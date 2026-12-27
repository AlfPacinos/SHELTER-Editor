using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Keeps a copy of the unsaved maps when the editor closes or Unity reloads scripts,
    /// so the next start can bring them back: every dirty tab, and the last undo steps of each.
    /// </summary>
    public static class MapRecovery
    {
        // The map writer refuses names the game cannot read, so a kept map has its own name and the typed one is kept beside it.
        private const string SafeName = "RECOVER.MAP", MainPrefix = "recovery.";
        private const string MapFile = "recovery.map", EdgeFile = "recovery.edg", InfoFile = "recovery.txt";

        /// <summary>At most this many undo steps of each kept unsaved map are kept on disk.</summary>
        public const int MostUndo = 50;

        public static bool Exists(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, MapFile));
        }

        /// <summary>The dated folders created when a recovery copy could not be opened, oldest first.</summary>
        public static List<string> ListSnapshots(string dir)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return result;
            foreach (string sub in Directory.GetDirectories(dir))
            {
                string name = Path.GetFileName(sub);
                if (name.StartsWith("not opened ", StringComparison.Ordinal)) result.Add(name);
            }
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        /// <summary>The source path kept in the recovery copy's txt file, or null.</summary>
        public static string ReadSourcePath(string snapshotDir)
        {
            if (string.IsNullOrEmpty(snapshotDir)) return null;
            string info = Path.Combine(snapshotDir, InfoFile);
            if (!File.Exists(info)) return null;
            try
            {
                string[] lines = File.ReadAllLines(info);
                if (lines.Length > 0 && lines[0].Trim().Length > 0) return lines[0].Trim();
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            return null;
        }

        /// <summary>Writes the kept map as PREFIX + map, edg, and (when keepName) txt with the path and the typed name.</summary>
        private static void WriteOne(string dir, string prefix, FalloutMap map, List<EdgeBlock> edges, string sourcePath, bool keepName, Func<int, int?> resolver)
        {
            string typedName = map.Name;
            try
            {
                map.Name = SafeName;
                File.WriteAllBytes(Path.Combine(dir, prefix + "map"), FalloutMapIO.WriteBytes(map, resolver));
                File.WriteAllBytes(Path.Combine(dir, prefix + "edg"), MapEdgeFile.Write(edges, map));
                if (keepName) File.WriteAllText(Path.Combine(dir, prefix + "txt"), (sourcePath ?? "") + "\n" + typedName);
            }
            finally { map.Name = typedName; }
        }

        /// <summary>Reads a kept map, its edges and its old path. The typed name comes from the txt file when there is one.</summary>
        private static FalloutMap ReadOne(string dir, string prefix, Func<int, int?> resolver, out List<EdgeBlock> edges, out string sourcePath)
        {
            FalloutMap map = FalloutMapIO.ReadBytes(File.ReadAllBytes(Path.Combine(dir, prefix + "map")), resolver);
            string edg = Path.Combine(dir, prefix + "edg");
            edges = File.Exists(edg) ? MapEdgeFile.Read(File.ReadAllBytes(edg)) : MapEdgeFile.CreateDefault(map);
            MapEdgeFile.EnsureBlocks(edges, map);
            string info = Path.Combine(dir, prefix + "txt");
            string[] lines = File.Exists(info) ? File.ReadAllLines(info) : new string[0];
            sourcePath = lines.Length > 0 && lines[0].Trim().Length > 0 ? lines[0].Trim() : null;
            if (lines.Length > 1) map.Name = lines[1];
            return map;
        }

        private static bool Attempt(out string error, Action action)
        {
            error = null;
            try { action(); return true; }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static bool Save(string dir, FalloutMap map, List<EdgeBlock> edges, string sourcePath, Func<int, int?> resolver, out string error)
        {
            return Attempt(out error, () => { Directory.CreateDirectory(dir); WriteOne(dir, MainPrefix, map, edges, sourcePath, true, resolver); });
        }

        public static bool TryLoad(string dir, Func<int, int?> resolver, out FalloutMap map, out List<EdgeBlock> edges, out string sourcePath, out string error)
        {
            FalloutMap read = null;
            List<EdgeBlock> readEdges = null;
            string readPath = null;
            error = null;
            bool ok = Attempt(out error, () => { read = ReadOne(dir, MainPrefix, resolver, out readEdges, out readPath); });
            map = ok ? read : null;
            edges = ok ? readEdges : null;
            sourcePath = ok ? readPath : null;
            return ok;
        }

        /// <summary>The other unsaved maps of the tab bar: tab_0.map, tab_0.edg, tab_0.txt, tab_1 ...</summary>
        public static bool SaveExtras(string dir, IList<(FalloutMap map, List<EdgeBlock> edges, string path)> tabs, Func<int, int?> resolver, out string error)
        {
            return Attempt(out error, () =>
            {
                Directory.CreateDirectory(dir);
                ClearExtras(dir);
                for (int i = 0; i < tabs.Count; i++)
                    WriteOne(dir, "tab_" + i + ".", tabs[i].map, tabs[i].edges, tabs[i].path, true, resolver);
            });
        }

        public static bool TryLoadExtras(string dir, Func<int, int?> resolver, List<(FalloutMap map, List<EdgeBlock> edges, string path)> tabs, out string error)
        {
            return Attempt(out error, () =>
            {
                for (int i = 0; File.Exists(Path.Combine(dir, "tab_" + i + ".map")); i++)
                {
                    string path;
                    FalloutMap map = ReadOne(dir, "tab_" + i + ".", resolver, out List<EdgeBlock> edges, out path);
                    tabs.Add((map, edges, path));
                }
            });
        }

        /// <summary>Keeps the undo steps of the unsaved map that is kept under the same tab number: undo_TAB_0.map + undo_TAB_0.edg, undo_TAB_1 ... oldest first.</summary>
        public static bool SaveUndo(string dir, int tab, IList<(FalloutMap Map, List<EdgeBlock> Edges)> steps, Func<int, int?> resolver, out string error)
        {
            return Attempt(out error, () =>
            {
                Directory.CreateDirectory(dir);
                string own = "undo_" + tab + "_";
                foreach (string file in Ours(dir))
                    if (Path.GetFileName(file).StartsWith(own, StringComparison.Ordinal)) File.Delete(file);
                for (int i = 0; i < steps.Count; i++)
                    WriteOne(dir, own + i + ".", steps[i].Map, steps[i].Edges, null, false, resolver);
            });
        }

        /// <summary>Reads the kept undo steps of the map kept under the same tab number, oldest first. They get the map's own name back.</summary>
        public static bool TryLoadUndo(string dir, int tab, string mapName, Func<int, int?> resolver, List<(FalloutMap Map, List<EdgeBlock> Edges)> steps, out string error)
        {
            return Attempt(out error, () =>
            {
                string own = "undo_" + tab + "_";
                for (int i = 0; File.Exists(Path.Combine(dir, own + i + ".map")); i++)
                {
                    FalloutMap map = ReadOne(dir, own + i + ".", resolver, out List<EdgeBlock> edges, out _);
                    if (!string.IsNullOrEmpty(mapName)) map.Name = mapName;
                    steps.Add((map, edges));
                }
            });
        }

        /// <summary>The files of the other tabs and of the undo steps: tab_*, undo_*.</summary>
        private static IEnumerable<string> Ours(string dir)
        {
            if (!Directory.Exists(dir)) return new string[0];
            var list = new List<string>();
            foreach (string file in Directory.GetFiles(dir))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("tab_", StringComparison.Ordinal) || name.StartsWith("undo_", StringComparison.Ordinal)) list.Add(file);
            }
            return list;
        }

        private static void ClearExtras(string dir)
        {
            foreach (string file in Ours(dir))
                try { File.Delete(file); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { UnityEngine.Debug.LogWarning("S.H.E.L.T.E.R.: could not remove " + file + ": " + ex.Message); }
        }

        /// <summary>Moves a copy that could not be opened to a folder of its own, so a new copy does not replace it.</summary>
        public static void SetAside(string dir)
        {
            if (!Exists(dir)) return;
            string to = Path.Combine(dir, "not opened " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff"));
            Directory.CreateDirectory(to);
            foreach (string name in new[] { MapFile, EdgeFile, InfoFile })
                if (File.Exists(Path.Combine(dir, name))) File.Move(Path.Combine(dir, name), Path.Combine(to, name));
            foreach (string file in Ours(dir))
                File.Move(file, Path.Combine(to, Path.GetFileName(file)));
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
            if (Directory.Exists(dir)) ClearExtras(dir);
        }
    }
}
