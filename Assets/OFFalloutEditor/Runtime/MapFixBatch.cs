using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The safe fixes of the Check tab that can run on every map of the game folder.</summary>
    public static class MapFixBatch
    {
        private const int Dead = 0x80;

        public static string NameOf(MapFix fix)
        {
            switch (fix)
            {
                case MapFix.ExitGrid: return "exit grids";
                case MapFix.CritterHp: return "critter HP";
                case MapFix.Edges: return "edges";
                default: return "start direction";
            }
        }

        /// <summary>The wrong words of an exit grid: 2 is the hex, 3 the elevation, 4 the direction. The game reads them only when the grid
        /// leads to a map.</summary>
        public static List<int> BadExitWords(MapObject o)
        {
            var bad = new List<int>();
            if (!PidUtil.IsExitGrid(o.Pid) || o.Data == null || o.Data.Length < 5 || o.Data[1] < 0 || o.Data[2] == -1) return bad;
            if (o.Data[2] < 0 || o.Data[2] >= MapConstants.HexCount) bad.Add(2);
            if (o.Data[3] < 0 || o.Data[3] > 2) bad.Add(3);
            if (o.Data[4] < 0 || o.Data[4] > 5) bad.Add(4);
            return bad;
        }

        /// <summary>A hex of -1 lets the player arrive at the start of the other map.</summary>
        public static int FixExit(MapObject o)
        {
            List<int> bad = BadExitWords(o);
            foreach (int word in bad) o.Data[word] = word == 2 ? -1 : 0;
            return bad.Count;
        }

        public static bool BadHp(MapObject o)
        {
            return o.ObjectType == ObjectType.Critter && o.Data != null && o.Data.Length > 8 && o.Data[8] < 0;
        }

        /// <summary>The living get all their hit points back: with 0 the game takes them for dead. The dead stay dead.</summary>
        public static int FixHp(MapObject o, ProtoDatabase protos)
        {
            if (!BadHp(o)) return 0;
            int full = protos != null && protos.TryGet(o.Pid, out ProtoInfo p) ? p.MaxHp : 1;
            o.Data[8] = (o.Data[4] & Dead) != 0 ? 0 : Math.Max(1, full);
            return 1;
        }

        /// <summary>Repairs one map and says how many values were wrong.</summary>
        public static int ApplyToMap(FalloutMap map, MapFix fix, ProtoDatabase protos = null)
        {
            if (map == null) return 0;
            if (fix == MapFix.StartTurn)
            {
                if (map.EnteringRotation >= 0 && map.EnteringRotation <= 5) return 0;
                map.EnteringRotation = 0;
                return 1;
            }
            if (fix != MapFix.ExitGrid && fix != MapFix.CritterHp) return 0;
            return map.AllObjectsRecursive().Where(o => o != null).ToList().Sum(o => fix == MapFix.ExitGrid ? FixExit(o) : FixHp(o, protos));
        }

        private static bool BadEdge(EdgeBlock b)
        {
            return new[] { b.Left, b.Top, b.Right, b.Bottom }.Any(t => t < 0 || t >= MapConstants.HexCount);
        }

        public static int ApplyEdges(FalloutMap map, List<EdgeBlock> edges)
        {
            if (map == null || edges == null) return 0;
            int changed = edges.RemoveAll(BadEdge);
            changed = Math.Max(changed, map.PresentElevations().Count(e => !edges.Any(b => b.Elevation == e)));
            MapEdgeFile.EnsureBlocks(edges, map);
            return changed;
        }

        public static MapBatch.Result Run(GameFileSystem fs, ProtoDatabase protos, MapFix fix, bool write, ICollection<string> leaveOut = null)
        {
            bool onEdges = fix == MapFix.Edges;
            return MapBatch.Run(fs, protos, (map, edges) => onEdges ? ApplyEdges(map, edges) : ApplyToMap(map, fix, protos), onEdges, write, leaveOut);
        }
    }
}
