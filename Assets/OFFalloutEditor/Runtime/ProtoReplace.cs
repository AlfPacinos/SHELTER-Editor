using System;

namespace OFFalloutEditor
{
    /// <summary>Replaces one prototype with another throughout a map.</summary>
    public static class ProtoReplace
    {
        /// <summary>How many objects would be changed, without changing anything.</summary>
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
                // Use the same guard as ReplaceInMap.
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

        /// <summary>How many objects were changed.</summary>
        public static int ReplaceInMap(FalloutMap map, int fromPid, int toPid, ProtoDatabase protos = null)
        {
            if (map == null || fromPid == toPid) return 0;
            if (PidUtil.TypeOf(fromPid) != PidUtil.TypeOf(toPid)) return 0;
            int changed = 0;
            // Top-level objects on every elevation.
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
            // Inventory items (and their nested inventories).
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
            // Keep the map valid: only replace when the data size matches.
            return fromWords == toWords && (o.Data == null || o.Data.Length == fromWords);
        }
    }
}
