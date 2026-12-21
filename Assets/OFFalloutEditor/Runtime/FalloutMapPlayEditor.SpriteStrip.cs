using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Sprite strip under the map: real sprites to pick for placing or painting.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private enum StripCategory { Walls, Scenery, Items, Critters, FloorTiles, RoofTiles }
        private static readonly string[] StripCategoryNames = { "Walls", "Scenery", "Items", "Critters", "Floors", "Roofs" };
        private const float StripCellW = 84f, StripCellH = 92f, StripHeight = 124f;

        private readonly SpriteThumbnails thumbs = new SpriteThumbnails();
        private StripCategory stripCategory = StripCategory.Walls;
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

        private bool StripShowsTiles { get { return stripCategory == StripCategory.FloorTiles || stripCategory == StripCategory.RoofTiles; } }
        private int StripCount { get { return StripShowsTiles ? stripTiles.Count : stripProtos.Count; } }

        private void DrawSpriteStrip()
        {
            GUILayout.BeginVertical(boxStyle, GUILayout.Height(StripHeight));
            GUILayout.BeginHorizontal();
            int cat = GUILayout.Toolbar((int)stripCategory, StripCategoryNames, GUILayout.MinWidth(340), GUILayout.MaxWidth(470));
            if (cat != (int)stripCategory) { stripCategory = (StripCategory)cat; stripPage = 0; }
            GUILayout.Space(6);
            GUILayout.Label("Find", miniStyle, GUILayout.Width(28));
            string search = GUILayout.TextField(stripSearch ?? "", GUILayout.MinWidth(60), GUILayout.MaxWidth(130));
            if (search != stripSearch) { stripSearch = search; stripPage = 0; }
            GUILayout.Space(6);
            if (GUILayout.Button("Rotate (R): " + placeRotation, GUILayout.Width(100))) RotatePlacement();
            autoWallBlockers = GUILayout.Toggle(autoWallBlockers, "Wall blockers", GUILayout.Width(100));
            GUILayout.FlexibleSpace();
            GUILayout.Label(stripHoverLabel, miniStyle);
            GUILayout.EndHorizontal();

            RefreshStripList();
            Rect cells = GUILayoutUtility.GetRect(100f, StripCellH, GUILayout.ExpandWidth(true), GUILayout.Height(StripCellH));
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
            if (StripShowsTiles)
            {
                for (int i = 2; i < protos.TileNames.Length; i++)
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
            int perPage = Mathf.Max(1, Mathf.FloorToInt((area.width - 64f) / StripCellW));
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
            if (StripCount == 0) { GUI.Label(new Rect(area.x + 36f, area.y + 30f, area.width - 72f, 22f), "No sprites match.", miniStyle); return; }
            if (e.type == EventType.Repaint) stripHoverLabel = (stripPage + 1) + "/" + pages + " (" + StripCount + ")";
            for (int slot = 0; slot < perPage; slot++)
            {
                int index = stripPage * perPage + slot;
                if (index >= StripCount) break;
                Rect cell = new Rect(area.x + 32f + slot * StripCellW, area.y, StripCellW - 4f, area.height);
                DrawStripCell(cell, index, e);
            }
        }

        private void DrawStripCell(Rect cell, int index, Event e)
        {
            string label;
            bool selected;
            Texture2D tex;
            if (StripShowsTiles)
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
                DrawRect(cell, selected ? new Color(0.85f, 0.7f, 0.2f, 1f) : new Color(0.12f, 0.13f, 0.15f, 1f));
                DrawRect(new Rect(cell.x + 2, cell.y + 2, cell.width - 4, cell.height - 4), new Color(0.18f, 0.19f, 0.22f, 1f));
                Rect pic = new Rect(cell.x + 4, cell.y + 4, cell.width - 8, cell.height - 24);
                if (tex != null)
                {
                    float scale = Mathf.Min(1f, Mathf.Min(pic.width / tex.width, pic.height / tex.height));
                    float w = tex.width * scale, h = tex.height * scale;
                    GUI.DrawTexture(new Rect(pic.x + (pic.width - w) * 0.5f, pic.yMax - h, w, h), tex, ScaleMode.StretchToFill, true);
                }
                else GUI.Label(pic, "(no art)", miniStyle);
                GUI.Label(new Rect(cell.x + 3, cell.yMax - 19, cell.width - 6, 18), label, miniStyle);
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
            if (!autoWallBlockers || !WallBlockers.WantsBlockers(selectedProto) || !map.HasElevation(activeElevation)) return;
            var marks = WallBlockers.CoveredHexes(frame, hoverTile).Where(h => h != hoverTile && !WallBlockers.IsBlocked(map, activeElevation, h));
            canvas.DrawHexMarks(canvasRect, marks, new Color(1f, 0.55f, 0.15f, 0.9f));
        }

        /// <summary>Adds blocking hexes for a wall that was just placed. Returns how many were added.</summary>
        private int AddWallBlockers(MapObject wall)
        {
            if (!autoWallBlockers || wall == null || protos == null || !protos.TryGet(wall.Pid, out ProtoInfo info) || !WallBlockers.WantsBlockers(info)) return 0;
            ProtoInfo blocker = BlockerProto();
            if (blocker == null) return -1;
            FrmFrame frame = canvas.Art == null ? null : canvas.Art.GetObjectFrame(wall.Fid, wall.Rotation, 0);
            return WallBlockers.AddFor(map, wall, frame, blocker).Count;
        }
    }
}
