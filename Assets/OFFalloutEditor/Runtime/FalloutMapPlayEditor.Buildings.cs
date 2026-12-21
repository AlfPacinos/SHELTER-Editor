using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Building tools: draw a house or a wall copied from the game's own houses, add doors and windows.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<BuildingTemplate> buildingStyles;
        private BuildingTemplate selectedStyle;
        private bool stylesRequested;
        private bool buildDragging;
        private int buildDragStart = -1, buildDragEnd = -1;

        private bool IsBuildingTool { get { return tool == ToolMode.Building || tool == ToolMode.WallLine || tool == ToolMode.Door || tool == ToolMode.Window; } }

        private List<BuildingTemplate> StripStyles
        {
            get
            {
                if (buildingStyles == null) return new List<BuildingTemplate>();
                string s = (stripSearch ?? "").Trim().ToLowerInvariant();
                return s.Length == 0 ? buildingStyles : buildingStyles.Where(b => b.Label.ToLowerInvariant().Contains(s)).ToList();
            }
        }

        /// <summary>Finds the house styles once, from Update, after the strip has shown its "reading" note.</summary>
        private void EnsureBuildingStyles()
        {
            if (!stylesRequested || buildingStyles != null || gameFs == null || protos == null || canvas.Art == null) return;
            stylesRequested = false;
            try
            {
                var tents = new TentFinder();
                buildingStyles = BuildingTemplates.Learn(gameFs, protos, canvas.Art, tents: tents);
                int houses = buildingStyles.Count;
                buildingStyles.AddRange(tents.Styles());
                statusMessage = "Found " + houses + " house styles and " + (buildingStyles.Count - houses) + " tents in the game's maps. Pick one in the strip.";
            }
            catch (Exception ex)
            {
                buildingStyles = new List<BuildingTemplate>();
                statusMessage = "Could not read house styles: " + ex.Message;
            }
        }

        private void ResetBuildingStyles()
        {
            ResetTerrainKits();
            buildingStyles = null;
            selectedStyle = null;
            foreach (Texture2D t in housePreviews.Values) if (t != null) DestroyImmediate(t);
            housePreviews.Clear();
            buildDragging = false;
        }

        private void PickBuildingStyle(BuildingTemplate style)
        {
            selectedStyle = style;
            if (!IsBuildingTool) tool = ToolMode.Building;
            if (style.IsTent)
            {
                tool = ToolMode.Building;
                statusMessage = style.Label + " (test). Click the map to put it up. Tents have one size.";
                return;
            }
            statusMessage = "House style " + style.Label + ". Drag on the map to draw a house"
                + (style.Doors.Count > 0 ? ", then use Add door" : "") + (style.Windows.Count > 0 ? " and Add window" : "") + ".";
        }

        private void BeginBuildDrag(int tile)
        {
            if (selectedStyle == null) { statusMessage = "Pick a house style in the strip under the map first (Buildings)."; return; }
            buildDragging = true;
            buildDragStart = buildDragEnd = tile;
        }

        private void UpdateBuildDrag(int tile) { if (buildDragging && tile >= 0) buildDragEnd = tile; }

        private List<int> BuildPreviewHexes()
        {
            if (!buildDragging || buildDragStart < 0 || buildDragEnd < 0 || selectedStyle == null) return new List<int>();
            if (tool == ToolMode.WallLine && !selectedStyle.IsTent) return BuildingTemplates.WallHexes(buildDragStart, buildDragEnd, selectedStyle);
            return selectedStyle.Outline(BuildingGeometry.Hx(buildDragStart), BuildingGeometry.Hy(buildDragStart), BuildingGeometry.Hx(buildDragEnd), BuildingGeometry.Hy(buildDragEnd));
        }

        /// <summary>Draws the house or wall. One Undo removes it all.</summary>
        private void FinishBuildDrag()
        {
            if (!buildDragging) return;
            buildDragging = false;
            if (selectedStyle == null || buildDragStart < 0 || buildDragEnd < 0) return;
            try
            {
                BuildingEdit result = tool == ToolMode.WallLine && !selectedStyle.IsTent
                    ? BuildingTemplates.DrawWall(map, activeElevation, protos, selectedStyle, buildDragStart, buildDragEnd)
                    : selectedStyle.Stamp(map, activeElevation, protos, BuildingGeometry.Hx(buildDragStart), BuildingGeometry.Hy(buildDragStart), BuildingGeometry.Hx(buildDragEnd), BuildingGeometry.Hy(buildDragEnd));
                MapEdgeFile.EnsureBlocks(edges, map);
                MarkDirty();
                statusMessage = result.Message;
            }
            catch (Exception ex) { ShowMessage("Could not build", ex.Message); }
        }

        private void ClickDoorOrWindow(int tile)
        {
            if (buildingStyles == null) { stylesRequested = true; statusMessage = "Reading house styles first. Click again in a moment."; return; }
            BuildingEdit result = BuildingTemplates.AddOpening(map, activeElevation, protos, buildingStyles, tile, tool == ToolMode.Door);
            if (result.Done) MarkDirty();
            statusMessage = result.Message;
        }

        private readonly Dictionary<BuildingTemplate, Texture2D> housePreviews = new Dictionary<BuildingTemplate, Texture2D>();

        /// <summary>A small picture of the house with its roof, drawn once per style for the strip.</summary>
        private Texture2D HousePreview(BuildingTemplate style)
        {
            if (housePreviews.TryGetValue(style, out Texture2D cached)) return cached;
            Texture2D tex = null;
            if (canvas.Art != null && protos != null)
            {
                var scratch = FalloutMap.CreateNew("PREVIEW.MAP", FalloutGame.Fallout2);
                for (int i = 0; i < MapConstants.SquareCount; i++) scratch.Tiles[0][i] = ((uint)MapConstants.NoTile << 16) | (uint)MapConstants.NoTile;
                style.Stamp(scratch, 0, protos, style.X0, style.Y0, style.X0 + style.W - 1, style.Y0 + style.H - 1);
                MapScenePainter.HexCenter(BuildingGeometry.Tile(style.X0, style.Y0), out float ax, out float ay);
                MapScenePainter.HexCenter(BuildingGeometry.Tile(style.X0 + style.W - 1, style.Y0 + style.H - 1), out float bx, out float by);
                MapScenePainter.HexCenter(BuildingGeometry.Tile(style.X0 + style.W - 1, style.Y0), out float cx, out float cy);
                MapScenePainter.HexCenter(BuildingGeometry.Tile(style.X0, style.Y0 + style.H - 1), out float dx, out float dy);
                float minX = Mathf.Min(Mathf.Min(ax, bx), Mathf.Min(cx, dx)) - 40f, maxX = Mathf.Max(Mathf.Max(ax, bx), Mathf.Max(cx, dx)) + 40f;
                float minY = Mathf.Min(Mathf.Min(ay, by), Mathf.Min(cy, dy)) - 110f, maxY = Mathf.Max(Mathf.Max(ay, by), Mathf.Max(cy, dy)) + 20f;
                const int W = 176, H = 132;
                float zoom = Mathf.Min(W / (maxX - minX), H / (maxY - minY));
                var buf = new uint[W * H];
                MapScenePainter.Render(buf, W, H, scratch, 0, canvas.Art, zoom, W / 2f - ((minX + maxX) / 2f - MapScenePainter.WorldCenterX) * zoom,
                    H / 2f - ((minY + maxY) / 2f - MapScenePainter.WorldCenterY) * zoom, out int tiles, out int objects);
                tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        uint v = buf[y * W + x];
                        px[(H - 1 - y) * W + x] = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)((v >> 24) == 0 && (v & 0xFFFFFF) == 0 ? 0 : 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
            }
            housePreviews[style] = tex;
            return tex;
        }

        /// <summary>Yellow outline of the walls being drawn.</summary>
        private void DrawBuildPreview(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (buildDragging) canvas.DrawHexMarks(canvasRect, BuildPreviewHexes(), new Color(1f, 0.85f, 0.2f, 0.95f));
        }
    }
}
