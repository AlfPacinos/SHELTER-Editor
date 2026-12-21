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
    public sealed partial class FalloutMapEditorWindow : EditorWindow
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
