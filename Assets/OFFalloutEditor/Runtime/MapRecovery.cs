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
        // The map writer refuses names the game cannot read, so the copy has its own name and the typed one is kept beside it.
        private const string SafeName = "RECOVER.MAP";

        public static bool Exists(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, MapFile));
        }

        public static bool Save(string dir, FalloutMap map, List<EdgeBlock> edges, string sourcePath, Func<int, int?> resolver, out string error)
        {
            error = null;
            string typedName = map.Name;
            try
            {
                Directory.CreateDirectory(dir);
                map.Name = SafeName;
                File.WriteAllBytes(Path.Combine(dir, MapFile), FalloutMapIO.WriteBytes(map, resolver));
                File.WriteAllBytes(Path.Combine(dir, EdgeFile), MapEdgeFile.Write(edges, map));
                File.WriteAllText(Path.Combine(dir, InfoFile), (sourcePath ?? "") + "\n" + typedName);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally { map.Name = typedName; }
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
                string[] lines = File.Exists(info) ? File.ReadAllLines(info) : new string[0];
                sourcePath = lines.Length > 0 && lines[0].Trim().Length > 0 ? lines[0].Trim() : null;
                if (lines.Length > 1) map.Name = lines[1];
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Moves a copy that could not be opened to a folder of its own, so a new copy does not replace it.</summary>
        public static void SetAside(string dir)
        {
            if (!Exists(dir)) return;
            string to = Path.Combine(dir, "not opened " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff"));
            Directory.CreateDirectory(to);
            foreach (string name in new[] { MapFile, EdgeFile, InfoFile })
                if (File.Exists(Path.Combine(dir, name))) File.Move(Path.Combine(dir, name), Path.Combine(to, name));
        }

        /// <summary>Removes the copy. A second editor may hold the files at that moment; then they stay for the next start.</summary>
        public static void Clear(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            foreach (string name in new[] { MapFile, EdgeFile, InfoFile })
            {
                string path = Path.Combine(dir, name);
                try { if (File.Exists(path)) File.Delete(path); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { UnityEngine.Debug.LogWarning("S.H.E.L.T.E.R.: could not remove " + path + ": " + ex.Message); }
            }
        }
    }
}
