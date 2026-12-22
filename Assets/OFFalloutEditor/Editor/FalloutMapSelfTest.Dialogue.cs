using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the dialogue designer (model, simulator, script export) and the quest list.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Compiles as the editor does. An older sslc knows no options and no #define: it gets the script in simpler words.</summary>
        private static string Compile(string sslc, string dir, string name, string source, out bool ok)
        {
            string ssl = Path.Combine(dir, name + ".ssl"), made = Path.Combine(dir, name + ".int");
            if (File.Exists(made)) File.Delete(made);
            File.WriteAllText(ssl, source, Encoding.GetEncoding(28591));
            string log = DialogueExport.RunCompiler(sslc, ssl, made, out ok);
            if (ok || !log.Contains("Unknown option")) return log;
            if (File.Exists(made)) File.Delete(made);
            File.WriteAllText(ssl, ScriptStandIns.ForOldCompiler(source), Encoding.GetEncoding(28591));
            using (Process p = Process.Start(new ProcessStartInfo(sslc, "\"" + ssl + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, WorkingDirectory = dir }))
            {
                log = p.StandardOutput.ReadToEnd();
                p.WaitForExit(20000);
            }
            ok = File.Exists(made);
            return log.Trim();
        }

        private static void TestDialogueDesigner(string root)
        {
            // A guard that lets you in with Speech 60 or a pass, takes 100 caps as a bribe, and sets a quest.
            DialogueGraph g = DialogueGraph.CreateNew("TSTGUARD");
            g.ScriptIndex = 5;
            DialogueNode hello = g.Nodes[0];
            hello.Replies.Clear();
            DialogueNode inside = g.AddNode(300, 40);
            inside.NpcText = "Go on in.";
            inside.Replies.Add(new DialogueReply { Text = "Thanks." });
            inside.OnEnter.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = 9, Value = 2 });
            DialogueNode no = g.AddNode(300, 200);
            no.NpcText = "Not a chance.";
            no.Replies.Add(new DialogueReply { Text = "Fine." });
            hello.Replies.Add(new DialogueReply { Text = "Let me in.", Target = inside.Id, Check = CheckKind.SkillRoll, CheckRef = 14, FailTarget = no.Id });
            var bribe = new DialogueReply { Text = "Here, 100 caps.", Target = inside.Id };
            bribe.Conditions.Add(new DialogueCondition { Kind = CondKind.Item, Ref = 41, Op = CondOp.AtLeast, Value = 100 });
            bribe.Actions.Add(new DialogueAction { Kind = ActionKind.TakeItem, Ref = 41, Value = 100 });
            hello.Replies.Add(bribe);
            hello.Replies.Add(new DialogueReply { Text = "Ugh.", MinIq = -3 });
            hello.Replies.Add(new DialogueReply { Text = "Bye." });
            var badRep = new DialogueStart { Node = no.Id };
            badRep.Conditions.Add(new DialogueCondition { Kind = CondKind.Karma, Op = CondOp.LessThan, Value = -100 });
            g.Starts.Insert(0, badRep);

            Check(g.Validate().Count == 0, "A small dialogue passes the checks (" + string.Join("; ", g.Validate()) + ")");
            DialogueGraph back = DialogueGraph.FromJson(g.ToJson());
            Check(back.Nodes.Count == 3 && back.Nodes[0].Replies[1].Conditions[0].Value == 100 && back.Starts.Count == 2, "A dialogue saves and loads with its nodes, conditions and start rules");

            var player = new TestCharacter();
            var sim = new DialogueSim(g, player.Clone(), 1) { Rolls = RollMode.AlwaysPass };
            sim.Start();
            var options = sim.Options();
            Check(sim.Current == hello && options.Count(o => o.Visible) == 2, "The simulator opens at the first passing start rule and hides the bribe and the dumb reply");
            Check(options[1].Reason.Contains("100") && options[2].Reason.Contains("Intelligence 3"), "Hidden replies say why: " + options[1].Reason + " / " + options[2].Reason);
            sim.Choose(0);
            Check(sim.Current == inside && sim.Player.Global(9) == 2, "A passed Speech roll leads on, and the next node sets the quest stage");

            player.Items[41] = 150;
            sim = new DialogueSim(g, player.Clone(), 1) { Rolls = RollMode.AlwaysFail };
            sim.Start();
            Check(sim.Options()[1].Visible, "The bribe shows when the test character carries 150 caps");
            sim.Choose(1);
            Check(sim.Player.Item(41) == 50 && sim.Current == inside, "Choosing the bribe takes 100 caps");
            sim = new DialogueSim(g, player.Clone(), 1) { Rolls = RollMode.AlwaysFail };
            sim.Start();
            sim.Choose(0);
            Check(sim.Current == no, "A failed roll goes to the failure node");
            player.Karma = -500;
            sim = new DialogueSim(g, player.Clone(), 1);
            sim.Start();
            Check(sim.Current == no, "A start rule on karma opens a different node for an evil character");

            string ssl = DialogueExport.WriteSsl(g);
            Check(ssl.Contains("procedure talk_p_proc") && ssl.Contains("giQ_Option(-3, NAME") && ssl.Contains("(obj_is_carrying_obj_pid(dude_obj, 41) >= 100)")
                && ssl.Contains("is_success(roll_vs_skill(dude_obj, 14, 0))") && ssl.Contains("set_global_var(9, 2);") && ssl.Contains("(global_var(0) < (-100))"),
                "The exported script has the talk procedure, the dumb reply, the item check, the Speech roll, the quest stage and the karma rule");
            DialogueDocument msg = DialogueExport.WriteMsg(g);
            Check(msg.Entries.Any(e => e.Id == DialogueExport.RefuseMsg) && msg.Entries.Any(e => e.Id == DialogueExport.ReplyMsg(g, hello, 1) && e.Text == "Here, 100 caps."), "The exported .MSG has the refusal line and each reply at its number");

            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (!string.IsNullOrEmpty(sslc) && File.Exists(sslc))
            {
                string dir = Path.Combine(Path.GetTempPath(), "of_sslc_test");
                Directory.CreateDirectory(dir);
                string log = Compile(sslc, dir, "tstguard", ssl, out bool ok);
                Check(ok, "sslc compiles the exported script: " + log);
            }
            else Lines.Add("INFO set OF_SSLC to sfall's sslc.exe to also compile the exported script");

            if (!Directory.Exists(root)) return;
            using (GameFileSystem vfs = GameFileSystem.Open(root))
            {
                GameNames names = GameNames.Load(vfs);
                Check(names.Globals.Count > 500 && names.Globals[0] == "GVAR_PLAYER_REPUTATION" && names.Perks.Count > 50, "Game names load: " + names.Globals.Count + " globals, " + names.Perks.Count + " perks, " + names.Traits.Count + " traits");
                QuestBook book = QuestBook.Load(vfs);
                Quest plants = book.ByGvar(9);
                Check(book.Quests.Count > 50 && plants != null && plants.Description.Length > 0, "The quest list loads " + book.Quests.Count + " quests; GVAR 9 is \"" + plants?.Description + "\" under " + book.Place(plants?.Location ?? 0));
                var again = new QuestBook();
                again.QuestTexts = book.QuestTexts;
                again.ReadList(book.WriteList());
                Check(again.Quests.Count == book.Quests.Count && again.Quests.Zip(book.Quests, (a, b) => a.Gvar == b.Gvar && a.Display == b.Display && a.Completed == b.Completed && a.Location == b.Location).All(x => x),
                    "The quest list writes back and reads the same quests");
                ProtoDatabase db = ProtoDatabase.Load(vfs);
                db.TryGet(2, out ProtoInfo metal);
                ProtoInfo box = db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Item && p.Subtype == 1 && p.Capacity > 0);
                Check(metal != null && metal.Weight > 10 && box != null, "Item weights and container sizes load (Metal Armor " + metal?.Weight + " lb; " + box?.Name + " holds " + box?.Capacity + ")");
            }
        }
    }
}
