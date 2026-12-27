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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>() != null) return;
            var go = new GameObject("S.H.E.L.T.E.R. (Play Mode)");
            DontDestroyOnLoad(go);
            go.AddComponent<FalloutMapPlayEditor>();
        }

        private void Awake()
        {
            newMapGame = (FalloutGame)PlayerPrefs.GetInt(PrefGame, (int)FalloutGame.Fallout2);
            if (newMapGame != FalloutGame.Fallout1 && newMapGame != FalloutGame.Fallout2) newMapGame = FalloutGame.Fallout2;
            compat = (CompatibilityOptions)PlayerPrefs.GetInt(PrefCompat, (int)(CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch));
            compat &= (CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch);
            gameFolder = PlayerPrefs.GetString(PrefGameFolder, "");
            uiSize = Mathf.Clamp(PlayerPrefs.GetInt(PrefUiSize, UiSizeDefault), UiSizeMin, UiSizeMax);
            sidePanelWidth = PlayerPrefs.GetFloat(PrefSideWidth, 330f);
            stripRows = Mathf.Clamp(PlayerPrefs.GetInt(PrefStripRows, 1), 1, 2);
            LoadFoldedSections();
            LoadModFolded();
            checklistFolded = PlayerPrefs.GetInt(PrefChecklistFolded, 0) != 0;
            mapBarCollapsed = PlayerPrefs.GetInt(PrefMapBarCollapsed, 0) != 0;
            LoadIdleChoice();
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                string[] guesses =
                {
                    "D:/Games/Fallout 2", "C:/GOG Games/Fallout 2",
                    "C:/Program Files (x86)/GOG Galaxy/Games/Fallout 2",
                    "C:/Program Files (x86)/Steam/steamapps/common/Fallout 2",
                    "C:/Program Files (x86)/Steam/steamapps/common/Fallout"
                };
                gameFolder = "";
                foreach (string guess in guesses)
                {
                    if (FolderArchive.HasMaster(guess))
                    {
                        gameFolder = guess;
                        break;
                    }
                }
            }
            ErrorLog.Install();
            LoadRecentMaps();
            CreateMap(newMapGame);
            if (!string.IsNullOrEmpty(gameFolder) && Directory.Exists(gameFolder)) TryLoadGameFolder(gameFolder, false);
            RecoverUnsavedMap(RecoveryDir);
            RecoverAutosave(AutosaveDir);
            RecoverOtherWork(AutosaveDir);
            RestoreSession();
            OpenIntroAtStart();
        }

        private void Update()
        {
            CommitPendingEdit();
            EnsureBuildingStyles();
            AutosaveTick();
        }

        private static string RecoveryDir
        {
            get { return Path.Combine(Application.persistentDataPath, "Recovery"); }
        }

        // The kept copy could not be opened; it stays on disk.
        private bool recoveryFailed;

        /// <summary>Brings back the map that was not saved when the editor last closed.</summary>
        private void RecoverUnsavedMap(string dir)
        {
            if (!MapRecovery.Exists(dir)) return;
            FalloutMap recovered;
            List<EdgeBlock> recoveredEdges;
            string source, error;
            if (MapRecovery.TryLoad(dir, SubtypeResolver, out recovered, out recoveredEdges, out source, out error))
            {
                ReleasePristineTab();
                history = new MapHistory();
                ShowMap(recovered, recoveredEdges, source, true, recovered.HasElevation(0) ? 0 : recovered.PresentElevations().FirstOrDefault());
                transferTarget = null;
                // Without this the first edit after the start could not be undone when the copy has no undo steps.
                history.Reset(map, edges);
                var keptUndo = new List<(FalloutMap Map, List<EdgeBlock> Edges)>();
                if (MapRecovery.TryLoadUndo(dir, 0, map.Name, SubtypeResolver, keptUndo, out _) && keptUndo.Count > 0) history.RestoreUndo(map, edges, keptUndo);
                canvas.RequestFit();
                if (canvas.Art != null) canvas.Art.Preload(map);
                statusMessage = "Recovered the unsaved map " + map.Name + ". Save it to keep it." + (keptUndo.Count > 0 ? " Undo works back " + keptUndo.Count + " step(s) from before." : "");
                savedMap = null; savedEdges = null;
                AddActiveTab();
                recoveryFailed = false;
                // A tab that cannot be read stays on disk, in a folder of its own.
                if (RecoverExtraTabs(dir)) MapRecovery.Clear(dir); else MapRecovery.SetAside(dir);
            }
            else
            {
                recoveryFailed = true;
                ShowMessage("Your unsaved map could not be opened", error + "\n\nThe copy is safe in:\n" + dir + "\n\nIt needs the game folder it was made with. Choose it in Options... > Game folder and the editor tries again.");
            }
        }

        private void OnApplicationQuit()
        {
            KeepUnsavedMap(RecoveryDir);
            SaveSession();
            CloseAutosave();
        }

        private void CommitPendingEdit()
        {
            if (!pendingCommit) return;
            pendingCommit = false;
            string label = pendingLabel;
            pendingLabel = null;
            history.Commit(map, edges, label);
        }

        private string pendingLabel;

        private void UndoEdit(bool redo)
        {
            CommitPendingEdit();
            FalloutMap restored = redo ? history.Redo() : history.Undo();
            if (restored == null)
            {
                statusMessage = redo ? "Nothing to redo." : "Nothing to undo.";
                return;
            }
            MapObject was = selectedObject;
            map = restored;
            if (history.RestoredEdges != null) edges = history.RestoredEdges;
            selectedObject = SameObject(was);
            transferTarget = null;
            if (!map.HasElevation(activeElevation) && map.PresentElevations().Length > 0) activeElevation = map.PresentElevations()[0];
            MapEdgeFile.EnsureBlocks(edges, map);
            dirty = true;
            statusMessage = redo ? "Redo." : "Undo.";
            RefreshCanvas();
        }

        /// <summary>The object in the map that is open now. Many objects of the game share an id, so the place counts too. Null when it is not clear.</summary>
        private MapObject SameObject(MapObject was)
        {
            if (was == null) return null;
            List<MapObject> same = map.AllTopLevelObjects().Where(o => o.Id == was.Id && o.Pid == was.Pid).ToList();
            List<MapObject> there = same.Where(o => o.Tile == was.Tile && o.Elevation == was.Elevation).ToList();
            return there.Count == 1 ? there[0] : there.Count == 0 && same.Count == 1 ? same[0] : null;
        }

        /// <summary>Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes, when no text field has focus.</summary>
        private void HandleUndoKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || !(e.control || e.command) || GUIUtility.keyboardControl != 0) return;
            if (e.keyCode == KeyCode.Z) { UndoEdit(e.shift); e.Use(); }
            else if (e.keyCode == KeyCode.Y) { UndoEdit(true); e.Use(); }
            else if (e.keyCode == KeyCode.T && e.shift) { ReopenClosedTab(); e.Use(); }
            else if (e.keyCode == KeyCode.S && e.shift) { RequestSaveAll(); e.Use(); }
            else if ((e.control || e.command) && e.keyCode == KeyCode.D && tool != ToolMode.Area && GUIUtility.keyboardControl == 0) { DuplicateSelectedObject(); e.Use(); }
            else if (e.keyCode == KeyCode.R && e.shift) { SetRuler(!rulerActive); e.Use(); }
            else if (e.keyCode == KeyCode.P && e.shift) { SetCopyProperties(!copyPropsActive); e.Use(); }
            else if (e.keyCode == KeyCode.R && GUIUtility.keyboardControl == 0 && tool == ToolMode.Select && selectedObjects.Count > 0) { RotateSelected(); e.Use(); }
        }

        private void ApplyPendingState()
        {
            if (pendingCloseModal)
            {
                modalTitle = null;
                modalMessage = null;
                modalYes = null;
                modalHasCancel = false;
                pendingCloseModal = false;
            }
            if (hasPendingModal)
            {
                modalTitle = pendingModalTitle;
                modalMessage = pendingModalMessage;
                modalYes = pendingModalYes;
                modalChoices = pendingModalChoices;
                modalPick = pendingModalPick;
                pendingModalChoices = null;
                pendingModalPick = null;
                modalHasCancel = pendingModalHasCancel;
                hasPendingModal = false;
                pendingModalTitle = null;
                pendingModalMessage = null;
                pendingModalYes = null;
            }
            if (pendingClosePicker)
            {
                pickerMode = PickerMode.None;
                pickerAccept = null;
                pendingClosePicker = false;
            }
            if (hasPendingShowGameMapPicker)
            {
                showGameMapPicker = pendingShowGameMapPicker;
                hasPendingShowGameMapPicker = false;
            }
            if (hasPendingTab)
            {
                tab = pendingTab;
                hasPendingTab = false;
            }
            if (hasPendingPicker)
            {
                pickerMode = pendingPickerMode;
                pickerTitle = pendingPickerTitle;
                pickerAccept = pendingPickerAccept;
                pickerFile = pendingPickerStartFile ?? "";
                pickerError = "";
                pickerDir = pendingPickerStartDir;
                if (string.IsNullOrEmpty(pickerDir) || !Directory.Exists(pickerDir)) pickerDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                RefreshPickerList();
                pickerSelected = -1;
                hasPendingPicker = false;
            }
        }

        private void OnDestroy()
        {
            KeepUnsavedMap(RecoveryDir);
            SaveSession();
            CloseAutosave();
            if (miniMap != null) DestroyImmediate(miniMap);
            StopMusicPreview();
            if (musicPreviewSource != null) DestroyImmediate(musicPreviewSource.gameObject);
            canvas.Dispose();
            linkCanvas.Dispose();
            thumbs.Clear();
            DisposeTheme();
            ClearMapPreview();
            ResetWorldMap();
            ForgetHeadPictures();
            DropCharacterPictures();
            DropGhost();
            if (canvas.Art != null) { canvas.Art.Dispose(); canvas.Art = null; }
            if (gameFs != null)
            {
                gameFs.Dispose();
                gameFs = null;
            }
        }

        private Func<int, int?> SubtypeResolver
        {
            get { return protos == null ? (Func<int, int?>)null : protos.SubtypeOf; }
        }

        private void MarkDirty() { MarkDirtyAs(null); }

        private void MarkDirtyAs(string label)
        {
            dirty = true;
            pendingCommit = true;
            if (!string.IsNullOrEmpty(label)) pendingLabel = label;
            canvasDirty = true;
        }

        private void RefreshCanvas()
        {
            canvasDirty = true;
        }

        private void CreateMap(FalloutGame game)
        {
            ReleasePristineTab();
            StopMusicPreview();
            map = FalloutMap.CreateNew("NEWMAP.MAP", game);
            mapsMade++;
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
            // A new map gets a history of its own: the other tabs keep theirs.
            history = new MapHistory();
            history.Reset(map, edges);
            canvas.RequestFit();
            RefreshCanvas();
            statusMessage = "New " + (game == FalloutGame.Fallout1 ? "Fallout 1" : "Fallout 2") + " map created. Set a name, then paint tiles or place objects.";
            savedMap = map.Clone();
            savedEdges = MapHistory.CloneEdges(edges);
            AddActiveTab();
        }

    }
}
