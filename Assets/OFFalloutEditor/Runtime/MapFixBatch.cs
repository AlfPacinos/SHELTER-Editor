using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Applies the safe fixes of the Check tab to every map in the game folder.</summary>
    public static class MapFixBatch
    {
            /// <summary>How many objects in this map would be fixed by this safe fix, without changing anything.</summary>
        public static int CountInMap(FalloutMap map, MapFix fix)
        {
            if (map == null) return 0;
            int count = 0;
            for (int e = 0; e < map.Objects.Length; e++)
            {
                if (map.Objects[e] == null) continue;
                for (int i = 0; i < map.Objects[e].Count; i++)
                {
                    MapObject o = map.Objects[e][i];
                    if (o == null || o.Data == null) continue;
                    if (fix == MapFix.ExitGrid && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 3)
                    {
                        if (o.Data[2] != -1 && (o.Data[2] < 0 || o.Data[2] >= MapConstants.HexCount)) count++;
                        if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) count++;
                        if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) count++;
                    }
                    if (fix == MapFix.CritterHp && o.ObjectType == ObjectType.Critter && o.Data.Length >= 9 && o.Data[8] < 0) count++;
                }
            }
            return count;
        }

        /// <summary>Applies this safe fix to every object in the map. Returns how many values changed.</summary>
        public static int ApplyToMap(FalloutMap map, MapFix fix)
        {
            if (map == null) return 0;
            int changed = 0;
            for (int e = 0; e < map.Objects.Length; e++)
            {
                if (map.Objects[e] == null) continue;
                for (int i = 0; i < map.Objects[e].Count; i++)
                {
                    MapObject o = map.Objects[e][i];
                    if (o == null || o.Data == null) continue;
                    if (fix == MapFix.ExitGrid && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 3)
                    {
                        if (o.Data[2] != -1 && (o.Data[2] < 0 || o.Data[2] >= MapConstants.HexCount)) { o.Data[2] = -1; changed++; }
                        if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) { o.Data[3] = 0; changed++; }
                        if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) { o.Data[4] = 0; changed++; }
                    }
                    if (fix == MapFix.CritterHp && o.ObjectType == ObjectType.Critter && o.Data.Length >= 9 && o.Data[8] < 0)
                    {
                        o.Data[8] = 0; changed++;
                    }
                }
            }
            return changed;
        }

        private static bool GoodEdge(int t) { return t >= 0 && t < MapConstants.HexCount; }

        private static int CountBadEdges(List<EdgeBlock> edges)
        {
            if (edges == null) return 0;
            return edges.Count(b => !GoodEdge(b.Left) || !GoodEdge(b.Top) || !GoodEdge(b.Right) || !GoodEdge(b.Bottom));
        }

        /// <summary>Reads the .edg file that belongs to a map in the game folder, or null when it has none.</summary>
        private static List<EdgeBlock> ReadEdgesForBatch(GameFileSystem fs, string name)
        {
            string edgPath = MapEdgeFile.GetEdgePath(Path.Combine(fs.WriteFolder, "maps", name));
            if (!File.Exists(edgPath)) return null;
            return MapEdgeFile.Read(File.ReadAllBytes(edgPath));
        }

        private static int ApplyEdges(FalloutMap map, List<EdgeBlock> edges)
        {
            if (edges == null) return 0;
            int changed = CountBadEdges(edges);
            edges.RemoveAll(b => !GoodEdge(b.Left) || !GoodEdge(b.Top) || !GoodEdge(b.Right) || !GoodEdge(b.Bottom));
            MapEdgeFile.EnsureBlocks(edges, map);
            return changed;
        }

        /// <summary>For every map in the game folder: how many values would change. Only maps with a change are returned.</summary>
        public static List<Tuple<string, int>> BatchCounts(GameFileSystem fs, ProtoDatabase protos, MapFix fix)
        {
            var result = new List<Tuple<string, int>>();
            if (fs == null) return result;
            if (fix != MapFix.ExitGrid && fix != MapFix.CritterHp && fix != MapFix.Edges) return result;
            foreach (string name in fs.ListMapNames())
            {
                FalloutMap m;
                List<EdgeBlock> edges = null;
                try
                {
                    byte[] data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                    if (m != null && fix == MapFix.Edges) edges = ReadEdgesForBatch(fs, name);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                int count = fix == MapFix.Edges ? CountBadEdges(edges) : CountInMap(m, fix);
                if (count > 0) result.Add(Tuple.Create(name, count));
            }
            return result;
        }

        /// <summary>Applies the fix to every map in the game folder that has it. Returns the number of maps written.</summary>
        public static int BatchApply(GameFileSystem fs, ProtoDatabase protos, MapFix fix, out int totalObjects)
        {
            totalObjects = 0;
            int mapsWritten = 0;
            if (fs == null) return 0;
            if (fix != MapFix.ExitGrid && fix != MapFix.CritterHp && fix != MapFix.Edges) return 0;
            foreach (string name in fs.ListMapNames())
            {
                FalloutMap m;
                List<EdgeBlock> edges = null;
                try
                {
                    byte[] data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                    if (m != null && fix == MapFix.Edges) edges = ReadEdgesForBatch(fs, name);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                if (fix == MapFix.Edges)
                {
                    int changed = ApplyEdges(m, edges);
                    if (changed == 0) continue;
                    try
                    {
                        string edgPath = MapEdgeFile.GetEdgePath(Path.Combine(fs.WriteFolder, "maps", name));
                        SafeFile.Write(edgPath, MapEdgeFile.Write(edges, m), true);
                        mapsWritten++;
                        totalObjects += changed;
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    continue;
                }
                int count = ApplyToMap(m, fix);
                if (count == 0) continue;
                try
                {
                    byte[] bytes = FalloutMapIO.WriteBytes(m, protos != null ? protos.SubtypeOf : null);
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
