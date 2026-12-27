using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum RollMode { Roll, AlwaysPass, AlwaysFail }

    /// <summary>A reply as the simulator shows it: whether the player sees it, and why not.</summary>
    public sealed class SimOption
    {
        public DialogueReply Reply;
        public int Index;
        public bool Visible;
        public string Reason = "";
    }

    /// <summary>Plays a dialogue the way the game would, with a test character, so you can try every branch.</summary>
    public sealed partial class DialogueSim
    {
        public readonly DialogueGraph Graph;
        public TestCharacter Player;
        public RollMode Rolls = RollMode.Roll;
        public DialogueNode Current;
        public bool Ended;
        public readonly List<string> Transcript = new List<string>();
        /// <summary>Which transcript lines are replies, and how the NPC took them.</summary>
        public readonly Dictionary<int, Reaction> Said = new Dictionary<int, Reaction>();
        public GameNames Names;
        public ProtoDatabase Protos;
        public QuestBook Quests;
        private readonly System.Random random;

        public DialogueSim(DialogueGraph graph, TestCharacter player, int seed = 0)
        {
            Graph = graph;
            Player = player;
            random = seed == 0 ? new System.Random() : new System.Random(seed);
        }

        /// <summary>Starts the talk at the first start rule the player meets; otherwise the NPC floats its refusal line.</summary>
        public void Start()
        {
            Transcript.Clear();
            Said.Clear();
            Ended = false;
            Current = null;
            back.Clear();
            wasQuiet = Player.NpcQuiet;
            if (Graph.QuietConditions.Count > 0 && DialogueRules.FirstFailing(Graph.QuietConditions, Player) == null) Player.NpcQuiet = true;
            if (Player.NpcQuiet)
            {
                wasQuiet = true;
                FloatQuiet();
                Transcript.Add("-- The NPC has stopped talking to the player. --");
                Ended = true;
                return;
            }
            DialogueNode with = !Graph.UsesFollower ? null : DialogueRules.Follows(Player) ? Graph.Find(Graph.FollowNode) : DialogueRules.WaitsForPlayer(Player) ? Graph.Find(Graph.WaitNode) : null;
            if (with != null) { Enter(with); return; }
            foreach (DialogueStart s in Graph.Starts)
            {
                DialogueCondition failing = DialogueRules.FirstFailing(s.Conditions, Player);
                if (failing != null) continue;
                Enter(Graph.Find(s.Node));
                return;
            }
            if (Graph.IsFromGame)
            {
                Transcript.Add("-- No node opens the dialogue for this test character. The script may float a line instead. Pick a node and use \"Test from here\", or tick a script condition below. --");
                Ended = true;
                return;
            }
            Transcript.Add(Graph.NpcName + " (floating): " + Graph.RefuseText);
            Transcript.Add("-- The NPC will not talk: no start rule matches the test character. --");
            Ended = true;
        }

        private void Enter(DialogueNode node, bool returning = false)
        {
            if (node == null) { End(); return; }
            Current = node;
            if (!returning) foreach (DialogueAction a in node.OnEnter) Do(a);
            if (GoesOn(node)) return;
            shown = Seen(node);
            string line = LineOf(node);
            if (line.Length > 0) Transcript.Add(Graph.NpcName + ": " + DialogueTexts.Shown(line, Graph));
            if (!returning) foreach (DialogueAction a in node.Later) Do(a);
            // Without replies the game shows the line with a button to go on, and the talk ends.
            if (node.Replies.Count == 0) End();
        }

        private void End()
        {
            Current = null;
            Ended = true;
            Transcript.Add("-- End of dialogue --");
            if (Player.NpcQuiet && !wasQuiet) { wasQuiet = true; FloatQuiet(); }
        }

        /// <summary>Every reply of the current node, with the reason a hidden one is hidden.</summary>
        public List<SimOption> Options() { return Current == null ? new List<SimOption>() : shown ?? Seen(Current); }

        private List<SimOption> Seen(DialogueNode node)
        {
            var list = new List<SimOption>();
            // Like giQ_Option in the game: Smooth Talker ranks count as extra Intelligence.
            int iq = Player.Special[4] + DialogueRules.PerkRank(Player, DialogueRules.SmoothTalkerPerk);
            for (int i = 0; i < node.Replies.Count; i++)
            {
                DialogueReply r = node.Replies[i];
                var o = new SimOption { Reply = r, Index = i, Visible = true };
                if (r.IqScript.Length > 0 && Player.Other.TryGetValue(r.IqScript, out int needs) && (needs < 0 ? iq > -needs : iq < needs)) { o.Visible = false; o.Reason = "needs Intelligence " + r.IqScript + " = " + needs; }
                else if (r.MinIq < 0 && iq > -r.MinIq) { o.Visible = false; o.Reason = "only for Intelligence " + (-r.MinIq) + " or less"; }
                else if (r.MinIq > 0 && iq < r.MinIq) { o.Visible = false; o.Reason = "needs Intelligence " + r.MinIq; }
                else
                {
                    DialogueCondition failing = DialogueRules.FirstFailing(r.Conditions, Player);
                    if (failing != null)
                    {
                        o.Visible = false;
                        o.Reason = "needs: " + DialogueRules.DescribeGroup(r.Conditions, failing, Names, Protos, Quests) + (failing.Or || failing.Kind == CondKind.Script || DialogueTerms.Conditions.TryGetValue(failing.Kind, out DialogueTerm t) && t.YesNo ? "" : " (has " + DialogueRules.Actual(failing, Player) + ")");
                    }
                }
                list.Add(o);
            }
            return list;
        }

        /// <summary>Picks a reply: applies its results, rolls its check, and moves to the next node.</summary>
        public void Choose(int index)
        {
            if (Current == null || index < 0 || index >= Current.Replies.Count) return;
            DialogueReply r = Current.Replies[index];
            Said[Transcript.Count] = r.Reaction;
            int wording = r.Others.Count == 0 ? 0 : random.Next(r.Others.Count + 1);
            Transcript.Add("You: " + DialogueTexts.Shown(wording == 0 ? r.Text : r.Others[wording - 1].Text, Graph));
            if (r.Reaction != Reaction.Neutral) Transcript.Add(r.Reaction == Reaction.Good ? "   [The NPC likes that]" : "   [The NPC does not like that]");
            foreach (DialogueAction a in r.Actions) Do(a);
            int next = r.Target;
            if (r.Check != CheckKind.None)
            {
                bool pass = Roll(r);
                Transcript.Add("   [" + CheckText(r) + ": " + (pass ? "success" : "failure") + "]");
                if (!pass) next = r.FailTarget;
            }
            Go(next);
        }

        public string CheckText(DialogueReply r)
        {
            string what = r.Check == CheckKind.SkillRoll ? GameNames.Skills.ElementAtOrDefault(r.CheckRef) ?? "skill" : (Names != null ? Names.Stat(r.CheckRef) : "stat");
            return what + " roll" + (r.CheckMod != 0 ? " (" + (r.CheckMod > 0 ? "+" : "") + r.CheckMod + ")" : "");
        }



        /// <summary>A skill roll succeeds below skill + modifier on d100; a stat roll below (stat + modifier) on d10.</summary>
        private bool Roll(DialogueReply r)
        {
            if (Rolls == RollMode.AlwaysPass) return true;
            if (Rolls == RollMode.AlwaysFail) return false;
            if (r.Check == CheckKind.SkillRoll)
            {
                int skill = r.CheckRef >= 0 && r.CheckRef < Player.Skills.Length ? Player.Skills[r.CheckRef] : 0;
                return random.Next(1, 101) <= skill + r.CheckMod;
            }
            int stat = r.CheckRef >= 0 && r.CheckRef < Player.Special.Length ? Player.Special[r.CheckRef] : 0;
            return random.Next(1, 11) <= stat + r.CheckMod;
        }
    }
}
