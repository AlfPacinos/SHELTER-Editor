using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>What a player of the mod can run into, from the ticks as they are now.</summary>
    public static class ModAdvice
    {
        private static string Names(IEnumerable<string> names, int most = 6)
        {
            var list = names.Distinct().ToList();
            return string.Join(", ", list.Take(most)) + (list.Count > most ? " and " + (list.Count - most) + " more" : "");
        }

        /// <summary>The installed mods that ticked files need or were made from.</summary>
        public static List<string> NeededMods(IList<ModFile> files)
        {
            var on = new HashSet<string>(files.Where(f => f.On).Select(f => f.Name));
            return files.Where(f => f.Mod.Length > 0 && ((f.On && !f.Foreign) || (!f.On && f.Kind == ModKind.OtherMod && !f.InGame && f.UsedBy.Any(on.Contains)))).Select(f => f.Mod).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(m => m, StringComparer.Ordinal).ToList();
        }

        public static List<string> For(GameFileSystem fs, ModScan scan)
        {
            var list = new List<string>();
            List<ModFile> files = scan.Files, on = files.Where(f => f.On).ToList();
            var onNames = new HashSet<string>(on.Select(f => f.Name));
            List<ModFile> foreign = on.Where(f => f.Foreign).ToList();
            if (foreign.Count > 0) list.Add(foreign.Count + " ticked file(s) belong to other mods (" + Names(foreign.Select(f => f.Mod)) + "). They are other people's work. Share them only when their authors allow it.");
            List<string> shared = on.Where(f => f.Shared).Select(f => f.Name).ToList();
            if (shared.Count > 0) list.Add("These files replace the whole list or text file of the game: " + Names(shared, 12) + ". If a player has another mod with the same file, only one of the two counts, and the other mod can break.");
            List<string> bases = on.Where(f => !f.Foreign && f.Mod.Length > 0).Select(f => f.Mod).ToList();
            if (bases.Count > 0) list.Add("Some files were made from files of " + Names(bases) + ". They hold parts of that work, and players need the same mod. Name it in the text about your mod.");

            foreach (var g in files.Where(f => !f.On && !f.InGame && f.UsedBy.Any(onNames.Contains)).GroupBy(f => f.Foreign ? f.Mod : ""))
                list.Add(g.Key.Length > 0
                    ? "Your files use " + g.Count() + " file(s) of the mod " + g.Key + ", such as " + g.First().Rel + ". Players need that mod too."
                    : "Your files use these, but they are not ticked: " + Names(g.Select(f => f.Rel)) + ".");
            foreach (var g in on.Where(f => f.New && f.ListOf() != null).GroupBy(f => f.ListOf()))
                if (files.Any(f => f.Rel == g.Key && !f.On)) list.Add(g.Key + " is not ticked, but it holds the numbers of " + Names(g.Select(f => f.Name)) + ". Without it the game does not find them.");
            foreach (var m in scan.Missing.Where(m => onNames.Contains(m.Key) || m.Key == "maps.txt"))
                list.Add(m.Key + " needs what is not on this computer: " + Names(m.Value) + ".");
            list.AddRange(Maps(fs, files, on));
            if (on.Any(f => f.Rel == "data/vault13.gam")) list.Add("vault13.gam has new variables: old saved games do not work with the mod.");
            return list;
        }

        /// <summary>New maps the game cannot find by a number.</summary>
        private static IEnumerable<string> Maps(GameFileSystem fs, List<ModFile> files, List<ModFile> on)
        {
            List<ModFile> added = on.Where(f => f.IsMap && f.New).ToList();
            if (added.Count == 0 || fs.IsFallout1) yield break;
            MapMusic known = MapMusic.Load(fs);
            if (known == null) yield break;
            string unknown = Names(added.Where(f => known.IndexOf(f.Name) < 0).Select(f => f.Name));
            if (unknown.Length > 0) yield return "The game's list of maps (maps.txt) does not have " + unknown + ". No exit can lead there. Pick a music for the map in the Map tab: this adds it.";
            ModFile list = files.FirstOrDefault(f => f.Rel == MapMusic.ListPath);
            if (list != null && !list.On && added.Any(f => known.IndexOf(f.Name) >= 0)) yield return "data/maps.txt is not ticked, but it holds the numbers of your new maps.";
        }
    }

    /// <summary>The text file in the mod: what is inside, and how to install and remove it.</summary>
    public static class ModReadme
    {
        public static byte[] Bytes(ModPackage p)
        {
            string text = Text(p).Replace("\n", "\r\n");
            return text.All(c => c < 128) ? Encoding.ASCII.GetBytes(text) : new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(text)).ToArray();
        }

        public static string Text(ModPackage p)
        {
            bool loose = p.Layout == ModLayout.Loose;
            var s = new StringBuilder(p.Name + "\n");
            if (p.Author.Trim().Length > 0) s.Append("by " + p.Author.Trim() + "\n");
            if (p.About.Trim().Length > 0) s.Append("\n" + p.About.Trim().Replace("\r", "") + "\n");
            s.Append("\nWHAT IS INSIDE\n");
            foreach (var g in p.Files.GroupBy(f => f.Kind))
            {
                var names = g.Select(f => f.Name).ToList();
                s.Append("- " + ModFile.KindNames[(int)g.Key].Split('(')[0].Trim() + ": " + (names.Count <= 12 ? string.Join(", ", names) : names.Count + " files") + "\n");
            }
            if (p.Needs.Count > 0) s.Append("\nMade on a game with these mods: " + string.Join(", ", p.Needs) + ".\nYou may need them too.\n");

            bool music = p.Files.Any(f => f.Kind == ModKind.Music);
            s.Append("\nINSTALL\n1. Close the game.\n");
            if (loose)
            {
                s.Append("2. Keep a copy of your game's data folder. Files with the same names are replaced.\n3. Copy the folders in here into the game folder (the one with master.dat).\n");
                if (p.Files.Any(f => GameList.MustBeReadOnly(f.Rel))) s.Append("4. Make the .pro files in data\\proto\\items and data\\proto\\critters read-only (right click, Properties).\n   If they are not, the game deletes them when it starts.\n");
            }
            else
                s.Append("2. Copy the folders in here into the game folder (the one with master.dat).\n3. Open mods\\mods_order.txt with a text editor and add this line at the end:\n\n" + p.Name + "\n\n"
                    + "This needs sfall 4.4 or newer (or 3.8.40 or newer). Later lines win over earlier ones.\nFiles in the game's data folder win over every mod.\n");
            s.Append("Start a new game. A saved game keeps the maps it has already visited.\n");
            if (music) s.Append("The music goes to sound\\music. If a map stays silent, copy it to the folder after music_path1 in fallout2.cfg.\n");
            List<string> shared = p.Files.Where(f => f.Shared).Select(f => f.Name).ToList();
            if (shared.Count > 0) s.Append("\nOTHER MODS\nThese files replace the whole file of the game: " + string.Join(", ", shared) + ".\nA mod that brings one of them too does not fit together with this one.\n");

            s.Append("\nREMOVE\n");
            if (!loose) s.Append("Delete the line " + p.Name + " from mods\\mods_order.txt, and the folder mods\\" + p.Name + ".\n");
            List<string> single = p.Files.Where(f => loose || f.AtRoot).Select(f => p.PlaceOf(f).Replace('/', '\\')).ToList();
            if (single.Count > 0) s.Append((loose ? "Delete these files, and put your own copies back:\n" : "Delete these files too:\n") + string.Join("\n", single) + "\n");
            s.Append("Delete " + p.ReadmeName + ".\nSaved games made with the mod may not work without it.\n");
            return s.ToString();
        }
    }
}
