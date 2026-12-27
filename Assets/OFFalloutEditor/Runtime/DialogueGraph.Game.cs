using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A line of a .MSG file that no node uses: what the NPC floats, what the player sees when looking.</summary>
    [Serializable]
    public sealed class DialogueKeptLine
    {
        public int Id;
        public string Sound = "", Text = "";
    }

    /// <summary>What a dialogue read from the game brings along, so that an export keeps the rest of the NPC's script.</summary>
    public sealed partial class DialogueGraph
    {
        /// <summary>The parts of the script that are not nodes, as source: combat, looking, timers, and the start of the talk.</summary>
        public string Rest = "";
        /// <summary>Whether the script uses one talking head and one background, so that they can be set here.</summary>
        public bool HeadIsSet, BackgroundIsSet;
        /// <summary>How many local variables scripts.lst gives the script.</summary>
        public int GameLocals;
        /// <summary>Procedures that were nodes. The rest of the script may call them.</summary>
        public List<string> NodeProcedures = new List<string>();
        public List<DialogueKeptLine> Kept = new List<DialogueKeptLine>();

        /// <summary>True for a dialogue read from a game script, which keeps its own start.</summary>
        public bool IsFromGame { get { return Rest.Length > 0; } }

        [NonSerialized] private HashSet<string> parts;
        [NonSerialized] private string partsOf;

        /// <summary>True when the game's script has a procedure with this name.</summary>
        internal bool HasPart(string name)
        {
            if (parts == null || partsOf != Rest)
            {
                partsOf = Rest;
                parts = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(Rest, @"\bprocedure (\w+)").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).Concat(NodeProcedures), StringComparer.OrdinalIgnoreCase);
            }
            return parts.Contains(name);
        }

        /// <summary>Every list of conditions in the dialogue.</summary>
        public IEnumerable<List<DialogueCondition>> AllConditionLists()
        {
            foreach (DialogueStart s in Starts) yield return s.Conditions;
            yield return QuietConditions;
            foreach (DialogueNode n in Nodes)
            {
                foreach (DialogueStart s in n.Routes) yield return s.Conditions;
                foreach (DialogueLine l in n.Lines) yield return l.Conditions;
                foreach (DialogueReply r in n.Replies) yield return r.Conditions;
            }
            foreach (DialogueAction a in AllActions())
            {
                if (a.When.Count > 0) yield return a.When;
                if (a.Tests.Count > 0) yield return a.Tests;
            }
        }

        /// <summary>What is wrong with conditions, results and their scripts, wherever they stand.</summary>
        internal List<string> ResultProblems()
        {
            var list = new List<string>();
            if (AllConditionLists().SelectMany(l => l).Where(c => c.Kind == CondKind.Script).Select(c => DialogueScript.TestProblem(c.Text)).FirstOrDefault(p => p != null) is string bad) list.Add("A script condition cannot run: " + bad + ".");
            CheckActions(list);
            foreach (var p in DialogueScript.All(this)) if (DialogueScript.Problem(p.Value.Text) is string wrong) list.Add(p.Key.Title + ": the script cannot run: " + wrong + ".");
            return list;
        }

        private void CheckActions(List<string> issues)
        {
            foreach (string name in DialogueAction.VariablesOf(this))
                if (!DialogueAction.IsName(name)) issues.Add("\"" + name + "\" cannot be the name of a variable: use letters, digits and _.");
                else if (System.Text.RegularExpressions.Regex.IsMatch(name, "^" + DialogueExport.OwnNames + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) issues.Add("The export uses the name " + name + " itself: choose another name for this variable.");
            foreach (DialogueNode n in Nodes)
                foreach (DialogueAction a in n.AllActions())
                {
                    if (a.Kind == ActionKind.CallPart && !DialogueExport.HasProcedure(this, a.Text)) issues.Add(n.Title + ": the script has no part named \"" + a.Text + "\".");
                    if (a.Kind == ActionKind.Remember && a.Tests.Count == 0) issues.Add(n.Title + ": \"Remember an answer\" has no question.");
                    if ((a.Kind == ActionKind.DebugNote || a.Script.Length > 0) && DialogueScript.TestProblem(a.Script) is string wrong) issues.Add(n.Title + ": a value in script cannot run: " + wrong + ".");
                    if (a.HasWords && a.Text.Length == 0 && a.Msg == 0) issues.Add(n.Title + ": a message has no words.");
                    if (a.Kind == ActionKind.SharedValue && (a.Text.Length != 8 || a.Text.Contains("\""))) issues.Add(n.Title + ": the name of a shared value must have exactly 8 letters.");
                }
        }

        /// <summary>How many local variables the script needs: the highest local variable number used, plus one.</summary>
        public int LocalVarCount()
        {
            int max = Math.Max(GameLocals - 1, RestLocal());
            foreach (DialogueCondition c in AllConditionLists().SelectMany(l => l))
                if (c.Kind == CondKind.LocalVar || c.Kind == CondKind.LocalFlag) max = Math.Max(max, c.Ref);
                else if (c.Kind == CondKind.Script) max = Math.Max(max, DialogueScript.HighestLocal(c.Text));
            foreach (DialogueAction a in Nodes.SelectMany(n => n.AllActions())) if (a.Kind == ActionKind.SetLocal || a.Kind == ActionKind.AddLocal || a.Kind == ActionKind.LocalFlagOn || a.Kind == ActionKind.LocalFlagOff) max = Math.Max(max, a.Ref); else if (a.Script.Length > 0) max = Math.Max(max, DialogueScript.HighestLocal(a.Script));
            foreach (var p in DialogueScript.All(this)) max = Math.Max(max, DialogueScript.HighestLocal(p.Value.Text));
            // The mark that the NPC stopped talking takes the first free one, then come the two of a follower.
            return max + 1 + (UsesQuiet ? 1 : 0) + (UsesFollower ? 2 : 0) + (Uses != null ? 1 : 0) + (UsesShop ? 1 : 0);
        }

        [NonSerialized] private string restRead;
        [NonSerialized] private int restLocal;

        private int RestLocal()
        {
            if (!ReferenceEquals(restRead, Rest)) { restRead = Rest; restLocal = Rest.Length == 0 ? -1 : DialogueScript.HighestLocal(Rest); }
            return restLocal;
        }

        /// <summary>Puts the boxes in columns, from the first line of the talk to the last. A height function, when given, keeps the boxes from overlapping.</summary>
        public void Arrange(Func<DialogueNode, float> height = null)
        {
            var column = new Dictionary<int, int>();
            var queue = new Queue<int>();
            Action<int, int> reach = (id, at) => { if (id >= 0 && !column.ContainsKey(id) && Find(id) != null) { column[id] = at; queue.Enqueue(id); } };
            Action run = () =>
            {
                while (queue.Count > 0)
                {
                    DialogueNode n = Find(queue.Dequeue());
                    int next = column[n.Id] + 1;
                    foreach (DialogueStart s in n.Routes) reach(s.Node, next);
                    foreach (DialogueReply r in n.Replies) { reach(r.Target, next); if (r.Check != CheckKind.None) reach(r.FailTarget, next); }
                }
            };
            foreach (DialogueStart s in Starts) reach(s.Node, 0);
            run();
            foreach (DialogueNode n in Nodes) { reach(n.Id, 0); run(); }
            var bottom = new Dictionary<int, float>();
            foreach (DialogueNode n in Nodes.OrderBy(n => column[n.Id]).ToList())
            {
                int c = column[n.Id];
                bottom.TryGetValue(c, out float y);
                n.X = 40f + c * 310f;
                n.Y = 40f + y;
                float nodeH = height == null ? 96f + Math.Max(1, n.Replies.Count) * 21f : height(n);
                bottom[c] = y + nodeH + (height == null ? 0f : 20f);
            }
        }
    }

    public static class DialogueNodeParts
    {
        public static IEnumerable<DialogueAction> AllActions(this DialogueNode n) { return n.OnEnter.Concat(n.Later).Concat(n.Replies.SelectMany(r => r.Actions)); }
    }
}
