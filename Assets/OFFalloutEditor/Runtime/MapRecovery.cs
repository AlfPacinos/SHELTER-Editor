using System;
using System.Collections.Generic;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>
    /// Keeps a copy of an unsaved map when the editor closes or Unity reloads scripts,
    /// so the next start can bring it back.
    /// </summary>
    public static class MapRecovery
    {
        private const string MapFile = "recovery.map";
        private const string EdgeFile = "recovery.edg";
        private const string InfoFile = "recovery.txt";

        public static bool Exists(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, MapFile));
        }

        public static bool Save(string dir, FalloutMap map, List<EdgeBlock> edges, string sourcePath, Func<int, int?> resolver, out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, MapFile), FalloutMapIO.WriteBytes(map, resolver));
                File.WriteAllBytes(Path.Combine(dir, EdgeFile), MapEdgeFile.Write(edges, map));
                File.WriteAllText(Path.Combine(dir, InfoFile), sourcePath ?? "");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool TryLoad(string dir, Func<int, int?> resolver, out FalloutMap map, out List<EdgeBlock> edges, out string sourcePath, out string error)
        {
            map = null;
            edges = null;
            sourcePath = null;
            error = null;
            try
            {
                map = FalloutMapIO.ReadBytes(File.ReadAllBytes(Path.Combine(dir, MapFile)), resolver);
                string edg = Path.Combine(dir, EdgeFile);
                edges = File.Exists(edg) ? MapEdgeFile.Read(File.ReadAllBytes(edg)) : MapEdgeFile.CreateDefault(map);
                MapEdgeFile.EnsureBlocks(edges, map);
                string info = Path.Combine(dir, InfoFile);
                sourcePath = File.Exists(info) ? File.ReadAllText(info).Trim() : "";
                if (sourcePath.Length == 0) sourcePath = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void Clear(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            foreach (string name in new[] { MapFile, EdgeFile, InfoFile })
            {
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
