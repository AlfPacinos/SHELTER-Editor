using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Applies the safe fixes of the Check tab to every map in the game folder.</summary>
    public static class MapFixBatch
    {
        private static bool Supported(MapFix fix)
        {
            return fix == MapFix.ExitGrid || fix == MapFix.CritterHp || fix == MapFix.Edges || fix == MapFix.StartTurn;
        }

        private static bool BadStartTurn(FalloutMap map)
        {
            return map.EnteringRotation < 0 || map.EnteringRotation > 5;
        }

        private static bool GoodEdge(int t) { return t >= 0 && t < MapConstants.HexCount; }

        private static bool IsBadEdge(EdgeBlock b)
        {
            return !GoodEdge(b.Left) || !GoodEdge(b.Top) || !GoodEdge(b.Right) || !GoodEdge(b.Bottom);
        }

        public static int CountInMap(FalloutMap map, MapFix fix)
        {
            if (map == null) return 0;
            if (fix == MapFix.StartTurn) return BadStartTurn(map) ? 1 : 0;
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
                        int destTile = o.Data[2];
                        // A destination tile of -1 means "leads nowhere": the elevation and rotation do not matter.
                        if (destTile != -1)
                        {
                            if (destTile < 0 || destTile >= MapConstants.HexCount) count++;
                            if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) count++;
                            if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) count++;
                        }
                    }
                    else if (fix == MapFix.CritterHp && o.ObjectType == ObjectType.Critter && o.Data.Length >= 9 && o.Data[8] < 0) count++;
                }
            }
            return count;
        }

        public static int ApplyToMap(FalloutMap map, MapFix fix)
        {
            if (map == null) return 0;
            if (fix == MapFix.StartTurn)
            {
                if (!BadStartTurn(map)) return 0;
                map.EnteringRotation = 0;
                return 1;
            }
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
                        int destTile = o.Data[2];
                        // A destination tile of -1 means "leads nowhere": the elevation and rotation do not matter.
                        if (destTile != -1)
                        {
                            if (destTile < 0 || destTile >= MapConstants.HexCount) { o.Data[2] = -1; changed++; }
                            if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) { o.Data[3] = 0; changed++; }
                            if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) { o.Data[4] = 0; changed++; }
                        }
                    }
                    else if (fix == MapFix.CritterHp && o.ObjectType == ObjectType.Critter && o.Data.Length >= 9 && o.Data[8] < 0)
                    {
                        o.Data[8] = 0; changed++;
                    }
                }
            }
            return changed;
        }

        public static int CountBadEdges(List<EdgeBlock> edges, FalloutMap map)
        {
            if (edges == null) return 0;
            int count = edges.Count(IsBadEdge);
            // Like MapValidator: a map elevation without an edge block is a problem too.
            if (map != null)
                foreach (int e in map.PresentElevations())
                    if (!edges.Any(b => b.Elevation == e)) count++;
            return count;
        }

        public static int ApplyEdges(FalloutMap map, List<EdgeBlock> edges)
        {
            if (edges == null) return 0;
            int changed = CountBadEdges(edges, map);
            edges.RemoveAll(IsBadEdge);
            MapEdgeFile.EnsureBlocks(edges, map);
            return changed;
        }

        /// <summary>Reads the map and, for the Edges fix, its .edg file. Returns false when the map cannot be read.</summary>
        private static bool LoadMap(GameFileSystem fs, ProtoDatabase protos, string name, MapFix fix, out FalloutMap map, out List<EdgeBlock> edges)
        {
            map = null;
            edges = null;
            try
            {
                byte[] data = fs.ReadMapForEdit(name);
                if (data == null) return false;
                map = FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                if (map != null && fix == MapFix.Edges)
                {
                    string edgPath = MapEdgeFile.GetEdgePath(Path.Combine(fs.WriteFolder, "maps", name));
                    if (File.Exists(edgPath)) edges = MapEdgeFile.Read(File.ReadAllBytes(edgPath));
                }
                return map != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>For every map in the game folder: how many values would change. Only maps with a change are returned.</summary>
        public static List<Tuple<string, int>> BatchCounts(GameFileSystem fs, ProtoDatabase protos, MapFix fix)
        {
            var result = new List<Tuple<string, int>>();
            if (fs == null || !Supported(fix)) return result;
            foreach (string name in fs.ListMapNames())
            {
                if (!LoadMap(fs, protos, name, fix, out FalloutMap m, out List<EdgeBlock> edges)) continue;
                int count = fix == MapFix.Edges ? CountBadEdges(edges, m) : CountInMap(m, fix);
                if (count > 0) result.Add(Tuple.Create(name, count));
            }
            return result;
        }

        /// <summary>Applies the fix to every map in the game folder that has it. Returns the number of maps written.</summary>
        public static int BatchApply(GameFileSystem fs, ProtoDatabase protos, MapFix fix, out int totalObjects)
        {
            totalObjects = 0;
            int mapsWritten = 0;
            if (fs == null || !Supported(fix)) return 0;
            foreach (string name in fs.ListMapNames())
            {
                if (!LoadMap(fs, protos, name, fix, out FalloutMap m, out List<EdgeBlock> edges)) continue;
                try
                {
                    string path = Path.Combine(fs.WriteFolder, "maps", name);
                    if (fix == MapFix.Edges)
                    {
                        int changed = ApplyEdges(m, edges);
                        if (changed == 0) continue;
                        SafeFile.Write(MapEdgeFile.GetEdgePath(path), MapEdgeFile.Write(edges, m), true);
                        mapsWritten++;
                        totalObjects += changed;
                    }
                    else
                    {
                        int count = ApplyToMap(m, fix);
                        if (count == 0) continue;
                        SafeFile.Write(path, FalloutMapIO.WriteBytes(m, protos != null ? protos.SubtypeOf : null), true);
                        mapsWritten++;
                        totalObjects += count;
                    }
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
