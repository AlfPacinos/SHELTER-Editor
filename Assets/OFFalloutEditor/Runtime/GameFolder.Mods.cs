using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Mods that lie outside their game: no master.dat in them, in their settings or above them. The user says once which game is theirs.</summary>
    public static partial class GameFolder
    {
        /// <summary>The game that was chosen for a mod folder, or null. The editor keeps the answers.</summary>
        public static Func<string, string> Chosen = mod => null;

        /// <summary>The game to read below a mod that finds no master.dat by itself; null when it needs none or none was chosen.</summary>
        public static string GameUnder(string mod)
        {
            if (Holds(mod)) return null;
            string game = Chosen(mod);
            return Holds(game) && !GameFileSystem.SameFolder(game, mod) ? game : null;
        }

        /// <summary>A folder with the files of a mod: loose ones, archives, or a data or mods folder that has some.</summary>
        public static bool IsMod(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false;
            if (HasFiles(folder) || HasFiles(Path.Combine(folder, "data")) || Archives(folder).Any() || IsStartedFrom(folder)) return true;
            string mods = Path.Combine(folder, "mods");
            return Directory.Exists(mods) && (Archives(mods).Any() || Directory.GetDirectories(mods).Any(HasFiles));
        }

        private static List<string> ModsBelow(string folder)
        {
            var found = new List<string>();
            try
            {
                foreach (string dir in Directory.GetDirectories(folder))
                {
                    if (IsMod(dir)) found.Add(dir);
                    else found.AddRange(Directory.GetDirectories(dir).Where(IsMod));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } // Not ours to read.
            return found;
        }

        /// <summary>
        /// What a mod outside its game brings that no list names, the strongest first: archives beside the data folder, and all of its
        /// mods folder when that has no list. An installer or the reader of its notes would put them into the game.
        /// </summary>
        public static List<string> Unlisted(string mod)
        {
            var all = Archives(mod).Where(f => !GameArchive.IsMatch(Path.GetFileName(f))).ToList();
            string mods = Path.Combine(mod, "mods");
            if (Directory.Exists(mods) && !File.Exists(ModOrder.PathOf(mod)))
                all.AddRange(Archives(mods).Concat(Directory.GetDirectories(mods).Where(d => HasFiles(d) && !all.Contains(d))));
            return all.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static readonly System.Text.RegularExpressions.Regex GameArchive = new System.Text.RegularExpressions.Regex(
            @"^(master|critter|sfall|patch\d{3})\.dat$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static IEnumerable<string> Archives(string folder) { return Directory.GetFiles(folder, "*.dat").Where(IsFallout); }

        /// <summary>Other programs have .dat files too, such as an uninstaller.</summary>
        private static bool IsFallout(string dat)
        {
            try
            {
                using (IArchive archive = Dat1Archive.HasDat1Header(dat) ? (IArchive)new Dat1Archive(dat) : new DatArchive(dat)) return archive.Keys.Any();
            }
            catch (Exception) { return false; }
        }

        /// <summary>How well a mod fits each game, from 0 to 1: the share of its maps, scripts, dialogues and prototypes that the game has as well.</summary>
        public static List<KeyValuePair<string, float>> Fit(string mod, IEnumerable<string> games)
        {
            var names = new List<string>();
            using (GameFileSystem fs = GameFileSystem.OnlyMod(mod))
                foreach (string folder in new[] { "maps", "scripts", "text/english/dialog", "proto/items", "proto/critters", "proto/scenery" })
                    names.AddRange(fs.NamesIn(folder).Select(n => folder + "/" + n));
            var fit = new List<KeyValuePair<string, float>>();
            foreach (string game in games)
            {
                float share = 0f;
                if (names.Count > 0)
                    try { using (GameFileSystem fs = GameFileSystem.Open(game)) share = names.Count(fs.FileExists) / (float)names.Count; }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) { continue; }
                fit.Add(new KeyValuePair<string, float>(game, share));
            }
            return fit.OrderByDescending(f => f.Value).ToList(); // Equal ones keep their order.
        }
    }
}
