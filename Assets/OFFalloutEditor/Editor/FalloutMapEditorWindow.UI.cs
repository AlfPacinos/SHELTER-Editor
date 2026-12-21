using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapEditorWindow : EditorWindow
    {
        private void EnsureStyles()
        {
            if (overlayStyle == null)
            {
                overlayStyle = new GUIStyle(EditorStyles.boldLabel);
                overlayStyle.normal.textColor = new Color(0.96f, 0.96f, 0.96f);
                overlayStyle.fontSize = 11;
            }
            if (overlaySmallStyle == null)
            {
                overlaySmallStyle = new GUIStyle(EditorStyles.miniLabel);
                overlaySmallStyle.normal.textColor = new Color(0.90f, 0.92f, 0.95f);
            }
        }

        private void DrawMainToolbar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(46))) { if (ConfirmDiscard()) CreateMap(newMapGame); }
            if (GUILayout.Button("Open Map...", EditorStyles.toolbarButton, GUILayout.Width(86))) OpenMapFileDialog();
            if (GUILayout.Button("Open from Game...", EditorStyles.toolbarButton, GUILayout.Width(122)))
            {
                if (!ConfirmDiscard()) return;
                if (gameFs == null) { ChooseGameFolder(); if (gameFs == null) return; }
                gameMapNames = gameFs.ListMapNames();
                gameMapSearch = "";
                showGameMapPicker = !showGameMapPicker;
            }
            GUILayout.Space(8);
            GUI.enabled = history.CanUndo || pendingCommit;
            if (GUILayout.Button(new GUIContent("Undo", "Undo the last map edit (Ctrl+Z)."), EditorStyles.toolbarButton, GUILayout.Width(44))) UndoEdit(false);
            GUI.enabled = history.CanRedo;
            if (GUILayout.Button(new GUIContent("Redo", "Redo the last undone edit (Ctrl+Y)."), EditorStyles.toolbarButton, GUILayout.Width(44))) UndoEdit(true);
            GUI.enabled = true;
            GUILayout.Space(8);
            if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(50))) SaveCurrent();
            if (GUILayout.Button("Save As...", EditorStyles.toolbarButton, GUILayout.Width(76)))
            {
                RefreshValidation();
                if (!HasValidationErrors()) SaveAs();
                else { tab = SideTab.Check; EditorUtility.DisplayDialog("Map has errors", "Fix the errors shown in the Check tab before saving.", "OK"); }
            }
            GUILayout.Space(8);
            if (GUILayout.Button("Game Folder...", EditorStyles.toolbarButton, GUILayout.Width(94))) ChooseGameFolder();
            if (GUILayout.Button("Test in Game", EditorStyles.toolbarButton, GUILayout.Width(92))) RunMapInGame();
            GUILayout.FlexibleSpace();
            GUILayout.Label(dirty ? "Unsaved changes" : (string.IsNullOrEmpty(currentPath) ? "Not saved to disk" : Path.GetFileName(currentPath)), EditorStyles.miniLabel);
            GUILayout.EndHorizontal();
        }

        private void DrawProfileBar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("New map game:", EditorStyles.miniLabel, GUILayout.Width(92));
            var chosenGame = (FalloutGame)EditorGUILayout.EnumPopup(newMapGame, GUILayout.Width(84));
            if (chosenGame != newMapGame)
            {
                newMapGame = chosenGame;
                EditorPrefs.SetInt(PrefGame, (int)newMapGame);
                if (map != null && !dirty && currentPath == null && map.AllTopLevelObjects().Count() == 0 && map.GlobalVars.Count == 0 && map.LocalVars.Count == 0)
                    ChangeMapVersion(chosenGame);
            }
            GUILayout.Space(8);
            bool sfall = (compat & CompatibilityOptions.Sfall) != 0;
            bool hires = (compat & CompatibilityOptions.HiResPatch) != 0;
            bool newSfall = GUILayout.Toggle(sfall, "Sfall", EditorStyles.toolbarButton, GUILayout.Width(52));
            bool newHires = GUILayout.Toggle(hires, "Hi-Res Patch", EditorStyles.toolbarButton, GUILayout.Width(92));
            if (newSfall != sfall || newHires != hires)
            {
                compat = (newSfall ? CompatibilityOptions.Sfall : CompatibilityOptions.None) | (newHires ? CompatibilityOptions.HiResPatch : CompatibilityOptions.None);
                EditorPrefs.SetInt(PrefCompat, (int)compat);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            GUILayout.Space(8);
            GUILayout.Label(gameDataLoadFailed ? "Game data: FAILED" : (protos == null ? "Game data: not loaded" : gameStatus), EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawGameMapPicker()
        {
            GUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Maps in game data", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", EditorStyles.miniButton, GUILayout.Width(48))) showGameMapPicker = false;
            GUILayout.EndHorizontal();
            if (gameFs == null)
            {
                EditorGUILayout.HelpBox("Load the Fallout game folder first.", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(gameStatus + " Clean .MAP files are read from the archives before any loose .SAV file with the same name.", MessageType.None);
                gameMapSearch = EditorGUILayout.TextField("Search", gameMapSearch);
                string search = (gameMapSearch ?? "").Trim().ToUpperInvariant();
                var filtered = gameMapNames.Where(n => search.Length == 0 || n.ToUpperInvariant().Contains(search)).ToList();
                GUILayout.Label(filtered.Count + " map(s) found. Click one to open it.", EditorStyles.miniLabel);
                gameMapScroll = GUILayout.BeginScrollView(gameMapScroll, GUILayout.Height(190));
                int shown = 0;
                foreach (string name in filtered)
                {
                    if (shown++ >= 150) break;
                    if (GUILayout.Button(name, EditorStyles.miniButton)) { OpenFromGame(name); break; }
                }
                GUILayout.EndScrollView();
            }
            GUILayout.EndVertical();
        }

        private void DrawSideTabs()
        {
            string[] mainTabs = { "Map", "Build", "Objects", "Variables", "Check" };
            int mainIndex = tab <= SideTab.Check ? (int)tab : -1;
            int chosen = GUILayout.Toolbar(mainIndex, mainTabs, EditorStyles.toolbarButton);
            if (chosen >= 0 && chosen != mainIndex) tab = (SideTab)chosen;
            GUILayout.BeginHorizontal();
            bool dialogueOn = GUILayout.Toggle(tab == SideTab.Dialogue, "Dialogue", EditorStyles.toolbarButton);
            bool generateOn = GUILayout.Toggle(tab == SideTab.Generate, "Generate map", EditorStyles.toolbarButton);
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

    }
}
