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
                if (LearnCache.TryLoad("buildingstyles", gameFs, out BuildingStyleCache cached) && cached.Styles != null)
                {
                    buildingStyles = cached.Styles;
                    ApplyBuildingTilesets();
                    statusMessage = "House styles ready. Pick one in the strip.";
                    return;
                }
                var tents = new TentFinder();
                buildingStyles = BuildingTemplates.Learn(gameFs, protos, canvas.Art, tents: tents);
                int houses = buildingStyles.Count;
                buildingStyles.AddRange(tents.Styles());
                ApplyBuildingTilesets();
                LearnCache.Save("buildingstyles", gameFs, new BuildingStyleCache { Styles = buildingStyles });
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
            ResetTilesets();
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
                statusMessage = style.Label + ". Click the map to put it up. Tents have one size.";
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
            ForgetBuildPlans();
        }

        private void UpdateBuildDrag(int tile) { if (buildDragging && tile >= 0) buildDragEnd = tile; }

        private bool mergeBuildings = true;
        private BuildingMerge mergePlan;
        private (int, int, BuildingTemplate, int) mergePlanFor = (-1, -1, null, 0);

        /// <summary>How the building being dragged joins the ones it overlaps. Worked out again only when the drag moves.</summary>
        private BuildingMerge MergePlan()
        {
            if (!mergeBuildings || tool != ToolMode.Building || selectedStyle == null || buildDragStart < 0 || buildDragEnd < 0) return null;
            var key = (buildDragStart, buildDragEnd, selectedStyle, activeElevation);
            if (key == mergePlanFor) return mergePlan;
            mergePlanFor = key;
            return mergePlan = BuildingMerge.Find(map, activeElevation, protos, StripStylesAll, selectedStyle, BuildingGeometry.Hx(buildDragStart), BuildingGeometry.Hy(buildDragStart), BuildingGeometry.Hx(buildDragEnd), BuildingGeometry.Hy(buildDragEnd));
        }

        private BuildingRooms roomPlan;
        private (int, int, BuildingTemplate, int, ToolMode) roomPlanFor = (-1, -1, null, 0, ToolMode.Building);

        /// <summary>How the wall or box being dragged joins the walls that stand there: an inner wall, a room, or a building with a shared wall.</summary>
        private BuildingRooms RoomPlan()
        {
            if (selectedStyle == null || selectedStyle.IsTent || buildDragStart < 0 || buildDragEnd < 0 || (tool == ToolMode.Building && !mergeBuildings)) return null;
            var key = (buildDragStart, buildDragEnd, selectedStyle, activeElevation, tool);
            if (key == roomPlanFor) return roomPlan;
            roomPlanFor = key;
            return roomPlan = tool == ToolMode.WallLine ? BuildingTemplates.InnerWall(map, activeElevation, protos, selectedStyle, buildDragStart, buildDragEnd, StripStylesAll)
                : BuildingRooms.Box(map, activeElevation, protos, StripStylesAll, selectedStyle, BuildingGeometry.Hx(buildDragStart), BuildingGeometry.Hy(buildDragStart), BuildingGeometry.Hx(buildDragEnd), BuildingGeometry.Hy(buildDragEnd));
        }

        private void ForgetBuildPlans() { mergePlanFor = (-1, -1, null, 0); roomPlanFor = (-1, -1, null, 0, ToolMode.Building); }

        /// <summary>Every style, the one picked first: a tileset copied from a style of the game has the same walls, and the picked one should win.</summary>
        private List<BuildingTemplate> StripStylesAll
        {
            get
            {
                if (buildingStyles == null) return new List<BuildingTemplate>();
                return selectedStyle == null ? buildingStyles : new[] { selectedStyle }.Concat(buildingStyles.Where(s => s != selectedStyle)).ToList();
            }
        }

        private List<int> BuildPreviewHexes()
        {
            if (!buildDragging || buildDragStart < 0 || buildDragEnd < 0 || selectedStyle == null) return new List<int>();
            BuildingRooms rooms = RoomPlan();
            if (rooms != null) return rooms.Outline();
            BuildingMerge plan = MergePlan();
            if (plan != null) return plan.Outline();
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
                ForgetBuildPlans();
                BuildingRooms rooms = RoomPlan();
                BuildingMerge plan = rooms == null ? MergePlan() : null;
                BuildingEdit result = plan != null ? plan.Draw() : rooms != null ? rooms.Draw() : tool == ToolMode.WallLine && !selectedStyle.IsTent
                    ? BuildingTemplates.DrawWall(map, activeElevation, protos, selectedStyle, buildDragStart, buildDragEnd, StripStylesAll)
                    : selectedStyle.Stamp(map, activeElevation, protos, BuildingGeometry.Hx(buildDragStart), BuildingGeometry.Hy(buildDragStart), BuildingGeometry.Hx(buildDragEnd), BuildingGeometry.Hy(buildDragEnd));
                statusMessage = result.Message;
                if (!result.Done) return;
                MapEdgeFile.EnsureBlocks(edges, map);
                MarkDirtyAs("Build");
            }
            catch (Exception ex) { ShowMessage("Could not build", ex.Message); }
        }

        private void ClickDoorOrWindow(int tile)
        {
            if (buildingStyles == null) { stylesRequested = true; statusMessage = "Reading house styles first. Click again in a moment."; return; }
            BuildingEdit result = BuildingTemplates.AddOpening(map, activeElevation, protos, StripStylesAll, tile, tool == ToolMode.Door);
            if (result.Done) MarkDirtyAs("Build");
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
                tex = TilesetScene.House(style, protos, false).Render(canvas.Art, 176, 132, 1f, Vector2.zero, true);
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
