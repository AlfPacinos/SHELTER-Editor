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
            if (paintStroke && (helpOpen || modalTitle != null || pickerMode != PickerMode.None)) EndPaintStroke();
            if (helpOpen && modalTitle == null && pickerMode == PickerMode.None) { DrawHelp(); return; }
            if (modalTitle != null) { DrawMessageModal(); return; }
            if (pickerMode != PickerMode.None) { DrawPickerModal(); return; }
            HandleCloseKey();
            if (introOpen) { DrawIntro(); return; }
            if (tutorialOpen) { DrawTutorialMenu(); return; }
            if (projectsOpen) { DrawProjects(); return; }
            if (modsOpen) { DrawMods(); return; }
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
            if (perksOpen) { DrawPerks(); return; }
            if (encounterOpen) { DrawEncounterPlanner(); return; }
            if (usesOpen && map != null) { DrawUses(); return; }
            if (cavePlannerOpen && caveModulesOpen && map != null) { DrawCaveModules(); return; }
            if (cavePlannerOpen && map != null) { DrawCavePlanner(); return; }
            if (linkPickOpen && map != null) { DrawLinkPick(); return; }
            HandleMenus();
            HandleContentsKey();
            SyncSelection();
            HandleObjectMenu(); // First: any key closes it, also Undo.
            HandleUndoKeys();
            HandleGroupKeys();
            HandleToolKeys();
            HandleStripKeys();
            HandleTestKey();
            DrawMainAreas();
            DrawObjectMenu();
            DrawOpenMenu();
        }

        private const float TopBarHeight = 66f;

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

        // ---------- Map tab ----------

    }
}
