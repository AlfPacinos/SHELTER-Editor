using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum FalloutGame
    {
        Fallout1 = 19,
        Fallout2 = 20
    }

    [Flags]
    public enum CompatibilityOptions
    {
        None = 0,
        Sfall = 1,
        HiResPatch = 2
    }

    public enum ObjectType
    {
        Item = 0,
        Critter = 1,
        Scenery = 2,
        Wall = 3,
        Tile = 4,
        Misc = 5
    }

    public enum ScriptType
    {
        System = 0,
        Spatial = 1,
        Timed = 2,
        Item = 3,
        Critter = 4
    }

    public static class MapConstants
    {
        public const int SquareWidth = 100;
        public const int SquareHeight = 100;
        public const int SquareCount = SquareWidth * SquareHeight;
        public const int HexWidth = 200;
        public const int HexHeight = 200;
        public const int HexCount = HexWidth * HexHeight;
        public const int ElevationCount = 3;
        public const int NoTile = 1;
        public const uint EmptySquare = (1u << 16) | 1u;

        public const int FlagSaved = 0x1;
        public const int FlagElevationAbsent0 = 0x2;
        public const int FlagElevationAbsent1 = 0x4;
        public const int FlagElevationAbsent2 = 0x8;
        public const int ElevationAbsentMask = 0xE;

        public const int ObjectNoSave = 0x4;
        public const int PlayerObjectId = 18000;
        public const int ExitGridFirstPid = 0x05000010;
        public const int ExitGridLastPid = 0x05000017;
        public const int DefaultTopEdge = 0;
        public const int DefaultLeftEdge = 199;
        public const int DefaultRightEdge = 39800;
        public const int DefaultBottomEdge = 39999;

        public static int ElevationAbsentBit(int elevation)
        {
            return FlagElevationAbsent0 << elevation;
        }

        public static string[] RotationNames = { "NE", "E", "SE", "SW", "W", "NW" };
        public static string[] ElevationNames = { "Elevation 0", "Elevation 1", "Elevation 2" };
    }

    public static class PidUtil
    {
        public static int TypeOf(int pid)
        {
            return (int)(((uint)pid >> 24) & 0xFF);
        }

        public static int Low24(int pid)
        {
            return pid & 0xFFFFFF;
        }

        public static bool IsExitGrid(int pid)
        {
            return pid >= MapConstants.ExitGridFirstPid && pid <= MapConstants.ExitGridLastPid;
        }

        public static bool IsKnownObjectPid(int pid)
        {
            int type = TypeOf(pid);
            return type >= 0 && type <= 5 && (pid & 0xFFFFFF) != 0;
        }

        public static int ScriptTypeOfSid(int sid)
        {
            return (int)(((uint)sid >> 24) & 0xFF);
        }

        public static int PackBuiltTile(int tile, int elevation, int rotation)
        {
            return (tile & 0x03FFFFFF) | ((rotation & 7) << 26) | ((elevation & 7) << 29);
        }

        public static string TypeName(int pid)
        {
            switch (TypeOf(pid))
            {
                case 0: return "Item";
                case 1: return "Critter";
                case 2: return "Scenery";
                case 3: return "Wall";
                case 4: return "Tile";
                case 5: return "Misc";
                default: return "Unknown";
            }
        }

        public static string ItemSubtypeName(int subtype)
        {
            switch (subtype)
            {
                case 0: return "Armor";
                case 1: return "Container";
                case 2: return "Drug";
                case 3: return "Weapon";
                case 4: return "Ammo";
                case 5: return "Misc item";
                case 6: return "Key";
                default: return "Item";
            }
        }

        public static string ScenerySubtypeName(int subtype)
        {
            switch (subtype)
            {
                case 0: return "Door";
                case 1: return "Stairs";
                case 2: return "Elevator";
                case 3: return "Ladder up";
                case 4: return "Ladder down";
                case 5: return "Scenery";
                default: return "Scenery";
            }
        }
    }

    /// <summary>One placed or inventory object. All fields match the MAP record on disk.</summary>
    public sealed class MapObject
    {
        public int Id;
        public int Tile = -1;
        public int X;
        public int Y;
        public int Sx;
        public int Sy;
        public int Frame;
        public int Rotation;
        public int Fid;
        public int Flags;
        public int Elevation;
        public int Pid;
        public int Cid = -1;
        public int LightDistance;
        public int LightIntensity;
        public int Outline;
        public int Sid = -1;
        public int ScriptIndex = -1;
        public int InventoryCapacity;
        public int InventoryPointer;
        public readonly List<InventoryEntry> Inventory = new List<InventoryEntry>();
        public int[] Data = new int[0];

        public ObjectType ObjectType
        {
            get { return (ObjectType)PidUtil.TypeOf(Pid); }
        }

        /// <summary>Deep copy with the same IDs and script links.</summary>
        public MapObject Clone()
        {
            var copy = new MapObject
            {
                Id = Id, Tile = Tile, X = X, Y = Y, Sx = Sx, Sy = Sy, Frame = Frame, Rotation = Rotation,
                Fid = Fid, Flags = Flags, Elevation = Elevation, Pid = Pid, Cid = Cid,
                LightDistance = LightDistance, LightIntensity = LightIntensity, Outline = Outline,
                Sid = Sid, ScriptIndex = ScriptIndex, InventoryCapacity = InventoryCapacity, InventoryPointer = InventoryPointer,
                Data = Data == null ? new int[0] : (int[])Data.Clone()
            };
            foreach (InventoryEntry entry in Inventory)
                copy.Inventory.Add(new InventoryEntry { Quantity = entry.Quantity, Item = entry.Item == null ? null : entry.Item.Clone() });
            return copy;
        }
    }

    public sealed class InventoryEntry
    {
        public int Quantity = 1;
        public MapObject Item;
    }

    /// <summary>One record in one of the five MAP script lists.</summary>
    public sealed class MapScriptRecord
    {
        public int Sid;
        public int Field4 = -1;
        public int BuiltTile;
        public int Radius;
        public int Time;
        public int Flags;
        public int Index;
        public int Program;
        public int OwnerId = -1;
        public int LocalVarsOffset = -1;
        public int LocalVarsCount;
        public int ReturnValue;
        public int Action;
        public int FixedParam;
        public int ActionBeingUsed = -1;
        public int ScriptOverrides;
        public int Field48;
        public int HowMuch;
        public int Field50;

        public MapScriptRecord Clone()
        {
            return (MapScriptRecord)MemberwiseClone();
        }
    }

    public sealed class EdgeBlock
    {
        public int Elevation;
        public int Left = MapConstants.DefaultLeftEdge;
        public int Top = MapConstants.DefaultTopEdge;
        public int Right = MapConstants.DefaultRightEdge;
        public int Bottom = MapConstants.DefaultBottomEdge;
        /// <summary>Version 2 .edg data (angled edges and flags, 5 words) of the first block of a level; null for version 1.</summary>
        public int[] Version2Data;
    }

    /// <summary>Complete editable representation of one Fallout MAP file.</summary>
    public sealed class FalloutMap
    {
        public int Version = 20;
        public string Name = "NEWMAP.MAP";
        public int EnteringTile = 20100;
        public int EnteringElevation = 0;
        public int EnteringRotation = 0;
        public int ScriptIndex = 0;
        public int Flags;
        public int Darkness = 1;
        public int MapIndex = 0;
        public uint LastVisitTime = 0;
        public int[] Reserved = new int[44];
        public int IgnoredTrailingBytes;
        public readonly List<int> GlobalVars = new List<int>();
        public readonly List<int> LocalVars = new List<int>();

        /// <summary>Null means the elevation is absent and has no tile block.</summary>
        public readonly uint[][] Tiles = new uint[MapConstants.ElevationCount][];
        public readonly List<MapScriptRecord>[] Scripts = CreateScriptLists();
        public readonly List<MapObject>[] Objects = CreateObjectLists();

        public FalloutGame Game
        {
            get { return Version == 19 ? FalloutGame.Fallout1 : FalloutGame.Fallout2; }
        }

        public bool IsSavedState
        {
            get { return (Flags & MapConstants.FlagSaved) != 0; }
        }

        private static List<MapScriptRecord>[] CreateScriptLists()
        {
            var lists = new List<MapScriptRecord>[5];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<MapScriptRecord>();
            return lists;
        }

        private static List<MapObject>[] CreateObjectLists()
        {
            var lists = new List<MapObject>[MapConstants.ElevationCount];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<MapObject>();
            return lists;
        }

        public static FalloutMap CreateNew(string name, FalloutGame game)
        {
            var map = new FalloutMap();
            map.Version = (int)game;
            map.Name = MapNaming.Normalize(name);
            map.Tiles[0] = CreateEmptyTileBlock();
            map.Flags = MapConstants.FlagElevationAbsent1 | MapConstants.FlagElevationAbsent2;
            return map;
        }

        public static uint[] CreateEmptyTileBlock()
        {
            var block = new uint[MapConstants.SquareCount];
            for (int i = 0; i < block.Length; i++) block[i] = MapConstants.EmptySquare;
            return block;
        }

        public bool HasElevation(int elevation)
        {
            return elevation >= 0 && elevation < MapConstants.ElevationCount && Tiles[elevation] != null;
        }

        public void EnsureElevation(int elevation)
        {
            if (Tiles[elevation] == null) Tiles[elevation] = CreateEmptyTileBlock();
            Flags &= ~MapConstants.ElevationAbsentBit(elevation);
        }

        /// <summary>Deep copy of the whole map (used by undo).</summary>
        public FalloutMap Clone()
        {
            var copy = new FalloutMap
            {
                Version = Version, Name = Name, EnteringTile = EnteringTile, EnteringElevation = EnteringElevation,
                EnteringRotation = EnteringRotation, ScriptIndex = ScriptIndex, Flags = Flags, Darkness = Darkness,
                MapIndex = MapIndex, LastVisitTime = LastVisitTime, Reserved = (int[])Reserved.Clone(),
                IgnoredTrailingBytes = IgnoredTrailingBytes
            };
            copy.GlobalVars.AddRange(GlobalVars);
            copy.LocalVars.AddRange(LocalVars);
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                copy.Tiles[e] = Tiles[e] == null ? null : (uint[])Tiles[e].Clone();
                foreach (MapObject obj in Objects[e]) copy.Objects[e].Add(obj.Clone());
            }
            for (int i = 0; i < Scripts.Length; i++)
            {
                foreach (MapScriptRecord rec in Scripts[i]) copy.Scripts[i].Add(rec.Clone());
            }
            return copy;
        }

        public void RemoveElevation(int elevation)
        {
            foreach (MapObject obj in Objects[elevation]) DetachScriptsRecursive(obj);
            Tiles[elevation] = null;
            Objects[elevation].Clear();
            Flags |= MapConstants.ElevationAbsentBit(elevation);
        }

        public int[] PresentElevations()
        {
            return Enumerable.Range(0, MapConstants.ElevationCount).Where(HasElevation).ToArray();
        }

        public void SetTileArtId(int elevation, int square, bool roof, int artId, int flags, bool keepFlags)
        {
            if (Tiles[elevation] == null) EnsureElevation(elevation);
            uint value = Tiles[elevation][square];
            uint oldHalf = roof ? (value >> 16) : (value & 0xFFFF);
            int useFlags = keepFlags ? (int)((oldHalf >> 12) & 0xF) : (flags & 0xF);
            uint newHalf = (uint)(((useFlags & 0xF) << 12) | (artId & 0x0FFF));
            if (roof) value = (value & 0x0000FFFF) | (newHalf << 16);
            else value = (value & 0xFFFF0000) | newHalf;
            Tiles[elevation][square] = value;
        }

        public void ResolveAbsentFlags()
        {
            Flags &= ~MapConstants.ElevationAbsentMask;
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                if (Tiles[e] == null) Flags |= MapConstants.ElevationAbsentBit(e);
            }
        }

        public int AllocateObjectId(HashSet<int> alsoUsed = null)
        {
            var used = new HashSet<int>();
            foreach (var list in Objects)
            {
                foreach (var obj in list) CollectIds(obj, used);
            }
            if (alsoUsed != null) used.UnionWith(alsoUsed);
            int start = used.Count == 0 ? 1 : (used.Max() % (MapConstants.PlayerObjectId - 1)) + 1;
            for (int i = 0; i < MapConstants.PlayerObjectId - 1; i++)
            {
                int candidate = ((start - 1 + i) % (MapConstants.PlayerObjectId - 1)) + 1;
                if (!used.Contains(candidate)) return candidate;
            }
            throw new InvalidOperationException("No free object id below the party range (18000).");
        }

        private static void CollectIds(MapObject obj, HashSet<int> ids)
        {
            ids.Add(obj.Id);
            foreach (var entry in obj.Inventory)
            {
                if (entry.Item != null) CollectIds(entry.Item, ids);
            }
        }

        public IEnumerable<MapObject> AllTopLevelObjects()
        {
            for (int e = 0; e < Objects.Length; e++)
            {
                foreach (var obj in Objects[e]) yield return obj;
            }
        }

        public IEnumerable<MapObject> AllObjectsRecursive()
        {
            foreach (var obj in AllTopLevelObjects())
            {
                foreach (var nested in Walk(obj)) yield return nested;
            }
        }

        private static IEnumerable<MapObject> Walk(MapObject root)
        {
            yield return root;
            foreach (var entry in root.Inventory)
            {
                if (entry.Item == null) continue;
                foreach (var nested in Walk(entry.Item)) yield return nested;
            }
        }

        public MapObject FindObjectByTile(int elevation, int tile)
        {
            if (elevation < 0 || elevation >= Objects.Length) return null;
            var list = Objects[elevation];
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Tile == tile) return list[i];
            }
            return null;
        }

        public MapScriptRecord FindScriptBySid(int sid)
        {
            foreach (var list in Scripts)
            {
                foreach (var record in list)
                {
                    if (record.Sid == sid) return record;
                }
            }
            return null;
        }

        public MapScriptRecord AttachObjectScript(MapObject obj, int scriptIndex, int? forcedList = null)
        {
            if (obj == null) throw new ArgumentNullException(nameof(obj));
            if (scriptIndex < 0) throw new ArgumentOutOfRangeException(nameof(scriptIndex));
            if (obj.Sid != -1) DetachObjectScript(obj);
            int listIndex = forcedList ?? (obj.ObjectType == ObjectType.Critter ? (int)ScriptType.Critter : (int)ScriptType.Item);
            if (listIndex < 0 || listIndex > 4) listIndex = (int)ScriptType.Item;
            int number = 0;
            var used = new HashSet<int>();
            foreach (var record in Scripts[listIndex]) used.Add(PidUtil.Low24(record.Sid));
            while (used.Contains(number)) number++;
            int sid = (listIndex << 24) | number;
            var created = new MapScriptRecord
            {
                Sid = sid,
                Field4 = -1,
                Index = scriptIndex,
                OwnerId = obj.Id,
                LocalVarsOffset = -1,
                ActionBeingUsed = -1
            };
            Scripts[listIndex].Add(created);
            obj.Sid = sid;
            obj.ScriptIndex = scriptIndex;
            return created;
        }

        public void DetachObjectScript(MapObject obj)
        {
            if (obj == null) return;
            if (obj.Sid != -1)
            {
                foreach (var list in Scripts)
                {
                    list.RemoveAll(s => s.Sid == obj.Sid);
                }
            }
            obj.Sid = -1;
            obj.ScriptIndex = -1;
        }

        /// <summary>Detaches the scripts of an object and of every item in its inventory.</summary>
        public void DetachScriptsRecursive(MapObject obj)
        {
            if (obj == null) return;
            foreach (MapObject node in Walk(obj).ToList()) DetachObjectScript(node);
        }

        /// <summary>
        /// Removes a top-level object. Its scripts and the scripts in its inventory are removed too,
        /// unless keepScripts is true (the object moves into an inventory and keeps its scripts).
        /// </summary>
        public void RemoveObject(MapObject obj, bool keepScripts = false)
        {
            if (obj == null) return;
            for (int e = 0; e < Objects.Length; e++)
            {
                if (Objects[e].Remove(obj))
                {
                    if (!keepScripts) DetachScriptsRecursive(obj);
                    obj.Elevation = e;
                    return;
                }
            }
        }

        /// <summary>Copies an object with new object IDs and its own copies of the script records.</summary>
        public MapObject DuplicateObject(MapObject source)
        {
            if (source == null) return null;
            MapObject copy = source.Clone();
            var newIds = new HashSet<int>();
            foreach (MapObject node in Walk(copy).ToList())
            {
                node.Id = AllocateObjectId(newIds);
                newIds.Add(node.Id);
                if (node.Sid == -1) continue;
                MapScriptRecord original = FindScriptBySid(node.Sid);
                int list = PidUtil.ScriptTypeOfSid(node.Sid);
                node.Sid = -1;
                if (original == null || original.Index < 0) { node.ScriptIndex = -1; continue; }
                AttachObjectScript(node, original.Index, list);
            }
            return copy;
        }
    }

    public static class MapNaming
    {
        public static string Normalize(string name)
        {
            string value = (name ?? "").Trim().ToUpperInvariant();
            if (value.EndsWith(".SAV", StringComparison.Ordinal)) value = value.Substring(0, value.Length - 4) + ".MAP";
            if (!value.EndsWith(".MAP", StringComparison.Ordinal)) value += ".MAP";
            return value;
        }

        public static string BaseName(string mapName)
        {
            string normalized = Normalize(mapName);
            return normalized.Substring(0, normalized.Length - 4);
        }

        public static bool IsValidMapName(string name, out string error)
        {
            error = null;
            string value = (name ?? "").Trim().ToUpperInvariant();
            if (!value.EndsWith(".MAP", StringComparison.Ordinal))
            {
                error = "The name must end with .MAP.";
                return false;
            }
            string stem = value.Substring(0, value.Length - 4);
            if (stem.Length < 1 || stem.Length > 8)
            {
                error = "The name before .MAP must have 1 to 8 characters (DOS 8.3 limit).";
                return false;
            }
            foreach (char c in stem)
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '$' || c == '~';
                if (!ok)
                {
                    error = "The name may only use A-Z, 0-9, _, -, $ and ~.";
                    return false;
                }
            }
            return true;
        }
    }
}
