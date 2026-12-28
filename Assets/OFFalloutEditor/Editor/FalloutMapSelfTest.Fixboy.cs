using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private const string Recipes = "[Main]\r\nhotkey=29+46\r\n\r\n; [Recipe EXAMPLE]\r\n\r\n; FOOD\r\n\r\n[Recipe SOUP] ; warm\r\noutput=627\r\npic_w=69\r\ngvar=CRFT_FOD\r\ntime=30                 ; half an hour\r\ncategory=1\r\ntool1=4|236             ; a knife\r\ntool2=75\r\nskill1=6+17:90          ; both\r\ninput1=535:1|536:2      ; fish\r\ninput2=106:1\r\n\r\n; DRUGS\r\n[Recipe STIM]\r\noutput=40:3\r\ncategory=2\r\ninput1=71:1\r\n\r\n; the end\r\n";

        /// <summary>The Fix-Boy recipes keep every byte that was not changed, and the settings file a mod names is used.</summary>
        private static void TestFixboy()
        {
            Encoding latin = Encoding.GetEncoding(28591);
            string Text(FixboyBook b) { return latin.GetString(b.Write()); }
            FixboyBook book = FixboyBook.Read(latin.GetBytes(Recipes));
            FixboyRecipe soup = book.Recipes[0], stim = book.Recipes[1];
            Check(book.Recipes.Count == 2 && Text(book) == Recipes && FixboyBook.Read(latin.GetBytes(Recipes.Replace("\r\n", "\n"))).Write().Length == Recipes.Replace("\r\n", "\n").Length, "Fix-Boy: the recipe file comes back byte for byte");
            Check(soup.Output.Pid == 627 && soup.Output.Count == 1 && stim.Output.Count == 3 && soup.Items("tool").Count == 2 && soup.Items("tool")[0].Count == 2 && soup.Items("input")[0][1].Count == 2 && soup.Skills[0].Skills.SequenceEqual(new[] { 6, 17 }) && soup.Skills[0].Least == 90 && soup.Number("time") == 30,
                "Fix-Boy: output, tools, skills, components and time are read");
            soup.SetNumber("time", 45);
            var inputs = soup.Items("input");
            inputs.RemoveAt(1);
            inputs.Add(new List<FixboyItem> { new FixboyItem { Pid = 81, Count = 5 } });
            soup.SetItems("input", inputs);
            Check(Text(book) == Recipes.Replace("time=30                 ; half an hour", "time=45").Replace("input2=106:1", "input2=81:5"), "Fix-Boy: a change touches only its own line");
            FixboyRecipe copy = book.Add(soup, 0), fresh = book.Add(null, 2);
            fresh.Output = new FixboyItem { Pid = 41, Count = 2 };
            fresh.SetItems("input", new List<List<FixboyItem>> { new List<FixboyItem> { new FixboyItem { Pid = 40, Count = 1 } } });
            FixboyBook again = FixboyBook.Read(book.Write());
            Check(copy.Name == "SOUP_2" && again.Recipes.Select(r => r.Name).SequenceEqual(new[] { "SOUP", "SOUP_2", "STIM", "NEW_RECIPE" }) && again.Recipes[3].Output.Count == 2 && again.Recipes[3].Number("category") == 2 && again.Validate(p => "item").Count == 0, "Fix-Boy: copied and new recipes are written behind their category and read back");
            book.Remove(stim);
            Check(Text(book).Contains("; DRUGS") && !Text(book).Contains("STIM") && Text(book).EndsWith("; the end\r\n"), "Fix-Boy: deleting a recipe keeps the heading above it");
            fresh.Set("gvar", "SHORT");
            fresh.Rename("SOUP");
            Check(book.Validate(p => p == 41 ? null : "item").Count >= 3, "Fix-Boy: a double name, an unknown item and a wrong variable name are found");
            Check(!ModFile.Never(FixboyBook.File) && ModFile.Never("config/other.ini") && ModFile.KindOf(FixboyBook.File) == ModKind.List, "Fix-Boy: Export as a mod takes the recipes, and no other settings file");

            const string root = "D:/Games/Fallout 2";
            if (Directory.Exists(root))
                using (GameFileSystem fs = GameFileSystem.Open(root))
                    if (FixboyBook.Installed(fs))
                    {
                        ProtoDatabase db = ProtoDatabase.Load(fs);
                        FixboyBook real = FixboyBook.Load(fs);
                        List<string> wrong = real.Validate(p => db.TryGet(p, out ProtoInfo i) ? i.Name : null);
                        foreach (FixboyRecipe r in real.Recipes) { r.SetItems("input", r.Items("input")); r.SetItems("tool", r.Items("tool")); r.Skills = r.Skills; r.Output = r.Output; }
                        Lines.Add("INFO Fix-Boy of the game: " + real.Recipes.Count + " recipes, " + real.Categories.Count + " categories, problems: " + string.Join(" | ", wrong));
                        Check(real.Recipes.Count > 40 && real.Categories.Count == 11 && real.Write().SequenceEqual(fs.ReadFile(FixboyBook.File)), "Fix-Boy: all recipes of the installed mod come back byte for byte, also after writing every value again");
                    }
            TestOwnSettings();
        }

        /// <summary>Fallout Nevada, Sonora and others name their own settings file in ddraw.ini.</summary>
        private static void TestOwnSettings()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_cfg_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestText(Path.Combine(temp, "ddraw.ini"), "[Misc]\r\nConfigFile=nevada.cfg\r\n");
                WriteTestText(Path.Combine(temp, "fallout2.cfg"), "[system]\r\nmaster_patches=wrong\r\n");
                WriteTestText(Path.Combine(temp, "nevada.cfg"), "[system]\r\nmaster_dat=first.dat\r\ncritter_dat=missing.dat\r\nmaster_patches=mine\r\n");
                WriteTestText(Path.Combine(temp, "mine", "text", "a.txt"), "MINE");
                WriteTestText(Path.Combine(temp, "wrong", "text", "b.txt"), "WRONG");
                WriteTestDat(Path.Combine(temp, "first.dat"), "maps/one.map", "FIRST");
                WriteTestDat(Path.Combine(temp, "master.dat"), "maps/two.map", "OTHER");
                WriteTestDat(Path.Combine(temp, "critter.dat"), "maps/three.map", "CRITTER");
                using (GameFileSystem fs = GameFileSystem.Open(temp))
                    Check(fs.HasMaster && fs.FileExists("text/a.txt") && !fs.FileExists("text/b.txt") && fs.FileExists("maps/one.map") && !fs.FileExists("maps/two.map") && fs.FileExists("maps/three.map"),
                        "Game folder: the settings file named in ddraw.ini is used, with its folders and archives");
                // sfall 5: name=1 is on, a lower line wins, and a .dat that is not named is loaded below them.
                WriteTestText(Path.Combine(temp, "mods", "mods_order.ini"), "; note\r\none.dat=1\r\ntwo.dat=1\r\noff.dat=0\r\n");
                foreach (string m in new[] { "one", "two", "off", "wild" }) WriteTestText(Path.Combine(temp, "mods", m + ".dat", "text", "m.txt"), m);
                WriteTestText(Path.Combine(temp, "mods", "wild.dat", "text", "w.txt"), "wild");
                using (GameFileSystem fs = GameFileSystem.Open(temp))
                    Check(Encoding.ASCII.GetString(fs.ReadFile("text/m.txt")) == "two" && fs.FileExists("text/w.txt") && fs.ModNames.Count == 3, "Mods: mods_order.ini of sfall 5 is read in its order (" + string.Join(", ", fs.ModNames) + ")");
                ModOrder.SetOn(temp, "off.dat", true);
                ModOrder.SetOn(temp, "one.dat", false);
                Check(File.ReadAllText(Path.Combine(temp, "mods", "mods_order.ini")) == "; note\r\ntwo.dat=1\r\noff.dat=1\r\n" && !File.Exists(Path.Combine(temp, "mods", "mods_order.txt")), "Mods: switching a mod on or off keeps the other lines of mods_order.ini");
                File.Delete(Path.Combine(temp, "first.dat")); File.Delete(Path.Combine(temp, "master.dat"));
                using (GameFileSystem fs = GameFileSystem.Open(temp)) Check(!fs.HasMaster && fs.HasArchives, "Game folder: an add-on without its game is told apart");
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
            TestGameFolders();
        }
    }
}
