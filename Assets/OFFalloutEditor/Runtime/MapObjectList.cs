using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>The object list of one elevation: filters by type and text, and leaves the selected object for the top row.</summary>
    public static class MapObjectList
    {
        public const int AllType = -4, BlockerType = -3;
        public static readonly string[] FilterNames =
        {
            "All objects", "Items", "Critters", "Scenery", "Walls", "Misc", "Storage containers", "Blockers"
        };
        public static readonly int[] FilterTypes =
        {
            AllType, (int)ObjectType.Item, (int)ObjectType.Critter, (int)ObjectType.Scenery,
            (int)ObjectType.Wall, (int)ObjectType.Misc, ProtoPalette.StorageType, BlockerType
        };

        /// <summary>Objects on the elevation that match the type and the text. The pinned object is left out and shown at the top.</summary>
        public static List<MapObject> Filter(FalloutMap map, int elevation, ProtoDatabase protos, int type, string search, MapObject pinned, out int total)
        {
            var result = new List<MapObject>();
            total = 0;
            if (map == null || !map.HasElevation(elevation)) return result;
            string find = (search ?? "").Trim();
            bool wantBlockers = type == BlockerType;
            foreach (MapObject o in map.Objects[elevation])
            {
                if (o == null || o.Tile < 0 || ReferenceEquals(o, pinned)) continue;
                bool isBlocker = protos != null && BuildingTemplate.IsBlocker(protos, o.Pid);
                if (isBlocker != wantBlockers) continue;
                if (type != AllType && type != BlockerType)
                {
                    if (type == ProtoPalette.StorageType) { if (!InventorySorter.IsStorage(o, protos)) continue; }
                    else if (PidUtil.TypeOf(o.Pid) != type) continue;
                }
                if (find.Length > 0 && !Matches(o, protos, find)) continue;
                total++;
                result.Add(o);
            }
            return result;
        }

        private static bool Matches(MapObject o, ProtoDatabase protos, string find)
        {
            string text = "0x" + ((uint)o.Pid).ToString("X8") + " #" + o.Id + " " + o.Tile;
            if (protos != null && protos.TryGet(o.Pid, out ProtoInfo p) && !string.IsNullOrEmpty(p.Name)) text += " " + p.Name;
            return text.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
