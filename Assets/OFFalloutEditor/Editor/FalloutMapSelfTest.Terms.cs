using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Every kind of condition and result: it has a name, it is written as script, and it is found again in the compiled script.</summary>
        private static void TestDialogueTerms()
        {
            foreach (DialogueTerm t in DialogueTerms.Conditions.Values.Concat(DialogueTerms.Actions.Values))
            {
                bool about = t.Script.Contains("{0}"), extra = t.Script.Contains("{1}") || t.Script.Contains("{n}"), value = t.Script.Contains("{v}") || t.Script.Contains("{m}");
                bool read = t.Read(t.Write(7, 16, -3, "SOUND"), out int a, out int x, out int v, out string s);
                if (!read || about && a != 7 || extra && x != 16 || value && v != -3 || t.Script.Contains("{s}") && s != "SOUND") Check(false, "\"" + t.Name + "\" reads back what it writes (" + t.Write(7, 16, -3, "SOUND") + ")");
            }
            CondKind[] asks = DialogueKinds.CondOrder;
            ActionKind[] does = DialogueKinds.ActionOrder;
            Check(asks.OrderBy(k => k).SequenceEqual(((CondKind[])Enum.GetValues(typeof(CondKind))).OrderBy(k => k)) && does.OrderBy(k => k).SequenceEqual(((ActionKind[])Enum.GetValues(typeof(ActionKind))).OrderBy(k => k)),
                "The designer's lists have every kind of condition and result once");
            Check(asks.Select(DialogueKinds.NameOf).Distinct().Count() == asks.Length && does.Select(DialogueKinds.NameOf).Distinct().Count() == does.Length, "Every kind has a name of its own");

            DialogueGraph g = EveryTerm(asks, does);
            Check(g.Validate().Count == 0, "A dialogue with every kind is valid (" + string.Join("; ", g.Validate()) + ")");
            string source = DialogueExport.WriteSsl(g);
            Check(source.Contains(" or ") && source.Contains("variable kept;"), "Conditions can be joined by \"or\", and a new variable is declared");
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (!string.IsNullOrEmpty(sslc) && File.Exists(sslc)) TestTermsCompiled(sslc, g, source, asks, does);
            TestTermsPlayed();
        }

        private static DialogueGraph EveryTerm(CondKind[] asks, ActionKind[] does)
        {
            DialogueGraph g = DialogueGraph.CreateNew("TERMTEST");
            g.ScriptName = "TERMTEST";
            DialogueNode n = g.Nodes[0], end = g.AddNode(300, 0);
            end.NpcText = "Bye.";
            end.Replies.Add(new DialogueReply { Text = "Bye.", Target = -1 });
            n.Replies.Clear();
            for (int i = 0; i < asks.Length; i += 4)
            {
                var r = new DialogueReply { Text = "Reply " + i, Target = end.Id };
                foreach (CondKind k in asks.Skip(i).Take(4)) r.Conditions.Add(Sample(k));
                r.Conditions[0].Or = true;
                n.Replies.Add(r);
            }
            n.Replies[0].Others.Add(new DialogueLine { Text = "The same in other words" });
            // A part of the script to run is only there in a dialogue of the game; a fight and the end of talking are flags of the export.
            foreach (ActionKind k in does.Where(k => k != ActionKind.CallPart && k != ActionKind.WorldMap && k != ActionKind.GoToMap)) n.OnEnter.Add(Sample(k));
            n.OnEnter[0].When.Add(Sample(CondKind.Caps));
            n.Later.Add(new DialogueAction { Kind = ActionKind.GoToMap, Ref = 5, Value = 0 });
            n.Later.Add(new DialogueAction { Kind = ActionKind.WorldMap });
            return g;
        }

        private static DialogueCondition Sample(CondKind k)
        {
            var c = new DialogueCondition { Kind = k, Ref = k == CondKind.Karma || k == CondKind.Level || k == CondKind.Gender ? 0 : k == CondKind.OtherStat ? 9 : 2, Extra = 1, Op = CondOp.AtLeast, Value = 3 };
            if (k == CondKind.Variable) c.Text = "kept";
            if (k == CondKind.Script) c.Text = "tile_num(dude_obj) == 5";
            if (k == CondKind.Script || DialogueTerms.Conditions.TryGetValue(k, out DialogueTerm t) && t.YesNo) { c.Op = CondOp.NotEqual; c.Value = 0; }
            return c;
        }

        private static DialogueAction Sample(ActionKind k)
        {
            var a = new DialogueAction { Kind = k, Ref = k == ActionKind.Karma ? 0 : 2, Extra = 2, Value = k == ActionKind.SayAndWait ? 50 : 4 };
            if (k == ActionKind.GiveItem || k == ActionKind.TakeItem || k == ActionKind.HandOver) a.Extra = 0;
            if (a.HasWords) a.Text = "Words of " + k;
            else if (a.HasVariable) a.Text = "kept";
            else if (k == ActionKind.PlaySound) a.Text = "WHN1XXX1";
            else if (k == ActionKind.SharedValue) a.Text = "CRFT_FOD";
            else if (k == ActionKind.RunScript) a.Text = "animate_stand_obj(self_obj);";
            else if (k == ActionKind.DebugNote) a.Script = "\"note\"";
            if (k == ActionKind.Remember) a.Tests.Add(Sample(CondKind.GlobalVar));
            return a;
        }

        private static void TestTermsCompiled(string sslc, DialogueGraph g, string source, CondKind[] asks, ActionKind[] does)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_selftest_talks");
            Directory.CreateDirectory(dir);
            string said = Compile(sslc, dir, "TERMTEST", source, out bool ok);
            Check(ok, "A dialogue with every kind compiles" + (ok ? "" : ": " + said));
            if (!ok) return;
            DialogueGraph back = DialogueImport.Open(File.ReadAllBytes(Path.Combine(dir, "TERMTEST.int")), DialogueFiles(g), g.ScriptIndex, "TERMTEST.int ; test # local_vars=9", out _);
            HashSet<CondKind> found = new HashSet<CondKind>(back.AllConditionLists().SelectMany(l => l).Select(c => c.Kind));
            HashSet<ActionKind> made = new HashSet<ActionKind>(back.AllActions().Select(a => a.Kind));
            // Room for a follower comes back as the three questions it is made of. A quest is a global variable, and what the export does with flags of its own is seen as those.
            List<string> lost = asks.Where(k => !found.Contains(k) && k != CondKind.Quest && k != CondKind.RoomForFollower).Select(k => k.ToString())
                .Concat(does.Where(k => !made.Contains(k) && k != ActionKind.SetQuest && k != ActionKind.Combat && k != ActionKind.StopTalking && !DialogueGraph.IsFollowerResult(k) && k != ActionKind.TakeItem).Select(k => k.ToString())).ToList();
            Check(lost.Count == 0, "Every kind is found again in the compiled script" + (lost.Count == 0 ? "" : ", but not " + string.Join(", ", lost)));
        }

        private static byte[] DialogueFiles(DialogueGraph g) { return DialogueExport.WriteMsg(g).WriteBytes(); }

        private static void TestTermsPlayed()
        {
            DialogueGraph g = DialogueGraph.CreateNew("TERMTEST");
            DialogueNode n = g.Nodes[0];
            n.Replies.Clear();
            n.OnEnter.Clear();
            n.OnEnter.Add(new DialogueAction { Kind = ActionKind.SayAndWait, Text = "Wait.", Value = 50 });
            n.OnEnter.Add(new DialogueAction { Kind = ActionKind.Caps, Value = 20 });
            n.OnEnter.Add(new DialogueAction { Kind = ActionKind.Remember, Text = "rich", Tests = { new DialogueCondition { Kind = CondKind.Caps, Value = 100 } } });
            n.OnEnter.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = 5, When = { new DialogueCondition { Kind = CondKind.Variable, Text = "rich", Op = CondOp.Equal, Value = 1 } } });
            var r = new DialogueReply { Text = "Either.", Target = -1 };
            r.Conditions.Add(new DialogueCondition { Kind = CondKind.InParty, Ref = 9, Op = CondOp.NotEqual, Or = true });
            r.Conditions.Add(new DialogueCondition { Kind = CondKind.Caps, Value = 20 });
            n.Replies.Add(r);
            DialogueSim Play(int caps) { var p = new TestCharacter(); p.Items[DialogueRules.ProtoCaps] = caps; var s = new DialogueSim(g, p, 1); s.Start(); return s; }
            DialogueSim poor = Play(0), rich = Play(90);
            Check(poor.Player.Xp == 0 && rich.Player.Xp == 5 && poor.Transcript.Any(t => t.EndsWith("Wait.")), "In the test a result happens only when its conditions pass, and an answer is remembered");
            bool first = poor.Options()[0].Visible;
            r.Conditions[0].Or = false;
            Check(first && !Play(0).Options()[0].Visible, "\"or\" needs one of the two conditions, \"and\" needs both");
        }
    }
}
