using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// What a folder is: a game with its own master.dat, a mod that runs from a folder of its own and takes master.dat from the game
    /// (Mutants Rising names it in fallout2.cfg), or only the loose files of a mod.
    /// </summary>
    public static class GameFolder
    {
        private static readonly string[] Parts = { "art", "maps", "proto", "scripts", "text", "sound" };

        /// <summary>The main archive of a folder: where its settings say, in the folder, or for a mod with its own program in the folder above.</summary>
        public static string BaseOf(string root, string named, string usual)
        {
            string own = Path.Combine(root, usual);
            try
            {
                string set = string.IsNullOrWhiteSpace(named) ? own : Path.GetFullPath(Path.Combine(root, named.Trim().Trim('"')));
                if (FolderArchive.IsArchive(set)) return set;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { }
            if (FolderArchive.IsArchive(own)) return own;
            string above = Path.GetDirectoryName(root.TrimEnd('\\', '/'));
            if (!string.IsNullOrEmpty(above) && IsStartedFrom(root) && FolderArchive.IsArchive(Path.Combine(above, usual))) return Path.Combine(above, usual);
            return own;
        }

        /// <summary>The master.dat a game started from this folder would read; null when there is none.</summary>
        public static string MasterOf(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
            string master = BaseOf(folder, GameFileSystem.Setting(folder, "master_dat"), "master.dat");
            return FolderArchive.IsArchive(master) ? master : null;
        }

        public static bool Holds(string folder) { return MasterOf(folder) != null; }

        /// <summary>True for a mod that is started from its own folder and reads the master.dat of another one.</summary>
        public static bool IsModOfAnother(string folder)
        {
            string master = MasterOf(folder);
            return master != null && !GameFileSystem.SameFolder(Path.GetDirectoryName(master), folder);
        }

        /// <summary>A folder the game can be started from: it has settings of the game or of sfall, or a list of mods.</summary>
        private static bool IsStartedFrom(string folder)
        {
            var marks = new[] { "fallout2.cfg", "fallout.cfg", "ddraw.ini", "mods/mods_order.txt", "mods/mods_order.ini" };
            return marks.Any(f => File.Exists(Path.Combine(folder, f)));
        }

        /// <summary>True when the folder holds loose files the way the game reads them, such as a mod in the mods folder.</summary>
        public static bool HasFiles(string folder) { return Directory.Exists(folder) && Parts.Any(p => Directory.Exists(Path.Combine(folder, p))); }

        private static bool HasArchive(string folder) { return Directory.EnumerateFiles(folder, "*.dat").Any(); }

        /// <summary>The game a folder lies in: the one right above it, or further up out of its data or mods folder. Null when there is none.</summary>
        public static string Above(string folder)
        {
            bool inside = false;
            string dir = folder;
            for (int i = 0; i < 6; i++)
            {
                string name = Path.GetFileName(dir);
                inside |= name.Equals("mods", StringComparison.OrdinalIgnoreCase) || name.Equals("data", StringComparison.OrdinalIgnoreCase);
                dir = Path.GetDirectoryName(dir);
                if (string.IsNullOrEmpty(dir)) return null;
                if (Holds(dir)) return i == 0 || inside ? dir : null;
            }
            return null;
        }

        /// <summary>Games in the folders below, two steps down.</summary>
        public static List<string> Below(string folder, int deep = 2)
        {
            var found = new List<string>();
            try
            {
                foreach (string dir in Directory.GetDirectories(folder))
                {
                    if (Holds(dir)) found.Add(dir);
                    if (deep > 1) found.AddRange(Below(dir, deep - 1));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } // Not ours to read.
            return found;
        }

        /// <summary>The game folder meant by a folder that was picked. A picked folder of loose files stays what it is when asked for.</summary>
        public static string Meant(string folder, bool filesToo, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) { problem = "The folder does not exist: " + folder; return null; }
            string full = Path.GetFullPath(folder);
            if (Path.GetPathRoot(full) != full) full = full.TrimEnd('\\', '/');
            if (Holds(full)) return full;
            bool part = new[] { "data", "mods" }.Contains(Path.GetFileName(full).ToLowerInvariant());
            if (filesToo && HasFiles(full) && !(part && Above(full) != null)) return full;
            string above = Above(full);
            if (above != null) return above;
            if (HasFiles(full) || HasArchive(full)) return full;
            List<string> below = Below(full);
            if (below.Count == 1) return below[0];
            problem = below.Count == 0
                ? "No game was found in this folder:\n" + full + "\n\nChoose the folder that holds master.dat, or the folder of a mod that is started from there. Such a mod says in fallout2.cfg, at master_dat, where the game lies."
                : "There is more than one game in this folder. Choose one of them:\n\n" + string.Join("\n", below.Take(8));
            return null;
        }

        /// <summary>What the list of sources says about a folder.</summary>
        public static string KindOf(string folder)
        {
            if (!Directory.Exists(folder)) return "missing";
            string master = MasterOf(folder);
            if (master == null) return "files of a mod";
            bool first = Directory.Exists(master) ? !File.Exists(Path.Combine(master, "data", "maps.txt")) : Dat1Archive.HasDat1Header(master);
            return (first ? "Fallout 1" : "Fallout 2") + (IsModOfAnother(folder) ? " mod" : "");
        }
    }
}
