using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>World Map, Paint the map: the screen, its side panel and the grounds to choose from.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] PaintModes = { "Squares", "Free brush", "Copied land" };
        private const int PaintBySquare = 0, PaintByBrush = 1, PaintByCopy = 2;
        /// <summary>Not grounds: the old map, and taking only rivers and roads away.</summary>
        private const string OldLand = "", NoLines = "-";

        private bool worldPaintOpen, paintPlaces = true;
        private WorldPainting worldPainting;
        /// <summary>Where this painting belongs, also while another game is being opened.</summary>
        private string paintingPath;
        private int paintMode, paintSquares = 1, paintSize = 60, landSea = 22, landHills = 35, landRivers = 4;
        private string paintId = "sea";
        private Texture2D paintTexture;
        private Vector2 paintScroll;
        private readonly Dictionary<LandGround, Texture2D> paintSwatches = new Dictionary<LandGround, Texture2D>();
        private Texture2D paintOldSwatch;
        private LandLibrary<LandGround> ownLands;

        /// <summary>The painting of this game or mod is kept beside the other work of the editor.</summary>
        private string PaintingFile
        {
            get
            {
                string name = MarkOf(System.Text.Encoding.UTF8.GetBytes(gameFs.WriteFolder.ToLowerInvariant()));
                return Path.Combine(Application.persistentDataPath, "WorldPaintings", name.Replace('/', '_').Replace('+', '-').TrimEnd('=') + ".world");
            }
        }

        private LandLibrary<LandGround> OwnLands
        {
            get { return ownLands ?? (ownLands = new LandLibrary<LandGround>(Path.Combine(Application.persistentDataPath, "WorldGrounds"), LandGround.Extension,
                LandGround.FromFile, g => g.ToFile(), g => g.Name)); }
        }

        private void OpenWorldPaint()
        {
            if (worldPainting == null)
            {
                paintingPath = PaintingFile;
                worldPainting = WorldPainting.Open(gameFs, canvas.Art.PaletteArgb, paintingPath, out string why);
                if (worldPainting == null) { ShowMessage("This map cannot be painted", why); return; }
                if (worldPainting.Notice != null) ShowMessage("A new painting", worldPainting.Notice);
            }
            encountersOpen = false;
            CloseAreas();
            worldDragging = worldPanning = paintStroke = false;
            worldPaintOpen = true;
        }

        private void CloseWorldPaint()
        {
            EndPaintStroke();
            StopCutting();
            KeepPainting();
            worldPaintOpen = false;
        }

        /// <summary>Writes the painting to its file, so that it is there next time, in the game or not.</summary>
        private void KeepPainting()
        {
            if (worldPainting == null || !worldPainting.Unkept) return;
            try { worldPainting.Keep(paintingPath); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Debug.LogWarning("S.H.E.L.T.E.R.: the painted world map could not be kept: " + ex.Message); }
        }

        private void DropPainting()
        {
            worldPainting = null;
            worldPaintOpen = paintStroke = false;
            landEdit = null;
            StopCutting();
            if (paintTexture != null) Destroy(paintTexture);
            paintTexture = null;
            DropSwatches();
        }

        private void DropSwatches()
        {
            foreach (Texture2D t in paintSwatches.Values) if (t != null) Destroy(t);
            paintSwatches.Clear();
            if (paintOldSwatch != null) Destroy(paintOldSwatch);
            paintOldSwatch = null;
        }

        private float PaintSideWidth { get { return Mathf.Clamp(UiWidth * 0.27f, 300f, 400f); } }

        private void DrawWorldPaint()
        {
            WorldPaint paint = worldPainting.Paint;
            PaintKeys(paint);
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to the places"))) { CloseWorldPaint(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = paint.CanUndo;
            if (GUILayout.Button(Tip("Undo", "Undo painting"))) paint.Undo();
            GUI.enabled = paint.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo painting"))) paint.Redo();
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Put the map in the game..."), worldPainting.Unsaved ? accentStyleButton : GUI.skin.button)) { AskSavePainting(); GUIUtility.ExitGUI(); }
            GUI.enabled = worldPainting.InGame;
            if (GUILayout.Button(Tip("Bring the old map back..."))) { AskTakeOutPainting(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.Label(paint.Across + " x " + paint.Down + " squares", miniStyle);
            if (worldPainting.InGame && !worldPainting.Unsaved) GUILayout.Label("in the game", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = PaintSideWidth;
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, UiHeight - top), panelStyle);
            paintScroll = GUILayout.BeginScrollView(paintScroll);
            if (landEdit != null) DrawLandEdit(paint); else DrawPaintSide(paint);
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            DrawPaintView(new Rect(0, top, UiWidth - sideW - 4f, UiHeight - top), paint);
        }

        private void PaintKeys(WorldPaint paint)
        {
            Event k = Event.current;
            if (k.type != EventType.KeyDown || GUIUtility.keyboardControl != 0 || paintStroke) return;
            bool ctrl = k.control || k.command;
            if (ctrl && k.keyCode == KeyCode.Z && !k.shift) { paint.Undo(); k.Use(); }
            else if (ctrl && (k.keyCode == KeyCode.Y || k.keyCode == KeyCode.Z)) { paint.Redo(); k.Use(); }
            else if (k.keyCode == KeyCode.Escape && cutFor != CutFor.Nothing) { StopCutting(); k.Use(); }
        }

        private void DrawPaintSide(WorldPaint paint)
        {
            int mode = GUILayout.SelectionGrid(paintMode, UiTips.Tips(PaintModes, "Paint by "), 3);
            if (mode != paintMode) { paintMode = mode; StopCutting(); GUIUtility.ExitGUI(); }
            if (paintMode == PaintByCopy) DrawCopySide(paint);
            else
            {
                Section("What to put down");
                DrawGrounds(paint);
                if (paintMode == PaintBySquare) paintSquares = IntSlider("Squares at once", paintSquares, 1, 6);
                else paintSize = IntSlider("Brush size", paintSize, 3, 300);
                Wrap(paintMode == PaintBySquare ? "Click squares or drag over them. Each one joins the squares beside it, and the old land." : "Hold the left mouse button and drag. The brush is for small things: it paints over the squares.");
            }
            paintPlaces = GUILayout.Toggle(paintPlaces, Tip("Show the places"));

            Section("A whole new land");
            landSea = IntSlider("Sea, %", landSea, 0, 60);
            landHills = IntSlider("Mountains, %", landHills, 0, 100);
            landRivers = IntSlider("Rivers", landRivers, 0, 12);
            if (GUILayout.Button(Tip("Make a land"))) MakeLand(paint);

            Section("The whole map");
            if (GUILayout.Button(Tip("Use a picture...", "Use a picture as map"))) PickWorldPicture(paint);
            if (GUILayout.Button(Tip("Save as a picture...", "Save map as picture"))) SaveWorldPicture(paint);
            GUI.enabled = paint.Changed;
            if (GUILayout.Button(Tip("Clear the painting"))) paint.Clear();
            GUI.enabled = true;
        }

        /// <summary>Own grounds take the place of the ready one of their kind while they are chosen.</summary>
        private void MakeLand(WorldPaint paint)
        {
            LandGround now = ChosenLand;
            byte sea = paint.NumberOf("sea"), plain = paint.NumberOf("plain"), hills = paint.NumberOf("hills");
            if (now != null && now.Own && !now.IsLine)
            {
                byte own = paint.Use(now);
                if (own == 0) return;
                if (now.Is == LandGround.Shape.Water) sea = own;
                else if (now.Is == LandGround.Shape.Flat) plain = own;
                else hills = own;
            }
            paint.NewLand(UnityEngine.Random.Range(1, 1000000), landSea, landHills, landRivers, sea, plain, hills);
        }

        private LandGround ChosenLand { get { return worldPainting.Paint.Grounds.Find(g => g.Id == paintId
            && !g.Own) ?? OwnLands.Items.Find(g => g.Id == paintId); } }

        /// <summary>The number that the chosen ground has in the painting.</summary>
        private byte ChosenNumber(WorldPaint paint)
        {
            LandGround g = ChosenLand;
            if (g == null) return 0;
            int at = paint.Grounds.IndexOf(g);
            return at >= 0 ? (byte)(at + 1) : paint.Use(g);
        }

        private void DrawGrounds(WorldPaint paint)
        {
            var all = paint.Grounds.Where(g => !g.Own).Concat(OwnLands.Items).Select(g => (g.Id, g.Name, g)).ToList();
            all.Add((OldLand, "The old map", null));
            if (paintMode == PaintBySquare) all.Add((NoLines, "No river or road", null));
            else if (paintId == NoLines) paintId = OldLand;
            for (int i = 0; i < all.Count; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Math.Min(all.Count, i + 2); j++) GroundButton(paint, all[j].Id, all[j].Name, all[j].g);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            LandGround now = ChosenLand;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("New ground..."))) { EditLand(null, now); GUIUtility.ExitGUI(); }
            GUI.enabled = now != null && now.Own;
            if (GUILayout.Button(Tip("Change it...", "Change ground"))) { EditLand(now, now); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Open...", "Open ground file"))) { OpenGroundFile(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
        }

        private void GroundButton(WorldPaint paint, string id, string name, LandGround g)
        {
            Texture2D t = id == NoLines ? null : SwatchOf(paint, g);
            GUIContent c = Tip(name, g != null && g.Own ? "Own ground" : "Paint " + name);
            float width = (PaintSideWidth - 58f) * 0.5f;
            if (GUILayout.Button(new GUIContent(" " + c.text, t, c.tooltip), id == paintId ? accentStyleButton
                : GUI.skin.button, GUILayout.Height(44f), GUILayout.Width(width))) paintId = id;
        }

        private Texture2D SwatchOf(WorldPaint paint, LandGround g)
        {
            if (g == null) return paintOldSwatch != null ? paintOldSwatch : paintOldSwatch = Swatch(paint, null, 34);
            if (!paintSwatches.TryGetValue(g, out Texture2D t) || t == null) paintSwatches[g] = t = Swatch(paint, g, 34);
            return t;
        }

        private static Texture2D Swatch(WorldPaint paint, LandGround g, int size) { return TextureOf(paint.Sample(g, size), size, size); }

        /// <summary>Rows from the top, as the game keeps them.</summary>
        private static Texture2D TextureOf(uint[] px, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(Enumerable.Range(0, w * h).Select(i => ColourOf(px[(h - 1 - i / w) * w + i % w])).ToArray());
            t.Apply();
            return t;
        }

        private static Color32 ColourOf(uint c) { return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255); }
        private static Color32[] PaintColours(WorldPaint p) { return p.Palette.Select(ColourOf).ToArray(); }
    }
}
