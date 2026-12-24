using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Puts one prototype in the place of another, on a map or on every map of the game folder.</summary>
    public static class ProtoReplace
    {
        private const int EquipFlags = 0x07000000, NoBlock = 0x10, Dead = 0x80;

        /// <summary>Why this swap cannot be done, or null.</summary>
        public static string Problem(ProtoInfo from, ProtoInfo to)
        {
            if (from == null || to == null) return "One of the two prototypes is not in the game.";
            if (from.Pid == to.Pid) return "That is the same prototype.";
            if (PidUtil.TypeOf(from.Pid) != PidUtil.TypeOf(to.Pid)) return "Both must be of the same type, such as two walls or two items.";
            // Doors, stairs, ladders and elevators each keep other values on the map.
            if (PidUtil.TypeOf(from.Pid) == (int)ObjectType.Scenery && from.Subtype != to.Subtype) return "Both must be the same kind of scenery, such as two doors.";
            if (PidUtil.IsExitGrid(from.Pid) != PidUtil.IsExitGrid(to.Pid)) return "An exit grid can only become another exit grid.";
            return null;
        }

        /// <summary>A box with things inside only becomes another box, or they would be lost in the game.</summary>
        private static bool Fits(MapObject o, ProtoInfo to)
        {
            return o.ObjectType != ObjectType.Item || o.Inventory.Count == 0 || to.Subtype == 1;
        }

        public static int Count(FalloutMap map, ProtoInfo from, ProtoInfo to)
        {
            return map == null || Problem(from, to) != null ? 0 : map.AllObjectsRecursive().Count(o => o != null && o.Pid == from.Pid && Fits(o, to));
        }

        public static int Replace(FalloutMap map, ProtoInfo from, ProtoInfo to)
        {
            if (map == null || Problem(from, to) != null) return 0;
            List<MapObject> all = map.AllObjectsRecursive().Where(o => o != null && o.Pid == from.Pid && Fits(o, to)).ToList();
            foreach (MapObject o in all) Change(o, to, map.Version);
            return all.Count;
        }

        /// <summary>Place, direction, script and inventory stay. The look, the light and the values come from the new prototype.</summary>
        private static void Change(MapObject o, ProtoInfo to, int version)
        {
            bool critter = o.ObjectType == ObjectType.Critter, dead = critter && o.Data != null && o.Data.Length > 8 && (o.Data[4] & Dead) != 0;
            int results = dead ? o.Data[4] : 0;
            o.Pid = to.Pid;
            // A body keeps lying: bits 16 to 23 of the picture number are the move.
            o.Fid = dead ? (to.Fid & ~0x00FF0000) | (o.Fid & 0x00FF0000) : to.Fid;
            if (!dead) o.Frame = 0;
            o.LightIntensity = System.Math.Max(to.LightIntensity, 0);
            o.LightDistance = o.LightIntensity != 0 ? System.Math.Min(to.LightDistance, 8) : 0;
            o.Flags = ObjectLayouts.FlagsFromProto(to.Flags, o.LightIntensity != 0) | (o.Flags & (dead ? EquipFlags | NoBlock : EquipFlags));
            // Doors, stairs and exit grids keep where they lead and whether they are locked.
            if (!critter && o.ObjectType != ObjectType.Item) return;
            o.Data = MapObjectFactory.DefaultData(to, version);
            if (dead && o.Data.Length > 8) { o.Data[4] = results; o.Data[8] = 0; }
        }

        public static MapBatch.Result Run(GameFileSystem fs, ProtoDatabase protos, ProtoInfo from, ProtoInfo to, bool write,
            ICollection<string> leaveOut = null)
        {
            return MapBatch.Run(fs, protos, (map, edges) => Replace(map, from, to), false, write, leaveOut);
        }
    }
}
