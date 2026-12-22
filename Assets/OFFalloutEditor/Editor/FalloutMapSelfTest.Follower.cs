using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for an NPC that becomes a follower: the test talk, the compiled script played in a small world, and the companion list.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>What the follower script asks the game about, kept simple: hexes are numbers on a line.</summary>
        private sealed class FollowerWorld
        {
            public readonly Dictionary<int, int> Locals = new Dictionary<int, int>();
            public readonly List<string> Party = new List<string>(), Replies = new List<string>(), Did = new List<string>();
            private readonly Dictionary<string, string> goes = new Dictionary<string, string>();
            private readonly Dictionary<int, string> words;
            public int Team = 7, Npc = 100, Player = 100, Others, Charisma = 6;
            public bool TwinInParty, Busy;
            public readonly ScriptPlayer Play;

            public FollowerWorld(byte[] script, byte[] msg)
            {
                words = Words(DialogueDocument.Read("A.MSG", msg));
                Play = new ScriptPlayer(ScriptCode.Read(script), 1, 1, n => "") { World = Answer };
            }

            public void Talk() { Replies.Clear(); goes.Clear(); Play.Do("talk_p_proc"); }
            public void Pick(string text) { string to = goes[text]; Replies.Clear(); goes.Clear(); Play.Do(to); }
            public void Tick() { Did.Clear(); Play.Do("critter_p_proc"); }

            private object Answer(string name, List<object> a)
            {
                int I(int i) { return a[i] is int n ? n : 0; }
                int Tile(object o) { return o.ToString() == "<dude_obj>" ? Player : Npc; }
                switch (name)
                {
                    case "self_obj": case "dude_obj": return "<" + name + ">";
                    case "local_var": return Locals.TryGetValue(I(0), out int v) ? v : 0;
                    case "set_local_var": Locals[I(0)] = I(1); return 0;
                    case "obj_pid": return 5;
                    case "party_member_obj": return TwinInParty ? "<twin>" : Party.Count > 0 ? "<self_obj>" : (object)0;
                    case "party_add": if (!TwinInParty && Party.Count == 0) Party.Add("npc"); return 0;
                    case "party_remove": Party.Clear(); return 0;
                    case "has_trait": return I(0) == 1 ? Team : 0;
                    case "critter_add_trait": if (I(2) == 6) Team = I(3); return 0;
                    case "metarule": return 1 + Others + Party.Count;
                    case "get_critter_stat": return Charisma;
                    case "critter_state": return 0;
                    case "tile_num": return Tile(a[0]);
                    case "tile_distance_objs": return Math.Abs(Npc - Player);
                    case "tile_distance": return Math.Abs(I(0) - I(1));
                    case "rotation_to_tile": return I(1) > I(0) ? 1 : 4;
                    case "tile_num_in_direction": return I(0) + (I(1) < 3 ? I(2) : -I(2));
                    case "anim_busy": return Busy ? 1 : 0;
                    case "reg_anim_func": Did.Add("stop"); return 0;
                    case "animate_move_obj_to_tile": Did.Add(I(2) == 1 ? "run" : "walk"); Npc = I(1); return 0;
                    case "giq_option": { string text = words.TryGetValue(I(2), out string s) ? s : "line " + I(2); Replies.Add(text); goes[text] = a[3].ToString(); return 0; }
                }
                return null;
            }
        }

        private static void TestFollower(string root)
        {
            DialogueGraph g = DialogueGraph.CreateNew("TSTFOLL");
            g.ScriptIndex = 0;
            g.MakeFollower(g.Nodes[0]);
            Check(g.Validate().Count == 0 && g.Warnings().All(w => w.Contains("local variable") || w.StartsWith("Greeting")), "Follower: the ready-made talk is complete (" + string.Join("; ", g.Validate().Concat(g.Warnings())) + ")");
            var loose = DialogueGraph.CreateNew("TSTFOLL");
            Check(!loose.UsesFollower && loose.LocalVarCount() == 0 && !DialogueExport.WriteSsl(loose).Contains("critter_p_proc") && DialogueGraph.FromJson("{\"Nodes\":[]}").FollowNode == -1, "Follower: a dialogue without one, new or old, stays as it was");
            TestFollowerTalk(g);
            DialogueGraph quiet = DialogueGraph.FromJson(g.ToJson());
            int first = quiet.LocalVarCount();
            quiet.QuietWhenAttacked = true;
            Check(first == 2 && quiet.LocalVarCount() == 3 && new[] { quiet.QuietVar, quiet.FollowVar, quiet.TeamVar }.SequenceEqual(new[] { 0, 1, 2 }), "Follower: each thing it remembers has a local variable of its own");
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) { Lines.Add("INFO set OF_SSLC to also test the follower's script"); return; }
            string dir = Path.Combine(Path.GetTempPath(), "of_follower_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                foreach (DialogueGraph one in new[] { g, quiet })
                {
                    string said = Compile(sslc, dir, "TSTFOLL", DialogueExport.WriteSsl(one), out bool ok);
                    Check(ok, "Follower: the script compiles" + (ok ? "" : ": " + said));
                    if (ok) TestFollowerScript(File.ReadAllBytes(Path.Combine(dir, "TSTFOLL.int")), DialogueFiles(one), one == quiet ? "with silence" : "new dialogue", "Greeting");
                }
                using (GameFileSystem fs = GameFileSystem.Open(root)) TestFollowerPatch(fs, sslc, dir);
                TestFollowerList(root, dir);
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        private static void TestFollowerTalk(DialogueGraph g)
        {
            var sim = new DialogueSim(g, new TestCharacter(), 1);
            void Say(string text) { sim.Choose(sim.Options().Find(o => o.Visible && o.Reply.Text == text).Index); }
            sim.Start();
            Say("Come with me.");
            sim.Start();
            bool follows = sim.Current != null && sim.Current.Id == g.FollowNode;
            Say("Wait here.");
            sim.Start();
            bool waits = sim.Current != null && sim.Current.Id == g.WaitNode;
            Say("Yes, come on.");
            sim.Start();
            Say("We should go separate ways.");
            sim.Player.Special[3] = 1;
            sim.Start();
            bool left = sim.Current == g.Nodes[0];
            Say("Come with me.");
            Check(follows && waits && left && sim.Current?.Title == "Too many already", "Follower: in the test it joins, waits, comes back and leaves, and a player with Charisma 1 is refused" + (follows && waits && left ? "" : ": " + string.Join(" / ", sim.Transcript) + follows + waits + left));
        }

        private static void TestFollowerScript(byte[] script, byte[] msg, string what, string start)
        {
            var bad = new List<string>();
            void Is(bool ok, string name) { if (!ok) bad.Add(name); }
            FollowerWorld New() { return new FollowerWorld(script, msg); }
            FollowerWorld w = New();
            void Begin(FollowerWorld to) { if (start == "Greeting") to.Talk(); else { to.Replies.Clear(); to.Play.Do(start); } }
            w.Player = 130; w.Tick();
            Is(w.Npc == 100, "stands still before it joins");
            Begin(w); w.Pick("Come with me.");
            Is(w.Party.Count == 1 && w.Team == 0, "joins");
            w.Tick();
            Is(w.Did.Contains("run") && Math.Abs(w.Npc - 130) <= 8, "runs after the player");
            w.Tick();
            Is(w.Did.Count == 0, "stands when it is near");
            w.Player = w.Npc + 12; w.Tick();
            Is(w.Did.Contains("walk"), "walks a short way");
            w.Talk();
            Is(w.Replies.Contains("Wait here.") && !w.Replies.Contains("Come with me."), "has a talk of its own");
            w.Pick("Stay close to me."); w.Player = w.Npc + 6; w.Tick();
            Is(w.Did.Count == 1 && Math.Abs(w.Npc - w.Player) <= 5, "stays close");
            w.Talk(); w.Pick("Wait here."); int stood = w.Npc; w.Player += 50; w.Tick();
            Is(w.Party.Count == 0 && w.Npc == stood && w.Team == 0, "waits");
            w.Others = 3; w.Talk();
            Is(w.Replies.Contains("Not yet.") && !w.Replies.Contains("Yes, come on."), "cannot come back to a full party");
            w.Others = 0; w.Talk(); w.Pick("Yes, come on."); w.Tick();
            Is(w.Party.Count == 1 && w.Did.Contains("run") && Math.Abs(w.Npc - w.Player) <= 5, "comes back and still stays close");
            w.Talk(); w.Pick("We should go separate ways."); stood = w.Npc; w.Player += 50; w.Tick();
            Is(w.Party.Count == 0 && w.Team == 7 && w.Npc == stood, "leaves and gets its team back");
            Begin(w);
            Is(w.Replies.Contains("Come with me."), "can be asked again");
            FollowerWorld twin = New(); Begin(twin); string ask = twin.Replies.Contains("Come with me.") ? "Come with me." : null;
            twin.TwinInParty = true; twin.Pick(ask); twin.Player = 150; twin.Tick();
            Is(twin.Team == 7 && twin.Npc == 100, "keeps its team when another of its kind is already with the player");
            Check(bad.Count == 0, "Follower, " + what + ": the compiled script, played, does all it should" + (bad.Count == 0 ? "" : ". NOT: " + string.Join("; ", bad)));
        }

        /// <summary>A game NPC gets the follower talk with only its nodes changed. What its script did all the time goes on while it does not follow.</summary>
        private static void TestFollowerPatch(GameFileSystem fs, string sslc, string dir)
        {
            byte[] script = fs.ReadFile("scripts/acklint.int"), words = fs.ReadFile("text/english/dialog/acklint.msg");
            const string line = "acklint.int     ; Klint   # local_vars=12";
            DialogueGraph game = DialogueImport.Open(script, words, 0, line, out _), g = DialogueImport.Open(script, words, 0, line, out _);
            DialogueNode from = g.Nodes.Find(n => n.Code.Length == 0 && n.Replies.Count > 0 && n.Procedure.Length > 0);
            g.MakeFollower(from);
            byte[] whole = DialogueExport.CompileWhole(g, dir, sslc, out string log);
            if (whole == null) { Check(false, "Follower: a game dialogue with it compiles: " + log); return; }
            byte[] now = DialogueExport.Patch(script, whole, g, game);
            TestFollowerScript(now, DialogueExport.PatchWords(words, g, game), "put into a game script", from.Procedure);
            string text = new ScriptText().All(ScriptCode.Read(now)).ToString();
            Check(ScriptCode.Read(script).Find("critter_p_proc") != null && text.Contains("call game_critter_p_proc") && DialoguePatch.Changes(g, game).Contains("following the player"), "Follower: the game script's own critter_p_proc still runs");
        }

        private static void TestFollowerList(string root, string dir)
        {
            WriteTestDat(Path.Combine(dir, "master.dat"), "maps/one.map", "X");
            string file = Path.Combine(dir, "data", "data", "party.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            byte[] old;
            using (GameFileSystem real = GameFileSystem.Open(root)) old = real.ReadFile(FollowerList.List);
            File.WriteAllBytes(file, old);
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            {
                string before = Encoding.ASCII.GetString(old);
                int next = FollowerList.NextNumber(before);
                bool had = FollowerList.Has(fs, 0x010000FE);
                int n = FollowerList.Put(fs, 0x010000FE, "Tester [x]", 1, 3, null);
                string after = File.ReadAllText(file);
                bool twice = FollowerList.Put(fs, 0x010000FE, "Again", 2, 4, new List<int> { 5, 6 }) == n && File.ReadAllText(file).Contains("level_pids=5,6") && File.ReadAllText(file).StartsWith(before.TrimEnd()) && FollowerList.NextNumber(File.ReadAllText(file)) == n + 1;
                Check(!had && n == next && next > 5 && FollowerList.Has(fs, 0x010000FE) && after.StartsWith(before.TrimEnd()) && FollowerList.NextNumber(after) == n + 1 && twice && File.Exists(file + ".bak"),
                    "Follower: a critter goes to the end of the companion list as number " + n + ", once, and its entry can be changed");
            }
            TestFightSetup(root, dir);
        }
    }
}
