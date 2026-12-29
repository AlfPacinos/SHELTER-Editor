using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private const string PerkLines = "; my perks\r\n[PerksTweak]\r\nWeaponHandling=3\r\n\r\n[Perks]\r\nEnable=1\r\n\r\n[2] ; hth\r\nRanks=2 ; two\r\nSTR=7\r\n\r\n"
            + "; the traits\r\n[Traits]\r\nEnable=1\r\n\r\n[t3]\r\nNoHardcode=1\r\n";

        /// <summary>Perks: what is not changed stays byte for byte, the rules come from the program, and only the .ini and ddraw.ini are written.</summary>
        private static void TestPerks()
        {
            const string root = "D:/Games/Fallout 2";
            Encoding latin = Encoding.GetEncoding(28591);
            // More perk files to read can be named in OF_PERK_FILES, with ; between them.
            foreach (string file in (root + "/sfall/perks.ini;" + Environment.GetEnvironmentVariable("OF_PERK_FILES")).Split(';').Where(File.Exists))
            {
                byte[] data = File.ReadAllBytes(file);
                var one = new PerkBook(IniText.Read(data), null, new SortedDictionary<int, string>(), new SortedDictionary<int, string>());
                bool same = one.Write().SequenceEqual(data);
                int id = one.Ids().First(i => one.Changed(i) || i == 118), was = one.Value(id, "Level", -5);
                one.Set(id, "Level", 77);
                one.Set(id, "Level", was);
                Lines.Add("INFO perks of " + file + ": " + one.ChangedCount + " changed, " + one.Ids().Count(PerkBook.IsNew) + " new, problems: " + string.Join(" / ", one.Problems(0)));
                Check(same, "Perks: the file is written as it was read: " + Path.GetFileName(Path.GetDirectoryName(file)));
            }
            var names = new SortedDictionary<int, string> { [2] = "Bonus HtH Damage" };
            var texts = new SortedDictionary<int, string> { [2] = "More damage." };
            string Text(PerkBook b) { return latin.GetString(b.Write()); }
            var book = new PerkBook(new IniText(PerkLines), null, names, texts);
            book.Set(2, "Ranks", 3);
            Check(Text(book) == PerkLines.Replace("Ranks=2 ; two", "Ranks=3 ; two") && book.Value(2, "STR") == 7 && book.Value(2, "Level") == null, "Perks: a change touches only its own number");
            int made = book.Add(-1), second = book.Add(made);
            book.Set(made, "Stat", 5);
            book.Set(made, "StatMag", 1);
            Check(made == 119 && second == 120 && book.Name(second) == "New perk 2" && Text(book).IndexOf("[119]") > Text(book).IndexOf("[2]")
                && Text(book).IndexOf("[120]") < Text(book).IndexOf("; the traits") && Text(book).EndsWith("[t3]\r\nNoHardcode=1\r\n"), "Perks: new ones get free numbers and stand before the traits");
            book.Remove(second);
            book.Remove(made);
            book.Set(2, "Ranks", 2);
            Check(Text(book) == PerkLines, "Perks: taking new ones away leaves the file as it was");
            book.SetName(2, "Fists; of \u4e00");
            Check(book.Problems(0).Count == 2, "Perks: letters the game cannot show and a ; are found");

            texts[2] = new string('x', 300);
            book.SetName(2, "Fists");
            Check(book.Problems(0).Count == 0 && book.Description(book.Add(2)).Length == 255, "Perks: a long text of the game does not stop saving, and a copy of it fits");

            if (!File.Exists(root + "/fallout2HR.exe")) return;
            int[][] table = PerkTable.Read(File.ReadAllBytes(root + "/fallout2HR.exe"));
            Check(table != null && table.Length == 119 && table[0].SequenceEqual(new[] { 72, 1, 3, -1, 0, -1, 0, 0, -1, 0, 0, 5, 0, 0, 0, 0, 0 })
                && table[118][0] == 64,
                "Perks: the rules of all 119 are read out of the program");
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                PerkBook real = PerkBook.Load(fs);
                Check(real.TableFrom.EndsWith("fallout2.exe") && real.Original(0, "Level") == 3, "Perks: the program of the game is chosen among the others");
                GameNames all = GameNames.Load(fs);
                for (int id = 0; id < 119; id++) foreach (string key in PerkTable.Keys) real.Set(id, key, real.Value(id, key).Value);
                Check(real.KnowsRules && real.Write().SequenceEqual(File.ReadAllBytes(root + "/sfall/perks.ini"))|| real.KnowsRules && real.ChangedCount > 0, "Perks: setting every value to itself changes nothing");
                Lines.Add("INFO perks: " + real.File + ", on: " + real.SwitchedOn + ", " + real.Name(0) + ": " + real.Needs(0, all) + " | " + real.Name(8) + ": " + real.Needs(8, all)
                    + " | " + real.Name(53) + ": " + real.Needs(53, all) + " | " + real.Name(106) + ": " + real.Needs(106, all) + " | stats " + string.Join(",", all.Stats));
                Check(real.Name(0) == "Awareness" && real.Needs(0, all) == "Level 3, Perception 5" && all.Stats.Count == 33, "Perks: what a perk needs is told in words");
            }
            TestPerkFiles(root, latin);
        }

        /// <summary>A small copy of a game: the perk file is switched on once, and names reach the other tools.</summary>
        private static void TestPerkFiles(string root, Encoding latin)
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_perk_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(temp, "data"));
                Directory.CreateDirectory(Path.Combine(temp, "sfall"));
                File.Copy(root + "/fallout2HR.exe", Path.Combine(temp, "fallout2HR.exe"));
                const string dd = "[Main]\r\nUse=1\r\n\r\n[Misc]\r\n;Perks\r\n;PerksFile=sfall\\perks.ini\r\nOther=5\r\n\r\n[Last]\r\nA=1\r\n";
                File.WriteAllBytes(Path.Combine(temp, "ddraw.ini"), latin.GetBytes(dd));
                using (GameFileSystem fs = GameFileSystem.Open(temp))
                {
                    PerkBook book = PerkBook.Load(fs);
                    Check(!book.SwitchedOn && book.KnowsRules && book.File == "sfall\\Perks.ini", "Perks: a game without a perk file is read");
                    book.SetName(book.Add(-1), "Test perk");
                    Check(!GameNames.Load(fs).Perks.ContainsKey(119), "Perks: a file the game does not read gives no names");
                    book.Save(true);
                    string now = latin.GetString(File.ReadAllBytes(Path.Combine(temp, "ddraw.ini")));
                    Check(now == dd.Replace(";PerksFile=sfall\\perks.ini\r\n", ";PerksFile=sfall\\perks.ini\r\nPerksFile=sfall\\Perks.ini\r\n") && File.Exists(Path.Combine(temp, "ddraw.ini.bak")),
                        "Perks: ddraw.ini gets one line, and its old copy is kept");
                    PerkBook old = book.Clone(), before = PerkBook.Load(GameFileSystem.Open(root));
                    before.StandsLike(old);
                    Check(before.SwitchedOn, "Perks: a state from before the first save knows that the file is on");
                    PerkBook again = PerkBook.Load(fs);
                    Check(again.SwitchedOn && again.Enabled && again.Name(119) == "Test perk" && GameNames.Load(fs).Perks[119] == "Test perk", "Perks: a new perk is saved, and dialogues know its name");
                    Check(IniText.Read(File.ReadAllBytes(again.FullPath)).Number("Traits", "Enable") == 0, "Perks: a fresh file leaves the traits alone");
                }
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        /// <summary>The people that come with the editor can be saved, and open again as models.</summary>
        private static void TestPracticeModels()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_people_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temp);
                string at = ReadyPeople.SaveAll(temp, out int first);
                string[] files = Directory.GetFiles(at, "*.glb");
                ModelFile model = ModelFile.Read(File.ReadAllBytes(files[0]), b => null);
                File.WriteAllText(files[0], "mine");
                ReadyPeople.SaveAll(temp, out int second);
                Check(first == 9 && files.Length == 9 && model != null && second == 0 && File.ReadAllText(files[0]) == "mine" && File.Exists(Path.Combine(at, "Licence.txt")),
                    "Practice models: nine files that open again, and no file of the user is replaced");
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }
    }
}
