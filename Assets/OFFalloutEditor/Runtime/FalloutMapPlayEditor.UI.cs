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
        private void OnGUI()
        {
            if (Event.current.type == EventType.Layout) ApplyPendingState();
            EnsureStyles();
            if (modalTitle != null) { DrawMessageModal(); return; }
            if (pickerMode != PickerMode.None) { DrawPickerModal(); return; }
            HandleUndoKeys();
            HandleStripKeys();
            GUILayout.BeginVertical(GUILayout.ExpandHeight(true));
            DrawToolbar();
            DrawProfileBar();
            float sideWidth = Mathf.Min(320f, Mathf.Max(240f, Screen.width * 0.35f));
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(sideWidth), GUILayout.ExpandHeight(true));
            if (showGameMapPicker) DrawGameMapPicker();
            DrawSideTabs();
            GUILayout.EndVertical();
            DrawCanvasArea();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawToolbar()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New", GUILayout.Width(50))) ConfirmDiscardThen(() => CreateMap(newMapGame));
            if (GUILayout.Button("Open Map...", GUILayout.Width(90)))
                ConfirmDiscardThen(() => StartPicker(PickerMode.OpenMap, "Open Fallout map", DefaultMapDir(), "", path => TryLoadMapFile(path)));
            if (GUILayout.Button("Open from Game...", GUILayout.Width(128)))
            {
                ConfirmDiscardThen(() =>
                {
                    if (gameFs == null)
                    {
                        StartPicker(PickerMode.GameFolder, "Choose Fallout game folder (contains master.dat)", gameFolder, "", folder =>
                        {
                            TryLoadGameFolder(folder, true);
                            if (gameFs != null) { gameMapNames = gameFs.ListMapNames(); gameMapSearch = ""; pendingShowGameMapPicker = true; hasPendingShowGameMapPicker = true; }
                        });
                        return;
                    }
                    gameMapNames = gameFs.ListMapNames();
                    gameMapSearch = "";
                    pendingShowGameMapPicker = !showGameMapPicker;
                    hasPendingShowGameMapPicker = true;
                });
            }
            GUILayout.Space(6);
            GUI.enabled = history.CanUndo || pendingCommit;
            if (GUILayout.Button("Undo", GUILayout.Width(50))) UndoEdit(false);
            GUI.enabled = history.CanRedo;
            if (GUILayout.Button("Redo", GUILayout.Width(50))) UndoEdit(true);
            GUI.enabled = true;
            GUILayout.Space(6);
            if (GUILayout.Button("Save", GUILayout.Width(52))) SaveCurrent();
            if (GUILayout.Button("Save As...", GUILayout.Width(80))) SaveAs();
            GUILayout.Space(6);
            if (GUILayout.Button("Game Folder...", GUILayout.Width(98)))
                StartPicker(PickerMode.GameFolder, "Choose Fallout game folder (contains master.dat)", gameFolder, "", folder => TryLoadGameFolder(folder, true));
            if (GUILayout.Button("Test in Game", GUILayout.Width(96))) RunMapInGame();
            GUILayout.FlexibleSpace();
            GUILayout.Label(dirty ? "Unsaved changes" : (string.IsNullOrEmpty(currentPath) ? "Not saved to disk" : Path.GetFileName(currentPath)), miniStyle);
            GUILayout.EndHorizontal();
        }

        private void DrawProfileBar()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("New map game:", GUILayout.Width(90));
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
            bool newSfall = GUILayout.Toggle(sfall, "Sfall", GUILayout.Width(54));
            bool newHires = GUILayout.Toggle(hires, "Hi-Res Patch", GUILayout.Width(96));
            if (newSfall != sfall || newHires != hires)
            {
                compat = (newSfall ? CompatibilityOptions.Sfall : CompatibilityOptions.None) | (newHires ? CompatibilityOptions.HiResPatch : CompatibilityOptions.None);
                PlayerPrefs.SetInt(PrefCompat, (int)compat);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            GUILayout.Space(6);
            GUILayout.Label(gameDataLoadFailed ? "Game data: FAILED" : (protos == null ? "Game data: not loaded" : gameStatus), miniStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawGameMapPicker()
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            Bold("Maps in game data");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Width(52))) { pendingShowGameMapPicker = false; hasPendingShowGameMapPicker = true; }
            GUILayout.EndHorizontal();
            if (gameFs == null) Box("Load the Fallout game folder first.");
            else
            {
                Wrap(gameStatus + " Clean .MAP files are read from the archives before any loose .SAV file with the same name.");
                gameMapSearch = TextField("Search", gameMapSearch);
                string search = (gameMapSearch ?? "").Trim().ToUpperInvariant();
                var filtered = gameMapNames.Where(n => search.Length == 0 || n.ToUpperInvariant().Contains(search)).ToList();
                Mini(filtered.Count + " map(s) found. Click one to open it.");
                gameMapScroll = GUILayout.BeginScrollView(gameMapScroll, GUILayout.Height(190));
                int shown = 0;
                string open = null;
                foreach (string name in filtered)
                {
                    if (shown++ >= 150) break;
                    if (GUILayout.Button(name)) { open = name; break; }
                }
                GUILayout.EndScrollView();
                if (open != null) OpenFromGame(open);
            }
            GUILayout.EndVertical();
        }

        private void DrawSideTabs()
        {
            string[] mainTabs = { "Map", "Build", "Objects", "Variables", "Check" };
            int mainIndex = tab <= SideTab.Check ? (int)tab : -1;
            int chosen = GUILayout.Toolbar(mainIndex, mainTabs);
            if (chosen >= 0 && chosen != mainIndex) tab = (SideTab)chosen;
            GUILayout.BeginHorizontal();
            bool dialogueOn = GUILayout.Toggle(tab == SideTab.Dialogue, "Dialogue");
            bool generateOn = GUILayout.Toggle(tab == SideTab.Generate, "Generate map");
            GUILayout.EndHorizontal();
            if (dialogueOn && tab != SideTab.Dialogue) tab = SideTab.Dialogue;
            if (generateOn && tab != SideTab.Generate) tab = SideTab.Generate;
            sideScroll = GUILayout.BeginScrollView(sideScroll, GUILayout.ExpandHeight(true));
            switch (tab)
            {
                case SideTab.Map: DrawMapTab(); break;
                case SideTab.Build: DrawBuildTab(); break;
                case SideTab.Objects: DrawObjectsTab(); break;
                case SideTab.Variables: DrawVariablesTab(); break;
                case SideTab.Check: DrawCheckTab(); break;
                case SideTab.Dialogue: DrawDialogueTab(); break;
                case SideTab.Generate: DrawGenerateTab(); break;
            }
            GUILayout.EndScrollView();
        }

        // ---------- Map tab ----------

    }
}
