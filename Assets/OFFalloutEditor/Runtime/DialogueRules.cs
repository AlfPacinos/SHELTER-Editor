using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The player and world state the simulator talks with: stats, skills, items, variables, perks and traits.</summary>
    public sealed class TestCharacter
    {
        public int[] Special = { 5, 5, 5, 5, 5, 5, 5 };
        public int[] Skills = Enumerable.Repeat(40, 18).ToArray();
        public int Level = 1;
        public bool Male = true;
        public int Karma;
        public int Xp;
        /// <summary>The NPC does not talk to the player any more.</summary>
        public bool NpcQuiet;
        public readonly Dictionary<int, int> Items = new Dictionary<int, int>();
        public readonly Dictionary<int, int> Globals = new Dictionary<int, int>();
        public readonly Dictionary<int, int> Locals = new Dictionary<int, int>();
        public readonly HashSet<int> Perks = new HashSet<int>();
        public readonly HashSet<int> Traits = new HashSet<int>();
        /// <summary>Script conditions that count as true.</summary>
        public readonly HashSet<string> Tests = new HashSet<string>();
        /// <summary>Everything else the dialogue asks: variables of the script, the time, who is in the party.</summary>
        public readonly Dictionary<string, int> Other = new Dictionary<string, int>();
        public void Add(string key, int more) { Other.TryGetValue(key, out int n); Other[key] = n + more; }

        public int Item(int pid) { return Items.TryGetValue(pid, out int n) ? n : 0; }
        public int Global(int i) { return Globals.TryGetValue(i, out int n) ? n : 0; }
        public int Local(int i) { return Locals.TryGetValue(i, out int n) ? n : 0; }

        public TestCharacter Clone()
        {
            var c = new TestCharacter { Special = (int[])Special.Clone(), Skills = (int[])Skills.Clone(), Level = Level, Male = Male, Karma = Karma, Xp = Xp, NpcQuiet = NpcQuiet };
            foreach (var kv in Items) c.Items[kv.Key] = kv.Value;
            foreach (var kv in Globals) c.Globals[kv.Key] = kv.Value;
            foreach (var kv in Locals) c.Locals[kv.Key] = kv.Value;
            foreach (var kv in Other) c.Other[kv.Key] = kv.Value;
            c.Perks.UnionWith(Perks);
            c.Traits.UnionWith(Traits);
            c.Tests.UnionWith(Tests);
            return c;
        }
    }

    /// <summary>Reads, checks and applies dialogue conditions and actions, and says them in plain words.</summary>
    public static partial class DialogueRules
    {
        public static readonly string[] OpWords = { "at least", "at most", "is", "is not", "more than", "less than" };
        public const int SmoothTalkerPerk = 49;

        /// <summary>The game's has_trait(0, ...) gives the perk rank. The test character only has or lacks a perk, so "has" is rank 1.</summary>
        public static int PerkRank(TestCharacter p, int perk) { return p.Perks.Contains(perk) ? 1 : 0; }

        public static int Actual(DialogueCondition c, TestCharacter p)
        {
            switch (c.Kind)
            {
                case CondKind.Skill: return c.Ref >= 0 && c.Ref < p.Skills.Length ? p.Skills[c.Ref] : 0;
                case CondKind.Stat: return c.Ref >= 0 && c.Ref < p.Special.Length ? p.Special[c.Ref] : 0;
                case CondKind.Level: return p.Level;
                case CondKind.Gender: return p.Male ? 0 : 1;
                case CondKind.Item: return p.Item(c.Ref);
                case CondKind.GlobalVar: case CondKind.Quest: return p.Global(c.Ref);
                case CondKind.LocalVar: return p.Local(c.Ref);
                case CondKind.Karma: return p.Karma;
                case CondKind.Perk: return PerkRank(p, c.Ref);
                case CondKind.Trait: return p.Traits.Contains(c.Ref) ? 1 : 0;
                case CondKind.Script: return p.Tests.Contains(c.Text) ? 1 : 0;
            }
            return ActualTerm(c, p);
        }

        public static bool Compare(int a, CondOp op, int b)
        {
            switch (op)
            {
                case CondOp.AtLeast: return a >= b;
                case CondOp.AtMost: return a <= b;
                case CondOp.Equal: return a == b;
                case CondOp.NotEqual: return a != b;
                case CondOp.MoreThan: return a > b;
                default: return a < b;
            }
        }

        public static bool Passes(DialogueCondition c, TestCharacter p) { return c.Kind == CondKind.Script ? p.Tests.Contains(c.Text) : Compare(Actual(c, p), c.Op, c.Value); }


        public static string RefName(CondKind kind, int r, GameNames names, ProtoDatabase protos, QuestBook quests)
        {
            switch (kind)
            {
                case CondKind.Skill: return GameNames.Skills.Length > r && r >= 0 ? GameNames.Skills[r] : "Skill " + r;
                case CondKind.Stat: return names != null ? names.Stat(r) : "Stat " + r;
                case CondKind.Item: return ItemName(r, protos);
                case CondKind.GlobalVar: return names != null ? names.Global(r) : "GVAR " + r;
                case CondKind.LocalVar: return "local " + r;
                case CondKind.Perk: return names != null ? names.Perk(r) : "Perk " + r;
                case CondKind.Trait: return names != null ? names.Trait(r) : "Trait " + r;
                case CondKind.Quest: return quests != null ? quests.NameOf(r, names) : "quest " + r;
            }
            return "";
        }

        public static string ItemName(int pid, ProtoDatabase protos)
        {
            return protos != null && protos.TryGet(pid, out ProtoInfo p) ? p.Name : "item " + pid;
        }

        public static string Describe(DialogueCondition c, GameNames names, ProtoDatabase protos, QuestBook quests)
        {
            if (DescribeTerm(c, names, protos) is string term) return term;
            string op = OpWords[(int)c.Op];
            switch (c.Kind)
            {
                case CondKind.Script: return "Script: " + DialogueScript.FirstLine(c.Text);
                case CondKind.Level: return "Level " + op + " " + c.Value;
                case CondKind.Gender: return (c.Op == CondOp.NotEqual) == (c.Value == 0) ? "Player is female" : "Player is male";
                case CondKind.Karma: return "Karma " + op + " " + c.Value;
                case CondKind.Perk:
                    // Values above 1 test the perk rank, as the game does.
                    if (c.Value > 1) return "Perk " + RefName(c.Kind, c.Ref, names, protos, quests) + " rank " + op + " " + c.Value;
                    return (Compare(1, c.Op, c.Value) ? "Has perk " : "Lacks perk ") + RefName(c.Kind, c.Ref, names, protos, quests);
                case CondKind.Trait: return (Compare(1, c.Op, c.Value) ? "Has trait " : "Lacks trait ") + RefName(c.Kind, c.Ref, names, protos, quests);
                case CondKind.Item: return "Carries " + op + " " + c.Value + " x " + RefName(c.Kind, c.Ref, names, protos, quests);
                case CondKind.Quest: return "Quest " + RefName(c.Kind, c.Ref, names, protos, quests) + " stage " + op + " " + c.Value;
                default: return RefName(c.Kind, c.Ref, names, protos, quests) + " " + op + " " + c.Value;
            }
        }

        public static string Describe(DialogueAction a, GameNames names, ProtoDatabase protos, QuestBook quests)
        {
            if (DescribeTerm(a, names, protos, quests) is string term) return term;
            switch (a.Kind)
            {
                case ActionKind.GiveItem: return "Give " + a.Value + " x " + ItemName(a.Ref, protos);
                case ActionKind.TakeItem: return "Take " + a.Value + " x " + ItemName(a.Ref, protos);
                case ActionKind.HandOver: return "The NPC hands over " + ItemName(a.Ref, protos);
                case ActionKind.SetGlobal: return "Set " + (names != null ? names.Global(a.Ref) : "GVAR " + a.Ref) + " to " + a.Value;
                case ActionKind.AddGlobal: return "Add " + a.Value + " to " + (names != null ? names.Global(a.Ref) : "GVAR " + a.Ref);
                case ActionKind.SetLocal: return "Set local " + a.Ref + " to " + a.Value;
                case ActionKind.AddLocal: return "Add " + a.Value + " to local " + a.Ref;
                case ActionKind.Karma: return "Karma " + (a.Value >= 0 ? "+" : "") + a.Value;
                case ActionKind.GiveXp: return "Give " + a.Value + " XP";
                case ActionKind.SetQuest: return "Quest " + (quests != null ? quests.NameOf(a.Ref, names) : "quest " + a.Ref) + " to stage " + a.Value;
                case ActionKind.Barter: return "Open barter";
                case ActionKind.StopTalking: return "The NPC stops talking to the player";
                case ActionKind.RunScript: return "Run script: " + DialogueScript.FirstLine(a.Text);
                default: return "Start combat";
            }
        }

        /// <summary>Applies an action to the test character. Returns a note for barter and combat, which the simulator cannot play.</summary>
        public static string Apply(DialogueAction a, TestCharacter p)
        {
            switch (a.Kind)
            {
                case ActionKind.GiveItem: p.Items[a.Ref] = p.Item(a.Ref) + a.Value; break;
                case ActionKind.TakeItem: p.Items[a.Ref] = System.Math.Max(0, p.Item(a.Ref) - a.Value); break;
                case ActionKind.HandOver: p.Items[a.Ref] = p.Item(a.Ref) + 1; break;
                case ActionKind.SetGlobal: case ActionKind.SetQuest: p.Globals[a.Ref] = a.Value; break;
                case ActionKind.AddGlobal: p.Globals[a.Ref] = p.Global(a.Ref) + a.Value; break;
                case ActionKind.SetLocal: p.Locals[a.Ref] = a.Value; break;
                case ActionKind.AddLocal: p.Locals[a.Ref] = p.Local(a.Ref) + a.Value; break;
                case ActionKind.Karma: p.Karma += a.Value; break;
                case ActionKind.GiveXp: p.Xp += a.Value; break;
                case ActionKind.Barter: return "(The barter screen opens here.)";
                case ActionKind.Combat: return "(Combat starts when the dialogue ends.)";
                case ActionKind.StopTalking: p.NpcQuiet = true; break;
                case ActionKind.RunScript: return "(Your script runs here in the game; the test cannot play it.)";
            }
            return ApplyTerm(a, p);
        }
    }
}
