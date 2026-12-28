using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Characters screen, bottom right: the move as the game plays it, beside a critter of the game for size.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>One figure on the stage: its move, the frame it shows and how far it came.</summary>
        private sealed class StageFigure
        {
            public FrmAnimation Move;
            public Texture2D[,] Frames;
            public int Frame;
            public float Next;
            public WalkSim Way;
        }

        private CharacterSet chrSet;
        private List<string> chrProblems = new List<string>();
        private CharacterImport.Standing chrStanding;
        private float chrBuildAt = -1f;
        private GameArt chrArt;
        private SpriteSheet chrCutter;
        private readonly Dictionary<string, SheetPicture> chrPictures = new Dictionary<string, SheetPicture>();
        private readonly Dictionary<string, FrmAnimation> chrBorrowMoves = new Dictionary<string, FrmAnimation>();
        private StageFigure chrMine, chrOther;
        private Texture2D hexPattern;
        private bool chrPlay = true, chrWalk = true, chrCompare = true;
        private int chrZoom = 2;

        private SpriteSheet Cutter { get { return chrCutter ?? (chrCutter = new SpriteSheet(canvas.Art.PaletteArgb)); } }

        private SheetPicture PictureOf(string id)
        {
            if (chrPictures.TryGetValue(id ?? "", out SheetPicture p)) return p;
            byte[] png = chr.Bytes(id);
            try { p = png == null ? null : SheetPicture.Decode(png); } catch (System.IO.InvalidDataException ex) { Debug.LogWarning(ex.Message); }
            return chrPictures[id ?? ""] = p;
        }

        private FrmAnimation BorrowMove(string code)
        {
            string key = chr.BorrowFrom + code;
            if (!chrBorrowMoves.TryGetValue(key, out FrmAnimation a)) chrBorrowMoves[key] = a = CritterPlace.ReadPlaced(gameFs, chr.BorrowFrom, code);
            return a;
        }

        /// <summary>Makes all moves again after a change. Called between frames, when the layout may change.</summary>
        private void BuildCharacter()
        {
            if (chrArt != canvas.Art) { chrArt = canvas.Art; chrCutter = null; chrArtNames = null; chrFound = null; chrBorrowMoves.Clear(); DropCharacterPictures(); }
            if (chr == null) { chrSet = null; chrProblems.Clear(); chrStanding = CharacterImport.Standing.New; return; }
            if (chrSet != null && (chrBuildAt < 0f || Time.realtimeSinceStartup < chrBuildAt)) return;
            chrBuildAt = -1f;
            // Whatever is wrong with a picture, the screen has to stay, or the user could not repair it.
            try { chrSet = new CharacterSet(chr, Cutter, PictureOf, BorrowMove); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                chrSet = new CharacterSet(new CharacterProject(), Cutter, PictureOf, BorrowMove);
                chrProblems = new List<string> { "The moves could not be made from these pictures. Change the settings of the sheet, or take it away." };
                RestartPreview();
                return;
            }
            chrStanding = CharacterImport.Find(gameFs, chr);
            chrProblems = CharacterImport.Problems(gameFs, protos, chr, chrSet);
            RestartPreview();
        }

        private void RestartPreview()
        {
            foreach (StageFigure f in new[] { chrMine, chrOther }) if (f != null) foreach (Texture2D t in f.Frames) if (t != null) DestroyImmediate(t);
            chrMine = chrOther = null;
        }

        private void DropCharacterPictures()
        {
            RestartPreview();
            foreach (Texture2D t in chrSheetTextures.Values) if (t != null) DestroyImmediate(t);
            chrSheetTextures.Clear();
            chrPictures.Clear();
            chrSet = null;
            if (hexPattern != null) DestroyImmediate(hexPattern);
        }

        private static StageFigure Figure(FrmAnimation move)
        {
            return move == null ? null : new StageFigure { Move = move, Frames = new Texture2D[6, move.Count], Next = Time.realtimeSinceStartup };
        }

        private void DrawCharacterPreview(Rect area)
        {
            GUILayout.BeginArea(area, panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Preview", accentStyle, GUILayout.Width(60f));
            chrPlay = GUILayout.Toggle(chrPlay, Tip("Play"), GUILayout.Width(52f));
            chrWalk = GUILayout.Toggle(chrWalk, Tip("Walk on hexes"), GUILayout.Width(116f));
            chrCompare = GUILayout.Toggle(chrCompare, Tip("Beside a game critter"), GUILayout.Width(150f));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("< Turn"), GUILayout.Width(56f))) { chrDirection = (chrDirection + 5) % 6; ResetWay(); }
            GUILayout.Label(SpriteSheet.DirectionNames[chrDirection], miniStyle, GUILayout.Width(70f));
            if (GUILayout.Button(Tip("Turn >"), GUILayout.Width(56f))) { chrDirection = (chrDirection + 1) % 6; ResetWay(); }
            if (GUILayout.Button(Tip(chrZoom + "x", "Preview zoom"), GUILayout.Width(36f))) chrZoom = chrZoom % 4 + 1;
            GUILayout.EndHorizontal();
            Rect stage = GUILayoutUtility.GetRect(area.width - 20f, area.height - 44f);
            if (Event.current.type == EventType.Repaint) DrawStage(stage);
            KeepTip(); GUILayout.EndArea();
        }

        private void ResetWay()
        {
            foreach (StageFigure f in new[] { chrMine, chrOther }) if (f != null) { f.Way = new WalkSim(); f.Frame = 0; }
        }

        private void DrawStage(Rect stage)
        {
            GUI.BeginGroup(stage);
            DrawRect(new Rect(0, 0, stage.width, stage.height), new Color(0.05f, 0.05f, 0.06f));
            // The middle of the stage is the middle of a hex; the pattern repeats around it.
            float w = stage.width / chrZoom, h = stage.height / chrZoom, midX = Mathf.Floor(w / 2f), midY = Mathf.Floor(h * 0.62f);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, stage.width, stage.height), HexPattern(), new Rect(-(midX - 16f) / 32f, (midY - 8f - h) / 24f, w / 32f, h / 24f));
            if (chrSet != null)
            {
                if (chrMine == null) chrMine = Figure(chrSet.Find(chrCode));
                bool sideways = SheetTravel.Hex[chrDirection].y == 0;
                Vector2 beside = sideways ? new Vector2(0f, -48f) : new Vector2(96f, 0f);
                if (chrCompare && chrOther == null && protos.TryGet(chr.Like, out ProtoInfo like)) chrOther = Figure(CritterPlace.ReadPlaced(gameFs, CritterArtName(like.Fid), chrCode));
                bool walk = chrWalk && CritterCodes.IsWalk(chrCode);
                int hexes = Mathf.Max(3, (int)((sideways ? w : h * 1.3f) / 32f) - 1);
                if (chrCompare) DrawFigure(chrOther, midX + beside.x, midY + beside.y, walk, hexes);
                DrawFigure(chrMine, midX, midY, walk, hexes);
            }
            GUI.EndGroup();
            string note = chrMine == null ? "Nothing to show yet." : chrCompare && chrOther == null ? "Choose the critter it behaves like to see it here for size." : "";
            if (note.Length > 0) GUI.Label(new Rect(stage.x + 8f, stage.y + 4f, stage.width - 16f, 20f), note, miniStyle);
        }

        private void DrawFigure(StageFigure f, float x, float y, bool walk, int hexes)
        {
            if (f == null) return;
            FrmFrame[] frames = f.Move.Dirs[chrDirection];
            float now = Time.realtimeSinceStartup;
            if (f.Next < now - 1f) f.Next = now;
            while (chrPlay && f.Next <= now)
            {
                f.Next += 1f / Mathf.Max(1, f.Move.Fps);
                f.Frame = (f.Frame + 1) % frames.Length;
                if (!walk) continue;
                f.Way.Step(chrDirection, frames[f.Frame].OffsetX, frames[f.Frame].OffsetY);
                if (f.Way.Hexes >= hexes) f.Way = new WalkSim();
            }
            FrmFrame frame = frames[f.Frame];
            if (f.Frames[chrDirection, f.Frame] == null) f.Frames[chrDirection, f.Frame] = SpriteThumbnails.FromFrame(frame, canvas.Art.PaletteArgb);
            Vector2Int hex = SheetTravel.Hex[chrDirection], at = new Vector2Int(frame.ArtOffsetX, frame.ArtOffsetY);
            if (walk) at += new Vector2Int(f.Way.X, f.Way.Y) + hex * (f.Way.Hexes - hexes / 2);
            else if (!CritterCodes.IsWalk(chrCode)) at = CritterPlace.Places(frames)[f.Frame];
            var r = new Rect(x + at.x - frame.Width / 2, y + at.y - frame.Height + 1, frame.Width, frame.Height);
            GUI.DrawTexture(new Rect(r.x * chrZoom, r.y * chrZoom, r.width * chrZoom, r.height * chrZoom), f.Frames[chrDirection, f.Frame]);
        }

        /// <summary>The outlines of hexes, 32 x 24 pixels, laid side by side over the stage.</summary>
        private Texture2D HexPattern()
        {
            if (hexPattern != null) return hexPattern;
            hexPattern = new Texture2D(32, 24, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[32 * 24];
            var line = new Color32(70, 110, 70, 255);
            void Dot(int x, int y) { px[(23 - (y % 24 + 24) % 24) * 32 + (x % 32 + 32) % 32] = line; }
            // Top edges and left side of a hex; its neighbours bring the rest.
            foreach (Vector2Int o in new[] { new Vector2Int(0, 0), new Vector2Int(16, 12) })
            {
                for (int i = 0; i < 16; i++) { Dot(o.x + 16 + i, o.y + i / 4); Dot(o.x + 15 - i, o.y + i / 4); }
                for (int i = 4; i < 12; i++) Dot(o.x, o.y + i);
            }
            hexPattern.SetPixels32(px);
            hexPattern.Apply(false, false);
            return hexPattern;
        }
    }
}
