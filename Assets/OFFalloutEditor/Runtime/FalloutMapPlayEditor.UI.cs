using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>Where the last mouse press arrived, for the GUI test.</summary>
        private Vector2 lastMouseDown = new Vector2(-1f, -1f);
        private int mouseDowns;

        private void OnGUI()
        {
            ApplyUiSize();
            MakeRoomForStrip();
            StartGuide();
            DrawGui();
            DrawLessonStrip();
            DrawGuide();
            DrawTooltip();
        }

        private void DrawGui()
        {
            if (Event.current.type == EventType.MouseDown) { lastMouseDown = Event.current.mousePosition * uiScale; mouseDowns++; CommitTileText(); }
            if (Event.current.type == EventType.Layout) ApplyPendingState();
            EnsureTheme();
            GUI.skin = theme;
            EnsureStyles();
            DrawBackground();
            HandleHelpKey();
            if (helpOpen && modalTitle == null && pickerMode == PickerMode.None) { DrawHelp(); return; }
            if (modalTitle != null) { DrawMessageModal(); return; }
            if (pickerMode != PickerMode.None) { DrawPickerModal(); return; }
            HandleCloseKey();
            if (introOpen) { DrawIntro(); return; }
            if (tutorialOpen) { DrawTutorialMenu(); return; }
            if (projectsOpen) { DrawProjects(); return; }
            if (modsOpen) { DrawMods(); return; }
            if (editorsOpen) { DrawEditors(); return; }
            if (modExportOpen) { DrawModExport(); return; }
            if (modCheckOpen) { DrawModCheck(); return; }
            if (findOpen) { DrawFindText(); return; }
            if (cacheOpen) { DrawCache(); return; }
            if (stampFilesOpen) { DrawStampFiles(); return; }
            if (piecesOpen) { DrawPieces(); return; }
            if (sceneryOpen) { DrawSceneryMaker(); return; }
            if (menuArtOpen) { DrawMenuArt(); return; }
            if (optionsOpen) { DrawOptions(); return; }
            if (whatsNewOpen) { DrawWhatsNew(); return; }
            if (f1WorldOpen) { DrawF1World(); return; }
            if (headScreenOpen) { DrawHeadScreen(); return; }
            if (designerOpen) { DrawDesigner(); return; }
            if (questEditorOpen) { DrawQuestEditor(); return; }
            if (worldMapOpen) { DrawWorldMapEditor(); return; }
            if (tilesetsOpen) { DrawTilesets(); return; }
            if (protoEditorOpen) { DrawProtoEditor(); return; }
            if (chrCheckOpen) { DrawCharacterCheck(); return; }
            if (charactersOpen) { DrawCharacters(); return; }
            if (fixboyOpen) { DrawFixboy(); return; }
            if (encounterOpen) { DrawEncounterPlanner(); return; }
            if (usesOpen && map != null) { DrawUses(); return; }
            if (cavePlannerOpen && caveModulesOpen && map != null) { DrawCaveModules(); return; }
            if (cavePlannerOpen && map != null) { DrawCavePlanner(); return; }
            if (linkPickOpen && map != null) { DrawLinkPick(); return; }
            HandleContentsKey();
            SyncSelection();
            HandleObjectMenu(); // First: any key closes it, also Undo.
            HandleUndoKeys();
            HandleGroupKeys();
            HandleToolKeys();
            HandleStripKeys();
            HandleTestKey();
            // Fixed screen areas: the top bar, the side panel and the map. What a tab holds never moves the map.
            float topHeight = TopBarHeight + (showGameDetails ? 64f : 0f);
            float statusHeight = 22f;
            float workHeight = UiHeight - topHeight - statusHeight;
            float sideWidth = Mathf.Clamp(sidePanelWidth, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.6f));
            DrawSideSplitter(new Rect(sideWidth - 2f, topHeight, 6f, workHeight));
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, topHeight));
            DrawToolbar();
            DrawProfileBar();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(0, topHeight, sideWidth, workHeight));
            if (showGameMapPicker) DrawGameMapPicker();
            if (dayOpen && (dayMap != map || uses == null)) dayOpen = dayPicking = false;
            if (dayOpen) DrawDay(); else DrawSideTabs();
            KeepTip(); GUILayout.EndArea();
            canvasCorner = new Vector2(sideWidth + 4f, topHeight);
            GUILayout.BeginArea(new Rect(sideWidth + 4f, topHeight, UiWidth - sideWidth - 4f, workHeight));
            DrawCanvasArea();
            KeepTip(); GUILayout.EndArea();
            DrawContents(new Rect(sideWidth + 4f, topHeight, UiWidth - sideWidth - 4f, workHeight));
            DrawTabList(new Rect(sideWidth + 4f, topHeight, UiWidth - sideWidth - 4f, workHeight));
            DrawHistoryWindow(new Rect(sideWidth + 4f, topHeight, UiWidth - sideWidth - 4f, workHeight));
            GUILayout.BeginArea(new Rect(0, UiHeight - statusHeight, UiWidth, statusHeight));
            GUILayout.BeginHorizontal(panelStyle);
            string toolName = (tool >= 0 && (int)tool < ToolNames.Length) ? ToolNames[(int)tool] : tool.ToString();
            string status = map == null ? "No map loaded" : string.Format("Tool: {0}   Elevation: {1}   Zoom: {2:0}%   {3}", toolName, activeElevation, canvas.Zoom * 100f, dirty ? "unsaved" : "saved");
            GUILayout.Label(status, miniStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            DrawObjectMenu();
        }

        private const float TopBarHeight = 66f;

        private void DrawToolbar()
        {
            if (moduleEdit != null) { DrawModuleBar(); return; }
            GUILayout.BeginHorizontal(panelStyle);
            if (GUILayout.Button(Tip("New"), GUILayout.Width(55))) ConfirmDiscardThen(() => { CreateMap(newMapGame); OfferGround(); });
            if (GUILayout.Button(Tip("Open Map..."), GUILayout.Width(99)))
                OpenMapDialog();
            if (GUILayout.Button(Tip("Open from Game..."), GUILayout.Width(134))) OpenGameMaps();
            Divider();
            if (GUILayout.Button(Tip("Save"), GUILayout.Width(57))) SaveCurrent();
            if (GUILayout.Button(Tip("Save As..."), GUILayout.Width(88))) SaveAs();
            Divider();
            GUI.enabled = history.CanUndo || pendingCommit;
            if (GUILayout.Button(Tip("Undo"), GUILayout.Width(55))) UndoEdit(false);
            GUI.enabled = history.CanRedo;
            if (GUILayout.Button(Tip("Redo"), GUILayout.Width(55))) UndoEdit(true);
            GUI.enabled = true;
            if (GUILayout.Button(Tip("History"), historyOpen ? accentStyleButton : GUI.skin.button, GUILayout.Width(64))) historyOpen = !historyOpen;
            Divider();
            if (GUILayout.Button(Tip("Test in Game"), GUILayout.Width(106))) RunMapInGame();
            if (GUILayout.Button(Tip("Help (F1)"), accentStyleButton, GUILayout.Width(86))) OpenHelp(null);
            if (GUILayout.Button(Tip("Options..."), GUILayout.Width(74))) OpenOptions();
            if (GUILayout.Button(Tip("Editors..."), GUILayout.Width(74))) { OpenEditors(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Characters..."), accentStyleButton, GUILayout.Width(100))) { OpenCharacters(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Main menu"), GUILayout.Width(84))) OpenIntro();
            if (GUILayout.Button(Tip("Quit"), GUILayout.Width(50))) AskClose();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void OpenMapDialog()
        {
            // The map on screen stays open in its tab, so nothing is thrown away here.
            StartPicker(PickerMode.OpenMap, "Open Fallout map", DefaultMapDir(), "", path => { introOpen = false; TryLoadMapFile(path); });
        }

        private void OpenFolderDialog()
        {
            StartPicker(PickerMode.GameFolder, "Choose your Fallout folder, or the folder of a mod", gameFolder, "", folder =>
            {
                LeaveGameData(() => OpenGameFolder(folder, () =>
                {
                    if (recoveryFailed && !dirty && moduleEdit == null) RecoverUnsavedMap(RecoveryDir);
                }));
            });
        }

        private void OpenGameMaps()
        {
            // The map on screen stays open in its tab, so nothing is thrown away here.
            if (gameFs == null)
            {
                StartPicker(PickerMode.GameFolder, "Choose your Fallout folder, or the folder of a mod", gameFolder, "", folder => OpenGameFolder(folder, () =>
                {
                    if (gameFs != null) { gameMapNames = gameFs.ListMapNames(); gameMapSearch = ""; pendingShowGameMapPicker = true; hasPendingShowGameMapPicker = true; }
                }));
                return;
            }
            gameMapNames = gameFs.ListMapNames();
            gameMapSearch = "";
            pendingShowGameMapPicker = !showGameMapPicker;
            hasPendingShowGameMapPicker = true;
        }

        private void DrawProfileBar()
        {
            if (moduleEdit != null) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("New maps for", miniStyle, GUILayout.Width(88));
            int newMapGameIndex = newMapGame == FalloutGame.Fallout2 ? 1 : 0;
            int chosen = EnumChoice<FalloutGame>("newmapgame", "", newMapGameIndex);
            if (chosen != newMapGameIndex)
            {
                newMapGame = chosen == 0 ? FalloutGame.Fallout1 : FalloutGame.Fallout2;
                PlayerPrefs.SetInt(PrefGame, (int)newMapGame);
                if (map != null && !dirty && currentPath == null && map.AllTopLevelObjects().Count() == 0 && map.GlobalVars.Count == 0 && map.LocalVars.Count == 0)
                    ChangeMapVersion(newMapGame);
            }
            GUILayout.Space(6);
            bool sfall = (compat & CompatibilityOptions.Sfall) != 0;
            bool hires = (compat & CompatibilityOptions.HiResPatch) != 0;
            bool newSfall = GUILayout.Toggle(sfall, Tip("Sfall"), GUILayout.Width(59));
            bool newHires = GUILayout.Toggle(hires, Tip("Hi-Res Patch"), GUILayout.Width(106));
            if (newSfall != sfall || newHires != hires)
            {
                compat = (newSfall ? CompatibilityOptions.Sfall : CompatibilityOptions.None) | (newHires ? CompatibilityOptions.HiResPatch : CompatibilityOptions.None);
                PlayerPrefs.SetInt(PrefCompat, (int)compat);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            Divider();
            // One short line; the full list of archives and mods opens on click.
            string summary = gameDataLoadFailed ? "Game data failed to load" : protos == null ? "No game data loaded"
                : "Game data: " + protos.LoadedFileCount + " prototypes" + (gameFs != null && gameFs.ModNames.Count > 0 ? ", " + gameFs.ModNames.Count + " mods" : "") + (OpenMod == null ? "" : ", saving into mod " + OpenMod);
            if (GUILayout.Button(Tip(summary + (showGameDetails ? "  (hide)" : "  (details)"), "Game data line"), gameDataLoadFailed ? accentStyle : miniStyle)) showGameDetails = !showGameDetails;
            GUILayout.FlexibleSpace();
            // In the second row: with big text the first one is full of buttons.
            string mapName = map == null ? "No map" : map.Name;
            OneLine(mapName, boldStyle);
            OneLine(dirty ? "unsaved" : (string.IsNullOrEmpty(currentPath) ? "not on disk" : "saved"), dirty ? accentStyle : miniStyle);
            Divider();
            DrawUiSize();
            GUILayout.EndHorizontal();
            if (showGameDetails)
            {
                GUILayout.BeginVertical(panelStyle);
                GUILayout.Label(gameStatus, wrapStyle);
                GUILayout.EndVertical();
            }
        }

        private void DrawGameMapPicker()
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            Bold("Maps in game data");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Close"), GUILayout.Width(57))) { pendingShowGameMapPicker = false; hasPendingShowGameMapPicker = true; }
            GUILayout.EndHorizontal();
            if (gameFs == null) Box("Load the Fallout game folder first.");
            else
            {
                Wrap(gameStatus + " Clean .MAP files are read from the archives before any loose .SAV file with the same name.");
                gameMapSearch = TextField("Search", gameMapSearch);
                string search = (gameMapSearch ?? "").Trim().ToUpperInvariant();
                var filtered = gameMapNames.Where(n => search.Length == 0 || n.ToUpperInvariant().Contains(search)).ToList();
                if (filtered.Count == 0) Mini("No maps match this search. Try another word or clear the search.");
                else Mini(filtered.Count + " map(s) found. Click one to see it; click it again or press Open to open it.");
                gameMapScroll = GUILayout.BeginScrollView(gameMapScroll, GUILayout.Height(190));
                int shown = 0;
                string open = null;
                foreach (string name in filtered)
                {
                    if (shown++ >= 150) break;
                    if (GUILayout.Button(name, name == pickedGameMap ? accentStyleButton : GUI.skin.button))
                    {
                        if (name == pickedGameMap) { open = name; break; }
                        pickedGameMap = name;
                        GUIUtility.ExitGUI();
                    }
                }
                GUILayout.EndScrollView();
                MarkLast(GuideTarget.List, 0);
                if (pickedGameMap.Length > 0 && filtered.Contains(pickedGameMap))
                {
                    float w = Mathf.Max(120f, sidePanelWidth - 46f);
                    string picked = pickedGameMap;
                    DrawMapPreview("game:" + picked, () => gameFs.ReadMapForEdit(picked), w, w * 0.62f);
                    if (GUILayout.Button(Tip("Open " + picked, "Open picked map"), accentStyleButton)) open = picked;
                }
                if (open != null) { OpenFromGame(open); GUIUtility.ExitGUI(); }
            }
            GUILayout.EndVertical();
        }

        private const float MinSideWidth = 240f;
        private const string PrefSideWidth = "OFFalloutEditor.Play.SideWidth";
        private float sidePanelWidth = 330f;
        private bool draggingSide;

        /// <summary>The edge between the side panel and the map: drag it to make the panel wider or narrower.</summary>
        private void DrawSideSplitter(Rect handle)
        {
            Event e = Event.current;
            bool hot = draggingSide || handle.Contains(e.mousePosition);
            if (e.type == EventType.Repaint) DrawRect(new Rect(handle.x + 2f, handle.y, 2f, handle.height), hot ? ThemeAccent : ThemeEdge);
            if (e.type == EventType.MouseDown && e.button == 0 && handle.Contains(e.mousePosition)) { draggingSide = true; e.Use(); }
            else if (draggingSide && e.type == EventType.MouseDrag) { sidePanelWidth = Mathf.Clamp(e.mousePosition.x, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.6f)); e.Use(); }
            else if (draggingSide && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)) { draggingSide = false; PlayerPrefs.SetFloat(PrefSideWidth, sidePanelWidth); e.Use(); }
        }

        private void DrawSideTabs()
        {
            // All seven tabs, in two rows, in the same order as the SideTab list.
            string[] tabs = { "Map", "Build", "Objects", "Variables", "Check", "Story" };
            int chosen = GUILayout.SelectionGrid((int)tab, UiTips.Tips(tabs, "Tab:"), 4, tabStyle);
            if (chosen != (int)tab) { tab = (SideTab)chosen; GUIUtility.keyboardControl = 0; GUIUtility.ExitGUI(); }
            GUILayout.Space(4);
            // The content is as wide as the panel, so nothing is cut off at the right; drag the panel edge for more room.
            float inner = Mathf.Max(120f, Mathf.Clamp(sidePanelWidth, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.6f)) - 34f);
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

        // ---------- Map tab ----------

    }
}
