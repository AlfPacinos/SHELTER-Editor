using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The parts of the main screen: the menus on top, the tools at the left, the map in the middle, the settings at the right, the
    /// pictures under them and one line at the bottom that says what happened. What a tab holds never moves the map.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float MinSideWidth = 240f, MainBarHeight = 38f, StatusHeight = 24f;
        private const string PrefSideWidth = "OFFalloutEditor.Play.SideWidth";
        private float sidePanelWidth = 330f;
        private bool draggingSide;

        private float SideWidth { get { return Mathf.Clamp(sidePanelWidth, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.5f)); } }

        private void DrawMainAreas()
        {
            float top = MainBarHeight + (showGameDetails ? 64f : 0f), side = SideWidth;
            float strip = StripAreaHeight, high = UiHeight - top - StatusHeight - strip;
            var middle = new Rect(ToolColumnWidth + 2f, top, UiWidth - ToolColumnWidth - side - 6f, high);
            DrawSideSplitter(new Rect(UiWidth - side - 5f, top, 6f, high));
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, top));
            DrawToolbar();
            KeepTip(); GUILayout.EndArea();
            DrawToolColumn(new Rect(0, top, ToolColumnWidth, high));
            GUILayout.BeginArea(new Rect(UiWidth - side, top, side, high));
            if (showGameMapPicker) DrawGameMapPicker();
            if (dayOpen && (dayMap != map || uses == null)) dayOpen = dayPicking = false;
            if (dayOpen) DrawDay(); else DrawSideTabs();
            KeepTip(); GUILayout.EndArea();
            canvasCorner = middle.position;
            GUILayout.BeginArea(middle);
            DrawCanvasArea();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(0, top + high, UiWidth, strip));
            DrawSpriteStrip();
            KeepTip(); GUILayout.EndArea();
            DrawContents(middle);
            DrawTabList(middle);
            DrawHistoryWindow(middle);
            GUILayout.BeginArea(new Rect(0, UiHeight - StatusHeight, UiWidth, StatusHeight));
            DrawStatusLine();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawToolbar()
        {
            if (moduleEdit != null) { DrawModuleBar(); return; }
            GUILayout.BeginHorizontal(panelStyle);
            foreach (string menu in MenuNames) MenuHead(menu);
            Divider();
            if (GUILayout.Button(Tip("Save"), GUILayout.Width(57))) SaveCurrent();
            GUI.enabled = history.CanUndo || pendingCommit;
            if (GUILayout.Button(Tip("Undo"), GUILayout.Width(55))) UndoEdit(false);
            GUI.enabled = history.CanRedo;
            if (GUILayout.Button(Tip("Redo"), GUILayout.Width(55))) UndoEdit(true);
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Test in Game"), accentStyleButton, GUILayout.Width(106))) RunMapInGame();
            GUILayout.FlexibleSpace();
            // One short line; the full list of archives and mods opens on click.
            string summary = gameDataLoadFailed ? "Game data failed to load" : protos == null ? "No game data loaded"
                : (gameFs != null && gameFs.IsFallout1 ? "Fallout 1" : "Fallout 2")
                    + (gameFs != null && gameFs.ModNames.Count > 0 ? ", " + Many(gameFs.ModNames.Count, "mod", "mods") : "")
                    + (OpenMod == null ? "" : ", saving into mod " + OpenMod);
            if (GUILayout.Button(Tip(summary, "Game data line"), gameDataLoadFailed ? accentStyle : miniStyle)) showGameDetails = !showGameDetails;
            GUILayout.EndHorizontal();
            if (!showGameDetails) return;
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label(gameStatus, wrapStyle);
            GUILayout.EndVertical();
        }

        /// <summary>At the right end of the row with the maps.</summary>
        private void DrawElevationButtons()
        {
            GUI.enabled = map != null;
            GUILayout.Label("Elevation", miniStyle, GUILayout.ExpandWidth(false));
            for (int i = 0; i < MapConstants.ElevationNames.Length; i++)
            {
                bool there = map != null && map.HasElevation(i);
                if (GUILayout.Button(Tip(i.ToString(), there ? "Elevation button" : "Elevation empty"),
                    i == activeElevation ? accentStyleButton : there ? GUI.skin.button : tabStyle, GUILayout.Width(26), GUILayout.Height(22))) GoToElevation(i);
            }
            GUI.enabled = true;
        }

        private void GoToElevation(int level)
        {
            if (level == activeElevation) return;
            activeElevation = level;
            if (selectedObject != null && selectedObject.Elevation != level) selectedObject = null;
            RefreshCanvas();
        }

        /// <summary>The Show menu begins in the corner of the map. The click is taken by HandleMenus, before the map gets it.</summary>
        private void DrawShowButton(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint) return;
            var at = new Rect(canvasRect.x + 8f, canvasRect.y + 8f, 66f, 23f);
            GUI.Button(at, Tip(ShowMenu + " \u25BE", "Menu head:" + ShowMenu), menuOpen == ShowMenu ? accentStyleButton : GUI.skin.button);
            menuHeads[ShowMenu] = InWindow(at);
        }

        private void DrawStatusLine()
        {
            GUILayout.BeginHorizontal(panelStyle);
            if (map == null) GUILayout.Label("No map loaded", miniStyle);
            else
            {
                GUILayout.Label(string.IsNullOrEmpty(statusMessage) ? ToolHint()
                    : statusMessage, statusStyle, GUILayout.ExpandWidth(true), GUILayout.MinWidth(80f));
                bool square = tool == ToolMode.Floor || tool == ToolMode.Roof;
                string where = square ? hoverSqX < 0 ? "" : "Square " + hoverSqX + ", " + hoverSqY + " (#" + (hoverSqY * MapConstants.SquareWidth + hoverSqX) + ")"
                    : hoverTile < 0 ? "" : "Hex " + hoverTile % MapConstants.HexWidth + ", " + hoverTile / MapConstants.HexWidth + " (#" + hoverTile + ")";
                GUILayout.Label(where, miniStyle, GUILayout.Width(150f));
                GUILayout.Label("Zoom " + Mathf.RoundToInt(canvas.Zoom * 100f) + "%", miniStyle, GUILayout.Width(76f));
                GUILayout.Label(dirty ? "Unsaved" : string.IsNullOrEmpty(currentPath) ? "Not on disk" : "Saved", dirty ? accentStyle : miniStyle, GUILayout.Width(76f));
            }
            GUILayout.EndHorizontal();
        }

        private GUIStyle statusStyleMade;
        private GUIStyle statusStyle
        {
            get { return statusStyleMade ?? (statusStyleMade = new GUIStyle(miniStyle) { wordWrap = false, clipping = TextClipping.Clip }); }
        }

        /// <summary>The edge between the map and the settings: drag it to make them wider or narrower.</summary>
        private void DrawSideSplitter(Rect handle)
        {
            Event e = Event.current;
            bool hot = draggingSide || handle.Contains(e.mousePosition);
            if (e.type == EventType.Repaint) DrawRect(new Rect(handle.x + 2f, handle.y, 2f, handle.height), hot ? ThemeAccent : ThemeEdge);
            if (e.type == EventType.MouseDown && e.button == 0 && handle.Contains(e.mousePosition)) { draggingSide = true; e.Use(); }
            else if (draggingSide && e.type == EventType.MouseDrag)
            {
                sidePanelWidth = Mathf.Clamp(UiWidth - e.mousePosition.x, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.5f));
                e.Use();
            }
            else if (draggingSide && e.rawType == EventType.MouseUp) { draggingSide = false; PlayerPrefs.SetFloat(PrefSideWidth, sidePanelWidth); e.Use(); }
        }

        private static readonly SideTab[] TabOrder = { SideTab.Build, SideTab.Objects, SideTab.Map, SideTab.Variables, SideTab.Story, SideTab.Check };
        private static readonly string[] TabNames = { "Tool", "Objects", "Map", "Variables", "Story", "Check" };

        private void DrawSideTabs()
        {
            int now = Array.IndexOf(TabOrder, tab);
            GUIContent[] names = UiTips.Tips(TabNames, "Tab:");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < names.Length; i++)
            {
                if (!GUILayout.Button(names[i], i == now ? accentStyleButton : tabStyle, GUILayout.Height(24f)) || i == now) continue;
                tab = TabOrder[i];
                GUIUtility.keyboardControl = 0;
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            // The content is as wide as the panel, so nothing is cut off at the right; drag the panel edge for more room.
            float inner = Mathf.Max(120f, SideWidth - 34f);
            fieldLabelWidth = Mathf.Clamp(inner * 0.45f, 100f, 175f);
            sideScroll = GUILayout.BeginScrollView(sideScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(inner));
            switch (tab)
            {
                case SideTab.Map: DrawMapTab(); break;
                case SideTab.Build: DrawBuildTab(); break;
                case SideTab.Objects: DrawObjectsTab(); break;
                case SideTab.Variables: DrawVariablesTab(); break;
                case SideTab.Check: DrawCheckTab(); break;
                case SideTab.Story: DrawDialogueTab(); break;
            }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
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
