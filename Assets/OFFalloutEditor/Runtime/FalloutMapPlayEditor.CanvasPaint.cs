using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Painting on the canvas and the Hide and Show switches of the map bar.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void PaintAt(int sx, int sy)
        {
            if (map == null) return;
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            bool roof = tool == ToolMode.Roof;
            map.SetTileArtId(activeElevation, sy * MapConstants.SquareWidth + sx, roof, BrushTileAt(sy * MapConstants.SquareWidth + sx, roof), brushFlags, keepTileFlags);
            MarkDirtyAs("Paint");
            statusMessage = "Painted " + (roof ? "roof" : "floor") + " tile " + brushArtId + " at square " + sx + ", " + sy + " (elevation " + activeElevation + ").";
        }

        private void PaintDragTo(int sx, int sy)
        {
            if (map == null) return;
            int target = sy * MapConstants.SquareWidth + sx;
            if (target == lastPaintedSquare) return;
            if (lastPaintedSquare < 0)
            {
                lastPaintedSquare = target;
                PaintAt(sx, sy);
                return;
            }
            int x = lastPaintedSquare % MapConstants.SquareWidth;
            int y = lastPaintedSquare / MapConstants.SquareWidth;
            int dx = Math.Abs(sx - x), stepX = x < sx ? 1 : -1;
            int dy = -Math.Abs(sy - y), stepY = y < sy ? 1 : -1;
            int err = dx + dy;
            int guard = 0;
            while ((x != sx || y != sy) && guard++ < 400)
            {
                int e2 = 2 * err;
                if (e2 >= dy && x != sx) { err += dy; x += stepX; }
                if (e2 <= dx && y != sy) { err += dx; y += stepY; }
                PaintAt(x, y);
            }
            lastPaintedSquare = target;
        }


        private Vector2 rightClickStart = new Vector2(-9999f, -9999f);
        private ToolMode toolBeforeSelect = ToolMode.Select;

        /// <summary>Right click: Select, or back to the tool used before it.</summary>
        private void ToggleSelectTool()
        {
            if (tool == ToolMode.Area && StopGroupAction()) return;
            if (tool == ToolMode.Select) { if (toolBeforeSelect != ToolMode.Select) tool = toolBeforeSelect; }
            else { toolBeforeSelect = tool; tool = ToolMode.Select; }
            canvasDirty = true;
        }

        /// <summary>A "Show" switch: lit when the markers are shown. Hex grid changes need the map drawn again.</summary>
        private bool ShowToggle(bool show, string label, bool redraw)
        {
            bool now = GUILayout.Toggle(show, Tip(label, "Show:" + label), tabStyle, GUILayout.Width(Mathf.Max(56f, label.Length * 6.2f + 12f)));
            RememberBarRect(label);
            if (now != show)
            {
                if (redraw) canvasDirty = true;
                statusMessage = now ? MarkerReport(label) : label + " hidden.";
            }
            return now;
        }

        /// <summary>A "Hide" switch: lit when the layer is hidden. Returns the new "show" value.</summary>
        /// <summary>Screen rects of the map bar switches, for the GUI test.</summary>
        private readonly Dictionary<string, Rect> barRects = new Dictionary<string, Rect>();
        private void RememberBarRect(string label)
        {
            if (Event.current.type == EventType.Repaint) barRects[label] = GUIUtility.GUIToScreenRect(GUILayoutUtility.GetLastRect());
        }

        /// <summary>What a Show switch now marks, so an empty map still answers the click.</summary>
        private string MarkerReport(string label)
        {
            if (map == null || !map.HasElevation(activeElevation)) return label + " shown.";
            var objects = map.Objects[activeElevation];
            int count;
            switch (label)
            {
                case "Scroll blockers": count = objects.Count(o => o.Pid == 0x0500000C); break;
                case "Wall blockers": count = protos == null ? 0 : objects.Count(o => BuildingTemplate.IsBlocker(protos, o.Pid)); break;
                case "Exit grids": count = objects.Count(o => PidUtil.IsExitGrid(o.Pid)); break;
                case "Lights": count = objects.Count(o => o.LightDistance > 0); break;
                default: return label + " shown" + (canvas.Zoom < 0.3f ? " (zoom in to see it)." : ".");
            }
            return count == 0 ? "No " + label.ToLowerInvariant() + " on elevation " + activeElevation + "." : label + " shown: " + count + " on elevation " + activeElevation + ".";
        }

        private bool HideToggle(bool show, string label)
        {
            bool hidden = GUILayout.Toggle(!show, Tip(label, "Hide:" + label), tabStyle, GUILayout.Width(64));
            RememberBarRect(label);
            if (hidden == show)
            {
                canvasDirty = true;
                statusMessage = label + (hidden ? " hidden on the map (the map file keeps them)." : " shown again.")
                    + (hidden && label == "Walls" && canvas.ShowRoofs ? " Hide Roofs too to see inside buildings." : "");
            }
            return !hidden;
        }
    }
}
