using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    public sealed partial class DialogueSim
    {
        /// <summary>How many steps Go back remembers, here and in the exported script.</summary>
        public const int BackSteps = 8;
        private readonly List<int> back = new List<int>();
        private bool wasQuiet;

        // The replies as they were when the node was entered: what happens after the line does not change them.
        private List<SimOption> shown;
        private int jumps;

        /// <summary>Starts the talk at one node, whatever the start rules say.</summary>
        public void StartAt(DialogueNode node)
        {
            Transcript.Clear();
            Said.Clear();
            Ended = false;
            back.Clear();
            wasQuiet = Player.NpcQuiet;
            Transcript.Add("-- The test starts at " + node.Title + ". --");
            Enter(node);
        }

        /// <summary>Does a result, when its conditions pass, and writes it down.</summary>
        private void Do(DialogueAction a)
        {
            if (DialogueRules.FirstFailing(a.When, Player) != null) return;
            string special = null;
            if (a.Kind == ActionKind.RandomVariable) special = "(" + (Player.Other[a.Text] = random.Next(Math.Min(a.Extra, a.Value), Math.Max(a.Extra, a.Value) + 1)) + ")";
            else if (a.Kind == ActionKind.RollVariable) special = (Player.Other[a.Text] = Roll(new DialogueReply { Check = CheckKind.SkillRoll, CheckRef = a.Ref, CheckMod = a.Extra }) ? 1 : 0) == 1 ? "(success)" : "(failure)";
            else special = DialogueRules.Apply(a, Player);
            if (a.Kind == ActionKind.SayAndWait || a.Kind == ActionKind.SayLine) { Transcript.Add(Graph.NpcName + ": " + DialogueTexts.Shown(a.Text, Graph)); return; }
            if (a.Kind == ActionKind.DebugNote) return;
            string says = a.HasWords ? (a.Kind == ActionKind.Message ? "Message: " : "The NPC floats: ") + DialogueTexts.Shown(a.Text, Graph) : DialogueRules.Describe(a, Names, Protos, Quests);
            Transcript.Add("   [" + says + "]" + (special != null ? " " + special : ""));
        }

        /// <summary>The first rule of the node that passes takes the talk to another one.</summary>
        private bool GoesOn(DialogueNode node)
        {
            foreach (DialogueStart s in node.Routes)
            {
                if (DialogueRules.FirstFailing(s.Conditions, Player) != null) continue;
                DialogueNode to = Graph.Find(s.Node);
                if (to == null || ++jumps > 50) { jumps = 0; End(); return true; }
                Transcript.Add("   [" + node.Title + " goes on to " + to.Title + "]");
                Enter(to);
                return true;
            }
            jumps = 0;
            if (!node.IsSilent) return false;
            End();
            return true;
        }

        private string LineOf(DialogueNode node)
        {
            if (node.AnyLine && node.Lines.Count > 0) return node.Lines[random.Next(node.Lines.Count)].Text;
            foreach (DialogueLine l in node.Lines) if (node.Code.Length == 0 && DialogueRules.FirstFailing(l.Conditions, Player) == null) return l.Text;
            return node.NpcText;
        }

        private void FloatQuiet() { if (!string.IsNullOrWhiteSpace(Graph.QuietText)) Transcript.Add(Graph.NpcName + " (floating): " + Graph.QuietText); }

        /// <summary>Follows a reply: to a node, back to the node before, or out of the dialogue.</summary>
        private void Go(int target)
        {
            if (target == DialogueReply.GoBack)
            {
                if (back.Count == 0) { End(); return; }
                int id = back[back.Count - 1];
                back.RemoveAt(back.Count - 1);
                // What happens on entering a node does not happen again on the way back.
                Enter(Graph.Find(id), true);
                return;
            }
            if (target < 0) { End(); return; }
            if (Current != null && Current.Id != target)
            {
                back.Add(Current.Id);
                if (back.Count > BackSteps) back.RemoveAt(0);
            }
            Enter(Graph.Find(target));
        }

        /// <summary>The player attacks the NPC or is caught stealing, outside the dialogue.</summary>
        public void Outside(bool attack)
        {
            Transcript.Add(attack ? "-- You hit the NPC. --" : "-- The NPC catches you stealing. --");
            if (Player.NpcQuiet || !(attack ? Graph.QuietWhenAttacked : Graph.QuietWhenRobbed)) return;
            Player.NpcQuiet = wasQuiet = true;
            Current = null;
            Ended = true;
            FloatQuiet();
        }
    }
}
