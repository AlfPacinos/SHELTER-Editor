using System;
using System.Collections.Generic;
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

        private static void TestDialogueTemplates()
        {
            DialogueGraph greet = DialogueGraph.CreateGreeting("TPLGRT");
            Check(greet.Nodes.Count == 2 && greet.Validate().Count == 0, "Greeting template makes a valid dialogue");
            DialogueGraph shop = DialogueGraph.CreateShop("TPLSHP");
            Check(shop.Validate().Count == 0 && shop.CanTrade, "Shop template makes a valid trader");
            Check(DialogueGraph.CreateQuestGiver("TPLQG").Validate().Any(i => i.Contains("no quest is chosen")),
                "Quest giver template without a quest asks for one, and does not count its stages in another variable");
            DialogueGraph qg = DialogueGraph.CreateQuestGiver("TPLQG", 500);
            Check(qg.Validate().Count == 0 && qg.Nodes.Count == 4, "Quest giver template makes a valid delivery talk");
            qg.ApplyTemplate("greeting");
            Check(qg.Nodes.Count == 2 && qg.ScriptName == "TPLQG", "Applying a template replaces the nodes and keeps the script name");
            Check(DialogueGraph.CreateNew("TPLENM", "shop").CanTrade, "The shop template works by name");
            DialogueGraph fol = DialogueGraph.CreateFollower("TPLFLW");
            Check(fol.CanJoin && fol.FollowNode >= 0 && fol.WaitNode >= 0 && fol.Validate().Count == 0,
                "Follower template makes a valid talk that can join, wait and leave (" + string.Join("; ", fol.Validate()) + ")");
            qg.ApplyTemplate("follower");
            Check(qg.CanJoin && qg.FollowNode >= 0 && qg.WaitNode >= 0 && qg.Nodes.Count == fol.Nodes.Count,
                "Applying the follower template keeps the follow and wait nodes");
            DialogueGraph byName = DialogueGraph.CreateNew("TPLFL2", "companion");
            Check(byName.CanJoin, "The follower template works by name");
            DialogueGraph loop = DialogueGraph.CreateNew("TPLOOP");
            loop.Nodes[0].Replies.Clear();
            DialogueNode lb = loop.AddNode(900, 900);
            lb.Title = "Loop";
            lb.Replies.Add(new DialogueReply { Text = "Back.", Target = loop.Nodes[0].Id });
            loop.Nodes[0].Replies.Add(new DialogueReply { Text = "On.", Target = lb.Id });
            Check(loop.TrappedNodes().Count == 2 && loop.Warnings().Any(w => w.Contains("round in circles")),
                "A talk with no ending reply is reported as trapped");
            loop.Nodes[0].Replies.Add(new DialogueReply { Text = "Bye." });
            Check(loop.TrappedNodes().Count == 0, "Adding an ending reply clears the trapped warning");
            loop.Arrange();
            Check(loop.Nodes[0].X == 40f && lb.X == 350f && lb.Y == 40f,
                "Arrange puts the start box in the first column and the box it leads to in the next");
        }

        private static void TestQuestFromDialogue()
        {
            DialogueGraph g = DialogueGraph.CreateNew("INVQST");
            DialogueNode n = g.Nodes[0];
            n.Comment = "Find the water chip.";
            n.Replies.Clear();
            n.Replies.Add(new DialogueReply { Text = "No thanks." });
            n.Replies.Add(new DialogueReply { Text = "I'll do it." });
            n.Replies[1].Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = 9, Value = 1 });
            n.Replies.Add(new DialogueReply { Text = "I finished it." });
            n.Replies[2].Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = 9, Value = 2 });
            n.Replies[2].Actions.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = 120 });
            n.Replies[2].Actions.Add(new DialogueAction { Kind = ActionKind.Caps, Value = 40 });
            n.Replies[2].Actions.Add(new DialogueAction { Kind = ActionKind.GiveItem, Ref = 127, Value = 2 });
            Check(QuestFromDialogue.QuestGvar(n, -1) == 9 && QuestFromDialogue.QuestGvar(n, 0) == 9,
                "Quest from node finds the quest variable even from a reply without one");
            var book = new QuestBook { QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG") };
            var names = new GameNames();
            for (int i = 0; i < 20; i++) { names.Globals.Add("GVAR_" + i); names.GlobalStarts.Add(0); }
            var added = new List<string>();
            QuestFromDialogue.Result made = QuestFromDialogue.CreateOrAttach(book, names, added, g, n, -1, 42);
            Check(made.Created && made.Gvar == 9 && book.Quests.Count == 1 && made.Quest.Description == "Find the water chip."
                && made.Quest.Display == 1 && made.Quest.Completed == 2 && made.Quest.Location == 42
                && made.Quest.StarterDialogue == "INVQST" && made.Quest.Rewards.Any(r => r.Xp == 120 && r.Caps == 40)
                && made.Quest.Rewards.Any(r => r.ItemPid == 127 && r.ItemCount == 2),
                "Quest from node creates the entry with stages, rewards and the starter dialogue");
            QuestFromDialogue.Result again = QuestFromDialogue.CreateOrAttach(book, names, added, g, n, -1, 42);
            Check(!again.Created && again.Quest == made.Quest && book.Quests.Count == 1
                && made.Quest.Rewards.Count == 2 && !again.Changed,
                "A second click attaches to the same quest without adding rewards twice");
            DialogueGraph blank = DialogueGraph.CreateNew("INVNEW");
            blank.Nodes[0].Replies.Clear();
            blank.Nodes[0].Replies.Add(new DialogueReply { Text = "I'm on it." });
            QuestFromDialogue.Result fresh = QuestFromDialogue.CreateOrAttach(book, names, added, blank, blank.Nodes[0], 0, 42);
            bool set = blank.Nodes[0].Replies[0].Actions.Any(a => a.Kind == ActionKind.SetQuest
                && a.Ref == fresh.Gvar && a.Value == 2);
            Check(fresh.Created && fresh.NewVariable && fresh.AddedReplyAction && set && added.Count == 1
                && names.Globals[fresh.Gvar].StartsWith("GVAR_NEW_QUEST") && fresh.Quest.Display == 1
                && fresh.Quest.Completed == 2, "A node without a quest variable gets a new variable and a set quest result on the selected reply");
            QuestFromDialogue.Result back = QuestFromDialogue.CreateOrAttach(book, names, added, blank, blank.Nodes[0], 0, 42);
            Check(!back.NewVariable && !back.Created && back.Quest == fresh.Quest && added.Count == 1,
                "After the new variable is in the reply, the same node attaches to its quest");
        }

        private static void TestDialogueReplace()
        {
            DialogueGraph g = DialogueGraph.CreateGreeting("RPLTXT");
            g.Nodes[0].NpcText = "Hello, stranger. Hello.";
            g.Nodes[0].Lines.Add(new DialogueLine { Text = "Say hello." });
            g.Nodes[0].Replies[0].Text = "Hello to you.";
            g.Nodes[0].Replies[0].Others.Add(new DialogueLine { Text = "Well, HELLO." });
            Check(g.CountText("hello") == 5, "Find counts the words in the NPC lines and the replies, any case");
            int changed = g.ReplaceText("hello", "hi");
            Check(changed == 5 && g.Nodes[0].NpcText == "hi, stranger. hi." && g.Nodes[0].Lines[0].Text == "Say hi."
                && g.Nodes[0].Replies[0].Text == "hi to you." && g.Nodes[0].Replies[0].Others[0].Text == "Well, hi."
                && g.ScriptName == "RPLTXT" && g.CountText("hello") == 0,
                "Replace changes every match in the lines and replies, and nothing else");
            Check(g.ReplaceText("", "x") == 0 && g.ReplaceText("   ", "x") == 0, "Replace with nothing to find changes nothing");
        }

        private static void TestDialogueDesigner(string root)
        {
            TestDialogueTemplates();
            TestDialogueReplace();
            TestQuestFromDialogue();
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
                // Focused check: a game quest shows stages from an open dialogue, without a full scan.
                string foundQuest = "";
                string foundDialogue = "";
                int foundUses = 0;
                foreach (Quest q in book.Quests)
                {
                    if (foundUses > 0) break;
                    string[] lines = Encoding.GetEncoding(28591).GetString(vfs.ReadFile("scripts/scripts.lst")).Replace("\r", "").Split('\n');
                    for (int i = 0; i < lines.Length && foundUses == 0; i++)
                    {
                        string name = DialogueImport.NameOf(lines[i]);
                        if (name.Length == 0) continue;
                        string scriptPath = "scripts/" + name + ".int";
                        if (!vfs.FileExists(scriptPath)) continue;
                        byte[] script = vfs.ReadFile(scriptPath);
                        byte[] words = vfs.FileExists("text/english/dialog/" + name + ".msg") ? vfs.ReadFile("text/english/dialog/" + name + ".msg") : null;
                        DialogueGraph graph;
                        try { graph = DialogueImport.Open(script, words ?? new byte[0], i, lines[i], out _); }
                        catch { continue; }
                        if (graph == null) continue;
                        List<QuestStageUse> stageUses = QuestInsights.StageUses(q, new[] { graph });
                        if (stageUses.Count > 0) { foundQuest = q.Description; foundDialogue = name; foundUses = stageUses.Count; }
                    }
                }
                Check(foundUses > 0, "A game quest shows stages from an open dialogue: " + foundQuest + " via " + foundDialogue + " (" + foundUses + " stage use(s)).");
                var again = new QuestBook();
                again.QuestTexts = book.QuestTexts;
                again.ReadList(book.WriteList());
                Check(again.Quests.Count == book.Quests.Count && again.Quests.Zip(book.Quests, (a, b) => a.Gvar == b.Gvar && a.Display == b.Display && a.Completed == b.Completed && a.Location == b.Location).All(x => x),
                    "The quest list writes back and reads the same quests");
                var staged = new QuestBook { QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG") };
                staged.Quests.Add(new Quest { Description = "Stage test", DescriptionId = 920, Gvar = 9, Display = 1, Completed = 6,
                    Stages = new List<QuestStage> {
                        new QuestStage { Value = 2, Name = "Start" }, new QuestStage { Value = 4, Name = "End" } } });
                Check(staged.Validate(names).Count == 0, "Quest named stages between the shown and done stages pass the checks");
                staged.Quests[0].Stages.Add(new QuestStage { Value = 4, Name = "Again" });
                staged.Quests[0].Stages.Add(new QuestStage { Value = 6, Name = "Too late" });
                List<string> stageIssues = staged.Validate(names);
                Check(stageIssues.Any(s => s.Contains("two named stages use value 4")) && stageIssues.Any(s => s.Contains("named stage 6 must be between")),
                    "Quest checks report duplicate and out-of-range named stages (" + string.Join("; ", stageIssues) + ")");
                staged.Quests[0].Stages.Clear();
                staged.Quests[0].Completed = 1;
                Check(staged.Validate(names).Any(s => s.Contains("done stage must be higher")),
                    "Quest checks report a done stage that is not higher than the shown stage");
                var rich = new Quest { Description = "Rat hunt", DescriptionId = 922, Gvar = 9, Display = 1, Completed = 6, Failed = 5,
                    Stages = new List<QuestStage> {
                        new QuestStage { Value = 2, Name = "Find", Journal = "Look in the cellar." },
                        new QuestStage { Value = 4, Name = "Kill", Journal = "Kill the rats." } },
                    Objectives = new List<QuestObjective> {
                        new QuestObjective { Text = "Find the key", DoneAt = 2 },
                        new QuestObjective { Text = "Talk to Bob", DoneAt = -1 } },
                    Rewards = new List<QuestReward> {
                        new QuestReward { Xp = 100, Caps = 50 },
                        new QuestReward { Xp = 50, ItemPid = 127, ItemCount = 2 } } };
                QuestRewardTotal total = QuestInsights.TotalRewards(rich);
                Check(total.Xp == 150 && total.Caps == 50 && total.Items == 2 && total.Rows == 2,
                    "Quest reward totals sum XP, caps and items");
                string rewardText = QuestInsights.RewardSummary(rich);
                Check(rewardText.Contains("150 XP") && rewardText.Contains("50 caps"), "Quest reward summary shows the totals");
                List<QuestJournalEntry> journal = QuestInsights.JournalEntries(rich);
                Check(journal.Count == 5 && journal[0].Text.Contains("Talk to Bob") && journal[1].Head.Contains("Find")
                    && journal[1].Text.Contains("Look in the cellar") && journal[1].Text.Contains("Find the key")
                    && journal[2].Text.Contains("Kill the rats")
                    && journal.Any(e => e.Head.StartsWith("Failed")) && journal.Last().Head.StartsWith("Done"),
                    "Quest journal preview has shown, named, failed and done stages with objectives");
                var chain = new QuestBook { QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG") };
                chain.Quests.Add(new Quest { Description = "First", DescriptionId = 930, Gvar = 1 });
                chain.Quests.Add(new Quest { Description = "Second", DescriptionId = 931, Gvar = 2, Prerequisites = { 1 } });
                chain.Quests.Add(new Quest { Description = "Third", DescriptionId = 932, Gvar = 3, Prerequisites = { 2 } });
                List<string> dep = QuestInsights.DependencyLines(chain, chain.Quests[2]);
                Check(dep.Count == 2 && dep[0].Contains("Second") && dep[0].Contains("GVAR 2") && dep[1].Contains("First"),
                    "Quest dependency view shows the prerequisite chain");
                chain.Quests.Add(new Quest { Description = "Fourth", DescriptionId = 935, Gvar = 4, Prerequisites = { 2, 3 } });
                List<string> diamond = QuestInsights.DependencyLines(chain, chain.Quests[3]);
                Check(diamond.Count(l => l.Contains("First")) == 2 && !diamond.Any(l => l.Contains("(loop)")),
                    "A shared prerequisite shows in both branches and is not a loop");
                chain.Quests[0].Prerequisites.Add(3);
                Check(QuestInsights.HasDependencyCycle(chain, chain.Quests[2]), "Quest dependency check finds a loop");
                string tplPath = Path.Combine(Path.GetTempPath(), "of_quest_templates_test.json");
                if (File.Exists(tplPath)) File.Delete(tplPath);
                var library = new QuestTemplateLibrary();
                library.Templates.Add(QuestTemplate.FromQuest("Hunt", rich));
                library.Save(tplPath);
                QuestTemplateLibrary loaded = QuestTemplateLibrary.Load(tplPath);
                var copy = new Quest { Description = "Other", DescriptionId = 933, Gvar = 12, Location = 5 };
                loaded.Find("hunt").ApplyTo(copy);
                Check(loaded.Templates.Count == 1 && copy.Display == 1 && copy.Completed == 6 && copy.Stages.Count == 2
                    && copy.Rewards.Count == 2 && copy.Description == "Rat hunt" && copy.Gvar == 12 && copy.DescriptionId == 933,
                    "Quest templates save, load and copy stages and rewards");
                File.Delete(tplPath);
                DialogueGraph qd = QuestDialogue.CreateForQuest(rich, "QST9");
                Check(qd.ScriptName == "QST9" && qd.Nodes.Count == 4 && qd.Validate().Count == 0,
                    "A quest entry makes a dialogue that passes the checks (" + string.Join("; ", qd.Validate()) + ")");
                Check(QuestInsights.SetsStage(new[] { qd }, rich.Gvar, rich.Display) && QuestInsights.SetsStage(new[] { qd }, rich.Gvar, rich.Completed),
                    "The quest dialogue sets the shown stage and the done stage");
                List<QuestStageUse> uses = QuestInsights.StageUses(rich, new[] { qd });
                Check(uses.Any(u => u.Stage == rich.Display && u.Sets) && uses.Any(u => u.Stage == rich.Completed && u.Sets)
                    && uses.All(u => u.Node.Length > 0), "Quest stage links list the dialogue nodes that check or set each stage");
                var qsim = new DialogueSim(qd, new TestCharacter());
                qsim.Start();
                int pickAt = qsim.Options().FindIndex(o => o.Visible && o.Reply.Text == "Do you need anything?");
                if (pickAt >= 0) qsim.Choose(pickAt);
                pickAt = qsim.Options().FindIndex(o => o.Visible && o.Reply.Text == "I'll do it.");
                if (pickAt >= 0) qsim.Choose(pickAt);
                bool took = qsim.Player.Global(rich.Gvar) == rich.Display;
                qsim.Start();
                pickAt = qsim.Options().FindIndex(o => o.Visible && o.Reply.Text == "I finished the job.");
                if (pickAt >= 0) qsim.Choose(pickAt);
                bool finished = qsim.Player.Global(rich.Gvar) == rich.Completed && qsim.Player.Xp == 150
                    && qsim.Player.Item(DialogueRules.ProtoCaps) == 50 && qsim.Player.Item(127) == 2;
                Check(took && finished, "The quest dialogue takes the job, pays the rewards and sets the done stage");
                var used = new Quest { Description = "Users test", DescriptionId = 921, Gvar = 9, Display = 1, Completed = 5 };
                var parts = new QuestPaths(null);
                var setter = new ScriptFacts { Name = "npcset" }; setter.Sets.Add((9, 2)); parts.Scripts.Add(setter);
                var asker = new ScriptFacts { Name = "npcask" }; asker.Asks.Add((9, ">=", 2)); parts.Scripts.Add(asker);
                var stray = new ScriptFacts { Name = "stray" }; stray.Sets.Add((10, 2)); parts.Scripts.Add(stray);
                List<(string name, string what)> users = parts.Of(used, 0).Users;
                Check(users.Count == 2 && users.Any(u => u.name == "npcset" && u.what == "sets stage 2") &&
                    users.Any(u => u.name == "npcask" && u.what == "checks stage >= 2"),
                    "Quest use list: every script that sets or checks the variable, with what it does");
                ProtoDatabase db = ProtoDatabase.Load(vfs);
                db.TryGet(2, out ProtoInfo metal);
                ProtoInfo box = db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Item && p.Subtype == 1 && p.Capacity > 0);
                Check(metal != null && metal.Weight > 10 && box != null, "Item weights and container sizes load (Metal Armor " + metal?.Weight + " lb; " + box?.Name + " holds " + box?.Capacity + ")");
                var lonely = new QuestBook { QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG") };
                var gap = new Quest { Description = "Stage gap", DescriptionId = 934, Gvar = rich.Gvar, Display = 1, Completed = 5,
                    Stages = new List<QuestStage> { new QuestStage { Value = 3, Name = "Middle" } } };
                lonely.Quests.Add(gap);
                List<string> gaps = QuestCrossCheck.Check(lonely, new[] { qd }, db);
                Check(gaps.Any(s => s.Contains("never set by a dialogue")) && gaps.Any(s => s.Contains("done stage 5")),
                    "Quest check reports a stage that no dialogue can reach");
                gap.Rewards.Add(new QuestReward { ItemPid = 999999, ItemCount = 1 });
                Check(lonely.Validate(names, db).Any(s => s.Contains("not an item")), "Quest check reports a reward item that is not real");
            }
        }
    }
}
