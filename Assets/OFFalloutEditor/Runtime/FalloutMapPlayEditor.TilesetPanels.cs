using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tilesets screen: the slots of a floor pattern, a road and a cave.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private int tilesetBase, swapFilter;
        private static readonly string[] SwapTabs = { "Walls", "Floor and rock", "Rocks" };

        private void DrawTilesetPanel()
        {
            string name = TextField("Tileset name", tileset.Name);
            if (name != tileset.Name) { tileset.Name = name; TouchTileset(); }
            if (slotHint.Length > 0) Box(slotHint);
            int lacking = tileset.Pictures.Count(p => !HasPicture(p));
            if (lacking > 0)
            {
                Box("This tileset brings " + lacking + " picture(s) of its own that this game folder does not have yet.");
                if (GUILayout.Button(Tip("Add its pictures to the game..."))) { ShowTilesetPictures(); GUIUtility.ExitGUI(); }
            }
            switch (tileset.Kind)
            {
                case TilesetKind.Building: DrawBuildingSlots(); break;
                case TilesetKind.Floor: DrawFloorSlots(); break;
                case TilesetKind.Road: DrawRoadSlots(); break;
                default: DrawCaveSlots(); break;
            }
        }

        private void DrawFloorSlots()
        {
            Section("The pattern");
            Wrap("The block repeats over the whole map, so separate strokes always line up. Left is east, as on the map.");
            int w = Steps("Tiles wide", tileset.Pattern.W, 1, 20), h = Steps("Tiles high", tileset.Pattern.H, 1, 20);
            if (w != tileset.Pattern.W || h != tileset.Pattern.H) { tileset.Pattern.Resize(w, h); TouchTileset(); GUIUtility.ExitGUI(); }
            bool roof = GUILayout.Toggle(tileset.OnRoof, Tip(" Made for roofs"));
            if (roof != tileset.OnRoof) { tileset.OnRoof = roof; TouchTileset(); }
            GUI.enabled = chosenSprite.Length > 0 && spriteTab == 2;
            if (GUILayout.Button(Tip("Fill empty slots"))) { for (int i = 0; i < tileset.Pattern.Names.Length; i++) if (tileset.Pattern.Names[i].Length == 0) tileset.Pattern.Names[i] = chosenSprite; TouchTileset(); }
            GUI.enabled = true;
            GUILayout.Space(4);
            DrawTileGrid(tileset.Pattern, 84f);
        }

        private void DrawRoadSlots()
        {
            Section("Start from a street of the game");
            if (tileBlend == null) { if (GUILayout.Button(Tip("Learn streets from the game maps (a few seconds)"))) { EnsureTileBlend(); GUIUtility.ExitGUI(); } }
            else
            {
                List<string> kinds = tileBlend.Streets.Kinds().Where(k => !StreetStyles.IsOwn(k)).ToList();
                if (kinds.Count > 0)
                {
                    tilesetBase = Pick("tsroad", Mathf.Clamp(tilesetBase, 0, kinds.Count - 1), kinds.Select(tileBlend.Streets.Label).ToArray(), 0);
                    if (GUILayout.Button(Tip("Copy this street")))
                    {
                        Tileset t = Tileset.FromStreet(tileBlend.Streets, kinds[tilesetBase], Names, tileset.Name);
                        tileset.RoadA = t.RoadA; tileset.RoadB = t.RoadB;
                        TouchTileset(); GUIUtility.ExitGUI();
                    }
                }
            }
            DrawRoadSide("Running from right to left", tileset.RoadA);
            DrawRoadSide("Running from the back to the front", tileset.RoadB);
        }

        private void DrawRoadSide(string title, TilesetRoad r)
        {
            Section(title);
            int road = r.Tiles.W - r.Left - r.Right;
            int left = Steps("Curb, first side", r.Left, 0, 6), width = Steps("Road squares across", road, 1, 12), right = Steps("Curb, second side", r.Right, 0, 6), along = Steps("Repeats after", r.Tiles.H, 1, 10);
            if (left != r.Left || width != road || right != r.Right || along != r.Tiles.H)
            {
                // Curbs keep their side when the road between them changes.
                var now = new TileGrid(left + width + right, along);
                for (int a = 0; a < along; a++)
                    for (int i = 0; i < now.W; i++)
                    {
                        int from = i < left ? Mathf.Min(i, r.Left - 1) : i < left + width ? r.Left + Mathf.Min(i - left, road - 1) : r.Right == 0 ? -1 : r.Left + road + Mathf.Min(i - left - width, r.Right - 1);
                        now.Set(i, a, from < 0 ? "" : r.Tiles.At(from, a % r.Tiles.H));
                    }
                r.Tiles = now; r.Left = left; r.Right = right;
                TouchTileset(); GUIUtility.ExitGUI();
            }
            GUILayout.Space(4);
            // Across is drawn from top to bottom, along from left to right, so a long row reads like the road.
            float w = Mathf.Min(72f, Mathf.Floor((slotAreaWidth - 60f) / r.Tiles.H)), h = Mathf.Round(w * 0.55f);
            Rect all = GUILayoutUtility.GetRect(60f + w * r.Tiles.H, h * r.Tiles.W, GUILayout.ExpandWidth(false));
            for (int i = 0; i < r.Tiles.W; i++)
            {
                bool curb = i < r.Left || i >= r.Tiles.W - r.Right;
                GUI.Label(new Rect(all.x, all.y + i * h + h / 2f - 10f, 58f, 20f), curb ? "Curb" : "Road", curb ? miniStyle : accentStyle);
                for (int a = 0; a < r.Tiles.H; a++)
                {
                    int ci = i, ca = a;
                    Slot(new Rect(all.x + 60f + a * w, all.y + i * h, w - 1f, h - 1f), true, new[] { r.Tiles.At(i, a) }, n => r.Tiles.Set(ci, ca, n), curb ? "curb" : "road");
                }
            }
        }

        private void DrawCaveSlots()
        {
            Section("The cave to start from");
            Wrap("Cave walls must fit on every side, so a cave tileset takes a whole cave and swaps its sprites one for one.");
            if (caveBrushData == null) { if (GUILayout.Button(Tip("Learn caves from the game maps (a few seconds)"))) { EnsureCaveBrush(); GUIUtility.ExitGUI(); } return; }
            List<CaveBrush.Style> caves = caveBrushData.Styles.Where(s => !s.Mine).ToList();
            string[] labels = new[] { tileset.CaveMap.Length > 0 ? "(a cave of your own)" : "(choose a cave)" }.Concat(caves.Select(c => c.Label)).ToArray();
            int now = tileset.CaveMap.Length > 0 ? 0 : 1 + caves.FindIndex(s => s.Maps.Contains(tileset.BaseCave));
            int at = Pick("tscave", now, labels, 0);
            if (at != now && at > 0) { tileset.BaseCave = caves[at - 1].Maps.First(); tileset.CaveMap = ""; tileset.Numbers.Clear(); TouchTileset(); GUIUtility.ExitGUI(); }
            GUI.enabled = map != null && moduleEdit == null && map.HasElevation(activeElevation);
            if (GUILayout.Button(Tip("Use the cave on the open map")))
            {
                try { tileset.TakeCave(map, activeElevation, protos, canvas.Art, Names); TouchTileset(); slotHint = ""; }
                catch (Exception ex) { ShowMessage("Could not take the cave", ex.Message); }
                GUIUtility.ExitGUI();
            }
            GUI.enabled = true;
            List<(string kind, string name)> sprites = CaveSprites();
            if (sprites.Count == 0) return;
            Section("Swap sprites");
            Mini("Left: the sprite of the cave. Right: what stands there instead. Empty: it stays.");
            int filter = GUILayout.Toolbar(swapFilter, UiTips.Tips(SwapTabs, "Swap:"));
            if (filter != swapFilter) { swapFilter = filter; spriteTab = filter == 0 ? 0 : filter == 1 ? 2 : 3; chosenSprite = ""; GUIUtility.ExitGUI(); }
            string kind = swapFilter == 0 ? Tileset.Wall : swapFilter == 1 ? Tileset.Tile : Tileset.Scenery;
            List<string> list = sprites.Where(s => s.kind == kind).Select(s => s.name).ToList();
            bool tile = kind == Tileset.Tile;
            Rect[] cells = FlowRects(list.Count, tile ? 158f : 128f, tile ? 58f : 92f);
            for (int i = 0; i < list.Count; i++)
            {
                string from = list[i];
                Rect c = cells[i];
                float w = c.width / 2f - 8f;
                var left = new Rect(c.x, c.y, w, c.height - 16f);
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(c, new Color(1f, 1f, 1f, 0.04f));
                    DrawSprite(left, SpriteTexture(from, tile));
                    GUI.Label(new Rect(c.x + 2f, c.yMax - 17f, c.width, 17f), from + (tile && caveBrushData.RockTiles.Contains(Names.Tile(from)) ? " (rock top)" : ""), overlaySmallStyle);
                    GUI.Label(new Rect(c.x + w + 2f, c.y + c.height / 2f - 18f, 14f, 20f), ">", miniStyle);
                }
                TilesetSwap swap = tileset.Swaps.FirstOrDefault(s => s.Kind == kind && s.From == from);
                Slot(new Rect(c.x + w + 14f, c.y, w, c.height - 16f), tile, new[] { swap == null ? "" : swap.To }, n =>
                {
                    tileset.Swaps.RemoveAll(s => s.Kind == kind && s.From == from);
                    if (n.Length > 0 && n != from) tileset.Swaps.Add(new TilesetSwap { Kind = kind, From = from, To = n });
                }, "instead of " + from);
            }
        }

        private string caveSpritesFor = "";
        private List<(string, string)> caveSprites = new List<(string, string)>();

        /// <summary>The sprites that can be swapped: those of the game's cave, or of the map kept in the tileset.</summary>
        private List<(string kind, string name)> CaveSprites()
        {
            string key = tileset.BaseCave + "/" + tileset.CaveMap.Length + "/" + tileset.Numbers.Count + "/" + artNames.GetHashCode();
            if (key == caveSpritesFor) return caveSprites;
            caveSpritesFor = key;
            if (tileset.CaveMap.Length > 0)
                return caveSprites = tileset.Numbers.Where(n => n.Art.Length > 0 && (n.Tile || (!BuildingTemplate.IsBlocker(protos, n.Number) && !BuildingTemplate.IsHiddenWall(n.Number))))
                    .Select(n => (n.Tile ? Tileset.Tile : PidUtil.TypeOf(n.Number) == (int)ObjectType.Wall ? Tileset.Wall : Tileset.Scenery, n.Art)).Distinct().OrderBy(n => n.Item2, StringComparer.Ordinal).ToList();
            CaveBrush.Style style = caveBrushData.Styles.FirstOrDefault(s => !s.Mine && s.Maps.Contains(tileset.BaseCave));
            return caveSprites = style == null ? new List<(string, string)>() : Tileset.SpritesOf(caveBrushData, style, protos, Names).Select(s => (s.kind, s.name)).ToList();
        }
    }
}
