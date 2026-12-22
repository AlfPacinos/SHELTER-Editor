using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for moving replies, Go back, an NPC that stops talking, and talking heads.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static DialogueGraph TalkGraph(out DialogueNode hello, out DialogueNode shop, out DialogueNode rude)
        {
            DialogueGraph g = DialogueGraph.CreateNew("TSTTALK");
            g.ScriptIndex = 5;
            hello = g.Nodes[0];
            hello.Replies.Clear();
            shop = g.AddNode(300, 40);
            shop.NpcText = "I sell rope.";
            shop.OnEnter.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = 50 });
            rude = g.AddNode(300, 200);
            rude.NpcText = "What did you say?";
            hello.Replies.Add(new DialogueReply { Text = "What do you sell?", Target = shop.Id });
            hello.Replies.Add(new DialogueReply { Text = "You smell.", Target = rude.Id });
            hello.Replies.Add(new DialogueReply { Text = "Bye." });
            shop.Replies.Add(new DialogueReply { Text = "Something else.", Target = DialogueReply.GoBack });
            shop.Replies.Add(new DialogueReply { Text = "You smell.", Target = rude.Id });
            rude.Replies.Add(new DialogueReply { Text = "Sorry.", Target = DialogueReply.GoBack });
            var insult = new DialogueReply { Text = "You heard me." };
            insult.Actions.Add(new DialogueAction { Kind = ActionKind.StopTalking });
            rude.Replies.Add(insult);
            return g;
        }

        private static void TestDialogueExtras(string root)
        {
            TestReplyColors(root);
            DialogueGraph g = TalkGraph(out DialogueNode hello, out DialogueNode shop, out DialogueNode rude);
            Func<DialogueNode, string> order = n => string.Join("|", n.Replies.Select(r => r.Text));
            int at = DialogueGraph.MoveReply(hello, 2, 0);
            Check(at == 0 && order(hello) == "Bye.|What do you sell?|You smell.", "A reply moves up to the first place");
            at = DialogueGraph.MoveReply(hello, 0, 99);
            Check(at == 2 && order(hello) == "What do you sell?|You smell.|Bye." && DialogueGraph.MoveReply(hello, 7, 0) == 7, "A reply moves down and stops at the last place");

            var last = new DialogueReply { Text = "Get lost.", Actions = { new DialogueAction { Kind = ActionKind.GiveXp } } };
            DialogueGraph.SetStopsTalk(last, true);
            DialogueGraph.SetStopsTalk(last, true);
            DialogueGraph once = DialogueGraph.CreateNew("TSTLAST");
            once.Nodes[0].Replies.Add(last);
            var first = new DialogueSim(once, new TestCharacter(), 1);
            first.Start();
            first.Choose(1);
            bool ended = first.Ended && first.Player.NpcQuiet;
            var second = new DialogueSim(once, first.Player, 1);
            second.Start();
            Check(last.Actions.Count == 2 && once.UsesQuiet && ended && second.Current == null && second.Transcript[0].Contains(once.QuietText), "A reply marked \"never talks again\" ends the talk, and the NPC only floats its line on the next try");
            DialogueGraph.SetStopsTalk(last, false);
            Check(last.Actions.Count == 1 && last.Actions[0].Kind == ActionKind.GiveXp && !once.UsesQuiet, "Taking the mark away leaves the reply's other results alone");

            var sim = new DialogueSim(g, new TestCharacter(), 1);
            sim.Start();
            sim.Choose(0);
            int xp = sim.Player.Xp;
            sim.Choose(1);
            sim.Choose(0);
            Check(sim.Current == shop && xp == 50 && sim.Player.Xp == 50, "Go back returns to the node before, and its results do not happen twice");
            sim.Choose(0);
            Check(sim.Current == hello && !sim.Ended, "Go back again returns one node more");
            var lost = new DialogueGraph { NpcName = "X" };
            DialogueNode only = lost.AddNode(0, 0);
            only.Replies.Add(new DialogueReply { Text = "Back", Target = DialogueReply.GoBack });
            lost.Starts.Add(new DialogueStart { Node = only.Id });
            var end = new DialogueSim(lost, new TestCharacter(), 1);
            end.Start();
            end.Choose(0);
            Check(end.Ended && g.Validate().Count == 0, "Go back with nothing to go back to ends the talk");

            sim.Choose(1);
            sim.Choose(1);
            Check(sim.Ended && sim.Player.NpcQuiet && sim.Transcript.Last().Contains(g.QuietText), "\"Stop talking for good\" ends with the floating line");
            sim.Start();
            Check(sim.Ended && sim.Current == null && sim.Transcript[0].Contains("(floating): " + g.QuietText), "Talking again only floats the line");

            foreach (bool attack in new[] { true, false })
            {
                DialogueGraph o = TalkGraph(out _, out _, out _);
                var s = new DialogueSim(o, new TestCharacter(), 1);
                s.Start();
                s.Outside(attack);
                bool before = s.Player.NpcQuiet;
                if (attack) o.QuietWhenAttacked = true; else o.QuietWhenRobbed = true;
                s.Outside(attack);
                Check(!before && s.Player.NpcQuiet && s.Ended, (attack ? "Attacking the NPC" : "Being caught stealing") + " ends all talk only when that is set");
            }
            DialogueGraph c = TalkGraph(out _, out _, out _);
            c.QuietConditions.Add(new DialogueCondition { Kind = CondKind.LocalVar, Ref = 3, Op = CondOp.AtLeast, Value = 1 });
            var player = new TestCharacter();
            var cs = new DialogueSim(c, player, 1);
            cs.Start();
            bool talks = cs.Current != null;
            player.Locals[3] = 1;
            cs.Start();
            Check(talks && cs.Current == null && player.NpcQuiet, "The NPC stops talking once the conditions pass");
            Check(c.QuietVar == 4 && c.LocalVarCount() == 5 && c.Warnings().Any(w => w.Contains("local_vars=5")), "The script remembers it in the first free local variable, and scripts.lst advice counts it");

            DialogueGraph old = DialogueGraph.FromJson("{\"ScriptName\":\"OLDONE\",\"Starts\":[{\"Node\":1}],\"Nodes\":[{\"Id\":1,\"NpcText\":\"Hi.\",\"Replies\":[{\"Text\":\"Bye.\",\"Target\":-1}]}]}");
            string plain = DialogueExport.WriteSsl(old);
            Check(old.Head == -1 && !old.UsesQuiet && old.QuietConditions != null && old.LocalVarCount() == 0 && plain.Contains("self_obj, 4, -1, -1)") && !plain.Contains("GoBack") && !plain.Contains("Quiet"),
                "A dialogue saved by an older version loads, and its script has none of the new parts");
            TestExtrasExport(g, c);
            if (Directory.Exists(root)) using (GameFileSystem fs = GameFileSystem.Open(root)) TestHeads(fs);
        }

        private static void TestExtrasExport(DialogueGraph g, DialogueGraph c)
        {
            g.QuietWhenAttacked = g.QuietWhenRobbed = true;
            g.Head = 3;
            g.Background = 19;
            c.QuietWhenAttacked = true;
            DialogueGraph back = DialogueGraph.FromJson(g.ToJson());
            string ssl = DialogueExport.WriteSsl(back);
            Check(ssl.Contains("self_obj, 4, 3, 19)") && ssl.Contains("procedure damage_p_proc begin") && ssl.Contains("procedure pickup_p_proc begin") && ssl.Contains("call GoBack;") && ssl.Contains("message_str(NAME, 101)"),
                "The exported script has the head, Go back, both events and the floating line");
            Check(DialogueExport.WriteMsg(back).Entries.Any(e => e.Id == DialogueExport.QuietMsg && e.Text == g.QuietText), "The exported .MSG has the line for when the NPC stopped talking");

            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) return;
            string dir = Path.Combine(Path.GetTempPath(), "of_sslc_test");
            Directory.CreateDirectory(dir);
            foreach (DialogueGraph x in new[] { back, c })
            {
                string src = Path.Combine(dir, x == c ? "tstcond.ssl" : "tsttalk.ssl"), made = Path.ChangeExtension(src, ".int");
                string log = Compile(sslc, dir, Path.GetFileNameWithoutExtension(src), DialogueExport.WriteSsl(x), out bool ok);
                List<ScriptHead.Call> calls = ok && File.Exists(made) ? ScriptHead.Find(File.ReadAllBytes(made)) : new List<ScriptHead.Call>();
                Check(ok && calls.Count > 0 && calls.All(k => k.Head == x.Head), "sslc compiles " + Path.GetFileName(src) + ", and the compiled script asks for head " + x.Head + ": " + log);
            }
        }

        private static void TestHeads(GameFileSystem fs)
        {
            TalkingHeads heads = TalkingHeads.Load(fs);
            var art = new GameArt(fs);
            Texture2D pic = heads.Heads.Count > 0 && heads.Backgrounds.Count > 0 ? heads.Picture(art, heads.Heads[0].Index, heads.Backgrounds[0].Index, 1) : null;
            Check(heads.Heads.Count >= 10 && heads.Backgrounds.Count >= 10 && pic != null && pic.width == 388, "Talking heads load: " + heads.Heads.Count + " heads with pictures, " + heads.Backgrounds.Count + " backgrounds");
            if (pic != null) UnityEngine.Object.DestroyImmediate(pic);

            int scripts = 0, wrong = 0, own = 0;
            ProtoDatabase db = ProtoDatabase.Load(fs);
            foreach (string name in db.ScriptNames.Distinct().Take(500))
            {
                byte[] data = fs.ReadFile("scripts/" + name + ".int");
                List<ScriptHead.Call> calls = ScriptHead.Find(data);
                if (calls.Count == 0) continue;
                byte[] changed = ScriptHead.Set(data, 5, 7);
                if (changed == null) { own++; continue; }
                scripts++;
                List<ScriptHead.Call> now = ScriptHead.Find(changed);
                bool good = changed.Length == data.Length && now.Count == calls.Count && now.Where(k => k.HeadFixed).All(k => k.Head == 5 && (!k.BackgroundFixed || k.Background == 7));
                // Only the numbers of those calls may change: 4 bytes each, and 2 more after a "make it negative".
                int bytes = data.Zip(changed, (a, b) => a == b ? 0 : 1).Sum();
                if (!good || bytes > calls.Count * 12) wrong++;
            }
            TestHeadFile(fs, db);
            Check(scripts > 50 && wrong == 0, "A head can be given to " + scripts + " of the first 500 game scripts, changing only that number (" + own + " pick it themselves)");
        }

        /// <summary>Replies are coloured as with the Empathy perk, from the game's own colour table.</summary>
        private static void TestReplyColors(string root)
        {
            byte[] pal;
            using (GameFileSystem fs = GameFileSystem.Open(root)) pal = fs.ReadFile("color.pal");
            foreach (byte[] source in new[] { pal, null })
            {
                int[][] c = Enumerable.Range(0, 6).Select(i => EmpathyColors.Of((Reaction)(i % 3), i >= 3, source)).Select(v => new[] { v >> 16, v >> 8 & 255, v & 255 }).ToArray();
                bool main = c[0][2] > c[0][0] && c[0][2] > c[0][1] && c[1][1] > c[1][0] && c[1][1] > c[1][2] && c[2][0] > c[2][1] && c[2][0] > c[2][2];
                bool lighter = Enumerable.Range(0, 3).All(i => c[i + 3].Sum() > c[i].Sum());
                Func<int, bool> kept = i => { int v = EmpathyColors.Readable(c[i][0] << 16 | c[i][1] << 8 | c[i][2]), r = v >> 16, gr = v >> 8 & 255, b = v & 255; return r * 0.3 + gr * 0.59 + b * 0.11 > 110 && (i == 0 ? b > r && b > gr : i == 1 ? gr > r && gr > b : r > gr && r > b); };
                Check(Enumerable.Range(0, 3).All(kept), "The reply colours are light enough for the dark panels and keep their hue: " + string.Join("  ", Enumerable.Range(0, 3).Select(i => EmpathyColors.Readable(c[i][0] << 16 | c[i][1] << 8 | c[i][2]).ToString("X6"))));
                Check(main && lighter, "Good replies are blue, neutral green, bad red, and lighter under the mouse (" + (source == null ? "no game data" : "color.pal") + "): " + string.Join("  ", c.Select(v => string.Join(",", v))));
            }
            DialogueGraph g = TalkGraph(out DialogueNode hello, out DialogueNode shop, out DialogueNode rude);
            hello.Replies[0].Reaction = Reaction.Good;
            hello.Replies[1].Reaction = Reaction.Bad;
            string code = DialogueExport.WriteSsl(g);
            Check(code.Contains("_0, 49);") && code.Contains("_1, 51);") && code.Contains("_2, 50);"), "The exported script tells the game which replies are good, neutral and bad");
            var sim = new DialogueSim(g, new TestCharacter(), 1);
            sim.Start();
            sim.Choose(1);
            Check(sim.Said.Count == 1 && sim.Said.All(s => s.Value == Reaction.Bad && sim.Transcript[s.Key] == "You: You smell.") && sim.Transcript.Contains("   [The NPC does not like that]"), "The test shows that the NPC did not like a bad reply");
        }

        /// <summary>The whole way in a small game folder of its own: read the script, change the head, write it, and let the game data find it.</summary>
        private static void TestHeadFile(GameFileSystem fs, ProtoDatabase db)
        {
            string name = db.ScriptNames.First(n => ScriptHead.Find(fs.ReadFile("scripts/" + n + ".int")).Any(c => c.HeadFixed && c.Head < 0));
            string root = Path.Combine(Path.GetTempPath(), "of_head_test"), path = Path.Combine(root, "data", "scripts", name + ".int");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            SafeFile.Write(path, fs.ReadFile("scripts/" + name + ".int"), true);
            using (GameFileSystem own = GameFileSystem.Open(root))
            {
                byte[] before = own.ReadFile("scripts/" + name + ".int");
                SafeFile.Write(path, ScriptHead.Set(before, 8, 14), true);
                List<ScriptHead.Call> now = ScriptHead.Find(own.ReadFile("scripts/" + name + ".int"));
                Check(now.All(c => c.Head == 8 && c.Background == 14) && File.ReadAllBytes(path + ".bak").SequenceEqual(before), "A head saved to " + name + ".int is read back from the game folder, and the old script is kept as .bak");
                // Compared by meaning: some scripts store -1 as "1, made negative".
                List<ScriptHead.Call> none = ScriptHead.Find(ScriptHead.Set(own.ReadFile("scripts/" + name + ".int"), -1, -1));
                Check(none.Count == now.Count && none.All(c => c.Head == -1 && c.Background == -1), "Taking the head away makes the script ask for no head again");
            }
        }
    }
}
