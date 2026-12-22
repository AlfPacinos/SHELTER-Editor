using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for using items on scenery: a rope on a well, a crowbar with a roll, bare hands, and the way into the game.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const int Rope = 127, Crowbar = 20;

        /// <summary>What the script asks and tells the game.</summary>
        private sealed class UseWorld
        {
            public readonly Dictionary<int, int> Locals = new Dictionary<int, int>(), Globals = new Dictionary<int, int>();
            public readonly List<string> Did = new List<string>();
            public int Holds, Skill;
            public bool RollWorks = true, ByPlayer = true;
            public readonly ScriptPlayer Play;

            public UseWorld(byte[] script, byte[] msg)
            {
                Dictionary<int, string> words = Words(DialogueDocument.Read("A.MSG", msg));
                Play = new ScriptPlayer(ScriptCode.Read(script), 1, 1, n => "") { World = (name, a) => Answer(name, a, words) };
            }

            public string Item(int pid) { Holds = pid; Did.Clear(); Play.Do("use_obj_on_p_proc"); return string.Join("; ", Did); }
            public string UseSkill() { Did.Clear(); Play.Do("use_skill_on_p_proc"); return string.Join("; ", Did); }
            public string Hands() { Did.Clear(); Play.Do("use_p_proc"); return string.Join("; ", Did); }

            private object Answer(string name, List<object> a, Dictionary<int, string> words)
            {
                int I(int i) { return a[i] is int n ? n : 0; }
                switch (name)
                {
                    case "dude_obj": return "<dude>";
                    case "self_obj": return "<self>";
                    case "source_obj": return ByPlayer ? "<dude>" : "<npc>";
                    case "obj_being_used_with": return "<item>";
                    case "action_being_used": return Skill;
                    case "obj_pid": return Holds;
                    case "local_var": return Locals.TryGetValue(I(0), out int v) ? v : 0;
                    case "set_local_var": Locals[I(0)] = I(1); return 0;
                    case "global_var": return Globals.TryGetValue(I(0), out int g) ? g : 0;
                    case "roll_vs_skill": return 1;
                    case "is_success": return RollWorks ? 1 : 0;
                    case "message_str": return words[I(1)];
                    case "script_overrides": Did.Add("handled"); return 0;
                    case "display_msg": Did.Add("says " + a[0]); return 0;
                    default:
                        if (name.StartsWith("gfade") || name == "rm_obj_from_inven" || name == "destroy_object" || name == "anim" || name == "load_map" || name == "move_to" || name.StartsWith("obj_") || name == "give_exp_points") { Did.Add(name + " " + string.Join(" ", a)); return 0; }
                        return null;
                }
            }
        }

        /// <summary>A well: a rope is tied to it once, then bare hands lead down. A crowbar breaks it with a roll, once a quest is far enough.</summary>
        private static SceneryScript Well()
        {
            SceneryScript s = SceneryScript.Create("Well", "UWELL1");
            SceneryRule rope = s.Rules[0], down = s.AddRule(), bar = s.AddRule();
            rope.Pid = Rope; rope.Says = "You tie the rope."; rope.Change = ObjectChange.Picture; rope.Frame = 2;
            rope.Results.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = 50 });
            down.Pid = 0; down.Once = false; down.After = rope.Id; down.Goes = PlayerGoes.Map; down.Map = 7;
            bar.Pid = Crowbar; bar.UsedUp = false; bar.Check = CheckKind.SkillRoll; bar.CheckRef = 13; bar.Says = "It breaks."; bar.FailSays = "It does not move."; bar.Change = ObjectChange.Vanishes;
            bar.When.Add(new DialogueCondition { Kind = CondKind.GlobalVar, Ref = 5, Op = CondOp.AtLeast, Value = 2 });
            s.Look = "A deep well.";
            return s;
        }

        /// <summary>An object that has a script already: the uses come first, the rest goes on as before.</summary>
        private static void TestUsesOnScript(GameFileSystem fs, string sslc)
        {
            string dir = fs.DataFolder, ssl = Path.Combine(dir, "olddoor.ssl");
            File.WriteAllText(ssl, "variable used_item := 5;\r\nprocedure start;\r\nprocedure use_p_proc;\r\nprocedure use_skill_on_p_proc;\r\nprocedure start begin end\r\nprocedure use_p_proc begin\r\n   display_msg(\"old use\"); set_local_var(3, used_item);\r\nend\r\nprocedure use_skill_on_p_proc begin\r\n   script_overrides; display_msg(\"old skill\");\r\nend\r\n");
            DialogueExport.RunCompiler(sslc, ssl, Path.Combine(dir, "scripts", "olddoor.int"), out _);
            File.AppendAllText(Path.Combine(dir, "scripts", "scripts.lst"), "olddoor.int ; x # local_vars=2\r\n");
            SceneryScript s = SceneryScript.Create("Door", "UDOOR1");
            s.BaseName = "olddoor";
            SceneryRule fix = s.Rules[0], rope = s.AddRule();
            fix.Skill = 13; fix.Check = CheckKind.SkillRoll; fix.CheckRef = 13; fix.Says = "Fixed."; fix.FailSays = "No luck."; fix.Change = ObjectChange.Unlocks;
            rope.Pid = Rope; rope.Says = "Tied.";
            string report = s.Export(fs, sslc, out bool compiled), line = DialogueSetup.Lines(fs)[3];
            var w = new UseWorld(fs.ReadFile("scripts/udoor1.int"), fs.ReadFile("text/english/dialog/udoor1.msg")) { RollWorks = false, Skill = 13 };
            string fail = w.UseSkill(), other, done, again;
            w.RollWorks = true; done = w.UseSkill(); again = w.UseSkill();
            w.Skill = 9; other = w.UseSkill();
            string hands = w.Hands(), tied = w.Item(Rope);
            int kept = ScriptCode.Read(fs.ReadFile("scripts/udoor1.int")).Globals[0].First.Number;
            Check(compiled && DialogueSetup.LocalsOf(line) == 5 && fail == "handled; says No luck." && done == "handled; says Fixed.; obj_unlock <self>" && again == "handled; says old skill" && other == again && hands == "says old use" && kept == 5 && tied.EndsWith("says Tied."),
                "Items on scenery: a skill works on an object that had a script, and the old script goes on (" + line + "; " + fail + "; " + done + "; " + again + "; " + other + "; " + hands + "; " + kept + "; " + tied + ")");
        }

        private static void TestUses(string root)
        {
            SceneryScript s = Well();
            Check(s.Problems().Count == 0, "Items on scenery: a complete well has no problems (" + string.Join("; ", s.Problems()) + ")");
            SceneryScript bad = Well();
            bad.Rules[0].Pid = -1; bad.Rules[0].After = bad.Rules[1].Id; bad.Rules[2].Says = ""; bad.Rules[2].Change = ObjectChange.Nothing; bad.Rules[1].Map = -1;
            Check(bad.Problems().Count == 4, "Items on scenery: a missing item, a missing map, a use that does nothing and two that wait for each other are found (" + string.Join("; ", bad.Problems()) + ")");
            SceneryScript less = Well();
            less.Remove(less.Rules[0]);
            Check(less.Rules[0].After == 0 && less.AddRule().Id == 1 && less.Copy().Rules.Count == 3 && less.Copy().Rules[1].When.Count == 1, "Items on scenery: deleting one frees those that waited for it, and a copy is whole");
            Check(SceneryScript.FreeName("Well", new[] { "UWELL1.int ; x" }) == "UWELL2" && SceneryScript.FreeName("Long wooden door", new string[0]) == "ULONGW1" && SceneryScript.FreeName("12", new string[0]).Length <= 8, "Items on scenery: a new script gets a free name");
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) { Lines.Add("INFO set OF_SSLC to also test the script of an object"); return; }
            string dir = Path.Combine(Path.GetTempPath(), "of_uses_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestDat(Path.Combine(dir, "master.dat"), "maps/one.map", "X");
                Directory.CreateDirectory(Path.Combine(dir, "data", "scripts"));
                File.WriteAllText(Path.Combine(dir, "data", "scripts", "scripts.lst"), "obj_dude.int    ; player # local_vars=0\r\n");
                using (GameFileSystem fs = GameFileSystem.Open(dir)) TestUsesInGame(fs, s, sslc);
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static void TestUsesInGame(GameFileSystem fs, SceneryScript s, string sslc)
        {
            string report = s.Export(fs, sslc, out bool compiled);
            Check(compiled && s.ScriptIndex == 1, "Items on scenery: the script compiles and gets a line in the list" + (compiled ? "" : ": " + report));
            if (!compiled) return;
            byte[] script = fs.ReadFile("scripts/uwell1.int"), words = fs.ReadFile("text/english/dialog/uwell1.msg");
            string line = DialogueSetup.Lines(fs)[1];
            SceneryScript again = SceneryScript.Load(fs, "uwell1");
            Check(DialogueSetup.LocalsOf(line) == 1 && again.Rules.Count == 3 && again.Rules[0].Results.Count == 1 && SceneryScript.Load(fs, "other") == null, "Items on scenery: it can be opened again to change it, and other scripts are not taken for one");
            var wrong = new List<string>();
            void Is(string did, string should, string what) { if (did != should) wrong.Add(what + " (did: " + did + ")"); }
            var w = new UseWorld(script, words);
            Is(w.Hands(), "", "bare hands do nothing before the rope");
            Is(w.Item(99), "", "another item is left to the game");
            w.ByPlayer = false; Is(w.Item(Rope), "", "an NPC does not set it off"); w.ByPlayer = true;
            Is(w.Item(Rope), "handled; rm_obj_from_inven <dude> <item>; destroy_object <item>; says You tie the rope.; give_exp_points 50; anim <self> 1010 2", "the rope");
            Is(w.Item(Rope), "", "a second rope");
            Is(w.Hands(), "handled; load_map 7 0", "bare hands after the rope");
            Is(w.Hands(), "handled; load_map 7 0", "bare hands again");
            Is(w.Item(Crowbar), "", "the crowbar before the quest");
            w.Globals[5] = 2; w.RollWorks = false;
            Is(w.Item(Crowbar), "handled; says It does not move.", "a failed roll");
            w.RollWorks = true;
            Is(w.Item(Crowbar), "handled; says It breaks.; destroy_object <self>", "the crowbar");
            w.Did.Clear(); w.Play.Do("description_p_proc");
            Is(string.Join("; ", w.Did), "handled; says A deep well.", "looking at it");
            Check(wrong.Count == 0, "Items on scenery: the compiled script, played, does all it should" + (wrong.Count == 0 ? "" : ". NOT: " + string.Join("; ", wrong)));

            TestUsesOnScript(fs, sslc);

            // Every result and every condition that the screen offers.
            SceneryScript all = SceneryScript.Create("All", "UALL1");
            all.Rules[0].Pid = Rope;
            all.Rules[0].Results.AddRange(SceneryScript.Does.Select(Sample));
            all.Rules[0].When.AddRange(SceneryScript.Asks.Select(Sample));
            foreach (ObjectChange c in Enum.GetValues(typeof(ObjectChange))) { SceneryRule r = all.AddRule(); r.Pid = Crowbar; r.Says = "x"; r.Change = c; r.Goes = PlayerGoes.Hex; r.Hex = 100; r.Check = CheckKind.StatRoll; }
            report = all.Problems().Count > 0 ? string.Join("; ", all.Problems()) : all.Export(fs, sslc, out compiled);
            Check(compiled && all.ScriptIndex == 4, "Items on scenery: every result and condition on offer compiles" + (all.ScriptIndex == 4 ? "" : ": " + report));
        }
    }
}
