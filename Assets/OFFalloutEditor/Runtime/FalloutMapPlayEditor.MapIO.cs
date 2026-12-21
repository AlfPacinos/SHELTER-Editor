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
        private void ConfirmDiscardThen(Action action)
        {
            if (!dirty) { action(); return; }
            ShowConfirm("Discard unsaved changes?", "The current map has unsaved changes. Discard them?", action);
        }

        private void ShowMessage(string title, string message)
        {
            pendingModalTitle = title;
            pendingModalMessage = message;
            pendingModalYes = null;
            pendingModalHasCancel = false;
            hasPendingModal = true;
        }

        private void ShowConfirm(string title, string message, Action onYes)
        {
            pendingModalTitle = title;
            pendingModalMessage = message;
            pendingModalYes = onYes;
            pendingModalHasCancel = true;
            hasPendingModal = true;
        }

        private string DefaultMapDir()
        {
            string last = PlayerPrefs.GetString(PrefLastDir, "");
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
                if (root != null && !GameFileSystem.SameFolder(root, gameFolder)) TryLoadGameFolder(root, false);
                byte[] data = File.ReadAllBytes(path);
                if (GameFileSystem.IsGzip(data)) data = GameFileSystem.DecompressGzip(data);
                LoadMapData(data, path);
            }
            catch (Exception ex)
            {
                ShowMessage("Could not open map", ex.Message);
            }
        }

        private void LoadMapData(byte[] data, string sourcePath)
        {
            if (moduleEdit != null) throw new InvalidOperationException("A cave module is open. Save it or go back to the modules first.");
            if (data == null) throw new InvalidDataException("The map file is empty.");
            FalloutMap loaded = FalloutMapIO.ReadBytes(data, SubtypeResolver);
            map = loaded;
            currentPath = sourcePath;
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
            if (!string.IsNullOrEmpty(sourcePath))
            {
                string edg = MapEdgeFile.GetEdgePath(sourcePath);
                if (File.Exists(edg))
                {
                    try { edges = MapEdgeFile.Read(File.ReadAllBytes(edg)); MapEdgeFile.EnsureBlocks(edges, map); }
                    catch (Exception ex) { edgNote = " The .edg file could not be read: " + ex.Message; }
                }
                PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(sourcePath) ?? "");
            }
            pendingCommit = false;
            history.Reset(map, edges);
            canvas.RequestFit();
            if (canvas.Art != null) canvas.Art.Preload(map);
            RefreshCanvas();
            statusMessage = "Loaded " + map.Name + " (version " + map.Version + ", " + map.AllTopLevelObjects().Count() + " objects).";
            if (map.IsSavedState) statusMessage += " This is a saved-state file. Saving writes a clean map.";
            if (edgNote != null) statusMessage += edgNote;
        }

        private void TryLoadGameFolder(string folder, bool showResult)
        {
            GameFileSystem vfs = null;
            try
            {
                vfs = GameFileSystem.Open(folder);
                var db = ProtoDatabase.Load(vfs);
                if (db.LoadedFileCount == 0 && !vfs.HasArchives)
                    throw new InvalidDataException("No Fallout game data was found. Choose the game folder that contains master.dat and critter.dat (Fallout 1 or Fallout 2).");
                if (gameFs != null) gameFs.Dispose();
                if (canvas.Art != null) { canvas.Art.Dispose(); canvas.Art = null; }
                gameFs = vfs;
                DialogueFit.UseFont(gameFs.FileExists("font1.aaf") ? gameFs.ReadFile("font1.aaf") : null);
                mapIndexLookup = null;
                ResetWorldMap();
                vfs = null;
                protos = db;
                thumbs.Clear();
                ResetBuildingStyles();
                gameNames = null;
                questBook = null;
                blockerProtoSearched = false;
                stripCacheKey = null;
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
                gameStatus = "Game data: " + protos.LoadedFileCount + " prototypes, " + protos.ScriptNames.Length + " scripts, " + protos.TileNames.Length + " tile names (" + gameFs.ArchiveSummary + ")." + (gameFs.ModNames.Count > 0 ? " Mods: " + gameFs.ModSummary + "." : "");
                canvasDirty = true;
                if (showResult)
                    ShowMessage("Game data loaded", protos.LoadedFileCount + " prototypes were loaded from:\n" + gameFolder + "\n\n" + (gameFs.ModNames.Count > 0 ? "Mods loaded from mods\\mods_order.txt: " + gameFs.ModSummary + "\n\n" : "") + "You can now open maps from the game and place real objects.");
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
                LoadMapData(data, null);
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
            }
            map.Version = newVersion;
            newMapGame = newGame;
            PlayerPrefs.SetInt(PrefGame, newVersion == 19 ? 19 : 20);
            MarkDirty();
            statusMessage = "Map format changed to " + (newGame == FalloutGame.Fallout1 ? "Fallout 1 (version 19)" : "Fallout 2 (version 20)") + ". Check the game-specific fields.";
        }

        private void SaveCurrent()
        {
            if (map == null) return;
            if (moduleEdit != null) { SaveModule(false); return; }
            RefreshValidation();
            var errors = lastIssues.Where(i => i.Severity == IssueSeverity.Error).ToList();
            if (errors.Count > 0)
            {
                pendingTab = SideTab.Check;
                hasPendingTab = true;
                string text = string.Join("\n", errors.Take(8).Select(e => "- " + e.Message).ToArray());
                if (errors.Count > 8) text += "\n... and " + (errors.Count - 8) + " more.";
                ShowMessage("Map has errors", "The map was not saved because it has " + errors.Count + " error(s):\n\n" + text);
                return;
            }
            if (string.IsNullOrEmpty(currentPath)) { SaveAs(); return; }
            WriteCurrent(currentPath);
        }

        private void SaveAs()
        {
            if (map == null) return;
            if (moduleEdit != null) { SaveModule(false); return; }
            if (HasValidationErrors())
            {
                pendingTab = SideTab.Check;
                hasPendingTab = true;
                ShowMessage("Map has errors", "Fix the errors shown in the Check tab before saving.");
                return;
            }
            StartSavePicker(PickerMode.SaveMap, "Save Fallout map", DefaultMapDir(), MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map", path =>
            {
                if (!path.EndsWith(".map", StringComparison.OrdinalIgnoreCase)) path += ".map";
                string fileName = Path.GetFileName(path);
                string nameError;
                if (!MapNaming.IsValidMapName(fileName, out nameError))
                {
                    ShowMessage("Invalid map file name", nameError + "\n\nUse a DOS 8.3 name, for example NEWTOWN.MAP.");
                    return;
                }
                map.Name = MapNaming.Normalize(fileName);
                currentPath = path;
                PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                WriteCurrent(path);
            });
        }

        private void WriteCurrent(string path)
        {
            try
            {
                MapEdgeFile.EnsureBlocks(edges, map);
                RefreshValidation();
                var errors = lastIssues.Where(i => i.Severity == IssueSeverity.Error).ToList();
                if (errors.Count > 0)
                {
                    pendingTab = SideTab.Check;
                hasPendingTab = true;
                    ShowMessage("Map has errors", "The map was not saved because it has " + errors.Count + " error(s). Open the Check tab for details.");
                    return;
                }
                byte[] data = FalloutMapIO.WriteBytes(map, SubtypeResolver);
                // Writing over another file (not the one this map came from) keeps its old copy once as .bak.
                bool other = !string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase);
                SafeFile.Write(path, data, other);
                if ((compat & CompatibilityOptions.HiResPatch) != 0) SafeFile.Write(MapEdgeFile.GetEdgePath(path), MapEdgeFile.Write(edges, map), other);
                dirty = false;
                currentPath = path;
                statusMessage = "Saved " + Path.GetFileName(path) + " (" + data.Length + " bytes)." + ((compat & CompatibilityOptions.HiResPatch) != 0 ? " Also wrote the .edg file." : "");
                RefreshValidation();
            }
            catch (Exception ex)
            {
                ShowMessage("Could not save map", ex.Message);
            }
        }

        // ---------- GUI helpers ----------

    }
}
