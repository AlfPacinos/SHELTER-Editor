using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The names of all conditions and results, and the order the designer lists them in.</summary>
    public static class DialogueKinds
    {
        private static readonly string[] CondNames = { "Skill", "SPECIAL stat", "Level", "Gender", "Item carried", "Global variable", "Local variable", "Karma", "Perk", "Trait", "Quest stage", "Script condition" };
        private static readonly string[] ActionNames = { "Give item", "Take item", "Set global", "Add to global", "Set local", "Add to local", "Karma", "Give XP", "Set quest stage", "Open barter", "Start combat", "Stop talking for good", "Run script" };
        private static readonly string[] FollowerNames = { "Becomes your follower", "Follower leaves you", "Follower waits here", "Follower keeps a distance" };
        private static readonly string[] MoreActionNames = { "Message in the log", "NPC floats a line", "Set variable", "Add to variable", "Remember an answer", "Number by chance", "Remember a roll", "Run a part of the script", "Note in the debug log", "NPC says, then waits", "NPC says, next node replies" };

        // The lists of kinds, in the order people look for them. The numbers of the kinds are in saved files, so those stay.
        public static readonly CondKind[] CondOrder = new[] {
            CondKind.Skill, CondKind.Stat, CondKind.OtherStat, CondKind.Level, CondKind.Gender, CondKind.Perk, CondKind.Trait, CondKind.Karma, CondKind.Health, CondKind.PlayerIsHurt, CondKind.Poisoned,
            CondKind.Item, CondKind.HasItem, CondKind.Caps, CondKind.Wears, CondKind.HoldsWeapon, CondKind.InParty, CondKind.PartySize, CondKind.RoomForFollower, CondKind.Quest, CondKind.GlobalVar, CondKind.GlobalFlag, CondKind.GlobalPart,
            CondKind.LocalVar, CondKind.LocalFlag, CondKind.MapVar, CondKind.Variable, CondKind.Hour, CondKind.Days, CondKind.Month, CondKind.MonthDay, CondKind.OnMap, CondKind.InTown, CondKind.AreaKnown, CondKind.FirstVisit }
            .Concat(DialogueTerms.Conditions.Keys.Where(k => k.ToString().StartsWith("Npc") || k == CondKind.SeesPlayer)).Concat(new[] { CondKind.LineExists, CondKind.Script }).ToArray();
        public static readonly ActionKind[] ActionOrder = new[] {
            ActionKind.GiveItem, ActionKind.TakeItem, ActionKind.HandOver, ActionKind.Caps, ActionKind.GiveXp, ActionKind.Karma, ActionKind.SetQuest, ActionKind.SetGlobal, ActionKind.AddGlobal, ActionKind.GlobalFlagOn, ActionKind.GlobalFlagOff,
            ActionKind.SetLocal, ActionKind.AddLocal, ActionKind.LocalFlagOn, ActionKind.LocalFlagOff, ActionKind.SetMapVar, ActionKind.AddMapVar, ActionKind.SetVariable, ActionKind.AddVariable, ActionKind.Remember, ActionKind.RandomVariable, ActionKind.RollVariable,
            ActionKind.Message, ActionKind.FloatLine, ActionKind.SayAndWait, ActionKind.SayLine }
            .Concat(new[] { ActionKind.BecomeFollower, ActionKind.FollowerWaits, ActionKind.FollowDistance, ActionKind.FollowerLeaves })
            .Concat(DialogueTerms.Actions.Keys.Where(k => k != ActionKind.Caps && !k.ToString().Contains("Flag") && !k.ToString().Contains("MapVar") && !k.ToString().StartsWith("Barter")))
            .Concat(new[] { ActionKind.Barter, ActionKind.BarterWith, ActionKind.BarterPrices, ActionKind.Combat, ActionKind.StopTalking, ActionKind.CallPart, ActionKind.RunScript, ActionKind.DebugNote }).ToArray();
        public static readonly string[] CondChoices = CondOrder.Select(NameOf).ToArray(), ActionChoices = ActionOrder.Select(NameOf).ToArray();

        public static string NameOf(CondKind k) { return DialogueTerms.Conditions.TryGetValue(k, out DialogueTerm t) ? t.Name : k == CondKind.Variable ? "Variable of the script" : CondNames[(int)k]; }
        public static string NameOf(ActionKind k) { return DialogueTerms.Actions.TryGetValue(k, out DialogueTerm t) ? t.Name : k == ActionKind.HandOver ? "NPC hands over an item" : DialogueGraph.IsFollowerResult(k) ? FollowerNames[k - ActionKind.BecomeFollower] : k >= ActionKind.Message ? MoreActionNames[k - ActionKind.Message] : ActionNames[(int)k]; }

    }
}
