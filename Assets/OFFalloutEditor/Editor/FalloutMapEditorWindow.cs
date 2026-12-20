using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Main editor window: open, edit, validate and save Fallout 1/2 maps.</summary>
    public sealed class FalloutMapEditorWindow : EditorWindow
    {
        private enum ToolMode { Select, Floor, Roof, Object, Delete, Entrance }
        private enum SideTab { Map, Build, Objects, Variables, Check, Dialogue, Generate }

        private const string PrefGameFolder = "OFFalloutEditor.GameFolder";
        private const string PrefGame = "OFFalloutEditor.Game";
        private const string PrefCompat = "OFFalloutEditor.Compatibility";
        private const string PrefLastDir = "OFFalloutEditor.LastDirectory";

        private static readonly string[] ToolNames = { "Select", "Paint floor", "Paint roof", "Place object", "Delete object", "Set entrance" };
        private const int StorageFilter = -2;
        private static readonly string[] ProtoFilterNames = { "All objects", "Items", "Critters", "Scenery", "Walls", "Misc", "Storage containers" };
        private static readonly int[] ProtoFilterTypes = { -1, (int)ObjectType.Item, (int)ObjectType.Critter, (int)ObjectType.Scenery, (int)ObjectType.Wall, (int)ObjectType.Misc, StorageFilter };
        private static readonly string[] EquipNames = { "Not equipped", "Left hand", "Right hand", "Worn" };

        private FalloutMap map;
        private string currentPath;
        private bool dirty;
        private bool canvasDirty = true;
        private readonly MapHistory history = new MapHistory();
        private bool pendingCommit;

        private FalloutGame newMapGame = FalloutGame.Fallout2;
        private CompatibilityOptions compat = CompatibilityOptions.HiResPatch;
        private List<EdgeBlock> edges = new List<EdgeBlock>();

        private GameFileSystem gameFs;
        private ProtoDatabase protos;
        private string gameFolder = "";
        private string gameStatus = "No game folder loaded.";
        private bool gameDataLoadFailed;

        private readonly MapCanvasView canvas = new MapCanvasView();
        private ToolMode tool = ToolMode.Select;
        private SideTab tab = SideTab.Map;
        private int activeElevation = 0;
        private int brushArtId;
        private int brushFlags;
        private bool keepTileFlags = true;
        private string tileSearch = "";
        private Vector2 tilePaletteScroll;

        private ProtoInfo selectedProto;
        private string protoSearch = "";
        private int protoTypeFilter;
        private Vector2 protoScroll;
        private MapObject selectedObject;
        private string scriptIndexInput = "-1";
        private int inventoryQuantity = 1;
        private int inventoryEquip;
        private int storageProtoIndex = -1;
        private Vector2 storageScroll;
        private MapObject transferTarget;

        private int hoverTile = -1;
        private int hoverSqX = -1;
        private int hoverSqY = -1;
        private bool panning;
        private Vector2 panLastMouse;
        private bool painting;
        private int lastPaintedSquare = -1;

        private bool showGameMapPicker;
        private string gameMapSearch = "";
        private Vector2 gameMapScroll;
        private List<string> gameMapNames = new List<string>();

        private List<ValidationIssue> lastIssues = new List<ValidationIssue>();
        private string statusMessage = "Ready.";
        private Vector2 sideScroll;
        private Vector2 issuesScroll;
        private Vector2 paletteScroll;
        private Vector2 varsScroll;
        private bool showReserved;
        private Rect lastCanvasRect = new Rect(392f, 120f, 800f, 600f);
        private GUIStyle overlayStyle;
        private GUIStyle overlaySmallStyle;

        private readonly MapGeneratorParameters genParams = new MapGeneratorParameters();
        private List<string> dialogueNames = new List<string>();
        private string dialogueSearch = "";
        private string dialogueStatus = "";
        private DialogueDocument dialogueDoc;
        private Vector2 dialogueListScroll;
        private Vector2 dialogueScroll;

        [MenuItem("Tools/Old Fallout Map Editor")]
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

        private void DrawMapTab()
        {
            EditorGUILayout.LabelField("Map header", EditorStyles.boldLabel);
            string newName = EditorGUILayout.TextField("Map name (8.3)", map.Name);
            if (newName != map.Name) { map.Name = newName; MarkDirty(); }
            if (!MapNaming.IsValidMapName(map.Name, out string nameError))
                EditorGUILayout.HelpBox(nameError, MessageType.Error);
            else
                GUILayout.Label("Header file name: " + MapNaming.Normalize(map.Name), EditorStyles.miniLabel);

            var newGame = (FalloutGame)EditorGUILayout.EnumPopup("Game format", map.Game);
            if (newGame != map.Game)
            {
                if (!dirty || EditorUtility.DisplayDialog("Change map format?", "Change between Fallout 1 (version 19) and Fallout 2 (version 20)? Object data for ladders is converted. Check the map afterwards.", "Change", "Cancel"))
                    ChangeMapVersion(newGame);
            }
            EditorGUILayout.HelpBox(map.Version == 19 ? "Fallout 1 format: version 19." : "Fallout 2 format: version 20. Use this format with Sfall and the Hi-Res Patch.", MessageType.None);

            int entering = EditorGUILayout.IntField("Entering tile", map.EnteringTile);
            if (entering != map.EnteringTile) { map.EnteringTile = entering; MarkDirty(); }
            int enteringElev = EditorGUILayout.Popup("Entering elevation", Mathf.Clamp(map.EnteringElevation, 0, 2), MapConstants.ElevationNames);
            if (enteringElev != map.EnteringElevation) { map.EnteringElevation = enteringElev; MarkDirty(); }
            int enteringRot = EditorGUILayout.Popup("Entering rotation", Mathf.Clamp(map.EnteringRotation, 0, 5), MapConstants.RotationNames);
            if (enteringRot != map.EnteringRotation) { map.EnteringRotation = enteringRot; MarkDirty(); }
            GUILayout.Label("Entering tile XY: " + (map.EnteringTile % MapConstants.HexWidth) + ", " + (map.EnteringTile / MapConstants.HexWidth) + "  (tile = y * 200 + x)", EditorStyles.miniLabel);

            int scriptIndex = EditorGUILayout.IntField(new GUIContent("Map script index", "1-based scripts.lst line. 0 means no map script."), map.ScriptIndex);
            if (scriptIndex != map.ScriptIndex) { map.ScriptIndex = scriptIndex; MarkDirty(); }
            if (protos != null && map.ScriptIndex > 0 && protos.ScriptName(map.ScriptIndex - 1) != null)
                GUILayout.Label("Map script: " + protos.ScriptName(map.ScriptIndex - 1) + ".int", EditorStyles.miniLabel);
            int mapIndex = EditorGUILayout.IntField("Map index (maps.txt)", map.MapIndex);
            if (mapIndex != map.MapIndex) { map.MapIndex = mapIndex; MarkDirty(); }
            int darkness = EditorGUILayout.IntField("Darkness", map.Darkness);
            if (darkness != map.Darkness) { map.Darkness = darkness; MarkDirty(); }

            int absent = map.Flags & MapConstants.ElevationAbsentMask;
            if (GUILayout.Button("Fit map to view")) canvas.RequestFit();
            GUILayout.Label("Header flags: 0x" + ((uint)(map.Flags & ~MapConstants.FlagSaved)).ToString("X2") + " (absent elevations: " + absent + "). Saved bit is cleared on save.", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Elevations", EditorStyles.boldLabel);
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                bool present = map.HasElevation(e);
                bool newPresent = EditorGUILayout.Toggle("Elevation " + e + " present", present);
                if (newPresent == present) continue;
                if (newPresent)
                {
                    map.EnsureElevation(e);
                    MapEdgeFile.EnsureBlocks(edges, map);
                    statusMessage = "Elevation " + e + " added with 10000 empty tiles.";
                }
                else
                {
                    bool ok = map.Objects[e].Count == 0 || EditorUtility.DisplayDialog("Remove elevation?", "Elevation " + e + " has " + map.Objects[e].Count + " object(s). Removing the elevation also removes those objects from the map.", "Remove", "Cancel");
                    if (!ok) continue;
                    map.RemoveElevation(e);
                    MapEdgeFile.EnsureBlocks(edges, map);
                    if (activeElevation == e) activeElevation = map.PresentElevations().FirstOrDefault();
                    if (map.EnteringElevation == e && map.PresentElevations().Length > 0) map.EnteringElevation = map.PresentElevations()[0];
                }
                MarkDirty();
            }
            EditorGUILayout.HelpBox("Each present elevation stores 10000 floor/roof squares (100 x 100) and up to 40000 object hexes.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("View", EditorStyles.boldLabel);
            bool newHex = GUILayout.Toggle(canvas.ShowHex, " Show hex dots at close zoom");
            if (newHex != canvas.ShowHex) { canvas.ShowHex = newHex; canvasDirty = true; }
            bool newGridSetting = GUILayout.Toggle(canvas.ShowGrid, " Show tile grid");
            if (newGridSetting != canvas.ShowGrid) { canvas.ShowGrid = newGridSetting; canvasDirty = true; }

            if ((compat & CompatibilityOptions.HiResPatch) != 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Hi-Res Patch map edges (.edg)", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("The high resolution patch uses these four hex positions per elevation for scrolling and edge clipping. Saving writes them to a .edg file next to the map.", MessageType.None);
                MapEdgeFile.EnsureBlocks(edges, map);
                foreach (EdgeBlock b in edges)
                {
                    EditorGUILayout.LabelField("Elevation " + b.Elevation, EditorStyles.miniBoldLabel);
                    EditorGUI.indentLevel++;
                    int left = EditorGUILayout.IntField("West (left)", b.Left);
                    int top = EditorGUILayout.IntField("North (top)", b.Top);
                    int right = EditorGUILayout.IntField("East (right)", b.Right);
                    int bottom = EditorGUILayout.IntField("South (bottom)", b.Bottom);
                    if (left != b.Left || top != b.Top || right != b.Right || bottom != b.Bottom) { b.Left = left; b.Top = top; b.Right = right; b.Bottom = bottom; MarkDirty(); }
                    EditorGUI.indentLevel--;
                }
                if (GUILayout.Button("Reset edges to full map")) { edges = MapEdgeFile.CreateDefault(map); MarkDirty(); }
            }
            else if ((compat & CompatibilityOptions.Sfall) != 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Sfall mode: Sfall reads the standard MAP format and needs no extra map flags. This profile adds Sfall checks and a reminder in the Check tab.", MessageType.None);
            }
        }

        private void DrawBuildTab()
        {
            if (map == null) return;
            EditorGUILayout.LabelField("Build tools", EditorStyles.boldLabel);
            int newElev = EditorGUILayout.Popup("Active elevation", activeElevation, MapConstants.ElevationNames);
            if (newElev != activeElevation) { activeElevation = newElev; selectedObject = selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null; RefreshCanvas(); }
            if (!map.HasElevation(activeElevation))
            {
                EditorGUILayout.HelpBox("Elevation " + activeElevation + " is not present. Paint or place an object to add it, or enable it in the Map tab.", MessageType.Warning);
            }

            tool = (ToolMode)GUILayout.SelectionGrid((int)tool, ToolNames, 2);
            GUILayout.Label(ToolHint(), EditorStyles.wordWrappedMiniLabel);

            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField((tool == ToolMode.Floor ? "Floor" : "Roof") + " brush", EditorStyles.boldLabel);
                int newId = EditorGUILayout.IntField("Tile art ID (0-4095)", brushArtId);
                brushArtId = Mathf.Clamp(newId, 0, 4095);
                int newFlags = EditorGUILayout.IntField("Tile flags (0-15)", brushFlags);
                brushFlags = Mathf.Clamp(newFlags, 0, 15);
                keepTileFlags = EditorGUILayout.Toggle("Keep existing flags", keepTileFlags);
                string tileName = protos == null ? null : protos.TileName(brushArtId);
                GUILayout.Label("tiles.lst: " + (tileName ?? "unknown (load game folder for names)") + ". ID 1 means no tile.", EditorStyles.miniLabel);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ID - 1")) brushArtId = Mathf.Max(0, brushArtId - 1);
                if (GUILayout.Button("ID + 1")) brushArtId = Mathf.Min(4095, brushArtId + 1);
                if (GUILayout.Button("No tile (1)")) brushArtId = MapConstants.NoTile;
                GUILayout.EndHorizontal();
                EditorGUILayout.Space();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fill floor")) FillLayer(false);
                if (GUILayout.Button("Fill roof")) FillLayer(true);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Clear tiles")) ClearTiles();
                if (GUILayout.Button("Clear objects")) ClearObjects();
                GUILayout.EndHorizontal();
            }
            else if (tool == ToolMode.Object)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Object placement", EditorStyles.boldLabel);
                if (selectedProto == null)
                    EditorGUILayout.HelpBox("Pick an object in the Objects tab, then click the map.", MessageType.Info);
                else
                    EditorGUILayout.HelpBox("Placing: " + selectedProto.DisplayLabel + "\nClick the map to place it on elevation " + activeElevation + ".", MessageType.None);
            }
            else if (tool == ToolMode.Entrance)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Click a hex to set the entering tile and elevation. The green marker shows the current start point.", MessageType.None);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tile palette", EditorStyles.boldLabel);
            if (protos == null || protos.TileNames.Length == 0)
            {
                EditorGUILayout.HelpBox("Load the Fallout game folder to see tile names from art/tiles/tiles.lst.", MessageType.Info);
            }
            else
            {
                tileSearch = EditorGUILayout.TextField("Find tile", tileSearch);
                string search = (tileSearch ?? "").Trim().ToLowerInvariant();
                var matches = new List<int>();
                for (int i = 0; i < protos.TileNames.Length && matches.Count < 150; i++)
                {
                    string name = protos.TileNames[i] ?? "";
                    if (search.Length == 0 || name.ToLowerInvariant().Contains(search)) matches.Add(i);
                }
                GUILayout.Label(matches.Count + " shown. Click a name to make it the floor brush.", EditorStyles.miniLabel);
                tilePaletteScroll = GUILayout.BeginScrollView(tilePaletteScroll, GUILayout.Height(170));
                foreach (int id in matches)
                {
                    if (GUILayout.Button(id + "  " + protos.TileNames[id], EditorStyles.miniButton))
                    {
                        brushArtId = id;
                        tool = ToolMode.Floor;
                    }
                }
                GUILayout.EndScrollView();
            }
        }

        private string ToolHint()
        {
            switch (tool)
            {
                case ToolMode.Floor: return "Click or drag to paint the floor with the current tile art ID.";
                case ToolMode.Roof: return "Click or drag to paint the roof with the current tile art ID.";
                case ToolMode.Object: return "Click a hex to place the chosen object on the active elevation.";
                case ToolMode.Delete: return "Click an object marker to delete that object and its script record.";
                case ToolMode.Entrance: return "Click a hex to make it the entering tile and elevation.";
                default: return "Click an object marker to select it. Middle or right mouse drag pans. Mouse wheel zooms.";
            }
        }

        private void FillLayer(bool roof)
        {
            if (!EditorUtility.DisplayDialog("Fill " + (roof ? "roof" : "floor") + "?", "Set every " + (roof ? "roof" : "floor") + " square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", "Fill", "Cancel")) return;
            if (!map.HasElevation(activeElevation)) map.EnsureElevation(activeElevation);
            for (int i = 0; i < MapConstants.SquareCount; i++)
                map.SetTileArtId(activeElevation, i, roof, brushArtId, brushFlags, keepTileFlags);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirty();
            statusMessage = (roof ? "Roof" : "Floor") + " filled on elevation " + activeElevation + " with tile " + brushArtId + ".";
        }

        private void ClearTiles()
        {
            if (!map.HasElevation(activeElevation)) { statusMessage = "Elevation " + activeElevation + " is not present. There are no tiles to clear."; return; }
            if (!EditorUtility.DisplayDialog("Clear tiles?", "Reset all floor and roof squares on elevation " + activeElevation + " to empty?", "Clear", "Cancel")) return;
            map.Tiles[activeElevation] = FalloutMap.CreateEmptyTileBlock();
            MarkDirty();
            statusMessage = "Tiles cleared on elevation " + activeElevation + ".";
        }

        private void ClearObjects()
        {
            if (!EditorUtility.DisplayDialog("Clear objects?", "Delete all " + map.Objects[activeElevation].Count + " object(s) on elevation " + activeElevation + "?", "Delete", "Cancel")) return;
            foreach (var obj in map.Objects[activeElevation].ToList()) map.RemoveObject(obj);
            selectedObject = null;
            MarkDirty();
            statusMessage = "Objects deleted on elevation " + activeElevation + ".";
        }

        private void DrawSelectedObjectInspector()
        {
            if (selectedObject == null)
            {
                EditorGUILayout.HelpBox("No object selected. Use the Select tool and click a marker, or pick one from the object list.", MessageType.Info);
                return;
            }
            if (!map.AllTopLevelObjects().Contains(selectedObject)) { selectedObject = null; return; }

            string name = ObjectName(selectedObject);
            EditorGUILayout.LabelField("Selected: " + name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Object ID / PID", selectedObject.Id + " / 0x" + ((uint)selectedObject.Pid).ToString("X8"));
            int newTile = EditorGUILayout.IntField("Tile", selectedObject.Tile);
            if (newTile != selectedObject.Tile) { selectedObject.Tile = Mathf.Clamp(newTile, 0, MapConstants.HexCount - 1); MarkDirty(); }
            int newRotation = EditorGUILayout.Popup("Rotation", Mathf.Clamp(selectedObject.Rotation, 0, 5), MapConstants.RotationNames);
            if (newRotation != selectedObject.Rotation) { selectedObject.Rotation = newRotation; MarkDirty(); }
            int newFrame = EditorGUILayout.IntField("Frame", selectedObject.Frame);
            if (newFrame != selectedObject.Frame) { selectedObject.Frame = newFrame; MarkDirty(); }

            string flagsHex = EditorGUILayout.TextField("Flags (hex)", "0x" + ((uint)selectedObject.Flags).ToString("X8"));
            uint parsed;
            if (TryParseHex(flagsHex, out parsed) && unchecked((int)parsed) != selectedObject.Flags)
            {
                selectedObject.Flags = unchecked((int)parsed);
                MarkDirty();
            }
            string fidHex = EditorGUILayout.TextField("Art FID (hex)", "0x" + ((uint)selectedObject.Fid).ToString("X8"));
            if (TryParseHex(fidHex, out parsed) && unchecked((int)parsed) != selectedObject.Fid)
            {
                selectedObject.Fid = unchecked((int)parsed);
                MarkDirty();
            }
            int newLightDist = EditorGUILayout.IntField("Light distance", selectedObject.LightDistance);
            if (newLightDist != selectedObject.LightDistance) { selectedObject.LightDistance = Mathf.Clamp(newLightDist, 0, 8); MarkDirty(); }
            int newLightInt = EditorGUILayout.IntField("Light intensity", selectedObject.LightIntensity);
            if (newLightInt != selectedObject.LightIntensity) { selectedObject.LightIntensity = newLightInt; MarkDirty(); }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Type data", EditorStyles.boldLabel);
            if (selectedObject.Data != null)
            {
                int? subtype = protos == null ? (int?)null : protos.SubtypeOf(selectedObject.Pid);
                string[] labels = ObjectLayouts.Labels(selectedObject.Pid, subtype, map.Version);
                for (int i = 0; i < labels.Length; i++)
                {
                    int value = i < selectedObject.Data.Length ? selectedObject.Data[i] : 0;
                    int newValue = EditorGUILayout.IntField(labels[i], value);
                    if (newValue == value) continue;
                    if (i < selectedObject.Data.Length) { selectedObject.Data[i] = newValue; MarkDirty(); }
                }
                if (labels.Length == 0) GUILayout.Label("No type data words.", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Script", EditorStyles.boldLabel);
            scriptIndexInput = EditorGUILayout.TextField(new GUIContent("scripts.lst line", "0-based scripts.lst line, or -1 for no script."), scriptIndexInput);
            if (selectedObject.ScriptIndex >= 0 && protos != null)
            {
                string sn = protos.ScriptName(selectedObject.ScriptIndex);
                if (sn != null) GUILayout.Label("Script: " + sn + ".int", EditorStyles.miniLabel);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply script"))
            {
                int idx;
                if (!int.TryParse(scriptIndexInput.Trim(), out idx) || idx < -1)
                    statusMessage = "Script index must be -1 or a scripts.lst line number.";
                else
                {
                    SetObjectScript(selectedObject, idx);
                    statusMessage = idx < 0 ? "Script removed from object " + selectedObject.Id + "." : "Script line " + idx + " assigned to object " + selectedObject.Id + ".";
                }
            }
            if (GUILayout.Button("Remove script")) { SetObjectScript(selectedObject, -1); scriptIndexInput = "-1"; }
            GUILayout.EndHorizontal();
            GUILayout.Label("Script SID: " + (selectedObject.Sid == -1 ? "none" : "0x" + ((uint)selectedObject.Sid).ToString("X8")), EditorStyles.miniLabel);

            EditorGUILayout.Space();
            bool holder = InventorySorter.CanHold(selectedObject, protos);
            bool isStorage = InventorySorter.IsStorage(selectedObject, protos);
            EditorGUILayout.LabelField((isStorage ? "Storage inventory" : "Inventory") + " (" + selectedObject.Inventory.Count + ") on object " + selectedObject.Id, EditorStyles.boldLabel);
            List<MapObject> storageTargets = map.AllTopLevelObjects()
                .Where(o => o != selectedObject && InventorySorter.IsStorage(o, protos))
                .OrderBy(o => o.Id).ToList();
            if (transferTarget == null || !storageTargets.Contains(transferTarget)) transferTarget = storageTargets.Count > 0 ? storageTargets[0] : null;
            int removeIndex = -1;
            for (int i = 0; i < selectedObject.Inventory.Count; i++)
            {
                var entry = selectedObject.Inventory[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(entry.Quantity + " x " + ObjectName(entry.Item), EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                bool moved = false;
                if (transferTarget != null && holder)
                {
                    if (GUILayout.Button(new GUIContent("Move", "Move this stack to the storage target selected below."), EditorStyles.miniButton, GUILayout.Width(46)))
                    {
                        moved = InventorySorter.MoveItem(map, protos, selectedObject, transferTarget, i, entry.Quantity);
                        if (moved) statusMessage = "Moved " + entry.Quantity + " x " + ObjectName(entry.Item) + " to " + ObjectName(transferTarget) + " (id " + transferTarget.Id + ").";
                    }
                }
                if (GUILayout.Button("Remove", EditorStyles.miniButton, GUILayout.Width(58))) removeIndex = i;
                GUILayout.EndHorizontal();
                if (moved || removeIndex >= 0)
                {
                    if (removeIndex >= 0)
                    {
                        map.DetachScriptsRecursive(selectedObject.Inventory[removeIndex].Item);
                        selectedObject.Inventory.RemoveAt(removeIndex);
                    }
                    MarkDirty();
                    break;
                }
            }
            if (holder)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Sort inventory", EditorStyles.miniButton))
                {
                    int merged = InventorySorter.Sort(selectedObject, protos);
                    MarkDirty();
                    statusMessage = "Sorted " + selectedObject.Inventory.Count + " stack(s) on object " + selectedObject.Id + (merged > 0 ? ", merged " + merged + " stack(s)." : ".");
                }
                if (isStorage && GUILayout.Button("Collect loose items", EditorStyles.miniButton))
                {
                    int collected = InventorySorter.CollectLooseItems(map, protos, selectedObject);
                    MarkDirty();
                    statusMessage = collected == 0 ? "No loose items on elevation " + selectedObject.Elevation + " to collect." : "Collected " + collected + " loose item(s) into storage object " + selectedObject.Id + " and sorted the inventory.";
                }
                GUILayout.EndHorizontal();
            }
            if (isStorage) GUILayout.Label("Storage container: it holds items in its inventory. Loose items on the same elevation can be collected here.", EditorStyles.wordWrappedMiniLabel);
            if (holder && selectedObject.Inventory.Count > 0)
            {
                if (storageTargets.Count == 0)
                {
                    GUILayout.Label("Add a storage container to move items between objects.", EditorStyles.wordWrappedMiniLabel);
                }
                else
                {
                    string[] targetNames = storageTargets.Select(o => ObjectName(o) + " (id " + o.Id + ", elev " + o.Elevation + ", " + o.Inventory.Count + " item(s))").ToArray();
                    int targetIndex = Mathf.Max(0, storageTargets.IndexOf(transferTarget));
                    int newIndex = EditorGUILayout.Popup("Storage target", targetIndex, targetNames);
                    if (newIndex >= 0 && newIndex < storageTargets.Count) transferTarget = storageTargets[newIndex];
                    if (GUILayout.Button("Move all to storage"))
                    {
                        int moved = InventorySorter.MoveAll(map, protos, selectedObject, transferTarget);
                        if (moved > 0)
                        {
                            MarkDirty();
                            statusMessage = "Moved " + moved + " stack(s) to storage object " + transferTarget.Id + ".";
                        }
                    }
                }
            }
            if (holder && selectedProto != null && PidUtil.TypeOf(selectedProto.Pid) == (int)ObjectType.Item)
            {
                inventoryQuantity = Mathf.Max(1, EditorGUILayout.IntField("Quantity", inventoryQuantity));
                bool isCritter = selectedObject.ObjectType == ObjectType.Critter;
                if (isCritter) inventoryEquip = EditorGUILayout.Popup("Equip", Mathf.Clamp(inventoryEquip, 0, 3), EquipNames);
                if (GUILayout.Button("Add " + selectedProto.Name + " to inventory"))
                {
                    MapObjectFactory.AddInventoryItem(map, selectedObject, selectedProto, inventoryQuantity, isCritter ? inventoryEquip : 0);
                    MarkDirty();
                    statusMessage = "Added " + inventoryQuantity + " x " + selectedProto.Name + " to object " + selectedObject.Id + ".";
                }
            }
            else if (holder)
            {
                GUILayout.Label("Pick an item in the palette below to add it to this object.", EditorStyles.wordWrappedMiniLabel);
            }

            if (GUILayout.Button("Delete selected object")) DeleteSelectedObject();
        }

        private static bool TryParseHex(string text, out uint value)
        {
            string cleaned = (text ?? "").Trim();
            if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) cleaned = cleaned.Substring(2);
            return uint.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        private void SetObjectScript(MapObject obj, int newIndex)
        {
            if (obj == null) return;
            if (newIndex < 0)
            {
                map.DetachObjectScript(obj);
            }
            else
            {
                var record = obj.Sid == -1 ? null : map.FindScriptBySid(obj.Sid);
                if (record != null)
                {
                    record.Index = newIndex;
                    record.OwnerId = obj.Id;
                    obj.ScriptIndex = newIndex;
                }
                else
                {
                    map.AttachObjectScript(obj, newIndex, obj.ObjectType == ObjectType.Critter ? (int?)ScriptType.Critter : (int?)ScriptType.Item);
                }
            }
            scriptIndexInput = obj.ScriptIndex.ToString();
            MarkDirty();
        }

        private void DeleteSelectedObject()
        {
            if (selectedObject == null) return;
            MapObject victim = selectedObject;
            selectedObject = null;
            map.RemoveObject(victim);
            MarkDirty();
            statusMessage = "Object " + victim.Id + " deleted.";
        }

        private string ObjectName(MapObject obj)
        {
            if (obj == null) return "(null)";
            ProtoInfo p;
            if (protos != null && protos.TryGet(obj.Pid, out p)) return p.Name;
            return PidUtil.TypeName(obj.Pid) + " 0x" + ((uint)obj.Pid).ToString("X8");
        }

        private void DrawObjectsTab()
        {
            DrawSelectedObjectInspector();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Object palette", EditorStyles.boldLabel);
            if (protos == null)
            {
                EditorGUILayout.HelpBox("Load the Fallout game folder to list real prototypes and their names.", MessageType.Warning);
                return;
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Storage container asset", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("A storage container is a Fallout container prototype (Item, subtype Container). It holds items in its inventory. Add one here, or use Pick for placing and click the map.", MessageType.None);
            List<ProtoInfo> containerProtos = InventorySorter.ContainerProtos(protos);
            if (containerProtos.Count == 0)
            {
                EditorGUILayout.HelpBox("No container prototype was found in the game data.", MessageType.Warning);
            }
            else
            {
                if (storageProtoIndex < 0 || storageProtoIndex >= containerProtos.Count) storageProtoIndex = Mathf.Max(0, containerProtos.IndexOf(InventorySorter.PickDefaultContainer(protos)));
                string[] containerLabels = containerProtos.Select(c => c.DisplayLabel).ToArray();
                storageProtoIndex = EditorGUILayout.Popup("Storage prototype", storageProtoIndex, containerLabels);
                ProtoInfo chosenContainer = containerProtos[Mathf.Clamp(storageProtoIndex, 0, containerProtos.Count - 1)];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Add storage container to map")) AddStorageContainer(chosenContainer);
                if (GUILayout.Button("Pick for placing", GUILayout.Width(112))) { selectedProto = chosenContainer; tool = ToolMode.Object; }
                GUILayout.EndHorizontal();
                var storages = map.Objects[activeElevation].Where(o => InventorySorter.IsStorage(o, protos)).ToList();
                if (storages.Count > 0)
                {
                    GUILayout.Label("Storage containers on elevation " + activeElevation + ":", EditorStyles.miniLabel);
                    storageScroll = GUILayout.BeginScrollView(storageScroll, GUILayout.Height(Mathf.Min(96f, storages.Count * 20f + 4f)));
                    foreach (var s in storages)
                    {
                        if (GUILayout.Button(ObjectName(s) + " (id " + s.Id + ", " + s.Inventory.Count + " item(s))", EditorStyles.miniButton))
                        {
                            selectedObject = s;
                            scriptIndexInput = s.ScriptIndex.ToString();
                            tool = ToolMode.Select;
                            canvasDirty = true;
                        }
                    }
                    GUILayout.EndScrollView();
                }
            }
            EditorGUILayout.Space();
            protoSearch = EditorGUILayout.TextField("Search", protoSearch);
            protoTypeFilter = EditorGUILayout.Popup("Type", protoTypeFilter, ProtoFilterNames);
            string search = (protoSearch ?? "").Trim().ToLowerInvariant();
            int wantedType = ProtoFilterTypes[Mathf.Clamp(protoTypeFilter, 0, ProtoFilterTypes.Length - 1)];
            var matches = new List<ProtoInfo>();
            foreach (var info in protos.Catalog)
            {
                if (wantedType == StorageFilter)
                {
                    if (!(PidUtil.TypeOf(info.Pid) == (int)ObjectType.Item && info.Subtype == 1)) continue;
                }
                else if (wantedType >= 0 && PidUtil.TypeOf(info.Pid) != wantedType) continue;
                if (search.Length > 0)
                {
                    string hay = (info.Name + " " + info.TypeName + " " + info.SubtypeName + " " + ((uint)info.Pid).ToString("X8") + " " + info.Pid).ToLowerInvariant();
                    if (!hay.Contains(search)) continue;
                }
                matches.Add(info);
            }
            GUILayout.Label(matches.Count + " match(es)" + (matches.Count > 150 ? ", showing first 150. Type more to narrow the list." : ". Click one, then click the map."), EditorStyles.wordWrappedMiniLabel);
            paletteScroll = GUILayout.BeginScrollView(paletteScroll, GUILayout.Height(260));
            for (int i = 0; i < matches.Count && i < 150; i++)
            {
                var info = matches[i];
                bool isSelected = selectedProto != null && selectedProto.Pid == info.Pid;
                bool newSelected = GUILayout.Toggle(isSelected, info.DisplayLabel, EditorStyles.miniButton);
                if (newSelected && !isSelected)
                {
                    selectedProto = info;
                    tool = ToolMode.Object;
                }
            }
            GUILayout.EndScrollView();
            if (selectedProto != null)
            {
                EditorGUILayout.HelpBox("Selected for placement: " + selectedProto.DisplayLabel + "\nFID 0x" + ((uint)selectedProto.Fid).ToString("X8") + ", size " + ProtosSizeText(selectedProto), MessageType.None);
                EditorGUILayout.LabelField("Placement tool", (tool == ToolMode.Object ? "Place object" : ToolNames[(int)tool]));
                if (GUILayout.Button("Use Place object tool")) tool = ToolMode.Object;
            }
        }

        private string ProtosSizeText(ProtoInfo info)
        {
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 0) return PidUtil.ItemSubtypeName(info.Subtype.Value);
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 2) return PidUtil.ScenerySubtypeName(info.Subtype.Value);
            return info.TypeName;
        }

        private void DrawVariablesTab()
        {
            EditorGUILayout.LabelField("Global map variables", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("These are the map_var values in the MAP header. Fallout 2 also loads initial values from the matching .GAM file when it loads a clean map.", MessageType.None);
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.GlobalVars.Count * 20f + 8f, 28f, 190f)));
            for (int i = 0; i < map.GlobalVars.Count; i++)
            {
                int v = EditorGUILayout.IntField("Global var " + i, map.GlobalVars[i]);
                if (v != map.GlobalVars[i]) { map.GlobalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add global var")) { map.GlobalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button("Remove last") && map.GlobalVars.Count > 0) { map.GlobalVars.RemoveAt(map.GlobalVars.Count - 1); MarkDirty(); }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Local map variables", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Local variables back script local vars. Clean maps usually store zero-filled arrays. The engine clears script local var counts when the saved-map flag is clear.", MessageType.None);
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.LocalVars.Count * 20f + 8f, 28f, 190f)));
            for (int i = 0; i < map.LocalVars.Count; i++)
            {
                int v = EditorGUILayout.IntField("Local var " + i, map.LocalVars[i]);
                if (v != map.LocalVars[i]) { map.LocalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add local var")) { map.LocalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button("Remove last") && map.LocalVars.Count > 0) { map.LocalVars.RemoveAt(map.LocalVars.Count - 1); MarkDirty(); }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            showReserved = EditorGUILayout.Foldout(showReserved, "Reserved header words (44)", true);
            if (showReserved)
            {
                for (int i = 0; i < 44; i++)
                {
                    int v = EditorGUILayout.IntField("Reserved " + i, map.Reserved[i]);
                    if (v != map.Reserved[i]) { map.Reserved[i] = v; MarkDirty(); }
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Script lists", EditorStyles.boldLabel);
            for (int i = 0; i < 5; i++)
                GUILayout.Label(((ScriptType)i) + ": " + map.Scripts[i].Count + " record(s)", EditorStyles.miniLabel);
            GUILayout.Label("Script lists are preserved from loaded maps. New object scripts are added when you place a prototype or set one by hand.", EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawCheckTab()
        {
            RefreshValidation();
            EditorGUILayout.LabelField("Check and export", EditorStyles.boldLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate now")) RefreshValidation();
            if (GUILayout.Button("Fit map")) canvas.RequestFit();
            if (GUILayout.Button("User manual")) OpenUserManual();
            GUILayout.EndHorizontal();
            if (GameTestRunner.HasSavedConfig(gameFolder) && GUILayout.Button(new GUIContent("Restore game files (undo Test in Game)", "Puts back the StartingMap line in ddraw.ini and the map files that Test in Game replaced or added."))) RestoreGameConfig();

            string mapOut = !string.IsNullOrEmpty(currentPath) ? currentPath : MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map";
            EditorGUILayout.HelpBox("Output files:\n- " + System.IO.Path.GetFileName(mapOut) + " (MAP, " + map.Version + ")\n" + ((compat & CompatibilityOptions.HiResPatch) != 0 ? "- " + MapNaming.BaseName(MapNaming.Normalize(System.IO.Path.GetFileName(mapOut))).ToLowerInvariant() + ".edg (Hi-Res Patch edges)\n" : "") + ((compat & CompatibilityOptions.Sfall) != 0 ? "- No extra file for Sfall; the standard MAP works.\n" : "") + "Copy these files into the game's data\\maps folder.", MessageType.None);

            EditorGUILayout.HelpBox("To travel there from the world map, the map index must exist in data\\maps.txt (Fallout 2) or map.msg (Fallout 1). Prototypes, art and scripts must also exist in the game data. The editor does not install the map into your game automatically.", MessageType.Info);

            int errors = lastIssues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = lastIssues.Count(i => i.Severity == IssueSeverity.Warning);
            EditorGUILayout.LabelField(errors + " error(s), " + warnings + " warning(s)", EditorStyles.boldLabel);
            if (errors > 0) EditorGUILayout.HelpBox("Saving is blocked until all errors are fixed.", MessageType.Error);

            issuesScroll = GUILayout.BeginScrollView(issuesScroll, GUILayout.ExpandHeight(true));
            foreach (var issue in lastIssues)
            {
                MessageType mt = issue.Severity == IssueSeverity.Error ? MessageType.Error : issue.Severity == IssueSeverity.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.HelpBox("[" + issue.Category + "] " + issue.Message, mt);
            }
            GUILayout.EndScrollView();
        }

        private void DrawDialogueTab()
        {
            EditorGUILayout.LabelField("Dialogue files (.MSG)", EditorStyles.boldLabel);
            if (gameFs == null)
            {
                EditorGUILayout.HelpBox("Load the game folder to list dialogue files from the game data. You can still make a new dialogue below.", MessageType.Info);
            }
            else
            {
                dialogueSearch = EditorGUILayout.TextField("Find dialogue", dialogueSearch);
                string filter = (dialogueSearch ?? "").Trim().ToUpperInvariant();
                var filtered = dialogueNames.Where(n => filter.Length == 0 || n.Contains(filter)).ToList();
                GUILayout.Label(filtered.Count + " dialogue file(s). Click one to open it.", EditorStyles.miniLabel);
                dialogueListScroll = GUILayout.BeginScrollView(dialogueListScroll, GUILayout.Height(130));
                int shown = 0;
                foreach (string name in filtered)
                {
                    if (shown++ >= 150) break;
                    if (GUILayout.Button(name, EditorStyles.miniButton)) OpenDialogue(name);
                }
                GUILayout.EndScrollView();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New dialogue")) NewDialogue();
            if (dialogueDoc != null && GUILayout.Button("Reload") && gameFs != null) OpenDialogue(dialogueDoc.Name);
            GUILayout.EndHorizontal();
            if (dialogueDoc == null)
            {
                EditorGUILayout.HelpBox("Open a dialogue file, or click New dialogue. A dialogue file holds numbered lines of text. Scripts show these lines by message ID.", MessageType.None);
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Editing: " + dialogueDoc.Name, EditorStyles.boldLabel);
            dialogueDoc.Name = EditorGUILayout.TextField("File name (8.3 .MSG)", dialogueDoc.Name);
            string nameError;
            if (!DialogueDocument.IsValidName(dialogueDoc.Name, out nameError)) EditorGUILayout.HelpBox(nameError, MessageType.Error);
            List<string> problems = dialogueDoc.Validate();
            if (problems.Count > 0) EditorGUILayout.HelpBox(string.Join("\n", problems.Take(4).ToArray()), MessageType.Warning);

            dialogueScroll = GUILayout.BeginScrollView(dialogueScroll, GUILayout.ExpandHeight(true));
            int removeIndex = -1;
            for (int i = 0; i < dialogueDoc.Entries.Count; i++)
            {
                DialogueEntry entry = dialogueDoc.Entries[i];
                GUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.BeginHorizontal();
                entry.Id = EditorGUILayout.IntField("Message ID", entry.Id);
                entry.Sound = EditorGUILayout.TextField("Sound", entry.Sound, GUILayout.Width(110));
                GUILayout.EndHorizontal();
                entry.Text = EditorGUILayout.TextArea(entry.Text ?? "", GUILayout.MinHeight(34));
                if (GUILayout.Button("Remove line", EditorStyles.miniButton, GUILayout.Width(86))) removeIndex = i;
                GUILayout.EndVertical();
                if (removeIndex >= 0) { dialogueDoc.Entries.RemoveAt(removeIndex); break; }
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Add line"))
            {
                int nextId = 100;
                foreach (DialogueEntry entry in dialogueDoc.Entries) if (entry.Id >= nextId) nextId = entry.Id + 100;
                dialogueDoc.Entries.Add(new DialogueEntry { Id = nextId, Sound = "", Text = "" });
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save to game folder")) SaveDialogueToGame();
            if (GUILayout.Button("Save As...")) SaveDialogueAs();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(dialogueStatus)) GUILayout.Label(dialogueStatus, EditorStyles.wordWrappedMiniLabel);
        }

        private void OpenDialogue(string name)
        {
            if (gameFs == null) return;
            byte[] data = gameFs.ReadFile(DialogueDocument.Folder + "/" + name.ToLowerInvariant());
            if (data == null) { dialogueStatus = name + " was not found in the game data."; return; }
            dialogueDoc = DialogueDocument.Read(name, data);
            dialogueStatus = "Loaded " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
            Repaint();
        }

        private void NewDialogue()
        {
            dialogueDoc = DialogueDocument.CreateNew("NEWDIAL.MSG");
            dialogueDoc.Entries.Add(new DialogueEntry { Id = 100, Text = "You see a person." });
            dialogueDoc.Entries.Add(new DialogueEntry { Id = 200, Text = "Hello." });
            dialogueStatus = "New dialogue created. Set the name and text, then save.";
        }

        private void RememberDialogueName(string name)
        {
            if (!dialogueNames.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                dialogueNames.Add(name);
                dialogueNames.Sort(StringComparer.OrdinalIgnoreCase);
            }
        }

        private bool SaveDialogueToGame()
        {
            if (dialogueDoc == null) return false;
            string error;
            if (!DialogueDocument.IsValidName(dialogueDoc.Name, out error)) { dialogueStatus = error; return false; }
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder)) { dialogueStatus = "Load the game folder first."; return false; }
            string dir = Path.Combine(gameFolder, "data", "text", "english", "dialog");
            Directory.CreateDirectory(dir);
            dialogueDoc.Name = DialogueDocument.NormalizeName(dialogueDoc.Name);
            File.WriteAllBytes(Path.Combine(dir, dialogueDoc.Name), dialogueDoc.WriteBytes());
            RememberDialogueName(dialogueDoc.Name);
            dialogueStatus = "Saved " + dialogueDoc.Name + " to " + dir + ". The game reads this loose file before master.dat.";
            return true;
        }

        private bool SaveDialogueAs()
        {
            if (dialogueDoc == null) return false;
            string defaultDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(gameFolder, "data", "text", "english", "dialog") : EditorPrefs.GetString(PrefLastDir, "");
            if (!Directory.Exists(defaultDir)) defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string path = EditorUtility.SaveFilePanel("Save Fallout dialogue", defaultDir, DialogueDocument.NormalizeName(dialogueDoc.Name).ToLowerInvariant(), "msg");
            if (string.IsNullOrEmpty(path)) return false;
            string fileName = Path.GetFileName(path);
            string error;
            if (!DialogueDocument.IsValidName(fileName, out error)) { EditorUtility.DisplayDialog("Invalid dialogue file name", error, "OK"); return false; }
            dialogueDoc.Name = DialogueDocument.NormalizeName(fileName);
            File.WriteAllBytes(path, dialogueDoc.WriteBytes());
            string dir = Path.GetDirectoryName(path) ?? "";
            EditorPrefs.SetString(PrefLastDir, dir);
            string dialogDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(gameFolder, "data", "text", "english", "dialog") : null;
            if (dialogDir != null && string.Equals(Path.GetFullPath(dir), Path.GetFullPath(dialogDir), StringComparison.OrdinalIgnoreCase)) RememberDialogueName(dialogueDoc.Name);
            dialogueStatus = "Saved " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
            return true;
        }

        private void DrawGenerateTab()
        {
            EditorGUILayout.LabelField("Procedural map generator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Makes a new map from the parameters below. The result replaces the current map in the editor. Use Save As... to keep it.", MessageType.None);
            genParams.Name = EditorGUILayout.TextField("Map name (8.3)", genParams.Name);
            string nameError;
            if (!MapNaming.IsValidMapName(genParams.Name, out nameError)) EditorGUILayout.HelpBox(nameError, MessageType.Error);
            genParams.Game = (FalloutGame)EditorGUILayout.EnumPopup("Game format", genParams.Game);
            GUILayout.BeginHorizontal();
            genParams.Seed = EditorGUILayout.IntField("Seed", genParams.Seed);
            if (GUILayout.Button("New seed", GUILayout.Width(72))) genParams.Seed = new System.Random().Next(1, 999999);
            GUILayout.EndHorizontal();
            genParams.Style = (GeneratedMapStyle)EditorGUILayout.EnumPopup("Style", genParams.Style);
            genParams.AreaPercent = EditorGUILayout.IntSlider("Area size (%)", genParams.AreaPercent, 20, 96);
            genParams.ElevationCount = EditorGUILayout.IntSlider("Elevations", genParams.ElevationCount, 1, 3);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tiles (art IDs 0-4095)", EditorStyles.miniBoldLabel);
            genParams.GroundTile = Mathf.Clamp(EditorGUILayout.IntField("Ground floor tile", genParams.GroundTile), 0, 4095);
            genParams.DetailTile = Mathf.Clamp(EditorGUILayout.IntField("Detail floor tile", genParams.DetailTile), 0, 4095);
            genParams.RoofTile = Mathf.Clamp(EditorGUILayout.IntField("Building roof tile", genParams.RoofTile), 0, 4095);
            if (protos != null)
            {
                string groundName = protos.TileName(genParams.GroundTile);
                if (groundName != null) GUILayout.Label("Ground tile name: " + groundName, EditorStyles.miniLabel);
            }
            GUILayout.Label("Detail tile: roads and cave edge (Town/Cave), ground patches (Wasteland).", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space();
            genParams.Buildings = EditorGUILayout.IntSlider("Buildings (Town style)", genParams.Buildings, 0, 20);
            genParams.SceneryCount = EditorGUILayout.IntSlider("Scenery objects", genParams.SceneryCount, 0, 150);
            genParams.CritterCount = EditorGUILayout.IntSlider("Critters", genParams.CritterCount, 0, 60);
            genParams.ItemCount = EditorGUILayout.IntSlider("Items on ground", genParams.ItemCount, 0, 80);
            if (protos == null) EditorGUILayout.HelpBox("Load the game folder to place prototypes. Without game data the map gets tiles only.", MessageType.Info);
            EditorGUILayout.Space();
            if (GUILayout.Button("Generate map", GUILayout.Height(26))) GenerateProceduralMap();
        }

        private void GenerateProceduralMap()
        {
            string error;
            if (!MapNaming.IsValidMapName(genParams.Name, out error)) { EditorUtility.DisplayDialog("Invalid map name", error, "OK"); return; }
            if (!ConfirmDiscard()) return;
            FalloutMap generated = FalloutMap.CreateNew(genParams.Name, genParams.Game);
            string summary;
            try { summary = MapGenerator.Generate(generated, genParams, protos); }
            catch (Exception ex) { EditorUtility.DisplayDialog("Could not generate map", ex.Message, "OK"); return; }
            map = generated;
            currentPath = null;
            newMapGame = genParams.Game;
            activeElevation = 0;
            selectedObject = null;
            selectedProto = null;
            hoverTile = -1;
            hoverSqX = hoverSqY = -1;
            tool = ToolMode.Select;
            edges = MapEdgeFile.CreateDefault(map);
            lastIssues = new List<ValidationIssue>();
            canvas.RequestFit();
            MarkDirty();
            statusMessage = summary;
        }

        private void RunMapInGame()
        {
            if (map == null) return;
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                EditorUtility.DisplayDialog("No game folder", "Set the Fallout game folder first with Game Folder...", "OK");
                return;
            }
            string engine = GameTestRunner.FindEngine(gameFolder);
            if (engine == null)
            {
                EditorUtility.DisplayDialog("No game engine", "No Fallout engine .exe was found in:\n" + gameFolder, "OK");
                return;
            }
            if (!GameTestRunner.IsFallout2Engine(engine))
            {
                EditorUtility.DisplayDialog("Test in Game needs Fallout 2", "Test in Game writes StartingMap in ddraw.ini and starts the engine with sfall. Fallout 1 has no sfall StartingMap setting, so the editor cannot start the Fallout 1 engine on a test map. Fallout 1 game data, map editing and validation work in the other tabs.", "OK");
                return;
            }
            if (map.Version != 20)
            {
                EditorUtility.DisplayDialog("Wrong map format", "The Fallout 2 engine needs a Fallout 2 map (version 20). Change Game format to Fallout 2, or load a Fallout 1 game folder.", "OK");
                return;
            }
            RefreshValidation();
            if (HasValidationErrors())
            {
                tab = SideTab.Check;
                EditorUtility.DisplayDialog("Map has errors", "Fix the errors in the Check tab before testing the map in the game.", "OK");
                return;
            }
            try
            {
                byte[] mapBytes = FalloutMapIO.WriteBytes(map, SubtypeResolver);
                byte[] edgeBytes = (compat & CompatibilityOptions.HiResPatch) != 0 ? MapEdgeFile.Write(edges, map) : null;
                string written = GameTestRunner.WriteTestMap(gameFolder, map, mapBytes, edgeBytes);
                string iniError;
                if (!GameTestRunner.ApplyStartingMap(gameFolder, MapNaming.Normalize(map.Name), out iniError))
                {
                    EditorUtility.DisplayDialog("Could not set the starting map", iniError, "OK");
                    return;
                }
                GameTestRunner.StartEngine(gameFolder, engine);
                statusMessage = "Test map written to " + written + ". Started " + engine + ". Choose New Game in the game.";
                string modsNote = gameFs != null && gameFs.ModNames.Count > 0 ? "The engine loads " + gameFs.ModNames.Count + " mod entries from mods\\mods_order.txt (" + gameFs.ModSummary + ").\n\n" : "";
                EditorUtility.DisplayDialog("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\n" + modsNote + "In the game main menu choose New Game. sfall StartingMap loads this map instead of the first map.\n\nThe editor keeps backups of ddraw.ini and of any game map file it replaced. Use Tools > Old Fallout Map Editor > Restore Game Config (or Restore game files in the Check tab) when you finish testing.", "OK");
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not start the game", ex.Message, "OK");
            }
        }

        private void DrawCanvasArea()
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Zoom -", EditorStyles.toolbarButton, GUILayout.Width(58)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom / 1.25f);
            }
            if (GUILayout.Button("Zoom +", EditorStyles.toolbarButton, GUILayout.Width(58)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom * 1.25f);
            }
            if (GUILayout.Button("Fit", EditorStyles.toolbarButton, GUILayout.Width(38))) canvas.RequestFit();
            GUILayout.Label(string.Format("Zoom {0:0}%   Elevation {1}   Tool: {2}", canvas.Zoom * 100f, activeElevation, ToolNames[(int)tool]), EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (map != null)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    string cell = hoverSqX >= 0 ? "square " + hoverSqX + ", " + hoverSqY + " (#" + (hoverSqY * MapConstants.SquareWidth + hoverSqX) + ")" : "";
                    GUILayout.Label(cell, EditorStyles.miniLabel);
                }
                else
                {
                    string hex = hoverTile >= 0 ? "hex " + (hoverTile % MapConstants.HexWidth) + ", " + (hoverTile / MapConstants.HexWidth) + "  tile #" + hoverTile : "";
                    GUILayout.Label(hex, EditorStyles.miniLabel);
                }
            }
            GUILayout.EndHorizontal();

            Rect canvasRect = GUILayoutUtility.GetRect(100f, 100f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            lastCanvasRect = canvasRect;
            if (map == null)
            {
                GUI.Label(canvasRect, "No map loaded.", EditorStyles.centeredGreyMiniLabel);
                GUILayout.EndVertical();
                return;
            }

            Event e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool inside = canvasRect.Contains(mouse);

            // Update hover coordinates every GUI pass.
            int ph = -1, psx = -1, psy = -1;
            if (inside)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    if (!canvas.ScreenToSquare(canvasRect, mouse, out psx, out psy)) { psx = -1; psy = -1; }
                }
                else if (!canvas.ScreenToHex(canvasRect, mouse, out ph, out int dummyX, out int dummyY))
                {
                    ph = -1;
                }
            }
            if (ph != hoverTile || psx != hoverSqX || psy != hoverSqY)
            {
                hoverTile = ph;
                hoverSqX = psx;
                hoverSqY = psy;
                canvasDirty = true;
            }

            // Mouse and keyboard input.
            if (inside || panning || painting)
            {
                if (e.type == EventType.MouseDown && inside)
                {
                    history.BreakGroup();
                    GUIUtility.keyboardControl = 0;
                    if (e.button == 0 && !e.alt)
                    {
                        HandleCanvasClick(canvasRect, mouse);
                        e.Use();
                    }
                    else if (e.button == 1 || e.button == 2 || (e.button == 0 && e.alt))
                    {
                        panning = true;
                        panLastMouse = mouse;
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseDrag)
                {
                    if (panning)
                    {
                        Vector2 delta = mouse - panLastMouse;
                        panLastMouse = mouse;
                        canvas.PanByGui(canvasRect, delta);
                        canvasDirty = true;
                        e.Use();
                    }
                    else if (painting && e.button == 0 && (tool == ToolMode.Floor || tool == ToolMode.Roof))
                    {
                        if (canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy)) PaintDragTo(sx, sy);
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseUp)
                {
                    if (panning || painting)
                    {
                        panning = false;
                        painting = false;
                        lastPaintedSquare = -1;
                        e.Use();
                    }
                }
                else if (e.type == EventType.ScrollWheel && inside)
                {
                    // IMGUI gives a negative delta.y for a wheel notch up: zoom in on wheel up, out on wheel down.
                    float factor = e.delta.y > 0 ? 0.86f : 1.16f;
                    canvas.ZoomAt(canvasRect, mouse, canvas.Zoom * factor);
                    canvasDirty = true;
                    e.Use();
                }
                else if (e.type == EventType.KeyDown && inside && e.keyCode == KeyCode.Delete && selectedObject != null)
                {
                    DeleteSelectedObject();
                    e.Use();
                }
            }

            if (canvasDirty || canvas.NeedsRedraw)
            {
                canvas.Redraw(canvasRect, map, activeElevation, tool == ToolMode.Floor || tool == ToolMode.Roof ? -1 : hoverTile,
                    selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null, true);
                canvasDirty = false;
            }
            if (canvas.Texture != null) GUI.DrawTexture(canvasRect, canvas.Texture, ScaleMode.StretchToFill, false);
            if (canvas.NeedsRedraw && e.type == EventType.Repaint) Repaint();

            EditorGUI.DrawRect(new Rect(canvasRect.x, canvasRect.y, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));
            EditorGUI.DrawRect(new Rect(canvasRect.x, canvasRect.yMax - 1, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));

            // Hints and status are drawn after the texture; the bars own no mouse input.
            Rect hintRect = new Rect(canvasRect.x + 8, canvasRect.y + 7, Mathf.Min(620, canvasRect.width - 16), 21);
            if (hintRect.width > 60)
            {
                EditorGUI.DrawRect(hintRect, new Color(0, 0, 0, 0.62f));
                GUI.Label(new Rect(hintRect.x + 6, hintRect.y + 2, hintRect.width - 12, 18), ToolHint(), overlayStyle);
            }
            Rect stateRect = new Rect(canvasRect.x + 8, canvasRect.yMax - 29, Mathf.Min(620, canvasRect.width - 16), 21);
            if (stateRect.width > 60)
            {
                EditorGUI.DrawRect(stateRect, new Color(0, 0, 0, 0.62f));
                GUI.Label(new Rect(stateRect.x + 6, stateRect.y + 2, stateRect.width - 12, 18), statusMessage, overlaySmallStyle);
            }
            if (!map.HasElevation(activeElevation))
            {
                GUI.Label(new Rect(canvasRect.x + 12, canvasRect.y + 36, canvasRect.width - 24, 22), "Elevation " + activeElevation + " is not present. Paint or place an object to create it.", EditorStyles.whiteBoldLabel);
            }
            if (e.type == EventType.Repaint)
            {
                EditorGUIUtility.AddCursorRect(canvasRect, panning ? MouseCursor.MoveArrow : (tool == ToolMode.Select ? MouseCursor.Arrow : MouseCursor.ArrowPlus));
            }
            GUILayout.EndVertical();
        }

        private Rect GetCanvasRectForZoom()
        {
            if (lastCanvasRect.width < 50f || lastCanvasRect.height < 50f)
                return new Rect(392f, 120f, Mathf.Max(100f, position.width - 392f), Mathf.Max(100f, position.height - 140f));
            return lastCanvasRect;
        }

        private void HandleCanvasClick(Rect canvasRect, Vector2 mouse)
        {
            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                if (canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy))
                {
                    lastPaintedSquare = sy * MapConstants.SquareWidth + sx;
                    PaintAt(sx, sy);
                    painting = true;
                }
                return;
            }
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out int hx, out int hy)) return;
            hoverTile = tile;
            switch (tool)
            {
                case ToolMode.Object:
                    PlaceObjectAt(tile);
                    break;
                case ToolMode.Select:
                    {
                        MapObject hit = map.FindObjectByTile(activeElevation, tile);
                        selectedObject = hit;
                        scriptIndexInput = hit != null ? hit.ScriptIndex.ToString() : "-1";
                        canvasDirty = true;
                        Repaint();
                        if (hit != null) statusMessage = "Selected " + ObjectName(hit) + " (id " + hit.Id + ", tile " + hit.Tile + "). See the Objects tab.";
                        else statusMessage = "No object on hex " + tile + ".";
                        break;
                    }
                case ToolMode.Delete:
                    {
                        MapObject hit = map.FindObjectByTile(activeElevation, tile);
                        if (hit == null) { statusMessage = "No object on hex " + tile + " to delete."; break; }
                        map.RemoveObject(hit);
                        if (selectedObject == hit) selectedObject = null;
                        MarkDirty();
                        statusMessage = "Deleted " + ObjectName(hit) + " (id " + hit.Id + ") from hex " + tile + ".";
                        break;
                    }
                case ToolMode.Entrance:
                    {
                        if (!map.HasElevation(activeElevation)) { map.EnsureElevation(activeElevation); MapEdgeFile.EnsureBlocks(edges, map); }
                        map.EnteringTile = tile;
                        map.EnteringElevation = activeElevation;
                        MarkDirty();
                        statusMessage = "Entering point set to hex " + tile + " (" + hx + ", " + hy + "), elevation " + activeElevation + ".";
                        break;
                    }
            }
        }

        private void PaintAt(int sx, int sy)
        {
            if (map == null) return;
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            bool roof = tool == ToolMode.Roof;
            map.SetTileArtId(activeElevation, sy * MapConstants.SquareWidth + sx, roof, brushArtId, brushFlags, keepTileFlags);
            MarkDirty();
            statusMessage = "Painted " + (roof ? "roof" : "floor") + " tile " + brushArtId + " at square " + sx + ", " + sy + " (elevation " + activeElevation + ").";
        }

        /// <summary>Paints every square between the last square and the new square, so a fast drag leaves no gaps.</summary>
        private void PaintDragTo(int sx, int sy)
        {
            if (map == null) return;
            int target = sy * MapConstants.SquareWidth + sx;
            if (target == lastPaintedSquare) return;
            if (lastPaintedSquare < 0)
            {
                lastPaintedSquare = target;
                PaintAt(sx, sy);
                return;
            }
            int x = lastPaintedSquare % MapConstants.SquareWidth;
            int y = lastPaintedSquare / MapConstants.SquareWidth;
            int dx = Math.Abs(sx - x), stepX = x < sx ? 1 : -1;
            int dy = -Math.Abs(sy - y), stepY = y < sy ? 1 : -1;
            int err = dx + dy;
            int guard = 0;
            while ((x != sx || y != sy) && guard++ < 400)
            {
                int e2 = 2 * err;
                if (e2 >= dy && x != sx) { err += dy; x += stepX; }
                if (e2 <= dx && y != sy) { err += dx; y += stepY; }
                PaintAt(x, y);
            }
            lastPaintedSquare = target;
        }

        private void AddStorageContainer(ProtoInfo proto)
        {
            if (map == null || proto == null) return;
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            int tile = FindFreeTileNearEntrance();
            try
            {
                MapObject obj = MapObjectFactory.CreateFromProto(map, proto, tile, activeElevation, 0, true);
                obj.InventoryCapacity = Math.Max(obj.InventoryCapacity, 10);
                map.Objects[activeElevation].Add(obj);
                selectedObject = obj;
                scriptIndexInput = obj.ScriptIndex.ToString();
                tool = ToolMode.Select;
                MarkDirty();
                statusMessage = "Added storage container " + ObjectName(obj) + " (id " + obj.Id + ") at hex " + tile + ", elevation " + activeElevation + ". Select it on the map to add items.";
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not add storage container", ex.Message, "OK");
            }
        }

        private int FindFreeTileNearEntrance()
        {
            int hx = map.EnteringTile % MapConstants.HexWidth;
            int hy = map.EnteringTile / MapConstants.HexWidth;
            for (int radius = 0; radius <= 12; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
                        int x = hx + dx, y = hy + dy;
                        if (x < 0 || x >= MapConstants.HexWidth || y < 0 || y >= MapConstants.HexHeight) continue;
                        int tile = y * MapConstants.HexWidth + x;
                        if (map.FindObjectByTile(activeElevation, tile) == null) return tile;
                    }
                }
            }
            return map.EnteringTile;
        }

        private void PlaceObjectAt(int tile)
        {
            if (selectedProto == null)
            {
                tool = ToolMode.Select;
                statusMessage = "Pick an object in the Objects tab first.";
                tab = SideTab.Objects;
                return;
            }
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            try
            {
                MapObject obj = MapObjectFactory.CreateFromProto(map, selectedProto, tile, activeElevation, 0, true);
                map.Objects[activeElevation].Add(obj);
                selectedObject = obj;
                scriptIndexInput = obj.ScriptIndex.ToString();
                MarkDirty();
                statusMessage = "Placed " + ObjectName(obj) + " (id " + obj.Id + ") at hex " + tile + ", elevation " + activeElevation + ".";
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not place object", ex.Message, "OK");
            }
        }
    }
}
