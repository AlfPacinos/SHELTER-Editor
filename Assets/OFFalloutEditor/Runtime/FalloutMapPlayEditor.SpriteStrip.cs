using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Sprite strip under the map: real sprites to pick for placing or painting.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private enum StripCategory { Buildings, Walls, Scenery, Items, Critters, FloorTiles, RoofTiles }
        private static readonly string[] StripCategoryNames = { "Buildings", "Walls", "Scenery", "Items", "Critters", "Floors", "Roofs" };
        private const float StripCellW = 104f, StripCellH = 100f;
        private const string PrefStripRows = "OFFalloutEditor.Play.StripRows";
        /// <summary>Rows of sprites in the strip: 1 or 2.</summary>
        private int stripRows = 1;
        private float StripHeight { get { return 44f + stripRows * StripCellH; } }

        private readonly SpriteThumbnails thumbs = new SpriteThumbnails();
        private StripCategory stripCategory = StripCategory.Buildings;
        private string stripSearch = "";
        private int stripPage;
        private int placeRotation;
        private bool autoWallBlockers = true;
        private string stripHoverLabel = "";
        private string stripCacheKey;
        private List<ProtoInfo> stripProtos = new List<ProtoInfo>();
        private List<int> stripTiles = new List<int>();
        private ProtoInfo blockerProto;
        private bool blockerProtoSearched;
        private (object, int, int, int, int, int) wallGhostFor;
        private List<int> wallGhostHexes = new List<int>();

        private bool StripShowsTiles { get { return stripCategory == StripCategory.FloorTiles || stripCategory == StripCategory.RoofTiles; } }
        private bool StripShowsStyles { get { return stripCategory == StripCategory.Buildings; } }
        private int StripCount { get { return StripShowsStyles ? StripStyles.Count : StripShowsTiles ? stripTiles.Count : stripProtos.Count; } }

        private void DrawSpriteStrip()
        {
            // Narrow screens put the tools on a second header line, so nothing runs off the right edge.
            float headerWidth = StripCategoryNames.Length * 73f + 610f;
            bool twoLines = UiWidth - Mathf.Clamp(sidePanelWidth, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.6f)) < headerWidth;
            GUILayout.BeginVertical(panelStyle, GUILayout.Height(StripHeight + (twoLines ? 26f : 0f)));
            GUILayout.BeginHorizontal(GUILayout.Height(26));
            int cat = GUILayout.SelectionGrid((int)stripCategory, UiTips.Tips(StripCategoryNames, "Strip:"), StripCategoryNames.Length, tabStyle, GUILayout.Width(StripCategoryNames.Length * 73f));
            if (cat != (int)stripCategory) { stripCategory = (StripCategory)cat; stripPage = 0; }
            if (twoLines) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(GUILayout.Height(26)); }
            GUILayout.Space(6);
            GUILayout.Label("Find", miniStyle, GUILayout.Width(31));
            string search = GUILayout.TextField(stripSearch ?? "", GUILayout.MinWidth(60), GUILayout.MaxWidth(130));
            if (search != stripSearch) { stripSearch = search; stripPage = 0; }
            GUILayout.Space(6);
            if (GUILayout.Button(Tip("Rotate (R): " + placeRotation, "Rotate (R)"), GUILayout.Width(110))) RotatePlacement();
            autoWallBlockers = GUILayout.Toggle(autoWallBlockers, Tip("Wall blockers"), GUILayout.Width(110));
            if (GUILayout.Button(Tip(stripRows == 1 ? "2 rows" : "1 row"), GUILayout.Width(66))) { stripRows = stripRows == 1 ? 2 : 1; PlayerPrefs.SetInt(PrefStripRows, stripRows); stripPage = 0; }
            if (stripCategory == StripCategory.Critters && GUILayout.Button(Tip("New character..."), GUILayout.Width(118))) { OpenCharacters(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            GUILayout.Label(stripHoverLabel, miniStyle, GUILayout.Height(21));
            GUILayout.EndHorizontal();

            RefreshStripList();
            Rect cells = GUILayoutUtility.GetRect(100f, StripCellH * stripRows, GUILayout.ExpandWidth(true), GUILayout.Height(StripCellH * stripRows));
            if (Event.current.type != EventType.Layout) DrawStripCells(cells);
            GUILayout.EndVertical();
        }

        private void RefreshStripList()
        {
            string key = stripCategory + "|" + stripSearch + "|" + (protos == null ? 0 : protos.Catalog.Count);
            if (key == stripCacheKey) return;
            stripCacheKey = key;
            stripProtos = new List<ProtoInfo>();
            stripTiles = new List<int>();
            if (protos == null) return;
            string s = (stripSearch ?? "").Trim().ToLowerInvariant();
            if (StripShowsStyles) return;
            if (StripShowsTiles)
            {
                for (int i = 2; i < Mathf.Min(protos.TileNames.Length, MapConstants.ArtLimit); i++)
                {
                    string name = protos.TileNames[i] ?? "";
                    if (name.Length == 0 || name.StartsWith("reserve", System.StringComparison.OrdinalIgnoreCase)) continue;
                    if (s.Length == 0 || name.ToLowerInvariant().Contains(s) || i.ToString() == s) stripTiles.Add(i);
                }
                return;
            }
            int type = stripCategory == StripCategory.Walls ? (int)ObjectType.Wall : stripCategory == StripCategory.Scenery ? (int)ObjectType.Scenery
                : stripCategory == StripCategory.Items ? (int)ObjectType.Item : (int)ObjectType.Critter;
            foreach (ProtoInfo p in protos.Catalog)
            {
                if (PidUtil.TypeOf(p.Pid) != type) continue;
                if (s.Length > 0 && !(p.Name + " " + p.SubtypeName + " " + ((uint)p.Pid).ToString("X8")).ToLowerInvariant().Contains(s)) continue;
                stripProtos.Add(p);
            }
        }

        private void DrawStripCells(Rect area)
        {
            Event e = Event.current;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((area.width - 64f) / StripCellW));
            int perPage = perRow * stripRows;
            int pages = Mathf.Max(1, (StripCount + perPage - 1) / perPage);
            stripPage = Mathf.Clamp(stripPage, 0, pages - 1);
            Rect prev = new Rect(area.x, area.y, 28f, area.height), next = new Rect(area.xMax - 28f, area.y, 28f, area.height);
            if (GUI.Button(prev, "<")) stripPage = Mathf.Max(0, stripPage - 1);
            if (GUI.Button(next, ">")) stripPage = Mathf.Min(pages - 1, stripPage + 1);
            if (e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
            {
                stripPage = Mathf.Clamp(stripPage + (e.delta.y > 0 ? 1 : -1), 0, pages - 1);
                e.Use();
            }
            if (protos == null) { GUI.Label(new Rect(area.x + 36f, area.y + 30f, area.width - 72f, 22f), "Load the game folder to see sprites.", miniStyle); return; }
            if (StripShowsStyles && buildingStyles == null) { stylesRequested = true; GUI.Label(new Rect(area.x + 36f, area.y + 30f, area.width - 72f, 22f), "Reading house styles from the game's maps (one time, a few seconds)...", miniStyle); return; }
            if (StripCount == 0) { GUI.Label(new Rect(area.x + 36f, area.y + 30f, area.width - 72f, 22f), "No sprites match.", miniStyle); return; }
            if (e.type == EventType.Repaint) stripHoverLabel = (stripPage + 1) + "/" + pages + " (" + StripCount + ")";
            for (int slot = 0; slot < perPage; slot++)
            {
                int index = stripPage * perPage + slot;
                if (index >= StripCount) break;
                Rect cell = new Rect(area.x + 32f + (slot % perRow) * StripCellW, area.y + (slot / perRow) * StripCellH, StripCellW - 4f, StripCellH - 4f);
                DrawStripCell(cell, index, e);
            }
        }

        private void DrawStripCell(Rect cell, int index, Event e)
        {
            string label;
            bool selected;
            Texture2D tex;
            if (StripShowsStyles)
            {
                BuildingTemplate st = StripStyles[index];
                label = st.Label;
                selected = selectedStyle == st && IsBuildingTool;
                tex = HousePreview(st);
            }
            else if (StripShowsTiles)
            {
                int id = stripTiles[index];
                label = id + " " + protos.TileNames[id];
                bool roof = stripCategory == StripCategory.RoofTiles;
                selected = brushArtId == id && tool == (roof ? ToolMode.Roof : ToolMode.Floor);
                tex = thumbs.ForTile(canvas.Art, id);
            }
            else
            {
                ProtoInfo p = stripProtos[index];
                label = p.Name;
                selected = selectedProto != null && selectedProto.Pid == p.Pid && tool == ToolMode.Object;
                tex = thumbs.ForObject(canvas.Art, p.Fid, placeRotation);
            }
            if (e.type == EventType.Repaint)
            {
                bool hovered = cell.Contains(e.mousePosition);
                DrawRect(cell, selected ? ThemeAccent : hovered ? ThemeHover : ThemeEdge);
                DrawRect(new Rect(cell.x + 2, cell.y + 2, cell.width - 4, cell.height - 4), ThemePanel);
                Rect pic = new Rect(cell.x + 4, cell.y + 4, cell.width - 8, cell.height - 26);
                if (tex != null)
                {
                    float scale = Mathf.Min(1f, Mathf.Min(pic.width / tex.width, pic.height / tex.height));
                    float w = tex.width * scale, h = tex.height * scale;
                    GUI.DrawTexture(new Rect(pic.x + (pic.width - w) * 0.5f, pic.yMax - h, w, h), tex, ScaleMode.StretchToFill, true);
                }
                else GUI.Label(pic, "(no art)", miniStyle);
                GUI.Label(new Rect(cell.x + 3, cell.yMax - 22, cell.width - 6, 20), label, miniStyle);
                if (cell.Contains(e.mousePosition)) stripHoverLabel = label;
            }
            if (e.type == EventType.MouseDown && e.button == 0 && cell.Contains(e.mousePosition))
            {
                PickStripEntry(index);
                e.Use();
            }
        }

        /// <summary>Makes a strip entry the object to place or the tile brush.</summary>
        private void PickStripEntry(int index)
        {
            GUIUtility.keyboardControl = 0;
            if (StripShowsStyles) { PickBuildingStyle(StripStyles[index]); canvasDirty = true; return; }
            if (StripShowsTiles)
            {
                brushArtId = stripTiles[index];
                tool = stripCategory == StripCategory.RoofTiles ? ToolMode.Roof : ToolMode.Floor;
                statusMessage = "Brush: tile " + brushArtId + " " + protos.TileNames[brushArtId] + ". Click or drag on the map to paint.";
            }
            else
            {
                selectedProto = stripProtos[index];
                tool = ToolMode.Object;
                statusMessage = "Placing " + selectedProto.Name + ". Click a hex. Press R to rotate.";
            }
            canvasDirty = true;
        }

        private void RotatePlacement()
        {
            placeRotation = (placeRotation + 1) % 6;
            statusMessage = "Placement rotation " + placeRotation + ".";
        }

        /// <summary>R rotates the object to place, when no text field has focus.</summary>
        private void HandleStripKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.R || e.control || e.command || e.alt || GUIUtility.keyboardControl != 0) return;
            RotatePlacement();
            e.Use();
        }

        private ProtoInfo BlockerProto()
        {
            if (!blockerProtoSearched) { blockerProto = WallBlockers.FindBlockerProto(protos); blockerProtoSearched = true; }
            return blockerProto;
        }

        private FrmFrame PlacementFrame()
        {
            return selectedProto == null || canvas.Art == null ? null : canvas.Art.GetObjectFrame(selectedProto.Fid, placeRotation, 0);
        }

        /// <summary>See-through preview of the object to place, and the blocking hexes a wall would add.</summary>
        private void DrawPlacementGhost(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || tool != ToolMode.Object || selectedProto == null || hoverTile < 0) return;
            FrmFrame frame = PlacementFrame();
            canvas.DrawGhost(canvasRect, hoverTile, frame, thumbs.ForObject(canvas.Art, selectedProto.Fid, placeRotation), new Color(1f, 1f, 1f, 0.6f));
            if (DrawSceneryGhost(canvasRect)) return;
            if (!autoWallBlockers || !WallBlockers.WantsBlockers(selectedProto) || !map.HasElevation(activeElevation)) return;
            var key = ((object)map, map.Objects[activeElevation].Count, activeElevation, hoverTile, selectedProto.Pid, placeRotation);
            if (!key.Equals(wallGhostFor))
            {
                wallGhostFor = key;
                wallGhostHexes = WallBlockers.Needed(map, activeElevation, frame, hoverTile, 0, 0, protos);
            }
            canvas.DrawHexMarks(canvasRect, wallGhostHexes, new Color(1f, 0.55f, 0.15f, 0.9f));
        }

        /// <summary>Adds blocking hexes for a wall that was just placed. Returns how many were added.</summary>
        private int AddWallBlockers(MapObject wall)
        {
            if (!autoWallBlockers || wall == null || protos == null || !protos.TryGet(wall.Pid, out ProtoInfo info) || !WallBlockers.WantsBlockers(info)) return 0;
            ProtoInfo blocker = BlockerProto();
            if (blocker == null) return -1;
            FrmFrame frame = canvas.Art == null ? null : canvas.Art.GetObjectFrame(wall.Fid, wall.Rotation, 0);
            return WallBlockers.AddFor(map, wall, frame, blocker, protos).Count;
        }
    }
}
