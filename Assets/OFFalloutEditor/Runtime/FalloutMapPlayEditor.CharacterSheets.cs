using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Characters screen, top right: the sprite sheet of a move with its cells, one cell close up for the foot point, and the settings.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly Dictionary<string, Texture2D> chrSheetTextures = new Dictionary<string, Texture2D>();
        private Vector2 chrSettingsScroll;
        private bool chrFootDrag, chrPickColour;
        private int chrDirection = 2;

        private void ShowMove(string code)
        {
            chrCode = code;
            chrPickColour = chrMarkPart = false;
            RestartPreview();
        }

        private Texture2D SheetTexture(string id)
        {
            if (chrSheetTextures.TryGetValue(id, out Texture2D tex) && tex != null) return tex;
            byte[] png = chr.Bytes(id);
            if (png == null) return null;
            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            tex.LoadImage(png);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return chrSheetTextures[id] = tex;
        }

        private void DrawCharacterSheet(float width, float height)
        {
            CritterMove move = CritterCodes.Find(chrCode);
            CharacterSheet s = chr.Sheet(chrCode);
            GUILayout.BeginHorizontal();
            GUILayout.Label(move.Name + "  (" + chrCode.ToUpperInvariant() + ")", accentStyle);
            GUILayout.FlexibleSpace();
            if (s != null) Mini(s.Source);
            GUILayout.EndHorizontal();
            if (s == null) { DrawMoveWithoutSheet(); return; }
            Texture2D tex = SheetTexture(s.Picture);
            if (tex == null) { Wrap("The picture of this move is missing. Add it again."); return; }
            GUILayout.BeginHorizontal();
            float h = height - 34f, settings = Mathf.Min(340f, width * 0.48f), close = Mathf.Clamp(h * 0.5f, 110f, 240f);
            GUILayout.BeginVertical(GUILayout.Width(width - settings - 10f));
            Rect sheet = GUILayoutUtility.GetRect(width - settings - 10f, h - close - 28f);
            DrawSheetCells(sheet, s, tex);
            Mini(chrMarkPart ? "Drag a box over the pictures of this move." : chrPickColour ? "Click the background in the picture above." : "Drag the cross to the ground between the feet:");
            Rect foot = GUILayoutUtility.GetRect(width - settings - 10f, close);
            DrawFootCell(foot, s, tex);
            GUILayout.EndVertical();
            GUILayout.BeginVertical(GUILayout.Width(settings));
            chrSettingsScroll = GUILayout.BeginScrollView(chrSettingsScroll);
            DrawSheetSettings(s, tex);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawMoveWithoutSheet()
        {
            if (chrSet == null) return;
            CharacterSet.Move m = chrSet.Moves[chrCode];
            if (chrSaid.Length > 0) GUILayout.Label(chrSaid, accentStyle);
            if (m.Problem.Length > 0) GUILayout.Label(m.Problem, accentStyle);
            Wrap(m.Source == MoveSource.Yours && chr.Model.Made.Contains(chrCode) ? "Made from your 3D model. Click Change the 3D model... to make it anew, or add a sheet to use your own pictures."
                : m.Source == MoveSource.Yours ? "This move comes from your FRM files. They go into the game as they are."
                : m.Source == MoveSource.Made ? "Made by the editor: " + CharacterFill.HowMade(chrCode) + ". Add a sheet to use your own pictures."
                : m.Source == MoveSource.Borrowed ? "Borrowed from " + chr.BorrowFrom + ": the character looks like that critter during this move."
                : m.Source == MoveSource.Missing ? "This move is missing." : "The game does not need this move. Add a sheet if you have pictures for it.");
            if (CritterCodes.AliasCodes.Contains(chrCode)) Wrap("Without your own pictures the game shows another critter here. The first Fallout 2, without sfall or Fallout 2 CE, always does.");
            if (chrCode == "aa" && m.Source == MoveSource.Missing) Wrap("Begin here: this is the one move you must add.");
            GUILayout.Space(6);
            if (GUILayout.Button(Tip("Add a sheet (PNG)..."), GUILayout.Width(190f))) { PickCharacterSheet(chrCode); GUIUtility.ExitGUI(); }
            CharacterSheet other = chr.Sheet("aa") ?? chr.Sheets.FirstOrDefault();
            if (other == null || !GUILayout.Button(Tip("Use the picture of " + CritterCodes.Find(other.Code).Name.ToLowerInvariant(), "Same picture"), GUILayout.Width(190f))) return;
            CharacterSource.AddSheet(chr, chrCode, chr.Bytes(other.Picture), other.Source, Cutter);
            GUIUtility.ExitGUI();
        }

        private void DrawSheetCells(Rect area, CharacterSheet s, Texture2D tex)
        {
            float scale = Mathf.Min(4f, Mathf.Min(area.width / tex.width, area.height / tex.height));
            var r = new Rect(area.x, area.y, tex.width * scale, tex.height * scale);
            Event e = Event.current;
            if (e.type == EventType.Repaint)
            {
                DrawRect(r, new Color(0.24f, 0.24f, 0.28f));
                GUI.DrawTexture(r, tex);
                foreach (int row in s.RowOf.Distinct())
                {
                    for (int i = 0; i < Mathf.Min(s.Frames, SpriteSheet.MaxFrames); i++)
                    {
                        RectInt c = SpriteSheet.CellRect(s, row, i);
                        var box = new Rect(r.x + c.x * scale, r.y + c.y * scale, c.width * scale, c.height * scale);
                        if (box.x < r.xMax && box.y < r.yMax) Outline(box, row == s.RowOf[chrDirection] ? new Color(1f, 0.7f, 0.2f, 0.95f) : new Color(0.4f, 0.85f, 1f, 0.55f));
                    }
                    RectInt at = SpriteSheet.CellRect(s, row, 0);
                    int[] who = Enumerable.Range(0, 6).Where(d => s.RowOf[d] == row).ToArray();
                    // Side by side the names would lie on each other: only the chosen one has room.
                    if (s.Across && row != s.RowOf[chrDirection]) continue;
                    if (at.y * scale < r.height) GUI.Label(new Rect(r.x + 3f + (s.Across ? at.x * scale : 0f), r.y + at.y * scale, 260f, 18f), who.Length == 6 ? "all" : string.Join(", ", who.Select(d => SpriteSheet.DirectionNames[d].ToLowerInvariant())), overlaySmallStyle);
                }
            }
            if (chrMarkPart) { MarkSheetPart(s, r, scale, tex); return; }
            if (e.type != EventType.MouseDown || e.button != 0 || !r.Contains(e.mousePosition)) return;
            int px = Mathf.Clamp((int)((e.mousePosition.x - r.x) / scale), 0, tex.width - 1), py = Mathf.Clamp((int)((e.mousePosition.y - r.y) / scale), 0, tex.height - 1);
            if (chrPickColour)
            {
                s.Key = (int)(PictureOf(s.Picture).Pixels[py * tex.width + px] & 0xFFFFFF);
                s.UseKey = s.OwnKey = true;
                chrPickColour = false;
            }
            else
            {
                // A click on a row shows its direction.
                int row = s.Across ? (px - s.MarginX) / Mathf.Max(1, s.CellW + s.GapX)
                    : (py - s.MarginY) / Mathf.Max(1, s.CellH + s.GapY), d = Array.IndexOf(s.RowOf, row);
                if (d >= 0) chrDirection = d;
            }
            GUIUtility.keyboardControl = 0;
            e.Use();
        }

        private static void Outline(Rect r, Color c)
        {
            DrawRect(new Rect(r.x, r.y, r.width, 1f), c);
            DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            DrawRect(new Rect(r.x, r.y, 1f, r.height), c);
            DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
        }

        /// <summary>The first frame of the shown direction, large, with the foot point on it.</summary>
        private void DrawFootCell(Rect area, CharacterSheet s, Texture2D tex)
        {
            if (s.CellW < 1 || s.CellH < 1) return;
            RectInt c = SpriteSheet.CellRect(s, s.RowOf[chrDirection], 0);
            float scale = Mathf.Min(area.width / s.CellW, area.height / s.CellH);
            var r = new Rect(area.x, area.y, s.CellW * scale, s.CellH * scale);
            Event e = Event.current;
            if (e.type == EventType.Repaint)
            {
                DrawRect(r, new Color(0.24f, 0.24f, 0.28f));
                GUI.DrawTextureWithTexCoords(r, tex, new Rect(c.x / (float)tex.width, 1f - c.yMax / (float)tex.height, c.width / (float)tex.width, c.height / (float)tex.height));
                float x = r.x + (s.FootX + 0.5f) * scale, y = r.y + (s.FootY + 0.5f) * scale;
                var red = new Color(1f, 0.25f, 0.2f);
                DrawRect(new Rect(x - 12f, y - 0.5f, 25f, 1.5f), red);
                DrawRect(new Rect(x - 0.5f, y - 12f, 1.5f, 25f), red);
            }
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { chrFootDrag = true; GUIUtility.keyboardControl = 0; }
            if (chrFootDrag && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                s.FootX = Mathf.Clamp((int)((e.mousePosition.x - r.x) / scale), 0, s.CellW - 1);
                s.FootY = Mathf.Clamp((int)((e.mousePosition.y - r.y) / scale), 0, s.CellH - 1);
                e.Use();
            }
            if (e.rawType == EventType.MouseUp) chrFootDrag = false;
        }

        private void DrawSheetSettings(CharacterSheet s, Texture2D tex)
        {
            fieldLabelWidth = 128f;
            DrawSheetFinder(s);
            int layout = SpriteSheet.LayoutOf(s);
            string[] names = SpriteSheet.LayoutNames.Concat(new[] { "Rows set by hand" }).ToArray();
            int picked = Pick("chrlayout", layout < 0 ? names.Length - 1 : layout, names, 0);
            if (picked != layout && picked >= 0 && picked < SpriteSheet.LayoutNames.Length) { SpriteSheet.UseLayout(s, picked); SpriteSheet.FitCells(s, tex.width, tex.height); GUIUtility.ExitGUI(); }
            s.Frames = Mathf.Max(1, IntField("Frames", s.Frames));
            if (GUILayout.Button(Tip("Fit cells to the picture"))) { SpriteSheet.FitCells(s, tex.width, tex.height); GUIUtility.ExitGUI(); }
            s.CellW = IntField("Cell width", s.CellW);
            s.CellH = IntField("Cell height", s.CellH);
            s.FirstColumn = IntField("First column", s.FirstColumn + 1) - 1;
            s.MarginX = IntField("Margin at the side", s.MarginX);
            s.MarginY = IntField("Margin on top", s.MarginY);
            s.GapX = IntField("Gap between columns", s.GapX);
            s.GapY = IntField("Gap between rows", s.GapY);
            s.Scale = IntField("Scale, percent", s.Scale);
            Mini("In the game: " + SpriteSheet.ScaledW(s) + " x " + SpriteSheet.ScaledH(s) + " pixels a cell.");
            Section("Time and way");
            s.Fps = IntSlider("Frames a second", s.Fps, 1, 30);
            if (CritterCodes.IsWalk(s.Code))
            {
                bool run = CritterCodes.IsRun(s.Code);
                s.Step = IntSlider("Step length", s.Step / 8, run ? 6 : 2, run ? 24 : 12) * 8;
                GUILayout.Label((s.Step * s.Fps / (32f * s.Frames)).ToString("0.0") + " hexes a second. Turn on Walk on hexes and change it until the feet stop sliding.", miniWrap);
            }
            else s.Action = IntField("Action frame", s.Action);
            Section("Foot point");
            s.FootX = IntField("Foot, from the left", s.FootX);
            s.FootY = IntField("Foot, from the top", s.FootY);
            if (GUILayout.Button(Tip("Use it for all moves"))) foreach (CharacterSheet o in chr.Sheets.Where(o => o.CellW == s.CellW && o.CellH == s.CellH)) { o.FootX = s.FootX; o.FootY = s.FootY; }
            Section("Background");
            s.UseKey = GUILayout.Toggle(s.UseKey, Tip("Take this colour away"));
            GUILayout.BeginHorizontal();
            Rect patch = GUILayoutUtility.GetRect(40f, 20f, GUILayout.ExpandWidth(false));
            if (Event.current.type == EventType.Repaint) DrawRect(patch, new Color((s.Key >> 16 & 255) / 255f, (s.Key >> 8 & 255) / 255f, (s.Key & 255) / 255f));
            bool pick = GUILayout.Toggle(chrPickColour, Tip("Pick it in the picture"), GUI.skin.button);
            if (pick != chrPickColour) { chrPickColour = pick; chrMarkPart = false; chrMarkFrom = chrMarkTo = Vector2.zero; }
            GUILayout.EndHorizontal();
            s.Tolerance = IntSlider("How near", s.Tolerance, 0, 80);
            Section("Rows or columns by hand");
            for (int d = 0; d < 6; d++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(SpriteSheet.DirectionNames[d], GUILayout.Width(90f));
                if (GUILayout.Button(Tip("-", "Row up"), GUILayout.Width(24f))) s.RowOf[d] = Mathf.Max(0, s.RowOf[d] - 1);
                GUILayout.Label((s.RowOf[d] + 1).ToString(), GUILayout.Width(22f));
                if (GUILayout.Button(Tip("+", "Row down"), GUILayout.Width(24f))) s.RowOf[d]++;
                s.Mirror[d] = GUILayout.Toggle(s.Mirror[d], Tip("mirrored"));
                GUILayout.EndHorizontal();
            }
        }
    }
}
