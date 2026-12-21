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
        private void OpenMapFileDialog()
        {
            if (!ConfirmDiscard()) return;
            string dir = EditorPrefs.GetString(PrefLastDir, !string.IsNullOrEmpty(gameFolder) && Directory.Exists(Path.Combine(gameFolder, "data", "maps")) ? Path.Combine(gameFolder, "data", "maps") : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            string path = EditorUtility.OpenFilePanel("Open Fallout map", dir, "map,sav");
            if (string.IsNullOrEmpty(path)) return;
            TryLoadMapFile(path);
        }

        private bool TryLoadMapFile(string path)
        {
            try
            {
                // A map from another game install (a mod such as FOC) loads with that install's game data.
                string root = GameFileSystem.FindGameRootOf(path);
                if (root != null && !GameFileSystem.SameFolder(root, gameFolder)) TryLoadGameFolder(root, false);
                byte[] data = File.ReadAllBytes(path);
                if (GameFileSystem.IsGzip(data)) data = GameFileSystem.DecompressGzip(data);
                LoadMapData(data, path);
                return true;
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not open map", ex.Message, "OK");
                return false;
            }
        }

        private void LoadMapData(byte[] data, string sourcePath)
        {
            if (data == null) throw new InvalidDataException("The map file is empty.");
            FalloutMap loaded = FalloutMapIO.ReadBytes(data, SubtypeResolver);
            map = loaded;
            currentPath = sourcePath;
            dirty = false;
            activeElevation = map.HasElevation(0) ? 0 : map.PresentElevations().FirstOrDefault();
            selectedObject = null;
            hoverTile = -1;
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
                EditorPrefs.SetString(PrefLastDir, Path.GetDirectoryName(sourcePath) ?? "");
            }
            pendingCommit = false;
            history.Reset(map);
            canvas.RequestFit();
            if (canvas.Art != null) canvas.Art.Preload(map);
            RefreshCanvas();
            statusMessage = "Loaded " + map.Name + " (version " + map.Version + ", " + map.AllTopLevelObjects().Count() + " objects).";
            if (map.IsSavedState)
                statusMessage += " This is a saved-state file. Saving writes a clean map.";
            if (edgNote != null)
                statusMessage += edgNote;
        }

        private bool TryLoadGameFolder(string folder, bool showDialog)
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
                vfs = null;
                protos = db;
                canvas.Art = new GameArt(gameFs);
                if (map != null) canvas.Art.Preload(map);
                // A prototype picked from the old game data may not exist in the new one.
                selectedProto = null;
                if (tool == ToolMode.Object) tool = ToolMode.Select;
                gameFolder = gameFs.GameRoot;
                EditorPrefs.SetString(PrefGameFolder, gameFolder);
                gameDataLoadFailed = false;
                gameMapNames = gameFs.ListMapNames();
                dialogueNames = gameFs.ListDialogueNames();
                storageProtoIndex = -1;
                transferTarget = null;
                gameStatus = "Game data: " + protos.LoadedFileCount + " prototypes, " + protos.ScriptNames.Length + " scripts, " + protos.TileNames.Length + " tile names (" + gameFs.ArchiveSummary + ")." + (gameFs.ModNames.Count > 0 ? " Mods: " + gameFs.ModSummary + "." : "");
                if (showDialog)
                    EditorUtility.DisplayDialog("Game data loaded", protos.LoadedFileCount + " prototypes were loaded from:\n" + gameFolder + "\n\n" + (gameFs.ModNames.Count > 0 ? "Mods loaded from mods\\mods_order.txt: " + gameFs.ModSummary + "\n\n" : "") + "You can now open maps from the game and place real objects.", "OK");
                return true;
            }
            catch (Exception ex)
            {
                if (vfs != null) vfs.Dispose();
                gameDataLoadFailed = true;
                gameStatus = "Game data failed: " + ex.Message;
                if (showDialog) EditorUtility.DisplayDialog("Could not load game data", ex.Message, "OK");
                return false;
            }
        }

        private void ChooseGameFolder()
        {
            string start = !string.IsNullOrEmpty(gameFolder) && Directory.Exists(gameFolder) ? gameFolder : "";
            string folder = EditorUtility.OpenFolderPanel("Choose Fallout game folder (contains master.dat)", start, "");
            if (string.IsNullOrEmpty(folder)) return;
            if (TryLoadGameFolder(folder, true))
            {
                canvasDirty = true;
                Repaint();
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
                showGameMapPicker = false;
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not open game map", ex.Message, "OK");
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
            EditorPrefs.SetInt(PrefGame, newVersion == 19 ? 19 : 20);
            MarkDirty();
            statusMessage = "Map format changed to " + (newGame == FalloutGame.Fallout1 ? "Fallout 1 (version 19)" : "Fallout 2 (version 20)") + ". Check the game-specific fields.";
        }

        private bool SaveCurrent()
        {
            if (map == null) return false;
            RefreshValidation();
            var errors = lastIssues.Where(i => i.Severity == IssueSeverity.Error).ToList();
            if (errors.Count > 0)
            {
                tab = SideTab.Check;
                string text = string.Join("\n", errors.Take(8).Select(e => "- " + e.Message).ToArray());
                if (errors.Count > 8) text += "\n... and " + (errors.Count - 8) + " more.";
                EditorUtility.DisplayDialog("Map has errors", "The map was not saved because it has " + errors.Count + " error(s):\n\n" + text, "OK");
                return false;
            }
            if (string.IsNullOrEmpty(currentPath)) return SaveAs();
            return WriteCurrent(currentPath);
        }

        private bool SaveAs()
        {
            if (map == null) return false;
            string defaultName = MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map";
            string defaultDir = EditorPrefs.GetString(PrefLastDir, !string.IsNullOrEmpty(gameFolder) && Directory.Exists(Path.Combine(gameFolder, "data", "maps")) ? Path.Combine(gameFolder, "data", "maps") : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            if (!Directory.Exists(defaultDir)) defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string path = EditorUtility.SaveFilePanel("Save Fallout map", defaultDir, defaultName, "map");
            if (string.IsNullOrEmpty(path)) return false;
            if (!path.EndsWith(".map", StringComparison.OrdinalIgnoreCase)) path += ".map";
            string fileName = Path.GetFileName(path);
            if (!MapNaming.IsValidMapName(fileName, out string nameError))
            {
                EditorUtility.DisplayDialog("Invalid map file name", nameError + "\n\nUse a DOS 8.3 name, for example NEWTOWN.MAP.", "OK");
                return false;
            }
            map.Name = MapNaming.Normalize(fileName);
            currentPath = path;
            EditorPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
            return WriteCurrent(path);
        }

        private bool WriteCurrent(string path)
        {
            try
            {
                MapEdgeFile.EnsureBlocks(edges, map);
                RefreshValidation();
                var errors = lastIssues.Where(i => i.Severity == IssueSeverity.Error).ToList();
                if (errors.Count > 0)
                {
                    EditorUtility.DisplayDialog("Map has errors", "The map was not saved because it has " + errors.Count + " error(s). Open the Check tab for details.", "OK");
                    tab = SideTab.Check;
                    return false;
                }
                byte[] data = FalloutMapIO.WriteBytes(map, SubtypeResolver);
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, data);
                string written = path;
                if ((compat & CompatibilityOptions.HiResPatch) != 0)
                {
                    string edgPath = MapEdgeFile.GetEdgePath(path);
                    File.WriteAllBytes(edgPath, MapEdgeFile.Write(edges, map));
                    written += "\n" + edgPath;
                }
                dirty = false;
                currentPath = path;
                statusMessage = "Saved " + Path.GetFileName(path) + " (" + data.Length + " bytes)." + ((compat & CompatibilityOptions.HiResPatch) != 0 ? " Also wrote the .edg file." : "");
                RefreshValidation();
                Repaint();
                return true;
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not save map", ex.Message, "OK");
                return false;
            }
        }

        private void OnGUI()
        {
            HandleUndoKeys();
            EnsureStyles();
            var title = "Old Fallout Map Editor";
            if (titleContent == null || titleContent.text != title) titleContent = new GUIContent(title);

            DrawMainToolbar();
            DrawProfileBar();

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(392), GUILayout.ExpandHeight(true));
            if (showGameMapPicker) DrawGameMapPicker();
            DrawSideTabs();
            GUILayout.EndVertical();
            DrawCanvasArea();
            GUILayout.EndHorizontal();
        }

        /// <summary>Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes. Text fields keep their own undo.</summary>
        private void HandleUndoKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || !(e.control || e.command) || EditorGUIUtility.editingTextField) return;
            if (e.keyCode == KeyCode.Z) { UndoEdit(e.shift); e.Use(); }
            else if (e.keyCode == KeyCode.Y) { UndoEdit(true); e.Use(); }
        }

    }
}
