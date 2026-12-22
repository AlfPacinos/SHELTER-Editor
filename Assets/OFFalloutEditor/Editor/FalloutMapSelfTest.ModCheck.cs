using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for "Check my mod" and for following a quest through the scripts.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void Finish(IEnumerator<string> run) { while (run.MoveNext()) { } }

        private static void TestModCheck(string root)
        {
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (!string.IsNullOrEmpty(sslc) && File.Exists(sslc)) TestMadeMod(sslc);
            if (!Directory.Exists(root)) return;
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                var c = new ModCheck(fs, CompatibilityOptions.None, null, null);
                Finish(c.Run(true));
                int maps = c.Findings.Where(f => f.Error && f.IsMap).Select(f => f.Where).Distinct().Count(), scripts = c.Findings.Where(f => f.Error && f.Where.EndsWith(".INT")).Select(f => f.Where).Distinct().Count();
                Check(c.Maps > 150 && c.Scripts > 1000 && maps * 20 < c.Maps && scripts * 50 < c.Scripts, "Check my mod: the game itself passes, but for " + maps + " of " + c.Maps + " maps and " + scripts + " of " + c.Scripts + " scripts");
                QuestBook book = QuestBook.Load(fs);
                GameNames names = GameNames.Load(fs);
                int bad = book.Quests.Count(q => c.Paths.Of(q, names.GlobalStarts[q.Gvar]).Problems.Any(p => p.StartsWith("No script") || p.StartsWith("It can") || p.StartsWith("The Pip")));
                Check(book.Quests.Count > 100 && bad * 20 < book.Quests.Count, "Quest check: the game's own quests can be done, but for " + bad + " of " + book.Quests.Count);
            }
        }

        /// <summary>A small game with one map and one script that are wrong in every way the check knows.</summary>
        private static void TestMadeMod(string sslc)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_modcheck_" + Guid.NewGuid().ToString("N")), data = Path.Combine(dir, "data");
            try
            {
                WriteTestDat(Path.Combine(dir, "master.dat"), "maps/one.map", "X");
                foreach (string sub in new[] { "scripts", "maps", "text/english/dialog", "text/english/game", "data" }) Directory.CreateDirectory(Path.Combine(data, sub));
                File.WriteAllText(Path.Combine(data, "scripts", "scripts.lst"), "obj_dude.int ; x # local_vars=0\r\nmybad.int ; x # local_vars=0\r\n");
                File.WriteAllText(Path.Combine(data, "data", "vault13.gam"), "GAME_GLOBAL_VARS:\r\nGVAR_A :=0; // (0)\r\nGVAR_B :=0; // (1)\r\n");
                File.WriteAllText(Path.Combine(data, "data", "quests.txt"), "1500, 100, 1, 1, 5\r\n");
                File.WriteAllText(Path.Combine(data, "data", "maps.txt"), "[Map 000]\r\nlookup_name=A\r\nmap_name=mine\r\n");
                File.WriteAllText(Path.Combine(data, "text/english/game", "quests.msg"), "{100}{}{Do it.}\r\n");
                File.WriteAllText(Path.Combine(data, "text/english/dialog", "mybad.msg"), "{100}{}{Hello}\r\n");
                string ssl = Path.Combine(dir, "mybad.ssl");
                File.WriteAllText(ssl, "variable x;\r\nprocedure start;\r\nprocedure talk_p_proc;\r\nprocedure start begin end\r\nprocedure talk_p_proc begin\r\n   display_msg(message_str(2, 100)); display_msg(message_str(2, 101));\r\n   if (global_var(1) == 4) then set_global_var(1, 3);\r\n   set_global_var(7, 1); x := create_object_sid(9999, 0, 0, -1); load_map(12, 0);\r\nend\r\n");
                DialogueExport.RunCompiler(sslc, ssl, Path.Combine(data, "scripts", "mybad.int"), out bool ok);
                FalloutMap map = FalloutMap.CreateNew("MINE.MAP", FalloutGame.Fallout2);
                map.ScriptIndex = 40;
                File.WriteAllBytes(Path.Combine(data, "maps", "mine.map"), FalloutMapIO.WriteBytes(map));
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                {
                    var c = new ModCheck(fs, CompatibilityOptions.None, null, null);
                    Finish(c.Run());
                    string all = string.Join(" | ", c.Findings.Select(f => f.Where + ": " + f.Text));
                    string[] must = { "line 101 of mybad.msg", "prototype 9999", "map number 12", "global variable 7", "number 39", "can never be done", "asks for stage 4" };
                    string lost = string.Join(", ", must.Where(m => !all.Contains(m)));
                    Check(ok && c.Maps == 1 && c.Scripts == 1 && c.Quests == 1 && lost.Length == 0 && !all.Contains("line 100"), "Check my mod: every planted mistake is found" + (lost.Length == 0 ? "" : ", but not " + lost + " in: " + all));
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }
    }
}
