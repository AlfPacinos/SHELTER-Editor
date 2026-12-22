using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The conditions and results of DialogueTerms in plain words, and what they do in the test.</summary>
    public static partial class DialogueRules
    {
        /// <summary>One of several: conditions joined by "or" stand together.</summary>
        public static List<List<DialogueCondition>> Groups(IEnumerable<DialogueCondition> list)
        {
            var groups = new List<List<DialogueCondition>>();
            bool more = false;
            foreach (DialogueCondition c in list)
            {
                if (!more) groups.Add(new List<DialogueCondition>());
                groups[groups.Count - 1].Add(c);
                more = c.Or;
            }
            return groups;
        }

        /// <summary>The first condition that fails, or null when all pass. Of a group joined by "or" one is enough.</summary>
        public static DialogueCondition FirstFailing(IEnumerable<DialogueCondition> list, TestCharacter p)
        {
            return Groups(list).FirstOrDefault(g => !g.Any(c => Passes(c, p)))?[0];
        }

        /// <summary>Every condition of the group this one is in, in words.</summary>
        public static string DescribeGroup(IEnumerable<DialogueCondition> list, DialogueCondition one, GameNames names, ProtoDatabase protos, QuestBook quests)
        {
            return string.Join(" or ", Groups(list).First(g => g.Contains(one)).Select(c => Describe(c, names, protos, quests)));
        }

        private static string About(TermRef kind, int r, GameNames names, ProtoDatabase protos)
        {
            switch (kind)
            {
                case TermRef.Global: return names != null ? names.Global(r) : "GVAR " + r;
                case TermRef.Item: return ItemName(r, protos);
                case TermRef.Critter: return protos != null && protos.TryGet(r, out ProtoInfo p) && !string.IsNullOrEmpty(p.Name) ? p.Name : "critter " + r;
                case TermRef.Skill: return r >= 0 && r < GameNames.Skills.Length ? GameNames.Skills[r] : "skill " + r;
                case TermRef.Perk: return names != null ? names.Perk(r) : "perk " + r;
                case TermRef.Area: return names != null && names.Areas.TryGetValue(r, out string area) ? area : "place " + r;
                default: return r.ToString();
            }
        }

        private static string Say(DialogueTerm t, int about, int extra, int value, string text, GameNames names, ProtoDatabase protos)
        {
            string second = t.Extra == "Slot" ? (extra >= 0 && extra < DialogueTerms.Slots.Length ? DialogueTerms.Slots[extra] : "in slot " + extra) : extra.ToString();
            bool signed = t.Value == "Caps" || t.Value == "Percent";
            return t.Says.Replace("{0}", About(t.Ref, about, names, protos)).Replace("{1}", second).Replace("{v}", (signed && value > 0 ? "+" : "") + value).Replace("{s}", text);
        }

        private static string DescribeTerm(DialogueCondition c, GameNames names, ProtoDatabase protos)
        {
            string op = OpWords[(int)c.Op] + " " + c.Value;
            if (c.Kind == CondKind.Variable) return IsNot(c) ? c.Text + " is not set" : c.Op == CondOp.NotEqual && c.Value == 0 ? c.Text + " is set" : c.Text + " " + op;
            if (!DialogueTerms.Conditions.TryGetValue(c.Kind, out DialogueTerm t)) return null;
            string says = Say(t, c.Ref, c.Extra, c.Value, "", names, protos);
            return t.YesNo ? (Compare(1, c.Op, c.Value) ? "" : "Not: ") + says : says + " " + op;
        }

        private static bool IsNot(DialogueCondition c) { return c.Op == CondOp.Equal && c.Value == 0; }

        private static string DescribeTerm(DialogueAction a, GameNames names, ProtoDatabase protos, QuestBook quests)
        {
            switch (a.Kind)
            {
                case ActionKind.Message: return "Message: " + Short(a.Text);
                case ActionKind.FloatLine: return "The NPC floats: " + Short(a.Text);
                case ActionKind.SayAndWait: return "The NPC says, and waits: " + Short(a.Text);
                case ActionKind.SayLine: return "The NPC says: " + Short(a.Text);
                case ActionKind.SetVariable: return a.Text + " becomes " + (a.Script.Length > 0 ? DialogueScript.FirstLine(a.Script) : a.Value.ToString());
                case ActionKind.AddVariable: return "Add " + a.Value + " to " + a.Text;
                case ActionKind.Remember: return a.Text + " remembers: " + string.Join(", ", Groups(a.Tests).Select(g => string.Join(" or ", g.Select(c => Describe(c, names, protos, quests)))));
                case ActionKind.RandomVariable: return a.Text + " becomes a number from " + a.Extra + " to " + a.Value;
                case ActionKind.RollVariable: return a.Text + " remembers a roll on " + About(TermRef.Skill, a.Ref, names, protos) + (a.Extra == 0 ? "" : (a.Extra > 0 ? " +" : " ") + a.Extra);
                case ActionKind.CallPart: return "Run the script's part " + a.Text;
                case ActionKind.DebugNote: return "Note in the debug log";
                case ActionKind.BecomeFollower: return "The NPC becomes your follower";
                case ActionKind.FollowerLeaves: return "The NPC leaves you";
                case ActionKind.FollowerWaits: return "The NPC waits here";
                case ActionKind.FollowDistance: return "The NPC follows " + a.Value + " hexes behind you";
            }
            return DialogueTerms.Actions.TryGetValue(a.Kind, out DialogueTerm t) ? Say(t, a.Ref, a.Extra, a.Value, a.Text, names, protos) : null;
        }

        private static string Short(string s) { return s.Length > 60 ? s.Substring(0, 57) + "..." : s; }

        public static string DescribeWhen(DialogueAction a, GameNames names, ProtoDatabase protos, QuestBook quests)
        {
            if (a.When.Count == 0) return "";
            return "if " + string.Join(" and ", Groups(a.When).Select(g => string.Join(" or ", g.Select(c => Describe(c, names, protos, quests)))));
        }

        /// <summary>The name a value has in the test character: its script.</summary>
        public static string Key(DialogueCondition c) { return c.Kind == CondKind.Variable ? c.Text : DialogueTerms.Conditions[c.Kind].Write(c.Ref, c.Extra, 0); }

        private static int ActualTerm(DialogueCondition c, TestCharacter p)
        {
            switch (c.Kind)
            {
                case CondKind.Caps: return p.Item(ProtoCaps);
                case CondKind.GlobalFlag: return (p.Global(c.Ref) & c.Extra) != 0 ? 1 : 0;
                case CondKind.RoomForFollower: return HasRoom(p) ? 1 : 0;
                case CondKind.LocalFlag: return (p.Local(c.Ref) & c.Extra) != 0 ? 1 : 0;
                default: return p.Other.TryGetValue(Key(c), out int n) ? n : 0;
            }
        }

        public const int ProtoCaps = 41;
        /// <summary>The name in the test character for an NPC that waits for the player.</summary>
        private const string Waits = "follower waits";
        private static readonly string Member = DialogueTerms.Conditions[CondKind.NpcInParty].Write(0, 0, 0), Members = DialogueTerms.Conditions[CondKind.PartySize].Write(0, 0, 0);

        private static int Other(TestCharacter p, string key) { return p.Other.TryGetValue(key, out int n) ? n : 0; }
        public static bool Follows(TestCharacter p) { return Other(p, Member) != 0; }
        public static bool WaitsForPlayer(TestCharacter p) { return Other(p, Waits) != 0; }

        /// <summary>As the game's companions count it: one for each two points of Charisma, one more with Magnetic Personality, five at most.</summary>
        private static bool HasRoom(TestCharacter p) { return !Follows(p) && System.Math.Max(0, Other(p, Members) - 1) < System.Math.Min(5, p.Special[3] / 2 + PerkRank(p, 98)); }

        private static void Follow(ActionKind kind, TestCharacter p)
        {
            bool joins = kind == ActionKind.BecomeFollower;
            if (kind == ActionKind.FollowerWaits && !Follows(p)) return;
            if (joins != Follows(p)) p.Other[Members] = System.Math.Max(1, Other(p, Members)) + (joins ? 1 : -1);
            p.Other[Member] = joins ? 1 : 0;
            p.Other[Waits] = kind == ActionKind.FollowerWaits ? 1 : 0;
        }

        /// <summary>What a result changes in the test. A note tells what the test cannot show.</summary>
        private static string ApplyTerm(DialogueAction a, TestCharacter p)
        {
            string Of(CondKind kind) { return DialogueTerms.Conditions[kind].Write(a.Ref, a.Extra, 0); }
            switch (a.Kind)
            {
                case ActionKind.BecomeFollower: case ActionKind.FollowerLeaves: case ActionKind.FollowerWaits: Follow(a.Kind, p); return null;
                case ActionKind.GlobalFlagOn: p.Globals[a.Ref] = p.Global(a.Ref) | a.Extra; return null;
                case ActionKind.GlobalFlagOff: p.Globals[a.Ref] = p.Global(a.Ref) & ~a.Extra; return null;
                case ActionKind.LocalFlagOn: p.Locals[a.Ref] = p.Local(a.Ref) | a.Extra; return null;
                case ActionKind.LocalFlagOff: p.Locals[a.Ref] = p.Local(a.Ref) & ~a.Extra; return null;
                case ActionKind.SetMapVar: p.Other[Of(CondKind.MapVar)] = a.Value; return null;
                case ActionKind.AddMapVar: p.Add(Of(CondKind.MapVar), a.Value); return null;
                case ActionKind.Caps: p.Items[ProtoCaps] = System.Math.Max(0, p.Item(ProtoCaps) + a.Value); return null;
                case ActionKind.NpcCaps: p.Add(Of(CondKind.NpcCaps), a.Value); return null;
                case ActionKind.MarkArea: p.Other[Of(CondKind.AreaKnown)] = a.Value; return null;
                case ActionKind.Heal: p.Add(Of(CondKind.Health), a.Value); return null;
                case ActionKind.Poison: p.Add(Of(CondKind.Poisoned), a.Value); return null;
                case ActionKind.TrainSkill: if (a.Ref >= 0 && a.Ref < p.Skills.Length) p.Skills[a.Ref] += a.Value; return null;
                case ActionKind.SetVariable: p.Other[a.Text] = a.Script.Length == 0 ? a.Value : p.Tests.Contains(a.Script) ? 1 : 0; return a.Script.Length == 0 ? null : "(The test cannot work it out. Tick it below to make it 1.)";
                case ActionKind.AddVariable: p.Add(a.Text, a.Value); return null;
                case ActionKind.Remember: p.Other[a.Text] = FirstFailing(a.Tests, p) == null ? 1 : 0; return p.Other[a.Text] == 1 ? "(yes)" : "(no)";
                case ActionKind.CallPart: return "(The test cannot play it.)";
                case ActionKind.CurePoison: p.Other[Of(CondKind.Poisoned)] = 0; return null;
                case ActionKind.GivePerk: p.Perks.Add(a.Ref); return null;
                case ActionKind.NpcTeam: p.Other[Of(CondKind.NpcTeam)] = a.Value; return null;
            }
            return null;
        }
    }
}
