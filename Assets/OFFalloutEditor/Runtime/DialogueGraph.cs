using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public enum CondKind { Skill, Stat, Level, Gender, Item, GlobalVar, LocalVar, Karma, Perk, Trait, Quest }
    public enum CondOp { AtLeast, AtMost, Equal, NotEqual, MoreThan, LessThan }
    public enum ActionKind { GiveItem, TakeItem, SetGlobal, AddGlobal, SetLocal, AddLocal, Karma, GiveXp, SetQuest, Barter, Combat }
    public enum CheckKind { None, SkillRoll, StatRoll }
    public enum Reaction { Good, Neutral, Bad }

    /// <summary>A check on the player or the story: "Speech at least 60", "has 2 Stimpaks", "quest stage is 3".</summary>
    [Serializable]
    public sealed class DialogueCondition
    {
        public CondKind Kind;
        public int Ref;          // skill, stat, item PID, variable, perk, trait or quest variable
        public CondOp Op = CondOp.AtLeast;
        public int Value;
    }

    /// <summary>Something that happens: give or take items, set a variable, karma, XP, quest stage, barter, combat.</summary>
    [Serializable]
    public sealed class DialogueAction
    {
        public ActionKind Kind;
        public int Ref;
        public int Value = 1;
    }

    [Serializable]
    public sealed class DialogueReply
    {
        public string Text = "";
        /// <summary>Lowest Intelligence that sees the reply; -3 means only Intelligence 3 or less (dumb replies).</summary>
        public int MinIq = 4;
        public Reaction Reaction = Reaction.Neutral;
        public List<DialogueCondition> Conditions = new List<DialogueCondition>();
        public List<DialogueAction> Actions = new List<DialogueAction>();
        /// <summary>Next node, or -1 to end the dialogue.</summary>
        public int Target = -1;
        public CheckKind Check;
        public int CheckRef;
        public int CheckMod;
        /// <summary>Node when the roll fails, or -1 to end.</summary>
        public int FailTarget = -1;
    }

    [Serializable]
    public sealed class DialogueNode
    {
        public int Id;
        public string Title = "";
        public string NpcText = "";
        public float X, Y;
        public List<DialogueAction> OnEnter = new List<DialogueAction>();
        public List<DialogueReply> Replies = new List<DialogueReply>();
    }

    /// <summary>Which node starts the talk; the first rule whose conditions all pass wins.</summary>
    [Serializable]
    public sealed class DialogueStart
    {
        public List<DialogueCondition> Conditions = new List<DialogueCondition>();
        public int Node;
    }

    /// <summary>A whole dialogue for one NPC script: nodes, start rules and the line it floats when it will not talk.</summary>
    [Serializable]
    public sealed class DialogueGraph
    {
        public string ScriptName = "NEWNPC";
        public string NpcName = "Stranger";
        /// <summary>Line in scripts.lst (0-based) the exported script uses for its messages.</summary>
        public int ScriptIndex = -1;
        public string RefuseText = "I have nothing to say to you.";
        public List<DialogueStart> Starts = new List<DialogueStart>();
        public List<DialogueNode> Nodes = new List<DialogueNode>();

        public static DialogueGraph CreateNew(string name)
        {
            var g = new DialogueGraph { ScriptName = name };
            DialogueNode first = g.AddNode(40, 40);
            first.Title = "Greeting";
            first.NpcText = "Hello, stranger.";
            first.Replies.Add(new DialogueReply { Text = "Goodbye." });
            g.Starts.Add(new DialogueStart { Node = first.Id });
            return g;
        }

        public DialogueNode Find(int id) { return Nodes.FirstOrDefault(n => n.Id == id); }

        public DialogueNode AddNode(float x, float y)
        {
            var n = new DialogueNode { Id = Nodes.Count == 0 ? 1 : Nodes.Max(o => o.Id) + 1, X = x, Y = y };
            n.Title = "Node " + n.Id;
            Nodes.Add(n);
            return n;
        }

        /// <summary>Removes a node and points every reply and start rule that led to it at the end of the dialogue.</summary>
        public void RemoveNode(int id)
        {
            Nodes.RemoveAll(n => n.Id == id);
            foreach (DialogueNode n in Nodes)
                foreach (DialogueReply r in n.Replies)
                {
                    if (r.Target == id) r.Target = -1;
                    if (r.FailTarget == id) r.FailTarget = -1;
                }
            Starts.RemoveAll(s => s.Node == id);
        }

        public string ToJson() { return JsonUtility.ToJson(this, true); }

        public static DialogueGraph FromJson(string json)
        {
            DialogueGraph g = JsonUtility.FromJson<DialogueGraph>(json);
            if (g == null || g.Nodes == null) throw new FormatException("This is not a dialogue file.");
            return g;
        }

        /// <summary>Problems that would make the dialogue break in the game.</summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            if (!DialogueDocument.IsValidName(ScriptName + ".MSG", out string nameError)) issues.Add("Script name: " + nameError);
            if (Nodes.Count == 0) issues.Add("The dialogue has no nodes.");
            if (Starts.Count == 0) issues.Add("No start rule: the NPC never talks.");
            foreach (DialogueStart s in Starts) if (Find(s.Node) == null) issues.Add("A start rule points at a missing node.");
            foreach (DialogueNode n in Nodes)
            {
                if (string.IsNullOrWhiteSpace(n.NpcText)) issues.Add(n.Title + ": the NPC line is empty.");
                if (n.Replies.Count == 0) issues.Add(n.Title + ": no replies, so the player cannot leave it.");
                if (n.Replies.Count > 19) issues.Add(n.Title + ": more than 19 replies.");
                foreach (DialogueReply r in n.Replies)
                {
                    if (r.Target >= 0 && Find(r.Target) == null) issues.Add(n.Title + ": a reply points at a missing node.");
                    if (r.Check != CheckKind.None && r.FailTarget >= 0 && Find(r.FailTarget) == null) issues.Add(n.Title + ": a failed check points at a missing node.");
                }
            }
            return issues;
        }

        /// <summary>
        /// Things that may go wrong but do not stop the export. Give the text of scripts.lst, when known, to check the
        /// script's "# local_vars=" count.
        /// </summary>
        public List<string> Warnings(string scriptsLst = null)
        {
            var warnings = new List<string>();
            foreach (DialogueNode n in Nodes)
                if (n.Replies.Count > 0 && n.Replies.All(r => r.Conditions.Count > 0))
                    warnings.Add(n.Title + ": every reply has conditions. If none pass, the player has no reply and the talk just ends. Add one reply with no conditions.");
            foreach (DialogueNode n in Nodes)
            {
                int hidden = DialogueFit.Hidden(n);
                if (hidden > 0) warnings.Add(n.Title + ": when all replies show, " + hidden + " do(es) not fit the dialogue window and cannot be picked. It holds nine lines, or eight short replies. Shorten them or split the node.");
                if (n.Replies.Count > 0 && !DialogueFit.LowIntCanAnswer(n)) warnings.Add(n.Title + ": a player with Intelligence 3 or less has no reply, so the talk ends here for them. Add a dumb reply.");
            }
            CheckLocalVars(warnings, scriptsLst);
            return warnings;
        }

        /// <summary>How many local variables the script needs: the highest local variable number used, plus one.</summary>
        public int LocalVarCount()
        {
            var conds = Starts.SelectMany(s => s.Conditions).Concat(Nodes.SelectMany(n => n.Replies.SelectMany(r => r.Conditions)));
            var acts = Nodes.SelectMany(n => n.OnEnter.Concat(n.Replies.SelectMany(r => r.Actions)));
            int max = -1;
            foreach (DialogueCondition c in conds) if (c.Kind == CondKind.LocalVar) max = Math.Max(max, c.Ref);
            foreach (DialogueAction a in acts) if (a.Kind == ActionKind.SetLocal || a.Kind == ActionKind.AddLocal) max = Math.Max(max, a.Ref);
            return max + 1;
        }

        private void CheckLocalVars(List<string> issues, string scriptsLst)
        {
            int need = LocalVarCount();
            if (need <= 0) return;
            string advice = "The dialogue uses " + need + " local variable" + (need == 1 ? "" : "s") + ". The script's line in scripts.lst must have \"# local_vars=" + need + "\" (or more), or the game cannot keep them.";
            string[] lines = scriptsLst?.Replace("\r", "").Split('\n');
            if (lines == null || ScriptIndex < 0 || ScriptIndex >= lines.Length) { issues.Add(advice); return; }
            var m = System.Text.RegularExpressions.Regex.Match(lines[ScriptIndex], @"local_vars\s*=\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            int have = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            if (have < need) issues.Add(advice + " Now it says " + have + ".");
        }
    }
}
