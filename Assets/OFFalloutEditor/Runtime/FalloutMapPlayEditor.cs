using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Play mode map editor. It starts by itself when you press Play in any scene, so the editor works
    /// in the Game view without opening a Unity Editor window.
    /// </summary>
    public sealed class FalloutMapPlayEditor : MonoBehaviour
    {
        private enum ToolMode { Select, Floor, Roof, Object, Delete, Entrance }
        private enum SideTab { Map, Build, Objects, Variables, Check, Dialogue, Generate }
        private enum PickerMode { None, GameFolder, OpenMap, SaveMap, SaveDialogue }

        private const string PrefGameFolder = "OFFalloutEditor.Play.GameFolder";
        private const string PrefGame = "OFFalloutEditor.Play.Game";
        private const string PrefCompat = "OFFalloutEditor.Play.Compatibility";
        private const string PrefLastDir = "OFFalloutEditor.Play.LastDirectory";
        private const int StorageFilter = -2;

        private static readonly string[] ToolNames = { "Select", "Paint floor", "Paint roof", "Place object", "Delete object", "Set entrance" };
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
        private SideTab pendingTab = SideTab.Map;
        private bool hasPendingTab;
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
        private bool pendingShowGameMapPicker;
        private bool hasPendingShowGameMapPicker;
        private List<string> gameMapNames = new List<string>();

        private List<ValidationIssue> lastIssues = new List<ValidationIssue>();
        private string statusMessage = "Ready.";
        private Vector2 sideScroll;
        private Vector2 issuesScroll;
        private Vector2 paletteScroll;
        private Vector2 varsScroll;
        private bool showReserved;
        private Rect lastCanvasRect = new Rect(400f, 110f, 800f, 600f);

        private readonly MapGeneratorParameters genParams = new MapGeneratorParameters();
        private List<string> dialogueNames = new List<string>();
        private string dialogueSearch = "";
        private string dialogueStatus = "";
        private DialogueDocument dialogueDoc;
        private Vector2 dialogueListScroll;
        private Vector2 dialogueScroll;

        private GUIStyle boldStyle, miniStyle, wrapStyle, boxStyle, overlayStyle, overlaySmallStyle;
        private string openChoiceKey;
        private Vector2 choiceScroll;

        // Message box and confirm box state.
        private string modalTitle;
        private string modalMessage;
        private Action modalYes;
        private bool modalHasCancel;

        // Deferred modal state. Apply in Update so OnGUI stays stable.
        private string pendingModalTitle;
        private string pendingModalMessage;
        private Action pendingModalYes;
        private bool pendingModalHasCancel;
        private bool hasPendingModal;
        private bool pendingCloseModal;

        // File and folder picker state.
        private PickerMode pickerMode;
        private bool hasPendingPicker;
        private PickerMode pendingPickerMode;
        private string pendingPickerTitle;
        private string pendingPickerStartDir;
        private string pendingPickerStartFile;
        private Action<string> pendingPickerAccept;
        private bool pendingClosePicker;
        private string pickerTitle = "";
        private string pickerDir = "";
        private string pickerFile = "";
        private string pickerError = "";
        private Vector2 pickerScroll;
        private Action<string> pickerAccept;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>() != null) return;
            var go = new GameObject("Old Fallout Map Editor (Play Mode)");
            DontDestroyOnLoad(go);
            go.AddComponent<FalloutMapPlayEditor>();
        }

        private void Awake()
        {
            newMapGame = (FalloutGame)PlayerPrefs.GetInt(PrefGame, (int)FalloutGame.Fallout2);
            if (newMapGame != FalloutGame.Fallout1 && newMapGame != FalloutGame.Fallout2) newMapGame = FalloutGame.Fallout2;
            compat = (CompatibilityOptions)PlayerPrefs.GetInt(PrefCompat, (int)CompatibilityOptions.HiResPatch);
            compat &= (CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch);
            gameFolder = PlayerPrefs.GetString(PrefGameFolder, "");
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
                    if (File.Exists(Path.Combine(guess, "master.dat")))
                    {
                        gameFolder = guess;
                        break;
                    }
                }
            }
            CreateMap(newMapGame);
            if (!string.IsNullOrEmpty(gameFolder) && Directory.Exists(gameFolder)) TryLoadGameFolder(gameFolder, false);
            RecoverUnsavedMap();
        }

        private void Update()
        {
            CommitPendingEdit();
        }

        private static string RecoveryDir
        {
            get { return Path.Combine(Application.persistentDataPath, "Recovery"); }
        }

        /// <summary>Brings back the map that was not saved when the editor last closed.</summary>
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

        private void KeepUnsavedMap()
        {
            if (!dirty || map == null) return;
            CommitPendingEdit();
            string error;
            if (MapRecovery.Save(RecoveryDir, map, edges, currentPath, SubtypeResolver, out error)) dirty = false;
            else Debug.LogWarning("Old Fallout Map Editor: could not keep a copy of the unsaved map: " + error);
        }

        private void OnApplicationQuit()
        {
            KeepUnsavedMap();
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

        /// <summary>Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes, when no text field has focus.</summary>
        private void HandleUndoKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || !(e.control || e.command) || GUIUtility.keyboardControl != 0) return;
            if (e.keyCode == KeyCode.Z) { UndoEdit(e.shift); e.Use(); }
            else if (e.keyCode == KeyCode.Y) { UndoEdit(true); e.Use(); }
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
                hasPendingPicker = false;
            }
        }

        private void OnDestroy()
        {
            KeepUnsavedMap();
            canvas.Dispose();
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

        private void MarkDirty()
        {
            dirty = true;
            pendingCommit = true;
            canvasDirty = true;
        }

        private void RefreshCanvas()
        {
            canvasDirty = true;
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
                PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(sourcePath) ?? "");
            }
            pendingCommit = false;
            history.Reset(map);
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
                vfs = null;
                protos = db;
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
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, data);
                if ((compat & CompatibilityOptions.HiResPatch) != 0)
                {
                    string edgPath = MapEdgeFile.GetEdgePath(path);
                    File.WriteAllBytes(edgPath, MapEdgeFile.Write(edges, map));
                }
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

        private void EnsureStyles()
        {
            if (boldStyle != null) return;
            boldStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            miniStyle = new GUIStyle(GUI.skin.label) { fontSize = 10 };
            wrapStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(6, 6, 5, 5) };
            overlayStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
            overlayStyle.normal.textColor = new Color(0.96f, 0.96f, 0.96f);
            overlaySmallStyle = new GUIStyle(GUI.skin.label) { fontSize = 10 };
            overlaySmallStyle.normal.textColor = new Color(0.90f, 0.92f, 0.95f);
        }

        private void Bold(string text) { GUILayout.Label(text, boldStyle); }
        private void Mini(string text) { GUILayout.Label(text, miniStyle); }
        private void Wrap(string text) { GUILayout.Label(text, wrapStyle); }
        private void Box(string text)
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.Label(text, wrapStyle);
            GUILayout.EndVertical();
        }

        private static void DrawRect(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static string TextField(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(175));
            value = GUILayout.TextField(value ?? "", GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            return value;
        }

        private static int IntField(string label, int value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(175));
            string text = GUILayout.TextField(value.ToString(CultureInfo.InvariantCulture), GUILayout.Width(100));
            int parsed;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) value = parsed;
            GUILayout.EndHorizontal();
            return value;
        }

        private static int IntSlider(string label, int value, int min, int max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(175));
            value = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true)));
            GUILayout.Label(value.ToString(CultureInfo.InvariantCulture), GUILayout.Width(44));
            GUILayout.EndHorizontal();
            return value;
        }

        private int Choice(string key, string label, int index, string[] options)
        {
            if (options == null || options.Length == 0) return index;
            index = Mathf.Clamp(index, 0, options.Length - 1);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(175));
            if (GUILayout.Button(options[index], GUILayout.ExpandWidth(true)))
                openChoiceKey = openChoiceKey == key ? null : key;
            GUILayout.EndHorizontal();
            if (openChoiceKey == key)
            {
                GUILayout.BeginVertical(boxStyle);
                choiceScroll = GUILayout.BeginScrollView(choiceScroll, GUILayout.Height(Mathf.Min(220f, options.Length * 22f + 6f)));
                int clicked = -1;
                for (int i = 0; i < options.Length; i++)
                {
                    if (GUILayout.Button((i == index ? "> " : "") + options[i])) clicked = i;
                }
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
                if (clicked >= 0)
                {
                    index = clicked;
                    openChoiceKey = null;
                }
            }
            return index;
        }

        private int EnumChoice<T>(string key, string label, int current)
        {
            return Choice(key, label, current, Enum.GetNames(typeof(T)));
        }

        // ---------- File and folder picker ----------

        private void StartPicker(PickerMode mode, string title, string startDir, string startFile, Action<string> accept)
        {
            pendingPickerMode = mode;
            pendingPickerTitle = title;
            pendingPickerStartDir = startDir;
            pendingPickerStartFile = startFile;
            pendingPickerAccept = accept;
            hasPendingPicker = true;
        }

        private void StartSavePicker(PickerMode mode, string title, string startDir, string startFile, Action<string> accept)
        {
            StartPicker(mode, title, startDir, startFile, accept);
        }

        private void RefreshPickerList()
        {
            if (!Directory.Exists(pickerDir))
            {
                string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
                pickerDir = !string.IsNullOrEmpty(parent) && Directory.Exists(parent) ? parent : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
        }

        private void DrawPickerModal()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.75f));
            float w = Mathf.Max(1f, Mathf.Min(720f, Screen.width - 40f));
            float h = Mathf.Max(1f, Mathf.Min(560f, Screen.height - 40f));
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUILayout.BeginArea(r, boxStyle);
            Bold(pickerTitle);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Up", GUILayout.Width(46)))
            {
                string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) { pickerDir = parent; pickerError = ""; }
            }
            pickerDir = GUILayout.TextField(pickerDir, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Go", GUILayout.Width(46)))
            {
                if (Directory.Exists(pickerDir)) pickerError = "";
                else pickerError = "Folder not found: " + pickerDir;
            }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(pickerError)) Wrap(pickerError);
            GUILayout.Space(4);
            if (pickerMode == PickerMode.SaveMap || pickerMode == PickerMode.SaveDialogue)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("File name", GUILayout.Width(80));
                pickerFile = GUILayout.TextField(pickerFile, GUILayout.ExpandWidth(true));
                GUILayout.EndHorizontal();
            }
            pickerScroll = GUILayout.BeginScrollView(pickerScroll, GUILayout.ExpandHeight(true));
            if (Directory.Exists(pickerDir))
            {
                string[] dirs = null, files = null;
                try
                {
                    dirs = Directory.GetDirectories(pickerDir);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    files = Directory.GetFiles(pickerDir);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                }
                catch (Exception ex) { pickerError = ex.Message; }
                int shown = 0;
                if (dirs != null)
                {
                    foreach (string d in dirs)
                    {
                        if (shown++ >= 150) break;
                        if (GUILayout.Button("[Folder] " + Path.GetFileName(d)))
                        {
                            pickerDir = d;
                            pickerError = "";
                            pickerScroll = Vector2.zero;
                            GUILayout.EndScrollView();
                            GUILayout.EndArea();
                            return;
                        }
                    }
                }
                if (files != null && pickerMode != PickerMode.GameFolder)
                {
                    foreach (string f in files)
                    {
                        string ext = Path.GetExtension(f).ToUpperInvariant();
                        bool show = pickerMode == PickerMode.OpenMap ? (ext == ".MAP" || ext == ".SAV") : pickerMode == PickerMode.SaveDialogue ? (ext == ".MSG") : (ext == ".MAP" || ext == ".EDG" || pickerFile.Length == 0);
                        if (!show) continue;
                        if (shown++ >= 250) break;
                        if (GUILayout.Button(Path.GetFileName(f)))
                        {
                            pickerFile = Path.GetFileName(f);
                            if (pickerMode == PickerMode.OpenMap)
                            {
                                PickerMode mode = pickerMode;
                                Action<string> accept = pickerAccept;
                                GUILayout.EndScrollView();
                                GUILayout.EndArea();
                                pendingClosePicker = true;
                                if (accept != null) accept(f);
                                return;
                            }
                        }
                    }
                }
                if (shown == 0) Mini("No folders or matching files here.");
            }
            GUILayout.EndScrollView();
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel", GUILayout.Width(90))) { pendingClosePicker = true; pickerAccept = null; GUILayout.EndHorizontal(); GUILayout.EndArea(); return; }
            GUILayout.FlexibleSpace();
            if (pickerMode == PickerMode.GameFolder)
            {
                if (GUILayout.Button("Use this folder", GUILayout.Width(150)))
                {
                    if (!Directory.Exists(pickerDir)) { pickerError = "Folder not found."; }
                    else
                    {
                        Action<string> accept = pickerAccept;
                        string dir = pickerDir;
                        GUILayout.EndHorizontal();
                        GUILayout.EndArea();
                        pendingClosePicker = true;
                        if (accept != null) accept(dir);
                        return;
                    }
                }
            }
            else
            {
                if (GUILayout.Button(pickerMode == PickerMode.OpenMap ? "Open" : "Save", GUILayout.Width(110)))
                {
                    if (string.IsNullOrEmpty(pickerFile)) pickerError = "Type a file name or click a file in the list.";
                    else
                    {
                        string path = Path.Combine(pickerDir, pickerFile);
                        Action<string> accept = pickerAccept;
                        GUILayout.EndHorizontal();
                        GUILayout.EndArea();
                        pendingClosePicker = true;
                        if (accept != null) accept(path);
                        return;
                    }
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawMessageModal()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.75f));
            float w = Mathf.Max(1f, Mathf.Min(620f, Screen.width - 40f));
            float h = Mathf.Max(1f, Mathf.Min(380f, Screen.height - 40f));
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUILayout.BeginArea(r, boxStyle);
            Bold(modalTitle ?? "");
            GUILayout.Space(8);
            sideScroll = GUILayout.BeginScrollView(sideScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(modalMessage ?? "", wrapStyle);
            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (modalHasCancel && GUILayout.Button("Cancel", GUILayout.Width(100)))
            {
                pendingCloseModal = true;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            if (GUILayout.Button("OK", GUILayout.Width(100)))
            {
                Action yes = modalYes;
                pendingCloseModal = true;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                if (yes != null) yes();
                return;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ---------- Main OnGUI ----------

        private void OnGUI()
        {
            if (Event.current.type == EventType.Layout) ApplyPendingState();
            EnsureStyles();
            if (modalTitle != null) { DrawMessageModal(); return; }
            if (pickerMode != PickerMode.None) { DrawPickerModal(); return; }
            HandleUndoKeys();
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

        private void DrawMapTab()
        {
            Bold("Map header");
            string newName = TextField("Map name (8.3)", map.Name);
            if (newName != map.Name) { map.Name = newName; MarkDirty(); }
            string nameError;
            if (!MapNaming.IsValidMapName(map.Name, out nameError)) Box(nameError);
            else Mini("Header file name: " + MapNaming.Normalize(map.Name));

            int mapGameIndex = map.Game == FalloutGame.Fallout2 ? 1 : 0;
            int newGameIndex = EnumChoice<FalloutGame>("mapgame", "Game format", mapGameIndex);
            if (newGameIndex != mapGameIndex)
            {
                FalloutGame newGame = newGameIndex == 0 ? FalloutGame.Fallout1 : FalloutGame.Fallout2;
                if (!dirty) ChangeMapVersion(newGame);
                else ShowConfirm("Change map format?", "Change between Fallout 1 (version 19) and Fallout 2 (version 20)? Object data for ladders is converted. Check the map afterwards.", () => ChangeMapVersion(newGame));
            }
            Box(map.Version == 19 ? "Fallout 1 format: version 19." : "Fallout 2 format: version 20. Use this format with Sfall and the Hi-Res Patch.");

            int entering = IntField("Entering tile", map.EnteringTile);
            if (entering != map.EnteringTile) { map.EnteringTile = entering; MarkDirty(); }
            int enteringElev = Choice("entelev", "Entering elevation", Mathf.Clamp(map.EnteringElevation, 0, 2), MapConstants.ElevationNames);
            if (enteringElev != map.EnteringElevation) { map.EnteringElevation = enteringElev; MarkDirty(); }
            int enteringRot = Choice("entrot", "Entering rotation", Mathf.Clamp(map.EnteringRotation, 0, 5), MapConstants.RotationNames);
            if (enteringRot != map.EnteringRotation) { map.EnteringRotation = enteringRot; MarkDirty(); }
            Mini("Entering tile XY: " + (map.EnteringTile % MapConstants.HexWidth) + ", " + (map.EnteringTile / MapConstants.HexWidth) + "  (tile = y * 200 + x)");

            int scriptIndex = IntField("Map script index", map.ScriptIndex);
            if (scriptIndex != map.ScriptIndex) { map.ScriptIndex = scriptIndex; MarkDirty(); }
            if (protos != null && map.ScriptIndex > 0 && protos.ScriptName(map.ScriptIndex - 1) != null)
                Mini("Map script: " + protos.ScriptName(map.ScriptIndex - 1) + ".int");
            int mapIndex = IntField("Map index (maps.txt)", map.MapIndex);
            if (mapIndex != map.MapIndex) { map.MapIndex = mapIndex; MarkDirty(); }
            int darkness = IntField("Darkness", map.Darkness);
            if (darkness != map.Darkness) { map.Darkness = darkness; MarkDirty(); }

            int absent = map.Flags & MapConstants.ElevationAbsentMask;
            if (GUILayout.Button("Fit map to view")) canvas.RequestFit();
            Mini("Header flags: 0x" + ((uint)(map.Flags & ~MapConstants.FlagSaved)).ToString("X2") + " (absent elevations: " + absent + "). Saved bit is cleared on save.");

            GUILayout.Space(6);
            Bold("Elevations");
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                bool present = map.HasElevation(e);
                bool newPresent = GUILayout.Toggle(present, "Elevation " + e + " present");
                if (newPresent == present) continue;
                int elev = e;
                if (newPresent)
                {
                    map.EnsureElevation(elev);
                    MapEdgeFile.EnsureBlocks(edges, map);
                    statusMessage = "Elevation " + elev + " added with 10000 empty tiles.";
                    MarkDirty();
                }
                else if (map.Objects[elev].Count == 0)
                {
                    RemoveElevation(elev);
                }
                else
                {
                    ShowConfirm("Remove elevation?", "Elevation " + elev + " has " + map.Objects[elev].Count + " object(s). Removing the elevation also removes those objects from the map.", () => RemoveElevation(elev));
                }
            }
            Box("Each present elevation stores 10000 floor/roof squares (100 x 100) and up to 40000 object hexes.");

            GUILayout.Space(6);
            Bold("View");
            bool newHex = GUILayout.Toggle(canvas.ShowHex, " Show hex dots at close zoom");
            if (newHex != canvas.ShowHex) { canvas.ShowHex = newHex; canvasDirty = true; }
            bool newGrid = GUILayout.Toggle(canvas.ShowGrid, " Show tile grid");
            if (newGrid != canvas.ShowGrid) { canvas.ShowGrid = newGrid; canvasDirty = true; }

            if ((compat & CompatibilityOptions.HiResPatch) != 0)
            {
                GUILayout.Space(6);
                Bold("Hi-Res Patch map edges (.edg)");
                Box("The high resolution patch uses these four hex positions per elevation for scrolling and edge clipping. Saving writes them to a .edg file next to the map.");
                MapEdgeFile.EnsureBlocks(edges, map);
                foreach (EdgeBlock b in edges)
                {
                    Bold("Elevation " + b.Elevation);
                    int left = IntField("West (left)", b.Left);
                    int top = IntField("North (top)", b.Top);
                    int right = IntField("East (right)", b.Right);
                    int bottom = IntField("South (bottom)", b.Bottom);
                    if (left != b.Left || top != b.Top || right != b.Right || bottom != b.Bottom) { b.Left = left; b.Top = top; b.Right = right; b.Bottom = bottom; MarkDirty(); }
                }
                if (GUILayout.Button("Reset edges to full map")) { edges = MapEdgeFile.CreateDefault(map); MarkDirty(); }
            }
            else if ((compat & CompatibilityOptions.Sfall) != 0)
            {
                GUILayout.Space(6);
                Box("Sfall mode: Sfall reads the standard MAP format and needs no extra map flags. This profile adds Sfall checks and a reminder in the Check tab.");
            }
        }

        private void RemoveElevation(int e)
        {
            map.RemoveElevation(e);
            MapEdgeFile.EnsureBlocks(edges, map);
            if (activeElevation == e) activeElevation = map.PresentElevations().FirstOrDefault();
            if (map.EnteringElevation == e && map.PresentElevations().Length > 0) map.EnteringElevation = map.PresentElevations()[0];
            MarkDirty();
        }

        // ---------- Build tab ----------

        private void DrawBuildTab()
        {
            if (map == null) return;
            Bold("Build tools");
            int newElev = Choice("activeelev", "Active elevation", activeElevation, MapConstants.ElevationNames);
            if (newElev != activeElevation) { activeElevation = newElev; selectedObject = selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null; RefreshCanvas(); }
            if (!map.HasElevation(activeElevation))
                Box("Elevation " + activeElevation + " is not present. Paint or place an object to add it, or enable it in the Map tab.");

            int toolIndex = GUILayout.SelectionGrid((int)tool, ToolNames, 2);
            if (toolIndex != (int)tool) { tool = (ToolMode)toolIndex; canvasDirty = true; }
            Wrap(ToolHint());

            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                GUILayout.Space(6);
                Bold((tool == ToolMode.Floor ? "Floor" : "Roof") + " brush");
                brushArtId = Mathf.Clamp(IntField("Tile art ID (0-4095)", brushArtId), 0, 4095);
                brushFlags = Mathf.Clamp(IntField("Tile flags (0-15)", brushFlags), 0, 15);
                keepTileFlags = GUILayout.Toggle(keepTileFlags, "Keep existing flags");
                string tileName = protos == null ? null : protos.TileName(brushArtId);
                Mini("tiles.lst: " + (tileName ?? "unknown (load game folder for names)") + ". ID 1 means no tile.");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ID - 1")) brushArtId = Mathf.Max(0, brushArtId - 1);
                if (GUILayout.Button("ID + 1")) brushArtId = Mathf.Min(4095, brushArtId + 1);
                if (GUILayout.Button("No tile (1)")) brushArtId = MapConstants.NoTile;
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fill floor")) ShowConfirm("Fill floor?", "Set every floor square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", () => FillLayer(false));
                if (GUILayout.Button("Fill roof")) ShowConfirm("Fill roof?", "Set every roof square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", () => FillLayer(true));
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Clear tiles") && map.HasElevation(activeElevation)) ShowConfirm("Clear tiles?", "Reset all floor and roof squares on elevation " + activeElevation + " to empty?", ClearTilesNow);
                if (GUILayout.Button("Clear objects")) ShowConfirm("Clear objects?", "Delete all " + map.Objects[activeElevation].Count + " object(s) on elevation " + activeElevation + "?", ClearObjectsNow);
                GUILayout.EndHorizontal();
            }
            else if (tool == ToolMode.Object)
            {
                GUILayout.Space(6);
                Bold("Object placement");
                if (selectedProto == null) Box("Pick an object in the Objects tab, then click the map.");
                else Box("Placing: " + selectedProto.DisplayLabel + "\nClick the map to place it on elevation " + activeElevation + ".");
            }
            else if (tool == ToolMode.Entrance)
            {
                GUILayout.Space(6);
                Box("Click a hex to set the entering tile and elevation. The green marker shows the current start point.");
            }

            GUILayout.Space(6);
            Bold("Tile palette");
            if (protos == null || protos.TileNames.Length == 0)
            {
                Box("Load the Fallout game folder to see tile names from art/tiles/tiles.lst.");
            }
            else
            {
                tileSearch = TextField("Find tile", tileSearch);
                string search = (tileSearch ?? "").Trim().ToLowerInvariant();
                var matches = new List<int>();
                for (int i = 0; i < protos.TileNames.Length && matches.Count < 150; i++)
                {
                    string name = protos.TileNames[i] ?? "";
                    if (search.Length == 0 || name.ToLowerInvariant().Contains(search)) matches.Add(i);
                }
                Mini(matches.Count + " shown. Click a name to make it the floor brush.");
                tilePaletteScroll = GUILayout.BeginScrollView(tilePaletteScroll, GUILayout.Height(170));
                int clickedTile = -1;
                foreach (int id in matches)
                {
                    if (GUILayout.Button(id + "  " + protos.TileNames[id])) clickedTile = id;
                }
                GUILayout.EndScrollView();
                if (clickedTile >= 0) { brushArtId = clickedTile; tool = ToolMode.Floor; }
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
            if (!map.HasElevation(activeElevation)) map.EnsureElevation(activeElevation);
            for (int i = 0; i < MapConstants.SquareCount; i++)
                map.SetTileArtId(activeElevation, i, roof, brushArtId, brushFlags, keepTileFlags);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirty();
            statusMessage = (roof ? "Roof" : "Floor") + " filled on elevation " + activeElevation + " with tile " + brushArtId + ".";
        }

        private void ClearTilesNow()
        {
            if (!map.HasElevation(activeElevation)) return;
            map.Tiles[activeElevation] = FalloutMap.CreateEmptyTileBlock();
            MarkDirty();
            statusMessage = "Tiles cleared on elevation " + activeElevation + ".";
        }

        private void ClearObjectsNow()
        {
            foreach (var obj in map.Objects[activeElevation].ToList()) map.RemoveObject(obj);
            selectedObject = null;
            MarkDirty();
            statusMessage = "Objects deleted on elevation " + activeElevation + ".";
        }

        // ---------- Objects tab ----------

        private void DrawSelectedObjectInspector()
        {
            if (selectedObject == null)
            {
                Box("No object selected. Use the Select tool and click a marker, or pick one from the object list.");
                return;
            }
            if (!map.AllTopLevelObjects().Contains(selectedObject)) { selectedObject = null; return; }

            Bold("Selected: " + ObjectName(selectedObject));
            Mini("Object ID / PID: " + selectedObject.Id + " / 0x" + ((uint)selectedObject.Pid).ToString("X8"));
            int newTile = IntField("Tile", selectedObject.Tile);
            if (newTile != selectedObject.Tile) { selectedObject.Tile = Mathf.Clamp(newTile, 0, MapConstants.HexCount - 1); MarkDirty(); }
            int newRotation = Choice("objrot", "Rotation", Mathf.Clamp(selectedObject.Rotation, 0, 5), MapConstants.RotationNames);
            if (newRotation != selectedObject.Rotation) { selectedObject.Rotation = newRotation; MarkDirty(); }
            int newFrame = IntField("Frame", selectedObject.Frame);
            if (newFrame != selectedObject.Frame) { selectedObject.Frame = newFrame; MarkDirty(); }

            string flagsHex = TextField("Flags (hex)", "0x" + ((uint)selectedObject.Flags).ToString("X8"));
            uint parsed;
            if (TryParseHex(flagsHex, out parsed) && unchecked((int)parsed) != selectedObject.Flags)
            {
                selectedObject.Flags = unchecked((int)parsed);
                MarkDirty();
            }
            string fidHex = TextField("Art FID (hex)", "0x" + ((uint)selectedObject.Fid).ToString("X8"));
            if (TryParseHex(fidHex, out parsed) && unchecked((int)parsed) != selectedObject.Fid)
            {
                selectedObject.Fid = unchecked((int)parsed);
                MarkDirty();
            }
            int newLightDist = IntField("Light distance", selectedObject.LightDistance);
            if (newLightDist != selectedObject.LightDistance) { selectedObject.LightDistance = Mathf.Clamp(newLightDist, 0, 8); MarkDirty(); }
            int newLightInt = IntField("Light intensity", selectedObject.LightIntensity);
            if (newLightInt != selectedObject.LightIntensity) { selectedObject.LightIntensity = newLightInt; MarkDirty(); }

            GUILayout.Space(6);
            Bold("Type data");
            if (selectedObject.Data != null)
            {
                int? subtype = protos == null ? (int?)null : protos.SubtypeOf(selectedObject.Pid);
                string[] labels = ObjectLayouts.Labels(selectedObject.Pid, subtype, map.Version);
                for (int i = 0; i < labels.Length; i++)
                {
                    int value = i < selectedObject.Data.Length ? selectedObject.Data[i] : 0;
                    int newValue = IntField(labels[i], value);
                    if (newValue == value) continue;
                    if (i < selectedObject.Data.Length) { selectedObject.Data[i] = newValue; MarkDirty(); }
                }
                if (labels.Length == 0) Mini("No type data words.");
            }

            GUILayout.Space(6);
            Bold("Script");
            scriptIndexInput = TextField("scripts.lst line (-1 = none)", scriptIndexInput);
            if (selectedObject.ScriptIndex >= 0 && protos != null)
            {
                string sn = protos.ScriptName(selectedObject.ScriptIndex);
                if (sn != null) Mini("Script: " + sn + ".int");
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
            Mini("Script SID: " + (selectedObject.Sid == -1 ? "none" : "0x" + ((uint)selectedObject.Sid).ToString("X8")));

            GUILayout.Space(6);
            bool holder = InventorySorter.CanHold(selectedObject, protos);
            bool isStorage = InventorySorter.IsStorage(selectedObject, protos);
            Bold((isStorage ? "Storage inventory" : "Inventory") + " (" + selectedObject.Inventory.Count + ") on object " + selectedObject.Id);
            List<MapObject> storageTargets = map.AllTopLevelObjects()
                .Where(o => o != selectedObject && InventorySorter.IsStorage(o, protos))
                .OrderBy(o => o.Id).ToList();
            if (transferTarget == null || !storageTargets.Contains(transferTarget)) transferTarget = storageTargets.Count > 0 ? storageTargets[0] : null;
            int removeIndex = -1;
            for (int i = 0; i < selectedObject.Inventory.Count; i++)
            {
                var entry = selectedObject.Inventory[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(entry.Quantity + " x " + ObjectName(entry.Item), miniStyle);
                GUILayout.FlexibleSpace();
                bool moved = false;
                if (transferTarget != null && holder)
                {
                    if (GUILayout.Button("Move", GUILayout.Width(48)))
                    {
                        moved = InventorySorter.MoveItem(map, protos, selectedObject, transferTarget, i, entry.Quantity);
                        if (moved) statusMessage = "Moved " + entry.Quantity + " x " + ObjectName(entry.Item) + " to " + ObjectName(transferTarget) + " (id " + transferTarget.Id + ").";
                    }
                }
                if (GUILayout.Button("Remove", GUILayout.Width(60))) removeIndex = i;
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
                if (GUILayout.Button("Sort inventory"))
                {
                    int merged = InventorySorter.Sort(selectedObject, protos);
                    MarkDirty();
                    statusMessage = "Sorted " + selectedObject.Inventory.Count + " stack(s) on object " + selectedObject.Id + (merged > 0 ? ", merged " + merged + " stack(s)." : ".");
                }
                if (isStorage && GUILayout.Button("Collect loose items"))
                {
                    int collected = InventorySorter.CollectLooseItems(map, protos, selectedObject);
                    MarkDirty();
                    statusMessage = collected == 0 ? "No loose items on elevation " + selectedObject.Elevation + " to collect." : "Collected " + collected + " loose item(s) into storage object " + selectedObject.Id + " and sorted the inventory.";
                }
                GUILayout.EndHorizontal();
            }
            if (isStorage) Wrap("Storage container: it holds items in its inventory. Loose items on the same elevation can be collected here.");
            if (holder && selectedObject.Inventory.Count > 0)
            {
                if (storageTargets.Count == 0)
                {
                    Wrap("Add a storage container to move items between objects.");
                }
                else
                {
                    string[] targetNames = storageTargets.Select(o => ObjectName(o) + " (id " + o.Id + ", elev " + o.Elevation + ", " + o.Inventory.Count + " item(s))").ToArray();
                    int targetIndex = Mathf.Max(0, storageTargets.IndexOf(transferTarget));
                    int newIndex = Choice("storagetarget", "Storage target", targetIndex, targetNames);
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
                inventoryQuantity = Mathf.Max(1, IntField("Quantity", inventoryQuantity));
                bool isCritter = selectedObject.ObjectType == ObjectType.Critter;
                if (isCritter) inventoryEquip = Choice("equip", "Equip", Mathf.Clamp(inventoryEquip, 0, 3), EquipNames);
                if (GUILayout.Button("Add " + selectedProto.Name + " to inventory"))
                {
                    MapObjectFactory.AddInventoryItem(map, selectedObject, selectedProto, inventoryQuantity, isCritter ? inventoryEquip : 0);
                    MarkDirty();
                    statusMessage = "Added " + inventoryQuantity + " x " + selectedProto.Name + " to object " + selectedObject.Id + ".";
                }
            }
            else if (holder)
            {
                Wrap("Pick an item in the palette below to add it to this object.");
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
            GUILayout.Space(6);
            Bold("Object palette");
            if (protos == null)
            {
                Box("Load the Fallout game folder to list real prototypes and their names.");
                return;
            }
            GUILayout.Space(4);
            Bold("Storage container asset");
            Box("A storage container is a Fallout container prototype (Item, subtype Container). It holds items in its inventory. Add one here, or use Pick for placing and click the map.");
            List<ProtoInfo> containerProtos = InventorySorter.ContainerProtos(protos);
            if (containerProtos.Count == 0)
            {
                Box("No container prototype was found in the game data.");
            }
            else
            {
                if (storageProtoIndex < 0 || storageProtoIndex >= containerProtos.Count) storageProtoIndex = Mathf.Max(0, containerProtos.IndexOf(InventorySorter.PickDefaultContainer(protos)));
                string[] containerLabels = containerProtos.Select(c => c.DisplayLabel).ToArray();
                storageProtoIndex = Choice("storageproto", "Storage prototype", storageProtoIndex, containerLabels);
                ProtoInfo chosenContainer = containerProtos[Mathf.Clamp(storageProtoIndex, 0, containerProtos.Count - 1)];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Add storage container to map")) AddStorageContainer(chosenContainer);
                if (GUILayout.Button("Pick for placing", GUILayout.Width(120))) { selectedProto = chosenContainer; tool = ToolMode.Object; }
                GUILayout.EndHorizontal();
                var storages = map.Objects[activeElevation].Where(o => InventorySorter.IsStorage(o, protos)).ToList();
                if (storages.Count > 0)
                {
                    Mini("Storage containers on elevation " + activeElevation + ":");
                    storageScroll = GUILayout.BeginScrollView(storageScroll, GUILayout.Height(Mathf.Min(96f, storages.Count * 22f + 4f)));
                    MapObject pick = null;
                    foreach (var s in storages)
                    {
                        if (GUILayout.Button(ObjectName(s) + " (id " + s.Id + ", " + s.Inventory.Count + " item(s))")) pick = s;
                    }
                    GUILayout.EndScrollView();
                    if (pick != null)
                    {
                        selectedObject = pick;
                        scriptIndexInput = pick.ScriptIndex.ToString();
                        tool = ToolMode.Select;
                        canvasDirty = true;
                    }
                }
            }
            GUILayout.Space(6);
            protoSearch = TextField("Search", protoSearch);
            protoTypeFilter = Choice("protofilter", "Type", protoTypeFilter, ProtoFilterNames);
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
            Wrap(matches.Count + " match(es)" + (matches.Count > 150 ? ", showing first 150. Type more to narrow the list." : ". Click one, then click the map."));
            paletteScroll = GUILayout.BeginScrollView(paletteScroll, GUILayout.Height(260));
            ProtoInfo clickedProto = null;
            for (int i = 0; i < matches.Count && i < 150; i++)
            {
                var info = matches[i];
                bool isSelected = selectedProto != null && selectedProto.Pid == info.Pid;
                bool newSelected = GUILayout.Toggle(isSelected, info.DisplayLabel);
                if (newSelected && !isSelected) clickedProto = info;
            }
            GUILayout.EndScrollView();
            if (clickedProto != null)
            {
                selectedProto = clickedProto;
                tool = ToolMode.Object;
            }
            if (selectedProto != null)
            {
                Box("Selected for placement: " + selectedProto.DisplayLabel + "\nFID 0x" + ((uint)selectedProto.Fid).ToString("X8") + ", size " + ProtosSizeText(selectedProto));
                Mini("Placement tool: " + (tool == ToolMode.Object ? "Place object" : ToolNames[(int)tool]));
                if (GUILayout.Button("Use Place object tool")) tool = ToolMode.Object;
            }
        }

        private string ProtosSizeText(ProtoInfo info)
        {
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 0) return PidUtil.ItemSubtypeName(info.Subtype.Value);
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 2) return PidUtil.ScenerySubtypeName(info.Subtype.Value);
            return info.TypeName;
        }

        // ---------- Variables tab ----------

        private void DrawVariablesTab()
        {
            Bold("Global map variables");
            Box("These are the map_var values in the MAP header. Fallout 2 also loads initial values from the matching .GAM file when it loads a clean map.");
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.GlobalVars.Count * 22f + 8f, 28f, 190f)));
            for (int i = 0; i < map.GlobalVars.Count; i++)
            {
                int v = IntField("Global var " + i, map.GlobalVars[i]);
                if (v != map.GlobalVars[i]) { map.GlobalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add global var")) { map.GlobalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button("Remove last") && map.GlobalVars.Count > 0) { map.GlobalVars.RemoveAt(map.GlobalVars.Count - 1); MarkDirty(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            Bold("Local map variables");
            Box("Local variables back script local vars. Clean maps usually store zero-filled arrays. The engine clears script local var counts when the saved-map flag is clear.");
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.LocalVars.Count * 22f + 8f, 28f, 190f)));
            for (int i = 0; i < map.LocalVars.Count; i++)
            {
                int v = IntField("Local var " + i, map.LocalVars[i]);
                if (v != map.LocalVars[i]) { map.LocalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add local var")) { map.LocalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button("Remove last") && map.LocalVars.Count > 0) { map.LocalVars.RemoveAt(map.LocalVars.Count - 1); MarkDirty(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            if (GUILayout.Button((showReserved ? "v " : "> ") + "Reserved header words (44)")) showReserved = !showReserved;
            if (showReserved)
            {
                for (int i = 0; i < 44; i++)
                {
                    int v = IntField("Reserved " + i, map.Reserved[i]);
                    if (v != map.Reserved[i]) { map.Reserved[i] = v; MarkDirty(); }
                }
            }

            GUILayout.Space(6);
            Bold("Script lists");
            for (int i = 0; i < 5; i++)
                Mini(((ScriptType)i) + ": " + map.Scripts[i].Count + " record(s)");
            Wrap("Script lists are preserved from loaded maps. New object scripts are added when you place a prototype or set one by hand.");
        }

        // ---------- Check tab ----------

        private void DrawCheckTab()
        {
            RefreshValidation();
            Bold("Check and export");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate now")) RefreshValidation();
            if (GUILayout.Button("Fit map")) canvas.RequestFit();
            if (GUILayout.Button("User manual")) OpenUserManual();
            GUILayout.EndHorizontal();
            if (GameTestRunner.HasSavedConfig(gameFolder) && GUILayout.Button("Restore game files (undo Test in Game)"))
                RestoreGameConfig();

            string mapOut = !string.IsNullOrEmpty(currentPath) ? currentPath : MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map";
            Box("Output files:\n- " + Path.GetFileName(mapOut) + " (MAP, " + map.Version + ")\n" + ((compat & CompatibilityOptions.HiResPatch) != 0 ? "- " + MapNaming.BaseName(MapNaming.Normalize(Path.GetFileName(mapOut))).ToLowerInvariant() + ".edg (Hi-Res Patch edges)\n" : "") + ((compat & CompatibilityOptions.Sfall) != 0 ? "- No extra file for Sfall; the standard MAP works.\n" : "") + "Copy these files into the game's data\\maps folder.");

            Box("To travel there from the world map, the map index must exist in data\\maps.txt (Fallout 2) or map.msg (Fallout 1). Prototypes, art and scripts must also exist in the game data. The editor does not install the map into your game automatically.");

            int errors = lastIssues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = lastIssues.Count(i => i.Severity == IssueSeverity.Warning);
            Bold(errors + " error(s), " + warnings + " warning(s)");
            if (errors > 0) Box("Saving is blocked until all errors are fixed.");

            issuesScroll = GUILayout.BeginScrollView(issuesScroll, GUILayout.ExpandHeight(true));
            foreach (var issue in lastIssues) Box("[" + issue.Category + "] " + issue.Message);
            GUILayout.EndScrollView();
        }

        private void RestoreGameConfig()
        {
            string folder = PlayerPrefs.GetString(PrefGameFolder, gameFolder);
            if (string.IsNullOrEmpty(folder) || !GameTestRunner.HasSavedConfig(folder))
            {
                ShowMessage("Nothing to restore", "Test in Game has not changed this game folder. Test a map in the game first.");
                return;
            }
            string message;
            GameTestRunner.RestoreConfig(folder, out message);
            ShowMessage("Game config", message);
        }

        private void OpenUserManual()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string path = Path.Combine(projectRoot ?? "", "USER_MANUAL.md");
            if (!File.Exists(path))
            {
                ShowMessage("User manual not found", "USER_MANUAL.md was not found in the project folder:\n" + path);
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowMessage("User manual", "Open this file by hand:\n" + path + "\n\n" + ex.Message);
            }
        }

        // ---------- Dialogue tab ----------

        private void DrawDialogueTab()
        {
            Bold("Dialogue files (.MSG)");
            if (gameFs == null)
            {
                Box("Load the game folder to list dialogue files from the game data. You can still make a new dialogue below.");
            }
            else
            {
                dialogueSearch = TextField("Find dialogue", dialogueSearch);
                string filter = (dialogueSearch ?? "").Trim().ToUpperInvariant();
                var filtered = dialogueNames.Where(n => filter.Length == 0 || n.Contains(filter)).ToList();
                Mini(filtered.Count + " dialogue file(s). Click one to open it.");
                dialogueListScroll = GUILayout.BeginScrollView(dialogueListScroll, GUILayout.Height(130));
                string open = null;
                int shown = 0;
                foreach (string name in filtered)
                {
                    if (shown++ >= 150) break;
                    if (GUILayout.Button(name)) { open = name; break; }
                }
                GUILayout.EndScrollView();
                if (open != null) OpenDialogue(open);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New dialogue")) NewDialogue();
            if (dialogueDoc != null && GUILayout.Button("Reload") && gameFs != null) OpenDialogue(dialogueDoc.Name);
            GUILayout.EndHorizontal();
            if (dialogueDoc == null)
            {
                Box("Open a dialogue file, or click New dialogue. A dialogue file holds numbered lines of text. Scripts show these lines by message ID.");
                return;
            }

            GUILayout.Space(6);
            Bold("Editing: " + dialogueDoc.Name);
            dialogueDoc.Name = TextField("File name (8.3 .MSG)", dialogueDoc.Name);
            string nameError;
            if (!DialogueDocument.IsValidName(dialogueDoc.Name, out nameError)) Box(nameError);

            List<string> problems = dialogueDoc.Validate();
            if (problems.Count > 0) Box(string.Join("\n", problems.Take(4).ToArray()));

            dialogueScroll = GUILayout.BeginScrollView(dialogueScroll, GUILayout.ExpandHeight(true));
            int removeIndex = -1;
            for (int i = 0; i < dialogueDoc.Entries.Count; i++)
            {
                DialogueEntry entry = dialogueDoc.Entries[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                entry.Id = IntField("Message ID", entry.Id);
                GUILayout.EndHorizontal();
                entry.Sound = TextField("Sound", entry.Sound);
                GUILayout.Label("Text");
                entry.Text = GUILayout.TextArea(entry.Text ?? "", GUILayout.MinHeight(48));
                if (GUILayout.Button("Remove line", GUILayout.Width(90))) removeIndex = i;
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
            if (!string.IsNullOrEmpty(dialogueStatus)) Wrap(dialogueStatus);
        }

        private void OpenDialogue(string name)
        {
            if (gameFs == null) return;
            byte[] data = gameFs.ReadFile(DialogueDocument.Folder + "/" + name.ToLowerInvariant());
            if (data == null) { dialogueStatus = name + " was not found in the game data."; return; }
            dialogueDoc = DialogueDocument.Read(name, data);
            dialogueStatus = "Loaded " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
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

        private void SaveDialogueAs()
        {
            if (dialogueDoc == null) return;
            string defaultDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(gameFolder, "data", "text", "english", "dialog") : DefaultMapDir();
            if (!Directory.Exists(defaultDir)) defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            StartSavePicker(PickerMode.SaveDialogue, "Save Fallout dialogue", defaultDir, DialogueDocument.NormalizeName(dialogueDoc.Name).ToLowerInvariant(), path =>
            {
                string fileName = Path.GetFileName(path);
                string error;
                if (!DialogueDocument.IsValidName(fileName, out error)) { ShowMessage("Invalid dialogue file name", error); return; }
                dialogueDoc.Name = DialogueDocument.NormalizeName(fileName);
                File.WriteAllBytes(path, dialogueDoc.WriteBytes());
                string dir = Path.GetDirectoryName(path) ?? "";
                PlayerPrefs.SetString(PrefLastDir, dir);
                string dialogDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(gameFolder, "data", "text", "english", "dialog") : null;
                if (dialogDir != null && string.Equals(Path.GetFullPath(dir), Path.GetFullPath(dialogDir), StringComparison.OrdinalIgnoreCase)) RememberDialogueName(dialogueDoc.Name);
                dialogueStatus = "Saved " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
            });
        }

        // ---------- Generate tab ----------

        private void DrawGenerateTab()
        {
            Bold("Procedural map generator");
            Box("Makes a new map from the parameters below. The result replaces the current map in the editor. Use Save As... to keep it.");
            genParams.Name = TextField("Map name (8.3)", genParams.Name);
            string nameError;
            if (!MapNaming.IsValidMapName(genParams.Name, out nameError)) Box(nameError);
            int genGameIndex = genParams.Game == FalloutGame.Fallout2 ? 1 : 0;
            genGameIndex = EnumChoice<FalloutGame>("gengame", "Game format", genGameIndex);
            genParams.Game = genGameIndex == 0 ? FalloutGame.Fallout1 : FalloutGame.Fallout2;
            GUILayout.BeginHorizontal();
            genParams.Seed = IntField("Seed", genParams.Seed);
            if (GUILayout.Button("New seed", GUILayout.Width(76))) genParams.Seed = new System.Random().Next(1, 999999);
            GUILayout.EndHorizontal();
            genParams.Style = (GeneratedMapStyle)EnumChoice<GeneratedMapStyle>("genstyle", "Style", (int)genParams.Style);
            genParams.AreaPercent = IntSlider("Area size (%)", genParams.AreaPercent, 20, 96);
            genParams.ElevationCount = IntSlider("Elevations", genParams.ElevationCount, 1, 3);

            GUILayout.Space(6);
            Bold("Tiles (art IDs 0-4095)");
            genParams.GroundTile = Mathf.Clamp(IntField("Ground floor tile", genParams.GroundTile), 0, 4095);
            genParams.DetailTile = Mathf.Clamp(IntField("Detail floor tile", genParams.DetailTile), 0, 4095);
            genParams.RoofTile = Mathf.Clamp(IntField("Building roof tile", genParams.RoofTile), 0, 4095);
            if (protos != null)
            {
                string groundName = protos.TileName(genParams.GroundTile);
                if (groundName != null) Mini("Ground tile name: " + groundName);
            }
            Wrap("Detail tile: roads and cave edge (Town/Cave), ground patches (Wasteland).");

            GUILayout.Space(6);
            genParams.Buildings = IntSlider("Buildings (Town style)", genParams.Buildings, 0, 20);
            genParams.SceneryCount = IntSlider("Scenery objects", genParams.SceneryCount, 0, 150);
            genParams.CritterCount = IntSlider("Critters", genParams.CritterCount, 0, 60);
            genParams.ItemCount = IntSlider("Items on ground", genParams.ItemCount, 0, 80);
            if (protos == null) Box("Load the game folder to place prototypes. Without game data the map gets tiles only.");
            GUILayout.Space(6);
            if (GUILayout.Button("Generate map", GUILayout.Height(28))) GenerateProceduralMap();
        }

        private void GenerateProceduralMap()
        {
            string error;
            if (!MapNaming.IsValidMapName(genParams.Name, out error)) { ShowMessage("Invalid map name", error); return; }
            ConfirmDiscardThen(() =>
            {
                FalloutMap generated = FalloutMap.CreateNew(genParams.Name, genParams.Game);
                string summary;
                try { summary = MapGenerator.Generate(generated, genParams, protos); }
                catch (Exception ex) { ShowMessage("Could not generate map", ex.Message); return; }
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
            });
        }

        private void RunMapInGame()
        {
            if (map == null) return;
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                ShowMessage("No game folder", "Set the Fallout game folder first with Game Folder...");
                return;
            }
            string engine = GameTestRunner.FindEngine(gameFolder);
            if (engine == null)
            {
                ShowMessage("No game engine", "No Fallout engine .exe was found in:\n" + gameFolder);
                return;
            }
            if (!GameTestRunner.IsFallout2Engine(engine))
            {
                ShowMessage("Test in Game needs Fallout 2", "Test in Game writes StartingMap in ddraw.ini and starts the engine with sfall. Fallout 1 has no sfall StartingMap setting, so the editor cannot start the Fallout 1 engine on a test map. Fallout 1 game data, map editing and validation work in the other tabs.");
                return;
            }
            if (map.Version != 20)
            {
                ShowMessage("Wrong map format", "The Fallout 2 engine needs a Fallout 2 map (version 20). Change Game format to Fallout 2, or load a Fallout 1 game folder.");
                return;
            }
            RefreshValidation();
            if (HasValidationErrors())
            {
                pendingTab = SideTab.Check;
                hasPendingTab = true;
                ShowMessage("Map has errors", "Fix the errors in the Check tab before testing the map in the game.");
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
                    ShowMessage("Could not set the starting map", iniError);
                    return;
                }
                GameTestRunner.StartEngine(gameFolder, engine);
                statusMessage = "Test map written to " + written + ". Started " + engine + ". Choose New Game in the game.";
                string modsNote = gameFs != null && gameFs.ModNames.Count > 0 ? "The engine loads " + gameFs.ModNames.Count + " mod entries from mods\\mods_order.txt (" + gameFs.ModSummary + ").\n\n" : "";
                ShowMessage("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\n" + modsNote + "In the game main menu choose New Game. sfall StartingMap loads this map instead of the first map.\n\nThe editor keeps backups of ddraw.ini and of any game map file it replaced. Use Restore game files in the Check tab when you finish testing.");
            }
            catch (Exception ex)
            {
                ShowMessage("Could not start the game", ex.Message);
            }
        }

        // ---------- Canvas ----------

        private void DrawCanvasArea()
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Zoom -", GUILayout.Width(60)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom / 1.25f);
                canvasDirty = true;
            }
            if (GUILayout.Button("Zoom +", GUILayout.Width(60)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom * 1.25f);
                canvasDirty = true;
            }
            if (GUILayout.Button("Fit", GUILayout.Width(40))) { canvas.RequestFit(); canvasDirty = true; }
            GUILayout.Label(string.Format("Zoom {0:0}%   Elevation {1}   Tool: {2}", canvas.Zoom * 100f, activeElevation, ToolNames[(int)tool]), miniStyle);
            GUILayout.FlexibleSpace();
            if (map != null)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    string cell = hoverSqX >= 0 ? "square " + hoverSqX + ", " + hoverSqY + " (#" + (hoverSqY * MapConstants.SquareWidth + hoverSqX) + ")" : "";
                    GUILayout.Label(cell, miniStyle);
                }
                else
                {
                    string hex = hoverTile >= 0 ? "hex " + (hoverTile % MapConstants.HexWidth) + ", " + (hoverTile / MapConstants.HexWidth) + "  tile #" + hoverTile : "";
                    GUILayout.Label(hex, miniStyle);
                }
            }
            GUILayout.EndHorizontal();

            Rect canvasRect = GUILayoutUtility.GetRect(600f, 400f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            lastCanvasRect = canvasRect;
            if (map == null)
            {
                GUI.Label(canvasRect, "No map loaded.");
                GUILayout.EndVertical();
                return;
            }

            Event e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool inside = canvasRect.Contains(mouse);

            int ph = -1, psx = -1, psy = -1;
            if (inside)
            {
                canvas.ScreenToHex(canvasRect, mouse, out ph, out int dummyX, out int dummyY);
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    if (!canvas.ScreenToSquare(canvasRect, mouse, out psx, out psy)) { psx = -1; psy = -1; }
                }
            }
            if (ph != hoverTile || psx != hoverSqX || psy != hoverSqY)
            {
                hoverTile = ph;
                hoverSqX = psx;
                hoverSqY = psy;
                canvasDirty = true;
            }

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
                canvas.Redraw(canvasRect, map, activeElevation, hoverTile,
                    selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null, true);
                canvasDirty = false;
            }
            if (canvas.Texture != null) GUI.DrawTexture(canvasRect, canvas.Texture, ScaleMode.StretchToFill, false);

            DrawRect(new Rect(canvasRect.x, canvasRect.y, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));
            DrawRect(new Rect(canvasRect.x, canvasRect.yMax - 1, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));

            Rect hintRect = new Rect(canvasRect.x + 8, canvasRect.y + 7, Mathf.Min(620, canvasRect.width - 16), 21);
            if (hintRect.width > 60)
            {
                DrawRect(hintRect, new Color(0, 0, 0, 0.62f));
                GUI.Label(new Rect(hintRect.x + 6, hintRect.y + 2, hintRect.width - 12, 18), ToolHint(), overlayStyle);
            }
            Rect stateRect = new Rect(canvasRect.x + 8, canvasRect.yMax - 29, Mathf.Min(620, canvasRect.width - 16), 21);
            if (stateRect.width > 60)
            {
                DrawRect(stateRect, new Color(0, 0, 0, 0.62f));
                GUI.Label(new Rect(stateRect.x + 6, stateRect.y + 2, stateRect.width - 12, 18), statusMessage, overlaySmallStyle);
            }
            if (!map.HasElevation(activeElevation))
            {
                GUI.Label(new Rect(canvasRect.x + 12, canvasRect.y + 36, canvasRect.width - 24, 22), "Elevation " + activeElevation + " is not present. Paint or place an object to create it.", overlayStyle);
            }
            GUILayout.EndVertical();
        }

        private Rect GetCanvasRectForZoom()
        {
            if (lastCanvasRect.width < 50f || lastCanvasRect.height < 50f)
                return new Rect(400f, 110f, Mathf.Max(100f, Screen.width - 420f), Mathf.Max(100f, Screen.height - 140f));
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
                ShowMessage("Could not add storage container", ex.Message);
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
                pendingTab = SideTab.Objects;
                hasPendingTab = true;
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
                ShowMessage("Could not place object", ex.Message);
            }
        }
    }
}
