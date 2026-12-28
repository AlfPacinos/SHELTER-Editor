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
    /// in the Game view. The tool runs only in Play mode.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private enum ToolMode { Select, Floor, Roof, Object, Delete, Entrance, Building, WallLine, Door, Window, Fill, FillRect, Erase, Road,
            Blocker, ExitGrid, Street, Ruin, Cave, Area, Basement, Upstairs, Spray }
        private enum SideTab { Map, Build, Objects, Variables, Check, Story }
        private enum PickerMode { None, GameFolder, OpenMap, SaveMap, SaveDialogue, OpenFile, SaveFile }
        /// <summary>File type the OpenFile and SaveFile pickers list, such as ".JSON"; empty lists every file.</summary>
        private string pickerExt = "";

        private const string PrefGameFolder = "OFFalloutEditor.Play.GameFolder";
        private const string PrefFoldedSections = "OFFalloutEditor.Play.FoldedSections";
        private const string PrefModFolded = "OFFalloutEditor.Play.ModFolded";
        private const string PrefChecklistFolded = "OFFalloutEditor.Play.ChecklistFolded";
        private const string PrefGame = "OFFalloutEditor.Play.Game";
        private const string PrefCompat = "OFFalloutEditor.Play.Compatibility2";
        private const string PrefLastDir = "OFFalloutEditor.Play.LastDirectory";
        private const int StorageFilter = ProtoPalette.StorageType;

        private static readonly string[] ToolNames = { "Select", "Paint floor", "Paint roof", "Place object", "Delete object", "Set entrance", "Draw building", "Draw wall", "Add door", "Add window", "Fill", "Fill selection", "Erase", "Road brush", "Wall blocker", "Exit grids", "Draw street", "Print ruin", "Draw cave", "Select area", "Add basement", "Add upper floor", "Spray scenery" };
        private static readonly string[] ProtoFilterNames = { "All objects", "Items", "Critters", "Scenery", "Walls", "Misc", "Storage containers" };
        private static readonly int[] ProtoFilterTypes = { -1, (int)ObjectType.Item, (int)ObjectType.Critter, (int)ObjectType.Scenery, (int)ObjectType.Wall, (int)ObjectType.Misc, StorageFilter };
        private static readonly string[] EquipNames = { "Not equipped", "Left hand", "Right hand", "Worn" };

        private FalloutMap map;
        private string currentPath;
        private bool dirty;
        private bool canvasDirty = true;
        private MapHistory history = new MapHistory();
        private bool pendingCommit;

        private FalloutGame newMapGame = FalloutGame.Fallout2;
        private CompatibilityOptions compat = CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch;
        private List<EdgeBlock> edges = new List<EdgeBlock>();

        private GameFileSystem gameFs;
        private ProtoDatabase protos;
        private string gameFolder = "";
        private string gameStatus = "No game folder loaded.";
        private bool showGameDetails;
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
        private readonly List<MapObject> selectedObjects = new List<MapObject>();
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
        private bool rulerActive;
        private int rulerA = -1;
        private int rulerB = -1;
        private bool copyPropsActive, copyPropsOnce;
        private ToolMode copyPropsTool;
        private MapObject copyPropsSource;
        private bool painting;
        private int lastPaintedSquare = -1;

        private bool showGameMapPicker;
        private string gameMapSearch = "";
        private string pickedGameMap = "";
        private Vector2 gameMapScroll;
        private bool pendingShowGameMapPicker;
        private bool hasPendingShowGameMapPicker;
        private List<string> gameMapNames = new List<string>();

        private List<ValidationIssue> lastIssues = new List<ValidationIssue>();
        private string statusMessage = "Ready.";
        private Vector2 sideScroll, pickerSideScroll;
        private Vector2 paletteScroll;
        private Vector2 varsScroll, localVarsScroll;
        private bool showReserved;
        private Rect lastCanvasRect = new Rect(400f, 110f, 800f, 600f);


        private List<string> dialogueNames = new List<string>();
        private string dialogueSearch = "";
        private string dialogueStatus = "";
        private DialogueDocument dialogueDoc;
        private Vector2 dialogueListScroll;
        private Vector2 dialogueScroll;

        private GUIStyle boldStyle, miniStyle, wrapStyle, boxStyle, overlayStyle, overlaySmallStyle;
        private string openChoiceKey;
        private Vector2 choiceScroll, ruleChoiceScroll;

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
        private List<string> pickerRecent = new List<string>();
        private List<string> pickerEntryPaths = new List<string>();
        private List<bool> pickerEntryIsDir = new List<bool>();
        private int pickerSelected = -1;
        private string pickerLastDir = "";
        private string pickerFile = "";
        private string pickerError = "";
        private Vector2 pickerScroll;
        private Action<string> pickerAccept;

    }
}
