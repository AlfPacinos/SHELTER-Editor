using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tilesets screen: the walls, corners, doors, windows, floor and roof of a building.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] WallSides = { "Back wall", "Front wall", "Left wall", "Right wall" };
        private static readonly string[] CornerNames = { "Back left", "Back right", "Front left", "Front right" };
        private int tilesetOpening;

        private void DrawBuildingSlots()
        {
            Section("Start from a style of the game");
            List<BuildingTemplate> styles = GameStyles().ToList();
            if (buildingStyles == null) { stylesRequested = true; Mini("Reading the house styles of the game..."); }
            else if (styles.Count > 0)
            {
                tilesetBase = Pick("tsstyle", Mathf.Clamp(tilesetBase, 0, styles.Count - 1), styles.Select(s => s.Label).ToArray(), 0);
                if (GUILayout.Button(Tip("Copy this style")))
                {
                    Tileset t = Tileset.FromStyle(styles[tilesetBase], Names, tileset.Name);
                    t.Path = tileset.Path; t.Pictures = tileset.Pictures;
                    tileset = t;
                    tilesetOpening = 0;
                    TouchTileset(); GUIUtility.ExitGUI();
                }
            }
            Section("Walls");
            Mini("Front and back walls take turns: a wide sprite, then a narrow one. Longer lists give more variety.");
            tileset.Back = WallSlots(0, tileset.Back);
            tileset.Front = WallSlots(1, tileset.Front);
            tileset.Left = WallSlots(2, tileset.Left);
            tileset.Right = WallSlots(3, tileset.Right);

            Section("Corners");
            Rect[] at = FlowRects(5, 86f, 104f);
            for (int i = 0; i < 4; i++)
            {
                int c = i;
                Slot(new Rect(at[i].x, at[i].y, at[i].width, at[i].height - 18f), false, new[] { tileset.Corners[i] }, n => tileset.Corners[c] = n, CornerNames[i].ToLowerInvariant() + " corner");
                GUI.Label(new Rect(at[i].x, at[i].yMax - 18f, at[i].width, 18f), CornerNames[i], miniStyle);
            }
            Slot(new Rect(at[4].x, at[4].y, at[4].width, at[4].height - 18f), false, new[] { tileset.FrontFirst }, n => tileset.FrontFirst = n, "optional: the narrow piece right after the front left corner");
            GUI.Label(new Rect(at[4].x, at[4].yMax - 18f, at[4].width, 18f), "After it", miniStyle);
            bool tall = GUILayout.Toggle(tileset.LeftStart == 2, Tip(" The back left corner covers the hex in front of it")), tallRight = GUILayout.Toggle(tileset.RightStart == 2, Tip(" The back right corner covers the hex in front of it"));
            if (tall != (tileset.LeftStart == 2)) { tileset.LeftStart = tall ? 2 : 1; TouchTileset(); }
            if (tallRight != (tileset.RightStart == 2)) { tileset.RightStart = tallRight ? 2 : 1; TouchTileset(); }

            DrawOpeningSlots();

            Section("Floor");
            DrawTileGrid(tileset.Floor, 84f);
            Section("Roof");
            Mini("The roof of a whole small house, with its edges. In bigger houses the middle repeats.");
            GUILayout.BeginHorizontal();
            GUI.enabled = chosenSprite.Length > 0 && spriteTab == 2;
            if (GUILayout.Button(Tip("Whole roof of this tile"))) { tileset.ResetRoof(chosenSprite); TouchTileset(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("No roof"))) { tileset.ResetRoof(""); TouchTileset(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            DrawTileGrid(tileset.Roof, 52f);
        }

        private string[] WallSlots(int side, string[] list)
        {
            bool row = side < BuildingKit.Left;
            int step = row ? 2 : 1, count = Steps(WallSides[side], list.Length, step, 24, step);
            if (count != list.Length)
            {
                // New slots go on with the pattern that is there.
                int old = list.Length;
                list = Enumerable.Range(0, count).Select(i => old == 0 ? "" : list[i % old]).ToArray();
                TouchTileset();
            }
            Rect[] at = FlowRects(list.Length, 56f, 88f);
            for (int i = 0; i < list.Length; i++)
            {
                int k = i;
                Slot(at[i], false, new[] { list[i] }, n => list[k] = n, row ? (i % 2 == 0 ? "wide" : "narrow") : "any");
            }
            return list;
        }

        private void DrawOpeningSlots()
        {
            Section("Doors and windows");
            List<TilesetOpening> all = tileset.Openings;
            tilesetOpening = Mathf.Clamp(tilesetOpening, 0, Mathf.Max(0, all.Count - 1));
            if (all.Count > 0) tilesetOpening = Pick("tsopening", tilesetOpening, all.Select((q, i) => (i + 1) + ": " + (q.Door ? "door" : "window") + ", " + WallSides[q.Side].ToLowerInvariant()).ToArray(), 0);
            GUILayout.BeginHorizontal();
            bool door = GUILayout.Button(Tip("New door")), window = GUILayout.Button(Tip("New window"));
            GUI.enabled = all.Count > 0;
            bool delete = GUILayout.Button(Tip("Delete it", "Delete opening"));
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (door || window) { all.Add(new TilesetOpening { Door = door, Side = all.Count > 0 ? all[tilesetOpening].Side : 0, Length = 3 }); tilesetOpening = all.Count - 1; TouchTileset(); GUIUtility.ExitGUI(); }
            if (delete) { all.RemoveAt(tilesetOpening); TouchTileset(); GUIUtility.ExitGUI(); }
            if (all.Count == 0) { Mini("No doors or windows yet: Add door and Add window will not work on this style."); return; }
            TilesetOpening o = all[tilesetOpening];
            int side = Pick("tsside", o.Side, WallSides, 0);
            if (side != o.Side) { o.Side = side; o.Ends = new string[0]; TouchTileset(); }
            int length = Steps("Hexes long", o.Length, 1, 12);
            if (length != o.Length) { o.Length = length; o.Pieces.RemoveAll(p => p.Along >= length); TouchTileset(); GUIUtility.ExitGUI(); }
            Mini("Each column is one hex along the wall. The frame goes on the wall line, the door in the same hex or beside it.");
            float w = Mathf.Min(64f, Mathf.Floor((slotAreaWidth - 70f) / o.Length)), h = 78f;
            Rect box = GUILayoutUtility.GetRect(70f + w * o.Length, h * 3f, GUILayout.ExpandWidth(false));
            string[] rows = o.Side < BuildingKit.Left ? new[] { "Behind", "Wall line", "In front" } : new[] { "Right side", "Wall line", "Left side" };
            for (int d = -1; d <= 1; d++)
            {
                GUI.Label(new Rect(box.x, box.y + (d + 1) * h + h / 2f - 10f, 68f, 20f), rows[d + 1], miniStyle);
                for (int k = 0; k < o.Length; k++)
                {
                    int along = k, away = d;
                    // Along a row, x grows to the left on the screen.
                    int col = o.Side < BuildingKit.Left ? o.Length - 1 - k : k;
                    List<TilesetPiece> cell = o.Pieces.Where(p => p.Along == along && p.Away == away).ToList();
                    Slot(new Rect(box.x + 70f + col * w, box.y + (d + 1) * h, w - 2f, h - 2f), false, cell.Select(p => p.Art).DefaultIfEmpty("").ToArray(), n => SetPiece(o, along, away, n), cell.Any(p => p.Art.Length == 0) ? "blocks the way, not seen" : null);
                }
            }
        }

        /// <summary>Puts a sprite into a door or window. A door takes the place of a door, a wall piece of a wall piece.</summary>
        private void SetPiece(TilesetOpening o, int along, int away, string art)
        {
            if (art.Length == 0) { o.Pieces.RemoveAll(p => p.Along == along && p.Away == away); return; }
            bool isDoor = Names.Building.TryGetValue(art, out ProtoInfo proto) && BuildingTemplate.IsDoor(protos, proto.Pid) && o.Door, isWall = Names.Walls.ContainsKey(art);
            TilesetPiece piece = o.Pieces.FirstOrDefault(p => p.Along == along && p.Away == away && (p.Art.Length == 0 || Names.Walls.ContainsKey(p.Art) == isWall));
            if (piece == null) o.Pieces.Add(piece = new TilesetPiece { Along = along, Away = away });
            piece.Art = art; piece.Door = isDoor; piece.Rotation = 0; piece.Flags = TemplatePiece.ProtoFlags;
        }
    }
}
