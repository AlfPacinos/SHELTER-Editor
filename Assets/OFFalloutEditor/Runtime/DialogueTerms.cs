using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>What the number of a condition or result stands for.</summary>
    public enum TermRef { None, Number, Global, Item, Critter, Area, Skill, Local, Map, Perk }

    /// <summary>
    /// One thing the game's scripts ask or do, with its script. {0} is what it is about, {1} a second number, {v} the value,
    /// {n} the second number turned round bit by bit, {m} minutes written as game ticks, {s} a text in quotes.
    /// The same line writes the script, and finds it in a script of the game.
    /// </summary>
    public sealed class DialogueTerm
    {
        public string Name, Script, Says, Extra, Value;
        public TermRef Ref;
        /// <summary>True for a question that is answered with yes or no, not with a number.</summary>
        public bool YesNo;
        private Regex find;
        private string starts;

        private static string Num(int n) { return n < 0 ? "(" + n.ToString(CultureInfo.InvariantCulture) + ")" : n.ToString(CultureInfo.InvariantCulture); }

        public string Write(int about, int extra, int value, string text = "")
        {
            return Script.Replace("{0}", Num(about)).Replace("{1}", Num(extra)).Replace("{n}", Num(~extra)).Replace("{v}", Num(value)).Replace("{m}", Num(value * 600)).Replace("{s}", "\"" + text + "\"");
        }

        /// <summary>Reads the numbers out of a piece of script that has this form.</summary>
        public bool Read(string script, out int about, out int extra, out int value, out string text)
        {
            about = extra = value = 0;
            text = "";
            // Most scripts already differ in the first words.
            if (starts == null) starts = Script.Substring(0, (Script + "{").IndexOf('{'));
            if (!script.StartsWith(starts, StringComparison.Ordinal)) return false;
            if (find == null) find = Pattern();
            Match m = find.Match(script);
            if (!m.Success) return false;
            if (!Number(m, "a", ref about) || !Number(m, "x", ref extra) || !Number(m, "n", ref extra) || !Number(m, "v", ref value) || !Number(m, "m", ref value)) return false;
            if (m.Groups["n"].Success) extra = ~extra;
            if (m.Groups["m"].Success) { if (value % 600 != 0) return false; value /= 600; }
            text = m.Groups["s"].Value;
            return true;
        }

        private static bool Number(Match m, string group, ref int number)
        {
            return !m.Groups[group].Success || int.TryParse(m.Groups[group].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }

        private Regex Pattern()
        {
            string p = Regex.Escape(Script).Replace("}", @"\}");
            foreach (string[] part in new[] { new[] { "0", "a" }, new[] { "1", "x" }, new[] { "n", "n" }, new[] { "v", "v" }, new[] { "m", "m" } })
            {
                string token = @"\{" + part[0] + @"\}";
                int at = p.IndexOf(token, StringComparison.Ordinal);
                if (at < 0) continue;
                // The first place gives the number; the others must have the same.
                p = p.Substring(0, at) + @"\(?(?<" + part[1] + @">-?\d+)\)?" + p.Substring(at + token.Length).Replace(token, @"\k<" + part[1] + ">");
            }
            return new Regex("^" + p.Replace(@"\{s\}", "\"(?<s>[^\"\\\\]*)\"") + "$");
        }
    }

    /// <summary>The table of conditions and results that are one piece of script each.</summary>
    public static class DialogueTerms
    {
        private static DialogueTerm Ask(string name, string script, string says, TermRef about = TermRef.None, string extra = null) { return new DialogueTerm { Name = name, Script = script, Says = says, Ref = about, Extra = extra, YesNo = true }; }
        private static DialogueTerm Count(string name, string script, string says, TermRef about = TermRef.None, string extra = null) { return new DialogueTerm { Name = name, Script = script, Says = says, Ref = about, Extra = extra }; }
        private static DialogueTerm Do(string name, string script, string says, string value = null, TermRef about = TermRef.None, string extra = null) { return new DialogueTerm { Name = name, Script = script, Says = says, Value = value, Ref = about, Extra = extra }; }

        public static readonly Dictionary<CondKind, DialogueTerm> Conditions = new Dictionary<CondKind, DialogueTerm>
        {
            [CondKind.Caps] = Count("Caps carried", "item_caps_total(dude_obj)", "Caps"),
            [CondKind.GlobalFlag] = Ask("Flag in a global", "((global_var({0}) bwand {1}) != 0)", "{0} has flag {1}", TermRef.Global, "Flag"),
            [CondKind.LocalFlag] = Ask("Flag in a local", "((local_var({0}) bwand {1}) != 0)", "local {0} has flag {1}", TermRef.Local, "Flag"),
            [CondKind.MapVar] = Count("Map variable", "map_var({0})", "map variable {0}", TermRef.Number),
            [CondKind.InParty] = Ask("Party member", "(party_member_obj({0}) != 0)", "{0} is in the party", TermRef.Critter),
            [CondKind.PartySize] = Count("Party size", "metarule(16, 0)", "Party size (with the player)"),
            [CondKind.Wears] = Ask("Item worn or held", "(obj_pid(critter_inven_obj(dude_obj, {1})) == {0})", "Has {0} {1}", TermRef.Item, "Slot"),
            [CondKind.HoldsWeapon] = Ask("Weapon in hand", "(obj_item_subtype(critter_inven_obj(dude_obj, {1})) == 3)", "Has a weapon {1}", TermRef.None, "Slot"),
            [CondKind.Hour] = Count("Time of day", "game_time_hour", "Time of day (0 to 2359)"),
            [CondKind.Days] = Count("Days passed", "(game_time / 864000)", "Days since the start"),
            [CondKind.Month] = Count("Month", "get_month", "Month"),
            [CondKind.MonthDay] = Count("Day of the month", "get_day", "Day of the month"),
            [CondKind.OnMap] = Ask("Current map", "(cur_map_index == {0})", "The dialogue is on map {0}", TermRef.Map),
            [CondKind.InTown] = Ask("Current place", "(metarule(46, 0) == {0})", "The dialogue is in {0}", TermRef.Area),
            [CondKind.AreaKnown] = Count("Place on the world map", "metarule(17, {0})", "World map mark of {0}", TermRef.Area),
            [CondKind.FirstVisit] = Ask("First time on this map", "(metarule(14, 0) != 0)", "The player is on this map for the first time"),
            [CondKind.NpcItem] = Count("Item the NPC has", "obj_is_carrying_obj_pid(self_obj, {0})", "The NPC carries {0}:", TermRef.Item),
            [CondKind.NpcCaps] = Count("Caps the NPC has", "item_caps_total(self_obj)", "Caps of the NPC"),
            [CondKind.Health] = Count("Hit points", "get_critter_stat(dude_obj, 35)", "Hit points"),
            [CondKind.Poisoned] = Count("Poison", "get_poison(dude_obj)", "Poison"),
            [CondKind.SeesPlayer] = Ask("NPC sees the player", "(obj_can_see_obj(self_obj, dude_obj) != 0)", "The NPC sees the player"),
            [CondKind.GlobalPart] = Count("Global, divided", "(global_var({0}) / {1})", "{0} divided by {1}", TermRef.Global, "Divide by"),
            [CondKind.HasItem] = Ask("Player has an item", "(obj_carrying_pid_obj(dude_obj, {0}) != 0)", "Has {0}", TermRef.Item),
            [CondKind.NpcHasItem] = Ask("NPC has an item", "(obj_carrying_pid_obj(self_obj, {0}) != 0)", "The NPC has {0}", TermRef.Item),
            [CondKind.NpcIsHurt] = Ask("NPC is hurt", "(get_critter_stat(self_obj, 35) < get_critter_stat(self_obj, 7))", "The NPC is hurt"),
            [CondKind.PlayerIsHurt] = Ask("Player is hurt", "(get_critter_stat(dude_obj, 35) < get_critter_stat(dude_obj, 7))", "The player is hurt"),
            [CondKind.NpcState] = Ask("State of the NPC", "((critter_state(self_obj) bwand {1}) != 0)", "The NPC's state has flag {1} (1 dead, 2 knocked down)", TermRef.None, "Flag"),
            [CondKind.NpcIs] = Ask("Who the NPC is", "(obj_pid(self_obj) == {0})", "The NPC is {0}", TermRef.Critter),
            [CondKind.NpcKind] = Ask("What the NPC is", "(obj_type(self_obj) == {0})", "The one who talks has object type {0} (1 is a critter)", TermRef.Number),
            [CondKind.NpcOnHex] = Ask("Where the NPC stands", "(tile_num(self_obj) == {0})", "The NPC stands on hex {0}", TermRef.Number),
            [CondKind.RoomForFollower] = Ask("Room for a follower", "(((party_member_obj(obj_pid(self_obj)) != 0) or (metarule(16, 0) > 5) or (metarule(16, 0) > ((get_critter_stat(dude_obj, 3) / 2) + has_trait(0, dude_obj, 98)))) == 0)", "There is room in the party for this NPC"),
            [CondKind.NpcInParty] = Ask("NPC is in the party", "(party_member_obj(obj_pid(self_obj)) != 0)", "The NPC is in the party"),
            [CondKind.NpcTeam] = Count("Team of the NPC", "has_trait(1, self_obj, 6)", "Team of the NPC"),
            [CondKind.NpcSeesMember] = Ask("NPC sees a party member", "(obj_can_see_obj(self_obj, party_member_obj({0})) != 0)", "The NPC sees {0}", TermRef.Critter),
            [CondKind.LineExists] = Ask("Text line exists", "(message_str({0}, {1}) != 0)", "Text list {0} has line {1}", TermRef.Number, "Line"),
            [CondKind.OtherStat] = Count("Other stat", "get_critter_stat(dude_obj, {0})", "Stat number {0}", TermRef.Number),
        };

        public static readonly Dictionary<ActionKind, DialogueTerm> Actions = new Dictionary<ActionKind, DialogueTerm>
        {
            [ActionKind.GlobalFlagOn] = Do("Set a flag in a global", "set_global_var({0}, (global_var({0}) bwor {1}));", "Set flag {1} in {0}", null, TermRef.Global, "Flag"),
            [ActionKind.GlobalFlagOff] = Do("Clear a flag in a global", "set_global_var({0}, (global_var({0}) bwand {n}));", "Clear flag {1} in {0}", null, TermRef.Global, "Flag"),
            [ActionKind.LocalFlagOn] = Do("Set a flag in a local", "set_local_var({0}, (local_var({0}) bwor {1}));", "Set flag {1} in local {0}", null, TermRef.Local, "Flag"),
            [ActionKind.LocalFlagOff] = Do("Clear a flag in a local", "set_local_var({0}, (local_var({0}) bwand {n}));", "Clear flag {1} in local {0}", null, TermRef.Local, "Flag"),
            [ActionKind.SetMapVar] = Do("Set map variable", "set_map_var({0}, {v});", "Set map variable {0} to {v}", "Value", TermRef.Number),
            [ActionKind.AddMapVar] = Do("Add to map variable", "set_map_var({0}, (map_var({0}) + {v}));", "Add {v} to map variable {0}", "Value", TermRef.Number),
            [ActionKind.Caps] = Do("Give or take caps", "item_caps_adjust(dude_obj, {v});", "Player's caps {v}", "Caps"),
            [ActionKind.NpcCaps] = Do("NPC's caps", "item_caps_adjust(self_obj, {v});", "NPC's caps {v}", "Caps"),
            [ActionKind.FadeOut] = Do("Screen goes dark", "gfade_out({v});", "The screen goes dark", "Steps"),
            [ActionKind.FadeIn] = Do("Screen comes back", "gfade_in({v});", "The screen comes back", "Steps"),
            [ActionKind.PassTime] = Do("Time passes", "game_time_advance({m});", "{v} minutes pass", "Minutes"),
            [ActionKind.MarkArea] = Do("Mark place on world map", "mark_area_known(0, {0}, {v});", "World map mark of {0} becomes {v} (1 known, 2 visited)", "Mark", TermRef.Area),
            [ActionKind.Heal] = Do("Heal the player", "critter_heal(dude_obj, {v});", "Heal {v} hit points", "Points"),
            [ActionKind.Poison] = Do("Poison the player", "poison(dude_obj, {v});", "Poison {v}", "Points"),
            [ActionKind.RadiationUp] = Do("Add radiation", "radiation_inc(dude_obj, {v});", "Radiation +{v}", "Points"),
            [ActionKind.RadiationDown] = Do("Take radiation away", "radiation_dec(dude_obj, {v});", "Radiation -{v}", "Points"),
            [ActionKind.TrainSkill] = Do("Raise a skill", "critter_mod_skill(dude_obj, {0}, {v});", "{0} +{v}", "Points", TermRef.Skill),
            [ActionKind.JoinParty] = Do("NPC joins, but does not follow", "critter_add_trait(self_obj, 1, 6, 0);\nparty_add(self_obj);", "The NPC joins the party, but only walks along when its script does that"),
            [ActionKind.LeaveParty] = Do("NPC leaves the party", "party_remove(self_obj);", "The NPC leaves the party"),
            [ActionKind.NpcHides] = Do("NPC disappears", "set_obj_visibility(self_obj, 1);", "The NPC disappears"),
            [ActionKind.NpcShows] = Do("NPC appears", "set_obj_visibility(self_obj, 0);", "The NPC appears"),
            [ActionKind.NpcDies] = Do("NPC dies", "kill_critter(self_obj, {v});", "The NPC dies", "Death"),
            [ActionKind.MoveNpc] = Do("Move the NPC", "move_to(self_obj, {v}, {1});", "The NPC moves to hex {v}, level {1}", "Hex", TermRef.None, "Level"),
            [ActionKind.MovePlayer] = Do("Move the player", "move_to(dude_obj, {v}, {1});", "The player moves to hex {v}, level {1}", "Hex", TermRef.None, "Level"),
            [ActionKind.GoToMap] = Do("Go to a map", "load_map({0}, {v});", "Go to map {0}, start {v}", "Start", TermRef.Map),
            [ActionKind.WorldMap] = Do("Go to the world map", "world_map;", "Go to the world map"),
            [ActionKind.PlaySound] = Do("Play a sound", "play_sfx({s});", "Play the sound {s}"),
            [ActionKind.BarterWith] = Do("Barter with other prices", "gdialog_mod_barter({v});", "Open barter, prices {v}%", "Percent"),
            [ActionKind.BarterPrices] = Do("Change barter prices", "gdialog_set_barter_mod({v});", "Barter prices {v}%", "Percent"),
            [ActionKind.GivePerk] = Do("Give a perk", "critter_add_trait(dude_obj, 0, {0}, {v});", "Perk {0}, rank {v}", "Rank", TermRef.Perk),
            [ActionKind.NpcTeam] = Do("Change the NPC's team", "critter_add_trait(self_obj, 1, 6, {v});", "The NPC joins team {v}", "Team"),
            [ActionKind.NpcFights] = Do("Change how the NPC fights", "critter_add_trait(self_obj, 1, 5, {v});", "The NPC fights like AI packet {v}", "AI packet"),
            [ActionKind.CurePoison] = Do("Cure poison", "poison(dude_obj, (-get_poison(dude_obj)));", "The poison is gone"),
            [ActionKind.SharedValue] = Do("Set a shared value (sfall)", "set_sfall_global({s}, {v});", "Shared value {s} becomes {v}", "Value"),
        };

        /// <summary>Slots as the game counts them.</summary>
        public static readonly string[] Slots = { "worn as armor", "in the right hand", "in the left hand" };
    }
}
