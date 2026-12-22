using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// What a piece of script looks at and what it changes. Two pieces may only trade places when neither changes what the other
    /// looks at. "*" is anything at all, "w" the game world, "out" what the player sees.
    /// </summary>
    public sealed class ScriptEffects
    {
        // They only name something, or put texts together.
        private static readonly HashSet<string> Still = new HashSet<string> { "dude_obj", "self_obj", "message_str", "obj_name", "script_action", "source_obj", "target_obj", "obj_being_used_with", "obj_pid", "action_being_used", "fixed_param", "cur_map_index", "elevation", "obj_type", "proto_data",
            "set_local_var", "set_global_var", "set_map_var", "debug_msg", "display_msg", "give_exp_points", "gsay_reply", "gsay_message", "gsay_option", "giq_option", "gdialog_mod_barter" };
        private static readonly HashSet<string> Dice = new HashSet<string> { "random", "roll_vs_skill", "do_check", "skill_contest", "roll_dice", "using_skill" };
        private readonly ScriptCode code;
        private readonly Dictionary<string, HashSet<string>> reads = new Dictionary<string, HashSet<string>>(), writes = new Dictionary<string, HashSet<string>>();

        public ScriptEffects(ScriptCode script) { code = script; }

        public static bool Meet(HashSet<string> a, HashSet<string> b)
        {
            if (a.Count == 0 || b.Count == 0) return false;
            if (a.Contains("*") || b.Contains("*") || a.Overlaps(b)) return true;
            return a.Any(x => x.EndsWith(":*") && b.Any(y => y[0] == x[0] && y[1] == ':')) || b.Any(x => x.EndsWith(":*") && a.Any(y => y[0] == x[0] && y.Length > 1 && y[1] == ':'));
        }

        /// <summary>True when asking twice may give two answers, or does something.</summary>
        public bool Changes(ScriptExpr e)
        {
            if (e.Kind == ExprKind.Command && Dice.Contains(e.Name) || e.Kind == ExprKind.Procedure && e.Number >= 0) return true;
            return e.Args.Any(Changes);
        }

        private static string Slot(string kind, ScriptExpr number) { return kind + (number.IsNumber(out int n) ? n.ToString() : "*"); }

        public HashSet<string> Reads(params ScriptExpr[] list)
        {
            var set = new HashSet<string>();
            foreach (ScriptExpr e in list) AddReads(e, set);
            return set;
        }

        private void AddReads(ScriptExpr e, HashSet<string> set)
        {
            foreach (ScriptExpr a in e.Args) AddReads(a, set);
            switch (e.Kind)
            {
                case ExprKind.Local: case ExprKind.Global: case ExprKind.Shared: set.Add("v:" + Key(e)); break;
                case ExprKind.Procedure: if (e.Number >= 0) set.UnionWith(Of(e.Name, reads, false)); break;
                case ExprKind.Command:
                    if (e.Name == "local_var") set.Add(Slot("l:", e.Args[0]));
                    else if (e.Name == "global_var") set.Add(Slot("g:", e.Args[0]));
                    else if (e.Name == "map_var") set.Add(Slot("m:", e.Args[0]));
                    else if (!e.Command.Infix && e.Name != "not" && e.Name != "-" && !Still.Contains(e.Name)) set.Add("w");
                    break;
            }
        }

        private static string Key(ScriptExpr e) { return e.Kind + "." + e.Name; }

        public HashSet<string> Reads(ScriptStep s)
        {
            var set = new HashSet<string>();
            if (s.Value != null) AddReads(s.Value, set);
            if (s.Kind == StepKind.CallLater) AddReads(s.Target, set);
            foreach (ScriptStep t in s.Then.Concat(s.Else)) set.UnionWith(Reads(t));
            return set;
        }

        public HashSet<string> Writes(ScriptStep s)
        {
            var set = new HashSet<string>();
            if (s.Value != null) AddWrites(s.Value, set);
            if (s.Kind == StepKind.Set) set.Add("v:" + Key(s.Target));
            if (s.Kind == StepKind.CallLater) set.Add("w");
            foreach (ScriptStep t in s.Then.Concat(s.Else)) set.UnionWith(Writes(t));
            return set;
        }

        private void AddWrites(ScriptExpr e, HashSet<string> set)
        {
            foreach (ScriptExpr a in e.Args) AddWrites(a, set);
            if (e.Kind == ExprKind.Procedure && e.Number >= 0) set.UnionWith(Of(e.Name, writes, true));
            if (e.Kind != ExprKind.Command) return;
            if (e.Name == "set_local_var") set.Add(Slot("l:", e.Args[0]));
            else if (e.Name == "set_global_var") set.Add(Slot("g:", e.Args[0]));
            else if (e.Name == "set_map_var") set.Add(Slot("m:", e.Args[0]));
            else if (e.Name == "debug_msg") set.Add("log");
            else if (e.Name == "display_msg" || e.Name == "float_msg") set.Add("out");
            else if (!e.Command.Gives) { set.Add("w"); set.Add("out"); }
            else if (Busy.IsMatch(e.Name) || e.Name == "metarule" && !(e.Args[0].IsNumber(out int rule) && Asks.Contains(rule))) set.Add("w");
        }

        // They give an answer and also change something.
        private static readonly Regex Busy = new Regex("^(create_|rm_|set_|critter_(add_trait|rm_trait|heal|attempt_placement)|item_caps_adjust|move_to|destroy_|inven_cmds|metarule3|sfall_func|fs_|call_offset|load_|play_|sound|using_skill)");
        // What "metarule" only tells: first visit, party size, places and maps known, drugs, game loaded, car, tagged skill, position, town, settings, damage type, barters, kill type.
        private static readonly HashSet<int> Asks = new HashSet<int> { 14, 16, 17, 18, 19, 21, 22, 30, 40, 44, 45, 46, 47, 48, 49, 50, 51 };

        /// <summary>What a procedure looks at or changes, with all it calls.</summary>
        private HashSet<string> Of(string name, Dictionary<string, HashSet<string>> known, bool changes)
        {
            if (known.TryGetValue(name, out HashSet<string> set)) return set;
            ScriptProcedure p = code.Find(name);
            if (p == null || !p.HasBody || p.Problem != null) return known[name] = new HashSet<string> { "*" };
            // While it is being worked out, a call back to itself adds nothing new.
            known[name] = new HashSet<string>();
            set = new HashSet<string>();
            foreach (ScriptStep s in p.Steps) set.UnionWith(changes ? Writes(s) : Reads(s));
            return known[name] = set;
        }
    }
}
