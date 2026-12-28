using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The narrow column at the left with every tool: a picture, the name and the key. The settings of the tool stand at the right.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float ToolColumnWidth = 126f, ToolRowMin = 17f, ToolRowMax = 25f, ToolGap = 7f;
        private const string GroundRow = "Ground";
        private GUIStyle toolStyle, toolStyleOn, toolKeyStyle;
        private Vector2 toolScroll;

        /// <summary>In front stands what a first map needs; what belongs together stands together.</summary>
        private static readonly ToolMode[][] ToolGroups =
        {
            new[] { ToolMode.Select, ToolMode.Area, ToolMode.Object, ToolMode.Delete },
            new[] { ToolMode.Floor, ToolMode.Roof, ToolMode.Fill, ToolMode.FillRect, ToolMode.Erase, ToolMode.Road, ToolMode.Spray },
            new[] { ToolMode.Building, ToolMode.WallLine, ToolMode.Door, ToolMode.Window, ToolMode.Basement, ToolMode.Upstairs },
            new[] { ToolMode.Cave, ToolMode.Street, ToolMode.Ruin },
            new[] { ToolMode.Entrance, ToolMode.ExitGrid, ToolMode.Blocker }
        };

        /// <summary>The short name on the button. The full name stands over the settings of the tool.</summary>
        private static string ShortToolName(ToolMode t)
        {
            switch (t)
            {
                case ToolMode.Floor: return "Floor";
                case ToolMode.Roof: return "Roof";
                case ToolMode.Delete: return "Delete";
                case ToolMode.Entrance: return "Entrance";
                case ToolMode.Building: return "Building";
                case ToolMode.WallLine: return "Wall";
                case ToolMode.Door: return "Door";
                case ToolMode.Window: return "Window";
                case ToolMode.Basement: return "Basement";
                case ToolMode.Upstairs: return "Upper floor";
                case ToolMode.Cave: return "Cave";
                case ToolMode.Road: return "Road";
                case ToolMode.Spray: return "Spray";
                case ToolMode.Blocker: return "Blocker";
                case ToolMode.ExitGrid: return "Exit grid";
                case ToolMode.Street: return "Street";
                case ToolMode.Ruin: return "Ruin";
                default: return ToolNames[(int)t];
            }
        }

        private bool GroundShown { get { return groundOpen && tool == ToolMode.Select && moduleEdit == null; } }

        private void DrawToolColumn(Rect area)
        {
            if (toolStyle == null || toolStyle.font != GUI.skin.button.font)
            {
                var left = new RectOffset(26, 2, 0, 0);
                toolStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, padding = left, fontSize = 12, clipping = TextClipping.Clip };
                toolStyleOn = new GUIStyle(accentStyleButton) { alignment = TextAnchor.MiddleLeft, padding = left, fontSize = 12,
                    clipping = TextClipping.Clip };
                toolKeyStyle = new GUIStyle(miniStyle) { alignment = TextAnchor.MiddleRight, fontSize = 11, padding = new RectOffset(0, 6, 0, 0) };
            }
            int rows = ToolGroups.Sum(g => g.Length) + 1;
            float gaps = (ToolGroups.Length - 1) * ToolGap + 8f, high = Mathf.Clamp(Mathf.Floor((area.height - gaps) / rows), ToolRowMin, ToolRowMax);
            float all = rows * high + gaps, wide = area.width - (all > area.height ? 15f : 0f);
            GUILayout.BeginArea(area, panelStyle);
            KeepTip(); GUILayout.EndArea();
            toolScroll = GUI.BeginScrollView(area, toolScroll, new Rect(0, 0, wide, Mathf.Min(all, Mathf.Max(all, area.height - 1f))), false, false,
                GUIStyle.none, all > area.height ? theme.verticalScrollbar : GUIStyle.none);
            float y = 4f;
            foreach (ToolMode[] g in ToolGroups)
            {
                foreach (ToolMode t in g)
                {
                    if (ToolRow(new Rect(4f, y, wide - 8f, high - 1f), ToolLabel(t), t.ToString(), KeyOf(t), t == tool && !GroundShown)) PickTool(t);
                    y += high;
                    if (t != ToolMode.Roof) continue;
                    GUI.enabled = map != null && moduleEdit == null;
                    if (ToolRow(new Rect(4f, y, wide - 8f, high - 1f), Tip(GroundRow, "Fill the ground..."), GroundRow, "", GroundShown)) PickGround();
                    GUI.enabled = true;
                    y += high;
                }
                y += ToolGap;
            }
            KeepTip();
            GUI.EndScrollView();
        }

        private bool ToolRow(Rect at, GUIContent label, string icon, string key, bool on)
        {
            bool used = GUI.Button(at, label, on ? toolStyleOn : toolStyle);
            if (Event.current.type == EventType.Repaint)
            {
                Texture2D picture = ToolIcons.Of(icon);
                Color was = GUI.color;
                GUI.color = Ink(on ? ThemeBg : ThemeAccent);
                float side = Mathf.Min(16f, at.height - 2f);
                if (picture != null) GUI.DrawTexture(new Rect(at.x + 5f, at.center.y - side * 0.5f, side, side), picture);
                GUI.color = on ? Ink(ThemeBg) : was;
                if (key.Length > 0) GUI.Label(at, key, toolKeyStyle);
                GUI.color = was;
            }
            return used;
        }

        /// <summary>A click in the column: the tool, and its settings at the right.</summary>
        private void PickTool(ToolMode t)
        {
            groundOpen = false;
            TakeTool(t);
            ShowToolTab();
            GUIUtility.ExitGUI();
        }

        private void PickGround()
        {
            TakeTool(ToolMode.Select);
            groundOpen = true;
            ShowToolTab();
            GUIUtility.ExitGUI();
        }

        private void ShowToolTab()
        {
            GUIUtility.keyboardControl = 0;
            tab = SideTab.Build;
            sideScroll = Vector2.zero;
        }
    }
}
