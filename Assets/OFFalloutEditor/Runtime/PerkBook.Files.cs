using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Where the perks of a game stand on the disk, what is wrong with them, and how they are told in words.</summary>
    public sealed partial class PerkBook
    {
        public const string PictureList = "art/skilldex/skilldex.lst";
        private const string Fresh = "; Perks changed or added with S.H.E.L.T.E.R.\r\n\r\n[Perks]\r\nEnable=1\r\n\r\n[Traits]\r\nEnable=0\r\n";

        /// <summary>The folder with ddraw.ini, and the file in it that PerksFile names or will name.</summary>
        public string Home { get; private set; }
        public string File { get; private set; }
        /// <summary>Whether ddraw.ini tells the game to read the file.</summary>
        public bool SwitchedOn { get; private set; }
        /// <summary>The program the rules were read from; empty when none was found.</summary>
        public string TableFrom { get; private set; } = "";
        public string FullPath { get { return Path.Combine(Home, File); } }
        private static string DdrawOf(string home) { return Path.Combine(home, "ddraw.ini"); }

        /// <summary>The folders the game runs from: of a project, those of its sources.</summary>
        private static List<string> Folders(GameFileSystem fs)
        {
            IEnumerable<string> all = fs.IsProject ? ProjectFile.ReadEntries(fs.GameRoot).Where(e => e.Enabled).Select(e => e.Path)
                : new[] { fs.GameRoot, fs.GameUnder };
            return all.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)).ToList();
        }

        private static string SettingOf(string home)
        {
            string file = DdrawOf(home);
            string named = System.IO.File.Exists(file) ? IniText.Read(System.IO.File.ReadAllBytes(file)).Get("Misc", "PerksFile") ?? "" : "";
            return named.Split(';')[0].Trim().TrimStart('.', '\\', '/');
        }

        /// <summary>The home and the name of the file, the copy to read, and whether the game reads it.</summary>
        private static (string Home, string File, string Path, bool On) Place(GameFileSystem fs, List<string> folders)
        {
            string game = folders.FirstOrDefault(f => System.IO.File.Exists(DdrawOf(f))) ?? folders.FirstOrDefault() ?? fs.GameRoot;
            string named = SettingOf(game), file = named.Length > 0 ? named : Directory.Exists(Path.Combine(game, "sfall")) ? "sfall\\Perks.ini" : "Perks.ini";
            string home = fs.IsProject ? fs.GameRoot : game, path = Path.Combine(home, file);
            bool own = fs.IsProject && System.IO.File.Exists(path);
            // A project begins with the perks its game plays with.
            if (fs.IsProject && !own && named.Length > 0) path = Path.Combine(game, file);
            return (home, file, path, own || named.Length > 0);
        }

        public static PerkBook Load(GameFileSystem fs)
        {
            List<string> folders = Folders(fs);
            var (home, file, path, on) = Place(fs, folders);
            IniText ini = System.IO.File.Exists(path) ? IniText.Read(System.IO.File.ReadAllBytes(path)) : new IniText(Fresh);
            // A mod may stand in the folder of its game, which has the program.
            int[][] table = PerkTable.Find(folders.Concat(folders.Select(Path.GetDirectoryName).Where(f => f != null && GameFolder.Holds(f))), out string from);
            var names = new SortedDictionary<int, string>();
            var texts = new SortedDictionary<int, string>();
            GameNames.ReadMsg(fs, "text/english/game/perk.msg", 101, 101 + PerkTable.Count, names);
            GameNames.ReadMsg(fs, "text/english/game/perk.msg", 1101, 1101 + PerkTable.Count, texts);
            return new PerkBook(ini, table, names, texts) { Home = home, File = file, SwitchedOn = fs.IsProject || on, TableFrom = from };
        }

        /// <summary>The names the game shows: those of the .ini win, and the new perks join the list.</summary>
        public static void AddNames(GameFileSystem fs, SortedDictionary<int, string> into)
        {
            if (fs.IsFallout1) return;
            var place = Place(fs, Folders(fs));
            if (!place.On || !System.IO.File.Exists(place.Path)) return;
            var book = new PerkBook(IniText.Read(System.IO.File.ReadAllBytes(place.Path)), null, into, into);
            if (!book.Enabled) return;
            foreach (int id in book.Ids()) if (book.Name(id).Length > 0) into[id] = book.Name(id);
        }

        /// <summary>Writes the .ini, and with switchOn the line in ddraw.ini that makes the game read it. Old copies are kept.</summary>
        public void Save(bool switchOn)
        {
            SwitchOn();
            string ddraw = DdrawOf(Home);
            IniText settings = null;
            if (switchOn && !SwitchedOn)
            {
                if (!System.IO.File.Exists(ddraw)) throw new FileNotFoundException("There is no ddraw.ini in " + Home + ". Perks can only be changed in a game with sfall or Fallout 2 CE.");
                settings = IniText.Read(System.IO.File.ReadAllBytes(ddraw));
                if (!settings.Has("Misc")) settings.Add("Misc", s => false, "");
                settings.Set("Misc", "PerksFile", File);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(FullPath));
            SafeFile.Write(FullPath, ini.Write(), true);
            if (settings == null) return;
            SafeFile.Write(ddraw, settings.Write(), true);
            SwitchedOn = true;
        }

        /// <summary>For an older state from Undo: the file on the disk is still switched on.</summary>
        public void StandsLike(PerkBook now) { SwitchedOn |= now.SwitchedOn; }

        /// <summary>What the game could not read or show.</summary>
        public List<string> Problems(int pictures)
        {
            var bad = new List<string>();
            foreach (int id in Ids().Where(i => IsNew(i) || Changed(i)))
            {
                string name = Name(id), who = "Perk " + id + (name.Length > 0 ? ", " + name : "") + ": ";
                if (name.Trim().Length == 0) bad.Add(who + "it has no name.");
                // Only the texts of this file count: those of perk.msg are the business of the game.
                string ownName = ini.Get(Part(id), "Name") ?? "", ownText = ini.Get(Part(id), "Desc") ?? "";
                if ((ownName + ownText).Any(c => c > 255)) bad.Add(who + "the game cannot show some letters of its texts.");
                if ((ownName + ownText).Contains(";")) bad.Add(who + "take the ; out of its texts. What stands behind it can get lost.");
                if (ownName.Length > LongestName || ownText.Length > LongestText) bad.Add(who + "its texts are too long for the game.");
                int picture = Value(id, "Image", 0);
                if (pictures > 0 && (picture < 0 || picture >= pictures)) bad.Add(who + "the game has no picture " + picture + ".");
                if (CanBePicked(id) && Value(id, "Type", 0) != 0 && Value(id, "Skill2", -1) == -1 && (Value(id, "Type", 0) == 2 || Value(id, "Skill1", -1) == -1))
                    bad.Add(who + "nobody can get it, because its second rule is empty.");
            }
            return bad;
        }

        /// <summary>What the player needs, in words. The names of skills and variables come from the game.</summary>
        public string Needs(int id, GameNames names)
        {
            if (Value(id, "Ranks") == null) return "";
            if (!CanBePicked(id)) return FromTheGame(id) && Value(id, "Ranks", 0) <= 0 ? "Not offered at a new level. The game gives it" : "Switched off: nobody can pick it";
            var all = new List<string> { "Level " + Math.Max(1, Value(id, "Level", 1)) };
            for (int i = 0; i < 7; i++)
            {
                int v = Value(id, PerkTable.Keys[10 + i], 0);
                if (v != 0) all.Add(GameNames.Special[i] + (v > 0 ? " " + v : " less than " + -v));
            }
            string Rule(string key)
            {
                int what = Value(id, key, -1), v = Value(id, key + "Mag", 0);
                if (what == -1) return null;
                string who = (what & GlobalMark) != 0 ? names.Global(what & ~GlobalMark) : names.Skill(what);
                return who + (v >= 0 ? " " + v + ((what & GlobalMark) != 0 ? "" : "%") : " less than " + -v);
            }
            int mode = Value(id, "Type", 0);
            string first = Rule("Skill1"), second = mode == 0 ? null : Rule("Skill2");
            if (first != null || second != null) all.Add(string.Join(mode == 1 ? " or " : ", ", new[] { first, second }.Where(r => r != null)));
            return string.Join(", ", all);
        }
    }
}
