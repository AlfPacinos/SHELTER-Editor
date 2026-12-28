using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The tools Add basement and Add upper floor: one click in a house.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private BuildingFootprint levelHouse;
        private (int, int, object) levelHouseFor = (-1, -1, null);

        private bool IsLevelTool { get { return tool == ToolMode.Basement || tool == ToolMode.Upstairs; } }

        private void ClickAddLevel(int tile)
        {
            if (buildingStyles == null) { stylesRequested = true; statusMessage = "Reading house styles first. Click again in a moment."; return; }
            try
            {
                StartMapStep();
                var made = BuildingLevels.Add(map, activeElevation, protos, canvas.Art, buildingStyles, tile, tool == ToolMode.Basement, OwnNumber());
                if (made.Result.Done)
                {
                    MapEdgeFile.EnsureBlocks(edges, map);
                    EndMapStep();
                    JumpTo(made.Arrival, made.Level);
                }
                levelHouseFor = (-1, -1, null);
                statusMessage = made.Result.Message;
            }
            catch (Exception ex) { ShowMessage("Could not build", ex.Message); }
        }

        /// <summary>The outline of the house under the mouse, which gets the new floor.</summary>
        private void DrawLevelPreview(Rect canvasRect)
        {
            if (!IsLevelTool || map == null || protos == null || hoverTile < 0 || Event.current.type != EventType.Repaint) return;
            if (buildingStyles == null) { stylesRequested = true; return; }
            var key = (hoverTile, activeElevation, (object)history.State);
            if (!key.Equals(levelHouseFor))
            {
                levelHouseFor = key;
                levelHouse = BuildingFootprint.Find(map, activeElevation, protos, buildingStyles, hoverTile);
            }
            if (levelHouse.Problem == null) canvas.DrawHexMarks(canvasRect, levelHouse.Outline(), new Color(1f, 0.85f, 0.2f, 0.95f));
        }
    }
}
