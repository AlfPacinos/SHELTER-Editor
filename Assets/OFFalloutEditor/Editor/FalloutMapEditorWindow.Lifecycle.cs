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
        public static void OpenWindow()
        {
            var window = GetWindow<FalloutMapEditorWindow>();
            window.titleContent = new GUIContent("Old Fallout Map Editor");
            window.minSize = new Vector2(1040, 660);
            window.Show();
        }

        [MenuItem("Tools/Old Fallout Map Editor/User Manual")]
        private static void OpenUserManual()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string path = Path.Combine(projectRoot ?? "", "USER_MANUAL.md");
            if (!File.Exists(path))
            {
                EditorUtility.DisplayDialog("User manual not found", "USER_MANUAL.md was not found in the Unity project folder:\n" + path, "OK");
                return;
            }
            EditorUtility.OpenWithDefaultApp(path);
        }

        [MenuItem("Tools/Old Fallout Map Editor/Restore Game Config")]
        private static void RestoreGameConfig()
        {
            string folder = EditorPrefs.GetString(PrefGameFolder, "");
            if (string.IsNullOrEmpty(folder) || !GameTestRunner.HasSavedConfig(folder))
            {
                EditorUtility.DisplayDialog("Nothing to restore", "Test in Game has not changed this game folder. Test a map in the game first.", "OK");
                return;
            }
            string message;
            GameTestRunner.RestoreConfig(folder, out message);
            EditorUtility.DisplayDialog("Game config", message, "OK");
        }

        private void OnEnable()
        {
            minSize = new Vector2(1040, 660);
            newMapGame = (FalloutGame)EditorPrefs.GetInt(PrefGame, (int)FalloutGame.Fallout2);
            if (newMapGame != FalloutGame.Fallout1 && newMapGame != FalloutGame.Fallout2) newMapGame = FalloutGame.Fallout2;
            compat = (CompatibilityOptions)EditorPrefs.GetInt(PrefCompat, (int)CompatibilityOptions.HiResPatch);
            compat &= (CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch);
            gameFolder = EditorPrefs.GetString(PrefGameFolder, "");

            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                string[] guesses = { "D:/Games/Fallout 2", "C:/GOG Games/Fallout 2", "C:/Program Files (x86)/GOG Galaxy/Games/Fallout 2", "C:/Program Files (x86)/Steam/steamapps/common/Fallout 2" };
                foreach (string guess in guesses)
                {
                    if (File.Exists(Path.Combine(guess, "master.dat")) || File.Exists(Path.Combine(guess, "critter.dat")))
                    {
                        gameFolder = guess;
                        break;
                    }
                }
            }

            CreateMap(newMapGame);
            if (!string.IsNullOrEmpty(gameFolder) && Directory.Exists(gameFolder))
            {
                TryLoadGameFolder(gameFolder, false);
            }
            RecoverUnsavedMap();
            saveChangesMessage = "The map has unsaved changes. Save them?";
        }

        private static string RecoveryDir
        {
            get { return Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Library", "OFFalloutEditor"); }
        }

        /// <summary>Brings back the map that was not saved when Unity reloaded scripts or the window closed.</summary>
        private void RecoverUnsavedMap()
        {
            if (!MapRecovery.Exists(RecoveryDir)) return;
            FalloutMap recovered;
            List<EdgeBlock> recoveredEdges;
            string source, error;
            if (MapRecovery.TryLoad(RecoveryDir, SubtypeResolver, out recovered, out recoveredEdges, out source, out error))
            {
                map = recovered;
                edges = recoveredEdges;
                currentPath = source;
                activeElevation = map.HasElevation(0) ? 0 : map.PresentElevations().FirstOrDefault();
                history.Reset(map);
                dirty = true;
                canvas.RequestFit();
                if (canvas.Art != null) canvas.Art.Preload(map);
                RefreshCanvas();
                statusMessage = "Recovered the unsaved map " + map.Name + ". Save it to keep it.";
            }
            else
            {
                Debug.LogWarning("Old Fallout Map Editor: the unsaved map could not be recovered: " + error);
            }
            MapRecovery.Clear(RecoveryDir);
        }

        public override void SaveChanges()
        {
            if (SaveCurrent()) base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            dirty = false;
            base.DiscardChanges();
        }

        private void OnDisable()
        {
            if (dirty && map != null)
            {
                string error;
                if (!MapRecovery.Save(RecoveryDir, map, edges, currentPath, SubtypeResolver, out error))
                    Debug.LogWarning("Old Fallout Map Editor: could not keep a copy of the unsaved map: " + error);
            }
            canvas.Dispose();
            if (canvas.Art != null) { canvas.Art.Dispose(); canvas.Art = null; }
            if (gameFs != null)
            {
                gameFs.Dispose();
                gameFs = null;
            }
        }

        private void Update()
        {
            CommitPendingEdit();
            hasUnsavedChanges = dirty;
            if (dirty || selectedObject != null || tool != ToolMode.Select) Repaint();
        }

        private void CommitPendingEdit()
        {
            if (!pendingCommit) return;
            pendingCommit = false;
            history.Commit(map);
        }

        private void UndoEdit(bool redo)
        {
            CommitPendingEdit();
            FalloutMap restored = redo ? history.Redo() : history.Undo();
            if (restored == null)
            {
                statusMessage = redo ? "Nothing to redo." : "Nothing to undo.";
                return;
            }
            int selectedId = selectedObject != null ? selectedObject.Id : -1;
            map = restored;
            selectedObject = selectedId >= 0 ? map.AllTopLevelObjects().FirstOrDefault(o => o.Id == selectedId) : null;
            transferTarget = null;
            if (!map.HasElevation(activeElevation) && map.PresentElevations().Length > 0) activeElevation = map.PresentElevations()[0];
            MapEdgeFile.EnsureBlocks(edges, map);
            dirty = true;
            statusMessage = redo ? "Redo." : "Undo.";
            RefreshCanvas();
        }

        private void MarkDirty()
        {
            dirty = true;
            pendingCommit = true;
            canvasDirty = true;
            Repaint();
        }

        private void RefreshCanvas()
        {
            canvasDirty = true;
            Repaint();
        }

        private Func<int, int?> SubtypeResolver
        {
            get { return protos == null ? (Func<int, int?>)null : protos.SubtypeOf; }
        }

        private void CreateMap(FalloutGame game)
        {
            map = FalloutMap.CreateNew("NEWMAP.MAP", game);
            newMapGame = game;
            currentPath = null;
            dirty = false;
            activeElevation = 0;
            selectedObject = null;
            selectedProto = null;
            hoverTile = -1;
            hoverSqX = hoverSqY = -1;
            tool = ToolMode.Select;
            edges = MapEdgeFile.CreateDefault(map);
            lastIssues = new List<ValidationIssue>();
            pendingCommit = false;
            history.Reset(map);
            canvas.RequestFit();
            RefreshCanvas();
            statusMessage = "New " + (game == FalloutGame.Fallout1 ? "Fallout 1" : "Fallout 2") + " map created. Set a name, then paint tiles or place objects.";
        }

        private bool ConfirmDiscard()
        {
            if (!dirty) return true;
            return EditorUtility.DisplayDialog("Discard unsaved changes?", "The current map has unsaved changes. Discard them?", "Discard", "Cancel");
        }

    }
}
