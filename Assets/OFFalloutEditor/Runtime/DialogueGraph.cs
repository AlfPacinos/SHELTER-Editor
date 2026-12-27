using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public enum CondKind { Skill, Stat, Level, Gender, Item, GlobalVar, LocalVar, Karma, Perk, Trait, Quest, Script,
        Caps, GlobalFlag, LocalFlag, MapVar, InParty, PartySize, Wears, HoldsWeapon, Hour, Days, Month, MonthDay, OnMap, InTown, AreaKnown, FirstVisit, NpcItem, NpcCaps, Health, Poisoned, SeesPlayer, Variable,
        GlobalPart, HasItem, NpcHasItem, NpcIsHurt, PlayerIsHurt, NpcState, NpcIs, NpcKind, NpcOnHex, NpcInParty, NpcTeam, NpcSeesMember, LineExists, OtherStat, RoomForFollower }
    public enum CondOp { AtLeast, AtMost, Equal, NotEqual, MoreThan, LessThan }
    public enum ActionKind { GiveItem, TakeItem, SetGlobal, AddGlobal, SetLocal, AddLocal, Karma, GiveXp, SetQuest, Barter, Combat, StopTalking, RunScript,
        GlobalFlagOn, GlobalFlagOff, LocalFlagOn, LocalFlagOff, SetMapVar, AddMapVar, Caps, NpcCaps, FadeOut, FadeIn, PassTime, MarkArea, Heal, Poison, RadiationUp, RadiationDown, TrainSkill,
        JoinParty, LeaveParty, NpcHides, NpcShows, NpcDies, MoveNpc, MovePlayer, GoToMap, WorldMap, PlaySound, BarterWith, BarterPrices,
        Message, FloatLine, SetVariable, AddVariable, Remember, RandomVariable, RollVariable, CallPart, DebugNote, SayAndWait, SayLine, GivePerk, NpcTeam, NpcFights, CurePoison, HandOver, SharedValue,
        BecomeFollower, FollowerLeaves, FollowerWaits, FollowDistance }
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
        /// <summary>A second number: the flag, or the slot.</summary>
        public int Extra;
        /// <summary>The test of "Script condition", or the name of a variable.</summary>
        public string Text = "";
        /// <summary>This one or the next: one of them is enough.</summary>
        public bool Or;

        public DialogueCondition Copy() { return (DialogueCondition)MemberwiseClone(); }
    }

    [Serializable]
    public sealed class DialogueReply
    {
        /// <summary>Its number in the .MSG file it came from, 0 for a new line.</summary>
        public int Msg;
        /// <summary>Target that returns to the node shown before this one.</summary>
        public const int GoBack = -2;
        public string Text = "";
        /// <summary>Lowest Intelligence that sees the reply; -3 means only Intelligence 3 or less (dumb replies).</summary>
        public int MinIq = 4;
        /// <summary>The Intelligence it needs, worked out in script; used in place of MinIq.</summary>
        public string IqScript = "";
        /// <summary>Other wordings: the game picks one by chance each time.</summary>
        public List<DialogueLine> Others = new List<DialogueLine>();
        public Reaction Reaction = Reaction.Neutral;
        public List<DialogueCondition> Conditions = new List<DialogueCondition>();
        public List<DialogueAction> Actions = new List<DialogueAction>();
        /// <summary>Next node, -1 to end the dialogue, or GoBack.</summary>
        public int Target = -1;
        public CheckKind Check;
        public int CheckRef;
        public int CheckMod;
        /// <summary>Node when the roll fails, -1 to end, or GoBack.</summary>
        public int FailTarget = -1;
    }

    /// <summary>Something else the NPC says in a node when its conditions pass.</summary>
    [Serializable]
    public sealed class DialogueLine
    {
        public string Text = "";
        public int Msg;
        public List<DialogueCondition> Conditions = new List<DialogueCondition>();
    }

    [Serializable]
    public sealed class DialogueNode
    {
        public int Id;
        public string Title = "";
        public string NpcText = "";
        public int Msg;
        /// <summary>Lines said in place of NpcText: the first whose conditions pass, or any of them when AnyLine is on.</summary>
        public List<DialogueLine> Lines = new List<DialogueLine>();
        public bool AnyLine;
        /// <summary>Without replies of its own the line still waits for some: another part of the script offers them.</summary>
        public bool LineOnly;
        /// <summary>Checked before the NPC speaks: the first that passes goes on to another node at once.</summary>
        public List<DialogueStart> Routes = new List<DialogueStart>();
        /// <summary>Happens after the line and the replies are chosen, so they still see the old values.</summary>
        public List<DialogueAction> Later = new List<DialogueAction>();
        /// <summary>The procedure of the game script this node was read from.</summary>
        public string Procedure = "";
        /// <summary>A short note shown on the graph and in lists. Not exported.</summary>
        public string Comment = "";
        /// <summary>The whole procedure, when the game does something here that a node cannot say. Only the words can be changed.</summary>
        public string Code = "";
        public float X, Y;
        public List<DialogueAction> OnEnter = new List<DialogueAction>();
        public List<DialogueReply> Replies = new List<DialogueReply>();

        /// <summary>A node that says nothing: it only decides where the talk goes on.</summary>
        public bool IsSilent { get { return Routes.Count > 0 && Replies.Count == 0 && Lines.Count == 0 && string.IsNullOrWhiteSpace(NpcText); } }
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
    public sealed partial class DialogueGraph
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

        public static DialogueGraph CreateNew(string name, string template)
        {
            if (string.IsNullOrWhiteSpace(template)) return CreateNew(name);
            string t = template.Trim().ToLowerInvariant();
            if (t == "greeting") return CreateGreeting(name);
            if (t == "shop") return CreateShop(name);
            if (t == "quest" || t == "questgiver" || t == "quest giver" || t == "quest-giver") return CreateQuestGiver(name);
            if (t == "follower" || t == "companion") return CreateFollower(name);
            return CreateNew(name);
        }

        /// <summary>Every result of the dialogue, wherever it stands.</summary>
        public IEnumerable<DialogueAction> AllActions() { return Nodes.SelectMany(n => n.AllActions()); }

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
            if (FollowNode == id) FollowNode = -1;
            if (WaitNode == id) WaitNode = -1;
            foreach (DialogueNode n in Nodes) n.Routes.RemoveAll(s => s.Node == id);
        }

        /// <summary>Nodes that no start rule and no reply can reach.</summary>
        public List<DialogueNode> UnreachableNodes()
        {
            // A script of the game may open any box by itself, so nothing can be said there.
            if (IsFromGame) return new List<DialogueNode>();
            var seen = new HashSet<int>();
            var stack = new Stack<int>();
            foreach (DialogueStart s in Starts) if (Find(s.Node) != null) { stack.Push(s.Node); seen.Add(s.Node); }
            if (FollowNode >= 0 && Find(FollowNode) != null) { stack.Push(FollowNode); seen.Add(FollowNode); }
            if (WaitNode >= 0 && Find(WaitNode) != null) { stack.Push(WaitNode); seen.Add(WaitNode); }
            // routes from nodes
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                DialogueNode n = Find(id);
                if (n == null) continue;
                foreach (DialogueReply r in n.Replies)
                {
                    if (r.Target >= 0 && Find(r.Target) != null && !seen.Contains(r.Target)) { seen.Add(r.Target); stack.Push(r.Target); }
                    if (r.FailTarget >= 0 && Find(r.FailTarget) != null && !seen.Contains(r.FailTarget)) { seen.Add(r.FailTarget); stack.Push(r.FailTarget); }
                }
                foreach (DialogueStart s in n.Routes) if (Find(s.Node) != null && !seen.Contains(s.Node)) { seen.Add(s.Node); stack.Push(s.Node); }
            }
            return Nodes.Where(n => !seen.Contains(n.Id)).ToList();
        }

        /// <summary>Nodes that reference the given quest global variable (as a Quest stage condition/result).</summary>
        public List<int> NodesReferencingQuest(int questGvar)
        {
            var ids = new List<int>();
            foreach (DialogueNode n in Nodes)
            {
                bool hit = n.OnEnter.Concat(n.Later).Any(a => (a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == questGvar)
                    || n.Replies.Any(r => r.Conditions.Any(c => (c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == questGvar))
                    || n.Replies.Any(r => r.Actions.Any(a => (a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == questGvar));
                if (hit) ids.Add(n.Id);
            }
            return ids;
        }

                 public string ToJson() { return JsonUtility.ToJson(this, true); }

        public static DialogueGraph FromJson(string json)
        {
            DialogueGraph g = JsonUtility.FromJson<DialogueGraph>(json);
            if (g == null || g.Nodes == null) throw new FormatException("This is not a dialogue file.");
            g.ScriptName = (g.ScriptName ?? "").Trim();
            return g;
        }

        /// <summary>Problems that would make the dialogue break in the game.</summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            if (!DialogueDocument.IsValidName(ScriptName + ".MSG", out string nameError)) issues.Add("Script name: " + nameError);
            if (Nodes.Count == 0) issues.Add("The dialogue has no nodes.");
            if (Starts.Count == 0 && !IsFromGame) issues.Add("No start rule: the NPC never talks.");
            foreach (DialogueStart s in Starts) if (Find(s.Node) == null) issues.Add("A start rule points at a missing node.");
            foreach (DialogueNode n in Nodes)
            {
                if (string.IsNullOrWhiteSpace(n.NpcText) && !n.IsSilent && n.Msg == 0 && n.Lines.Count == 0 && n.Procedure.Length == 0) issues.Add(n.Title + ": the NPC line is empty.");
                if (n.Replies.Count == 0 && !n.IsSilent && !IsFromGame) issues.Add(n.Title + ": no replies, so the player cannot leave it.");
                if (n.Routes.Any(s => Find(s.Node) == null)) issues.Add(n.Title + ": a rule that goes on points at a missing node.");
                if (n.Replies.Count > 19 && n.Code.Length == 0) issues.Add(n.Title + ": more than 19 replies.");
                foreach (DialogueReply r in n.Replies)
                {
                    if (r.Target >= 0 && Find(r.Target) == null) issues.Add(n.Title + ": a reply points at a missing node.");
                    if (r.Check != CheckKind.None && r.FailTarget >= 0 && Find(r.FailTarget) == null) issues.Add(n.Title + ": a failed check points at a missing node.");
                }
            }
            if (AllConditionLists().SelectMany(l => l).Where(c => c.Kind == CondKind.Script).Select(c => DialogueScript.TestProblem(c.Text)).FirstOrDefault(p => p != null) is string bad) issues.Add("A script condition cannot run: " + bad + ".");
            foreach (DialogueNode n in Nodes)
                if (n.Replies.Any(r => r.Conditions.Any(c => c.Kind == CondKind.Quest && c.Ref < 0)
                    || r.Actions.Any(a => a.Kind == ActionKind.SetQuest && a.Ref < 0)))
                    issues.Add(n.Title + ": a reply uses a quest, but no quest is chosen.");
            CheckActions(issues);
            issues.AddRange(ShopProblems());
            foreach (var p in DialogueScript.All(this))
                if (DialogueScript.Problem(p.Value.Text) is string wrong) issues.Add(p.Key.Title + ": the script cannot run: " + wrong + ".");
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
                    warnings.Add(n.Title + ": every reply has conditions. If none pass, the player has no reply and the dialogue just ends. Add one reply with no conditions.");
            foreach (DialogueNode n in Nodes)
            {
                int hidden = DialogueFit.Hidden(n);
                if (hidden > 0) warnings.Add(n.Title + ": when all replies show, " + hidden + " do(es) not fit the dialogue window and cannot be picked. It holds nine lines, or eight short replies. Shorten them or split the node.");
                if (n.Replies.Count > 0 && !DialogueFit.LowIntCanAnswer(n)) warnings.Add(n.Title + ": a player with Intelligence 3 or less has no reply, so the dialogue ends here for them. Add a dumb reply.");
            }
            if (DialogueScript.All(this).Any(p => DialogueScript.NamesLocal(p.Value.Text))) warnings.Add("A script names a local variable. Use its number, so the editor can count it and does not use the same one.");
            foreach (DialogueNode n in UnreachableNodes()) warnings.Add(n.Title + ": this node cannot be reached from any start rule or reply.");
            foreach (DialogueNode n in TrappedNodes())
                warnings.Add(n.Title + ": no reply here ends the dialogue and no way leads to an end. The player can only go round in circles. Add a reply that ends the dialogue.");
            CheckLocalVars(warnings, scriptsLst);
            return warnings;
        }


        private void CheckLocalVars(List<string> issues, string scriptsLst)
        {
            int need = LocalVarCount();
            if (need <= 0 || need <= GameLocals) return;
            string advice = "The dialogue uses " + need + " local variable" + (need == 1 ? "" : "s") + ". The script's line in scripts.lst must have \"# local_vars=" + need + "\" (or more), or the game cannot keep them.";
            string[] lines = scriptsLst?.Replace("\r", "").Split('\n');
            // A script the list does not have yet gets its line, with the right number, when it is added.
            if (lines != null && !DialogueSetup.IsLineOf(lines, ScriptIndex, ScriptName)) return;
            if (lines == null) { issues.Add(advice); return; }
            var m = System.Text.RegularExpressions.Regex.Match(lines[ScriptIndex], @"local_vars\s*=\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            int have = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            if (have < need) issues.Add(advice + " Now it says " + have + ". Export to game changes it for you.");
        }
    }
}
