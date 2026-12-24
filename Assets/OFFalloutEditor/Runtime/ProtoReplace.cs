using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Replaces one prototype with another throughout a map, or across every map of a game folder.</summary>
    public static class ProtoReplace
    {
        /// <summary>How many objects would be changed in this map, without changing anything.</summary>
        public static int CountInMap(FalloutMap map, int fromPid, int toPid, ProtoDatabase protos = null)
        {
            if (map == null || fromPid == toPid) return 0;
            if (PidUtil.TypeOf(fromPid) != PidUtil.TypeOf(toPid)) return 0;
            int count = 0;
            for (int e = 0; e < map.Objects.Length; e++)
                if (map.Objects[e] != null)
                    for (int i = 0; i < map.Objects[e].Count; i++)
                        count += CountObject(map.Objects[e][i], fromPid, toPid, protos, map.Version);
            return count;
        }

        private static int CountObject(MapObject o, int fromPid, int toPid, ProtoDatabase protos, int version)
        {
            if (o == null) return 0;
            int count = 0;
            if (o.Pid == fromPid)
            {
                if (protos == null) count++;
                else
                {
                    int? fromSub = null, toSub = null;
                    if (protos.TryGet(o.Pid, out ProtoInfo fp)) fromSub = fp.Subtype;
                    if (protos.TryGet(toPid, out ProtoInfo tp)) toSub = tp.Subtype;
                    int fromWords = ObjectLayouts.WordCount(o.Pid, fromSub, version);
                    int toWords = ObjectLayouts.WordCount(toPid, toSub, version);
                    if (fromWords == toWords && (o.Data == null || o.Data.Length == fromWords)) count++;
                }
            }
            if (o.Inventory != null)
                foreach (InventoryEntry entry in o.Inventory)
                    if (entry != null && entry.Item != null)
                        count += CountObject(entry.Item, fromPid, toPid, protos, version);
            return count;
        }

        /// <summary>How many objects were changed in this map.</summary>
        public static int ReplaceInMap(FalloutMap map, int fromPid, int toPid, ProtoDatabase protos = null)
        {
            if (map == null || fromPid == toPid) return 0;
            if (PidUtil.TypeOf(fromPid) != PidUtil.TypeOf(toPid)) return 0;
            int changed = 0;
            for (int e = 0; e < map.Objects.Length; e++)
                if (map.Objects[e] != null)
                    for (int i = 0; i < map.Objects[e].Count; i++)
                        changed += ReplaceObject(map.Objects[e][i], fromPid, toPid, protos, map.Version);
            return changed;
        }

        private static int ReplaceObject(MapObject o, int fromPid, int toPid, ProtoDatabase protos, int version)
        {
            if (o == null) return 0;
            int changed = 0;
            if (o.Pid == fromPid && CanReplace(o, toPid, protos, version))
            {
                o.Pid = toPid;
                changed++;
            }
            if (o.Inventory != null)
                foreach (InventoryEntry entry in o.Inventory)
                    if (entry != null && entry.Item != null)
                        changed += ReplaceObject(entry.Item, fromPid, toPid, protos, version);
            return changed;
        }

        private static bool CanReplace(MapObject o, int toPid, ProtoDatabase protos, int version)
        {
            if (protos == null) return true;
            int? fromSub = null, toSub = null;
            if (protos.TryGet(o.Pid, out ProtoInfo fp)) fromSub = fp.Subtype;
            if (protos.TryGet(toPid, out ProtoInfo tp)) toSub = tp.Subtype;
            int fromWords = ObjectLayouts.WordCount(o.Pid, fromSub, version);
            int toWords = ObjectLayouts.WordCount(toPid, toSub, version);
            return fromWords == toWords && (o.Data == null || o.Data.Length == fromWords);
        }

        /// <summary>For every map in the game folder: how many objects would change. Only maps with a change are returned.</summary>
        public static List<Tuple<string, int>> BatchCounts(GameFileSystem fs, ProtoDatabase protos, int fromPid, int toPid)
        {
            var result = new List<Tuple<string, int>>();
            if (fs == null || protos == null || fromPid == toPid) return result;
            if (PidUtil.TypeOf(fromPid) != PidUtil.TypeOf(toPid)) return result;
            foreach (string name in fs.ListMapNames())
            {
                byte[] data;
                FalloutMap m;
                try
                {
                    data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos.SubtypeOf);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                int count = CountInMap(m, fromPid, toPid, protos);
                if (count > 0) result.Add(Tuple.Create(name, count));
            }
            return result;
        }

        /// <summary>Applies the replacement to every map in the game folder that contains the prototype. Returns the number of maps written.</summary>
        public static int BatchApply(GameFileSystem fs, ProtoDatabase protos, int fromPid, int toPid, out int totalObjects)
        {
            totalObjects = 0;
            int mapsWritten = 0;
            if (fs == null || protos == null || fromPid == toPid) return 0;
            if (PidUtil.TypeOf(fromPid) != PidUtil.TypeOf(toPid)) return 0;
            foreach (string name in fs.ListMapNames())
            {
                byte[] data;
                FalloutMap m;
                try
                {
                    data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos.SubtypeOf);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                int count = ReplaceInMap(m, fromPid, toPid, protos);
                if (count == 0) continue;
                try
                {
                    byte[] bytes = FalloutMapIO.WriteBytes(m, protos.SubtypeOf);
                    string path = Path.Combine(fs.WriteFolder, "maps", name);
                    SafeFile.Write(path, bytes, true);
                    mapsWritten++;
                    totalObjects += count;
                }
                catch (Exception)
                {
                    continue;
                }
            }
            return mapsWritten;
        }
    }
}
