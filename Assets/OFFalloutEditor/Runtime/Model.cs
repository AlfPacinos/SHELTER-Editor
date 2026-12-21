using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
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
}
