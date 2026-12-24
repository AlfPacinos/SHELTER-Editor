using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One change made to every map of the game folder, or only counted. Every map that could not be written is named.</summary>
    public static class MapBatch
    {
        public sealed class Result
        {
            public readonly List<(string Map, int Count)> Changed = new List<(string Map, int Count)>();
            public readonly List<string> Failed = new List<string>();
            public int Total { get { return Changed.Sum(c => c.Count); } }
        }

        /// <summary>change gets a fresh copy of each map and says how many values it changed. With withEdges it changes the .edg file, not the map.</summary>
        public static Result Run(GameFileSystem fs, ProtoDatabase protos, Func<FalloutMap, List<EdgeBlock>, int> change, bool withEdges,
            bool write, ICollection<string> leaveOut)
        {
            var result = new Result();
            if (fs == null || protos == null) return result;
            foreach (string name in fs.ListMapNames())
            {
                if (leaveOut != null && leaveOut.Contains(name)) continue;
                try
                {
                    byte[] data = fs.ReadMapForEdit(name);
                    if (data == null) continue;
                    FalloutMap map = FalloutMapIO.ReadBytes(data, protos.SubtypeOf);
                    string path = PathOf(fs, name), edg = MapEdgeFile.GetEdgePath(path);
                    if (withEdges && !File.Exists(edg)) continue;
                    List<EdgeBlock> edges = withEdges ? MapEdgeFile.Read(File.ReadAllBytes(edg)) : null;
                    int count = change(map, edges);
                    if (count == 0) continue;
                    if (write) Write(fs, name, withEdges ? edg : path, withEdges ? MapEdgeFile.Write(edges, map) : FalloutMapIO.WriteBytes(map,
                        protos.SubtypeOf), !withEdges);
                    result.Changed.Add((name, count));
                }
                catch (Exception ex) { result.Failed.Add(name + ": " + ex.Message); }
            }
            return result;
        }

        public static string PathOf(GameFileSystem fs, string name)
        {
            return Path.Combine(fs.WriteFolder, "maps", MapNaming.BaseName(name).ToLowerInvariant() + ".map");
        }

        private static void Write(GameFileSystem fs, string name, string path, byte[] data, bool isMap)
        {
            SafeFile.Write(path, data, true);
            if (!isMap) return;
            byte[] now = fs.ReadMapForEdit(name);
            if (now == null || !now.SequenceEqual(data)) throw new IOException("written, but the game reads the copy of a mod instead.");
        }
    }
}
