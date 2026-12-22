using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Moves work from the data folder into a mod's folder. Each file is copied and compared first; then the old one is only
    /// renamed ("set aside"), so nothing is ever lost and it can be put back.
    /// </summary>
    public static class ModMove
    {
        /// <summary>Music and script sources stay: the game and the compiler look for them outside the mods.</summary>
        public static bool CanMove(ModFile f, string dataFolder) { return f.Path != null && !f.AtRoot && f.Kind != ModKind.Music && f.Kind != ModKind.Source && ModPackage.Inside(f.Path, dataFolder); }

        /// <summary>Files the mod has already, with other bytes in them: they are not moved.</summary>
        public static List<ModFile> Clashes(IEnumerable<ModFile> files, string gameRoot, string mod)
        {
            return files.Where(f => { string to = PlaceOf(f, gameRoot, mod); return File.Exists(to) && !File.ReadAllBytes(to).SequenceEqual(File.ReadAllBytes(f.Path)); }).ToList();
        }

        private static string PlaceOf(ModFile f, string gameRoot, string mod) { return Path.Combine(ModWork.FolderOf(gameRoot, mod), f.Rel.Replace('/', Path.DirectorySeparatorChar)); }

        /// <summary>Returns how many files were moved. stuck says what stayed, and why.</summary>
        public static int Run(IEnumerable<ModFile> files, string gameRoot, string dataFolder, string mod, List<string> stuck)
        {
            List<ModFile> all = files.Where(f => CanMove(f, dataFolder)).ToList();
            var clash = new HashSet<ModFile>(Clashes(all, gameRoot, mod));
            foreach (ModFile f in clash) stuck.Add(f.Rel + ": the mod has another file with this name");
            var copied = new List<ModFile>();
            // First all copies, then the old ones: when the disk is full, the game still has everything in its old place.
            foreach (ModFile f in all.Where(f => !clash.Contains(f)))
            {
                string to = PlaceOf(f, gameRoot, mod);
                try
                {
                    byte[] bytes = File.ReadAllBytes(f.Path);
                    if (!File.Exists(to)) { Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllBytes(to, bytes); }
                    if (!File.ReadAllBytes(to).SequenceEqual(bytes)) throw new IOException("the copy is not the same");
                    if (GameList.MustBeReadOnly(f.Rel)) File.SetAttributes(to, File.GetAttributes(to) | FileAttributes.ReadOnly);
                    copied.Add(f);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { stuck.Add(f.Rel + ": " + e.Message); }
            }
            int moved = 0;
            foreach (ModFile f in copied)
                try { if (ModWork.SetAside(f.Path)) moved++; else stuck.Add(f.Rel + ": it is in the mod, but an older one is set aside already, so the old file stays in the data folder"); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { stuck.Add(f.Rel + ": it is in the mod, but the old file stays in the data folder. " + e.Message); }
            return moved;
        }
    }
}
