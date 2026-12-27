using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The map bar above the map: view and tool groups, Hide and Show switches, and the collapse button.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefMapBarCollapsed = "OFFalloutEditor.Play.MapBarCollapsed";
        private bool mapBarCollapsed;

        private void DrawMapBar()
        {
            GUILayout.BeginHorizontal();
            string barLabel = mapBarCollapsed ? "Map bar \u25B8" : "Map bar \u25BE";
            if (GUILayout.Button(Tip(barLabel, "Map bar"), GUI.skin.button, GUILayout.Width(88), GUILayout.Height(22)))
            {
                mapBarCollapsed = !mapBarCollapsed;
                PlayerPrefs.SetInt(PrefMapBarCollapsed, mapBarCollapsed ? 1 : 0);
            }
            if (mapBarCollapsed)
            {
                GUILayout.Label(string.Format("Zoom {0:0}%   Elevation {1}   Tool: {2}", canvas.Zoom * 100f, activeElevation, ToolNames[(int)tool]), miniStyle);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                return;
            }
            GUILayout.Label("View:", miniStyle, GUILayout.Width(38));
            if (GUILayout.Button(Tip("Zoom -"), GUILayout.Width(66)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom / 1.25f);
                canvasDirty = true;
            }
            if (GUILayout.Button(Tip("Zoom +"), GUILayout.Width(66)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom * 1.25f);
                canvasDirty = true;
            }
            if (GUILayout.Button(Tip("Fit"), GUILayout.Width(44))) { canvas.RequestFit(); canvasDirty = true; }
            GUILayout.Space(8);
            GUILayout.Label("Tools:", miniStyle, GUILayout.Width(42));
            bool newRuler = GUILayout.Toggle(rulerActive, Tip("Ruler", "Ruler"), GUI.skin.button, GUILayout.Width(52));
            if (newRuler != rulerActive) SetRuler(newRuler);
            bool newCopy = GUILayout.Toggle(copyPropsActive, Tip("Copy properties", "Copy properties"), GUI.skin.button, GUILayout.Width(118));
            if (newCopy != copyPropsActive) SetCopyProperties(newCopy);
            GUILayout.Label(string.Format("Zoom {0:0}%   Elevation {1}   Tool: {2}", canvas.Zoom * 100f, activeElevation, ToolNames[(int)tool]), miniStyle);
            GUILayout.FlexibleSpace();
            if (map != null)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    string cell = hoverSqX >= 0 ? "square " + hoverSqX + ", " + hoverSqY + " (#" + (hoverSqY * MapConstants.SquareWidth + hoverSqX) + ")" : "square --";
                    GUILayout.Label(cell, miniStyle);
                }
                else
                {
                    string hex = hoverTile >= 0 ? "hex " + (hoverTile % MapConstants.HexWidth) + ", " + (hoverTile / MapConstants.HexWidth) + "  tile #" + hoverTile : "hex --";
                    GUILayout.Label(hex, miniStyle);
                }
            }
            GUILayout.EndHorizontal();
            // Second row: layers to hide and markers to show.
            GUILayout.BeginHorizontal(GUILayout.Height(24));
            GUILayout.Label("Hide:", miniStyle, GUILayout.Width(37));
            canvas.ShowWalls = HideToggle(canvas.ShowWalls, "Walls");
            canvas.ShowRoofs = HideToggle(canvas.ShowRoofs, "Roofs");
            canvas.ShowObjects = HideToggle(canvas.ShowObjects, "Objects");
            canvas.ShowCritters = HideToggle(canvas.ShowCritters, "Critters");
            GUILayout.Space(10);
            GUILayout.Label("Show:", miniStyle, GUILayout.Width(42));
            canvas.ShowHexGrid = ShowToggle(canvas.ShowHexGrid, "Hex grid", true);
            canvas.ShowScrollBlockers = ShowToggle(canvas.ShowScrollBlockers, "Scroll blockers", false);
            canvas.ShowWallBlockers = ShowToggle(canvas.ShowWallBlockers, "Wall blockers", false);
            canvas.ShowExitGrids = ShowToggle(canvas.ShowExitGrids, "Exit grids", false);
            canvas.ShowLights = ShowToggle(canvas.ShowLights, "Lights", false);
            SetIdle(ShowToggle(canvas.ShowIdle, "Idle", false));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void SetRuler(bool on)
        {
            rulerActive = on;
            rulerA = rulerB = -1;
            statusMessage = on ? "Ruler: click two hexes to measure." : "Ruler off.";
            canvasDirty = true;
        }

        private void SetCopyProperties(bool on)
        {
            copyPropsActive = on;
            copyPropsOnce = false;
            copyPropsSource = null;
            statusMessage = on ? "Copy properties: click the source object." : "Copy properties off.";
            canvasDirty = true;
        }
    }
}
