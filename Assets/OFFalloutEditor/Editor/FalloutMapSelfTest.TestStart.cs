using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for "Test from here": the place, the things the player gets, and that Restore takes all away.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTestStart()
        {
            FalloutMap map = FalloutMap.CreateNew("HERE.MAP", FalloutGame.Fallout2);
            var t = new TestStart { Hex = 12345, Level = 0 };
            int was = map.EnteringTile;
            FalloutMap copy = FalloutMapIO.ReadBytes(t.MapFor(map, null));
            Check(copy.EnteringTile == 12345 && map.EnteringTile == was && !t.GivesThings, "Test from here: only the test copy of the map starts on the hex");
            t.Equip = true;
            t.Items.Add(new TestAmount { Id = 127, Value = 2 });
            t.Items.Add(new TestAmount { Id = DialogueRules.ProtoCaps, Value = 500 });
            t.Skills.Add(new TestAmount { Id = 13, Value = 120 });
            t.Special.Add(new TestAmount { Id = 0, Value = 9 });
            t.Globals.Add(new TestAmount { Id = 5, Value = 3 });
            t.Xp = 1000;
            Check(t.Problems(map, 10).Count == 0 && t.GivesThings, "Test from here: a complete setup has no problems");
            var bad = new TestStart { Hex = 50000, Equip = true, Items = { new TestAmount() }, Skills = { new TestAmount { Id = 1, Value = 999 } }, Globals = { new TestAmount { Id = 10 } } };
            Check(bad.Problems(map, 10).Count == 4, "Test from here: a hex off the map, no item, a skill of 999 and an unknown variable are found");
            string dir = Path.Combine(Path.GetTempPath(), "of_teststart_" + Guid.NewGuid().ToString("N")), file = Path.Combine(dir, "data", "scripts", "gl_shtst.int");
            Directory.CreateDirectory(dir);
            try
            {
                GameTestRunner.WriteTestFile(dir, file, null);
                bool none = !GameTestRunner.HasSavedConfig(dir);
                GameTestRunner.WriteTestFile(dir, file, new byte[] { 1 });
                GameTestRunner.WriteTestFile(dir, file, new byte[] { 2 });
                bool there = File.ReadAllBytes(file)[0] == 2;
                GameTestRunner.WriteTestFile(dir, file, null);
                bool off = !File.Exists(file);
                GameTestRunner.WriteTestFile(dir, file, new byte[] { 3 });
                GameTestRunner.RestoreConfig(dir, out _);
                Check(none && there && off && !File.Exists(file) && !GameTestRunner.HasSavedConfig(dir), "Test from here: the script of a test is replaced, taken away, and gone after Restore");
            }
            finally { Directory.Delete(dir, true); }
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) return;
            var did = new List<string>();
            int time = 302500;
            object World(string name, List<object> a)
            {
                switch (name)
                {
                    case "game_time": return time;
                    case "dude_obj": return "<dude>";
                    case "create_object_sid": return "<" + a[0] + ">";
                    case "get_critter_stat": return 5;
                    case "has_skill": return 40;
                    default: did.Add(name + " " + string.Join(" ", a)); return 0;
                }
            }
            byte[] made = t.Compile(sslc);
            new ScriptPlayer(ScriptCode.Read(made), 1, 1, n => "") { World = World }.Do("start");
            string got = string.Join("; ", did);
            did.Clear();
            time = 400000;
            new ScriptPlayer(ScriptCode.Read(made), 1, 1, n => "") { World = World }.Do("start");
            Check(got == "set_global_var 5 3; set_critter_stat <dude> 0 4; critter_mod_skill <dude> 13 80; add_mult_objs_to_inven <dude> <127> 2; item_caps_adjust <dude> 500; give_exp_points 1000; move_to <dude> 12345 0" && did.Count == 0,
                "Test from here: the script gives all of it in a new game, and nothing in a game loaded later (" + got + ")");
        }
    }
}
