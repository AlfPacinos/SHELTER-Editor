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
    public sealed class DialogueSim
    {
        public readonly DialogueGraph Graph;
        public TestCharacter Player;
        public RollMode Rolls = RollMode.Roll;
        public DialogueNode Current;
        public bool Ended;
        public readonly List<string> Transcript = new List<string>();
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
            Ended = false;
            Current = null;
            foreach (DialogueStart s in Graph.Starts)
            {
                DialogueCondition failing = DialogueRules.FirstFailing(s.Conditions, Player);
                if (failing != null) continue;
                Enter(Graph.Find(s.Node));
                return;
            }
            Transcript.Add(Graph.NpcName + " (floating): " + Graph.RefuseText);
            Transcript.Add("-- The NPC will not talk: no start rule matches the test character. --");
            Ended = true;
        }

        private void Enter(DialogueNode node)
        {
            if (node == null) { End(); return; }
            Current = node;
            foreach (DialogueAction a in node.OnEnter) Note(DialogueRules.Apply(a, Player), a);
            Transcript.Add(Graph.NpcName + ": " + node.NpcText);
        }

        private void Note(string special, DialogueAction a)
        {
            Transcript.Add("   [" + DialogueRules.Describe(a, Names, Protos, Quests) + "]" + (special != null ? " " + special : ""));
        }

        private void End()
        {
            Current = null;
            Ended = true;
            Transcript.Add("-- End of dialogue --");
        }

        /// <summary>Every reply of the current node, with the reason a hidden one is hidden.</summary>
        public List<SimOption> Options()
        {
            var list = new List<SimOption>();
            if (Current == null) return list;
            // Like giQ_Option in the game: Smooth Talker ranks count as extra Intelligence.
            int iq = Player.Special[4] + DialogueRules.PerkRank(Player, DialogueRules.SmoothTalkerPerk);
            for (int i = 0; i < Current.Replies.Count; i++)
            {
                DialogueReply r = Current.Replies[i];
                var o = new SimOption { Reply = r, Index = i, Visible = true };
                if (r.MinIq < 0 && iq > -r.MinIq) { o.Visible = false; o.Reason = "only for Intelligence " + (-r.MinIq) + " or less"; }
                else if (r.MinIq > 0 && iq < r.MinIq) { o.Visible = false; o.Reason = "needs Intelligence " + r.MinIq; }
                else
                {
                    DialogueCondition failing = DialogueRules.FirstFailing(r.Conditions, Player);
                    if (failing != null)
                    {
                        o.Visible = false;
                        o.Reason = "needs: " + DialogueRules.Describe(failing, Names, Protos, Quests) + " (has " + DialogueRules.Actual(failing, Player) + ")";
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
            Transcript.Add("You: " + r.Text);
            foreach (DialogueAction a in r.Actions) Note(DialogueRules.Apply(a, Player), a);
            int next = r.Target;
            if (r.Check != CheckKind.None)
            {
                bool pass = Roll(r);
                Transcript.Add("   [" + CheckText(r) + ": " + (pass ? "success" : "failure") + "]");
                if (!pass) next = r.FailTarget;
            }
            if (next < 0) End();
            else Enter(Graph.Find(next));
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
