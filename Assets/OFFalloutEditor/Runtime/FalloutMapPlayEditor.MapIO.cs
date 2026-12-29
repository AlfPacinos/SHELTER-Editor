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
        /// <summary>Kept for the flows that open another map: with map tabs nothing is thrown away, because the map on screen stays open in its tab.</summary>
        private void ConfirmDiscardThen(Action action)
        {
            action();
        }

        private void ShowMessage(string title, string message)
        {
            pendingModalTitle = title;
            pendingModalMessage = message;
            pendingModalYes = null;
            pendingModalChoices = null;
            pendingModalHasCancel = false;
            hasPendingModal = true;
        }

        private void ShowConfirm(string title, string message, Action onYes)
        {
            pendingModalTitle = title;
            pendingModalMessage = message;
            pendingModalYes = onYes;
            pendingModalChoices = null;
            pendingModalHasCancel = true;
            hasPendingModal = true;
        }

        private string DefaultMapDir()
        {
            string last = PlayerPrefs.GetString(PrefLastDir, "");
            if ((OpenMod != null || InProject) && !(Directory.Exists(last) && ModPackage.Inside(last, WriteFolder)))
            {
                string maps = Path.Combine(WriteFolder, "maps");
                Directory.CreateDirectory(maps);
                return maps;
            }
            if (!string.IsNullOrEmpty(last) && Directory.Exists(last)) return last;
            if (!string.IsNullOrEmpty(gameFolder) && Directory.Exists(Path.Combine(gameFolder, "data", "maps"))) return Path.Combine(gameFolder, "data", "maps");
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private void TryLoadMapFile(string path)
        {
            try
            {
                // A map from another game install (a mod such as FOC) loads with that install's game data.
                string root = GameFileSystem.FindGameRootOf(path);
                if (InProject && gameFs.SourceOf(path) != null) { LoadSourceMap(path); return; }
                if (root == null || GameFileSystem.SameFolder(root, gameFolder)) { LoadMapFile(path); return; }
                LeaveGameData(() =>
                {
                    TryLoadGameFolder(root, false);
                    try { LoadMapFile(path); }
                    catch (Exception ex) { ShowMessage("Could not open map", ex.Message); }
                });
            }
            catch (Exception ex)
            {
                ShowMessage("Could not open map", ex.Message);
            }
        }

        private void LoadMapFile(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (GameFileSystem.IsGzip(data)) data = GameFileSystem.DecompressGzip(data);
            LoadMapData(data, path);
        }

        /// <summary>The edge file beside the map. A map of the game can have its edges in an archive instead: without them, saving would undo them.</summary>
        private byte[] EdgeBytesFor(string sourcePath)
        {
            if (string.IsNullOrEmpty(sourcePath)) return MapEdgeFile.OfGame(gameFs, openingName);
            string edg = MapEdgeFile.GetEdgePath(sourcePath);
            if (File.Exists(edg)) return File.ReadAllBytes(edg);
            string root = gameFs == null ? null : GameFileSystem.FindGameRootOf(sourcePath);
            return root != null && GameFileSystem.SameFolder(root, gameFs.GameRoot) ? MapEdgeFile.OfGame(gameFs, sourcePath) : null;
        }

        /// <summary>The name of the map being opened from the game's archives.</summary>
        private string openingName;

        private void LoadMapData(byte[] data, string sourcePath)
        {
            if (moduleEdit != null) throw new InvalidOperationException("A cave module is open. Save it or go back to the modules first.");
            if (data == null) throw new InvalidDataException("The map file is empty.");
            ReleasePristineTab();
            FalloutMap loaded = FalloutMapIO.ReadBytes(data, SubtypeResolver);
            // Some mods have another name inside the map than the file has, too long to be saved. The game goes by the file.
            string fileName = sourcePath != null ? Path.GetFileNameWithoutExtension(sourcePath) + ".MAP" : openingName;
            if (!MapNaming.IsValidMapName(loaded.Name, out _) && MapNaming.IsValidMapName(fileName, out _)) loaded.Name = MapNaming.Normalize(fileName);
            StopMusicPreview();
            map = loaded;
            // A .SAV belongs to a saved game: Save asks for a new file instead of writing over it.
            currentPath = sourcePath != null && sourcePath.EndsWith(".SAV", StringComparison.OrdinalIgnoreCase) ? null : sourcePath;
            dirty = false;
            activeElevation = map.HasElevation(0) ? 0 : map.PresentElevations().FirstOrDefault();
            selectedObject = null;
            hoverTile = -1;
            transferTarget = null;
            painting = false;
            buildDragging = false;
            mapToolDragging = false;
            lastIssues = new List<ValidationIssue>();
            edges = MapEdgeFile.CreateDefault(map);
            string edgNote = null;
            try
            {
                byte[] edg = EdgeBytesFor(sourcePath);
                if (edg != null) { edges = MapEdgeFile.Read(edg); MapEdgeFile.EnsureBlocks(edges, map); }
            }
            catch (Exception ex) { edgNote = " The .edg file could not be read: " + ex.Message; }
            if (!string.IsNullOrEmpty(sourcePath))
            {
                PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(sourcePath) ?? "");
                RememberMap(sourcePath);
            }
            pendingCommit = false;
            // An opened map gets a history of its own: the other tabs keep theirs.
            history = new MapHistory();
            history.Reset(map, edges);
            canvas.RequestFit();
            if (canvas.Art != null) canvas.Art.Preload(map);
            RefreshCanvas();
            statusMessage = "Loaded " + map.Name + " (version " + map.Version + ", " + map.AllTopLevelObjects().Count() + " objects).";
            if (map.IsSavedState) statusMessage += " This is a saved-state file. Saving writes a clean map.";
            if (edgNote != null) statusMessage += edgNote;
            // What it was when it came in, to list what a save writes.
            savedMap = loaded.Clone();
            savedEdges = MapHistory.CloneEdges(edges);
            AddActiveTab();
        }

        private bool keepGameEdits;

        /// <summary>Reads the same folder again after new files were written. Unsaved world map and quest edits stay.</summary>
        private void ReloadGameFolder()
        {
            keepGameEdits = true;
            try { TryLoadGameFolder(gameFolder, false); }
            finally { keepGameEdits = false; }
        }

        private void ForgetGameEdits()
        {
            ResetWorldMap();
            gameNames = null;
            questBook = null;
            selQuest = -1;
            questsDirty = false;
            fixBook = null;
            fixDirty = false;
            ForgetPerks();
            ForgetQuestPaths();
            uses = null;
            usesOpen = usesDirty = dayOpen = dayPicking = false;
            addedGlobals.Clear();
        }

        private void TryLoadGameFolder(string folder, bool showResult)
        {
            // The next start and a reload come here with the folder of a project as well.
            if (ProjectFile.IsProjectFolder(folder)) { TryLoadProjectFolder(folder, showResult); return; }
            KeepProjectPlace();
            GameFileSystem vfs = null;
            try
            {
                vfs = GameFileSystem.Open(folder);
                vfs.UseMod(PlayerPrefs.GetString(OpenModKey(vfs.GameRoot), ""));
                var db = ProtoDatabase.Load(vfs);
                if (db.LoadedFileCount == 0 && !vfs.HasArchives)
                    throw new InvalidDataException("No Fallout game data was found. Choose the game folder that contains master.dat and critter.dat (Fallout 1 or Fallout 2), or the folder of a mod.");
                if (vfs.HasArchives && !vfs.HasMaster && db.MissingFileCount > 0)
                    throw new InvalidDataException("This is a mod without a master.dat, and the game chosen for it is gone or does not have the files it needs. Click Change folder... in Options, choose the mod again and click its game.");
                if (gameFs != null) gameFs.Dispose();
                if (canvas.Art != null) { canvas.Art.Dispose(); canvas.Art = null; }
                gameFs = vfs;
                DialogueFit.UseFont(gameFs.FileExists("font1.aaf") ? gameFs.ReadFile("font1.aaf") : null);
                mapIndexLookup = null;
                mapNumbers = null;
                if (!keepGameEdits) ForgetGameEdits();
                vfs = null;
                protos = db;
                thumbs.Clear();
                ClearMapPreview();
                ResetBuildingStyles();
                protoPickKey = null;
                blockerProtoSearched = false;
                stripCacheKey = null;
                stripOrigin = "";
                canvas.Art = new GameArt(gameFs);
                if (map != null) canvas.Art.Preload(map);
                // A prototype picked from the old game data may not exist in the new one.
                selectedProto = null;
                if (tool == ToolMode.Object) tool = ToolMode.Select;
                gameFolder = gameFs.GameRoot;
                PlayerPrefs.SetString(PrefGameFolder, gameFolder);
                gameDataLoadFailed = false;
                gameMapNames = gameFs.ListMapNames();
                dialogueNames = gameFs.ListDialogueNames();
                storageProtoIndex = -1;
                transferTarget = null;
                string under = gameFs.GameUnder == null ? "" : "The game below this mod is " + gameFs.GameUnder + ".";
                gameStatus = "Game data: " + protos.LoadedFileCount + " prototypes, " + protos.ScriptNames.Length + " scripts, " + protos.TileNames.Length + " tile names (" + gameFs.ArchiveSummary + ")." + (gameFs.ModNames.Count > 0 ? " Mods: " + gameFs.ModSummary + "." : "") + (under.Length > 0 ? " " + under : "");
                canvasDirty = true;
                if (showResult)
                    ShowMessage("Game data loaded", protos.LoadedFileCount + " prototypes were loaded from:\n" + gameFolder + "\n\n" + (under.Length > 0 ? under + "\n\n" : "") + (gameFs.ModNames.Count > 0 ? (under.Length > 0 ? "Mods loaded: " : "Mods loaded from mods\\" + ModOrder.FileName(gameFolder) + ": ") + gameFs.ModSummary + "\n\n" : "") + (gameFs.HasCritters ? "" : "This folder has no critter.dat, so many people have no picture. The game needs that file too: copy it from Fallout 2.\n\n") + "You can now open maps from the game and place real objects.");
            }
            catch (Exception ex)
            {
                if (vfs != null) vfs.Dispose();
                gameDataLoadFailed = true;
                gameStatus = "Game data failed: " + ex.Message;
                if (showResult) ShowMessage("Could not load game data", ex.Message);
            }
        }

        private void OpenFromGame(string mapName)
        {
            if (gameFs == null)
            {
                statusMessage = "Load the game folder first.";
                return;
            }
            try
            {
                byte[] data = gameFs.ReadMapForEdit(mapName);
                if (data == null) throw new FileNotFoundException("Map " + mapName + " was not found in the game folder or archives.");
                openingName = mapName;
                try { LoadMapData(data, null); } finally { openingName = null; }
                RememberFrontMap();
                statusMessage = "Loaded " + map.Name + " from the game data. Save As writes your edited copy.";
                pendingShowGameMapPicker = false;
                hasPendingShowGameMapPicker = true;
            }
            catch (Exception ex)
            {
                ShowMessage("Could not open game map", ex.Message);
            }
        }

        private void RefreshValidation()
        {
            lastIssues = MapValidator.Validate(map, compat, protos, edges);
        }

        private bool HasValidationErrors()
        {
            return lastIssues.Any(i => i.Severity == IssueSeverity.Error);
        }

        private void ChangeMapVersion(FalloutGame newGame)
        {
            int oldVersion = map.Version;
            int newVersion = (int)newGame;
            if (oldVersion == newVersion) return;
            foreach (var obj in map.AllObjectsRecursive())
            {
                int? subtype = protos == null ? (int?)null : protos.SubtypeOf(obj.Pid);
                if (subtype.HasValue && PidUtil.TypeOf(obj.Pid) == (int)ObjectType.Scenery && (subtype.Value == 3 || subtype.Value == 4))
                {
                    if (oldVersion == 19 && newVersion == 20)
                    {
                        int built = obj.Data.Length > 1 ? obj.Data[1] : -1;
                        obj.Data = new[] { obj.Data.Length > 0 ? obj.Data[0] : 0, 0, built };
                    }
                    else if (oldVersion == 20 && newVersion == 19)
                    {
                        int built = obj.Data.Length > 2 ? obj.Data[2] : -1;
                        obj.Data = new[] { obj.Data.Length > 0 ? obj.Data[0] : 0, built };
                    }
                }
                else if (subtype == 1 && PidUtil.TypeOf(obj.Pid) == (int)ObjectType.Scenery && obj.Data.Length > 2)
                {
                    int first = obj.Data[1]; // stairs: the map and the place change places
                    obj.Data[1] = obj.Data[2];
                    obj.Data[2] = first;
                }
            }
            map.Version = newVersion;
            newMapGame = newGame;
            PlayerPrefs.SetInt(PrefGame, newVersion == 19 ? 19 : 20);
            MarkDirty();
            statusMessage = "Map format changed to " + (newGame == FalloutGame.Fallout1 ? "Fallout 1 (version 19)" : "Fallout 2 (version 20)") + ". Check the game-specific fields.";
        }

        // ---------- GUI helpers ----------

    }
}
