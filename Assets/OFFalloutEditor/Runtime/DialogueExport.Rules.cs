using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Conditions and results as script.</summary>
    public static partial class DialogueExport
    {
        private static readonly string[] Ops = { ">=", "<=", "==", "!=", ">", "<" };

        /// <summary>A number below zero stands in brackets: older compilers read "x -1" as a subtraction.</summary>
        private static string Num(int n) { string s = n.ToString(CultureInfo.InvariantCulture); return n < 0 ? "(" + s + ")" : s; }

        public static string Expr(DialogueCondition c)
        {
            string left;
            if (DialogueTerms.Conditions.TryGetValue(c.Kind, out DialogueTerm term))
            {
                left = term.Write(c.Ref, c.Extra, 0);
                if (term.YesNo) return DialogueRules.Compare(1, c.Op, c.Value) ? left : "(not " + left + ")";
                return "(" + left + " " + Ops[(int)c.Op] + " " + Num(c.Value) + ")";
            }
            switch (c.Kind)
            {
                case CondKind.Skill: left = "has_skill(dude_obj, " + c.Ref + ")"; break;
                case CondKind.Stat: left = "get_critter_stat(dude_obj, " + c.Ref + ")"; break;
                case CondKind.Level: left = "get_pc_stat(1)"; break;
                case CondKind.Gender: left = "get_critter_stat(dude_obj, 34)"; break;
                case CondKind.Item: left = "obj_is_carrying_obj_pid(dude_obj, " + c.Ref + ")"; break;
                case CondKind.LocalVar: left = "local_var(" + c.Ref + ")"; break;
                case CondKind.Variable: left = c.Text; break;
                case CondKind.Karma: left = "global_var(0)"; break;
                case CondKind.Perk: left = "has_trait(0, dude_obj, " + c.Ref + ")"; break;
                case CondKind.Script: return "(" + DialogueScript.Tidy(c.Text) + ")";
                case CondKind.Trait: left = "has_trait(2, dude_obj, " + c.Ref + ")"; break;
                default: left = "global_var(" + c.Ref + ")"; break;
            }
            return "(" + left + " " + Ops[(int)c.Op] + " " + Num(c.Value) + ")";
        }

        /// <summary>All of them must pass; of those joined by "or" one is enough.</summary>
        private static string All(List<DialogueCondition> list)
        {
            return string.Join(" and ", DialogueRules.Groups(list).Select(g => g.Count == 1 ? Expr(g[0]) : "(" + string.Join(" or ", g.Select(Expr)) + ")"));
        }

        /// <summary>The words of a message, as a text.</summary>
        private static string Words(DialogueTexts t, DialogueAction a) { string w = t.Of(a); return int.TryParse(w, out _) ? "message_str(NAME, " + w + ")" : w; }

        private static bool InARow(DialogueTexts t, DialogueReply r) { return int.TryParse(t.Of(r), out int first) && r.Others.Select((o, i) => t.Of(o) == Num(first + i + 1)).All(b => b); }

        /// <summary>One reply, with its conditions. With other wordings one of them is picked by chance.</summary>
        private static void WriteOption(StringBuilder sb, DialogueTexts t, DialogueReply r, string goes, int reaction)
        {
            string Option(string words) { return "giQ_Option(" + (r.IqScript.Length > 0 ? DialogueScript.Tidy(r.IqScript) : r.MinIq.ToString()) + ", NAME, " + words + ", " + goes + ", " + reaction + ");\r\n"; }
            string pad = r.Conditions.Count > 0 ? "      " : "   ";
            if (r.Conditions.Count > 0) sb.Append("   if (").Append(All(r.Conditions)).Append(") then begin\r\n");
            if (r.Others.Count == 0) sb.Append(pad).Append(Option(t.Of(r)));
            else if (InARow(t, r)) sb.Append(pad).Append(Option("random(" + t.Of(r) + ", " + t.Of(r.Others[r.Others.Count - 1]) + ")"));
            else
            {
                sb.Append(pad).Append("line_pick := random(0, ").Append(r.Others.Count).Append(");\r\n");
                for (int i = 0; i <= r.Others.Count; i++) sb.Append(pad).Append("if (line_pick == ").Append(i).Append(") then ").Append(Option(t.Of(i == 0 ? (object)r : r.Others[i - 1])));
            }
            if (r.Conditions.Count > 0) sb.Append("   end\r\n");
        }

        private static void Action(DialogueGraph g, StringBuilder sb, DialogueTexts t, string pad, DialogueAction a)
        {
            if (a.When.Count == 0) { Effect(g, sb, t, pad, a); return; }
            sb.Append(pad).Append("if (").Append(All(a.When)).Append(") then begin\r\n");
            Effect(g, sb, t, pad + "   ", a);
            sb.Append(pad).Append("end\r\n");
        }

        private static void Effect(DialogueGraph g, StringBuilder sb, DialogueTexts t, string pad, DialogueAction a)
        {
            string item = a.Text.Length > 0 && a.HasVariable ? a.Text : "item_obj", set = a.Script.Length > 0 ? DialogueScript.Tidy(a.Script) : Num(a.Value);
            switch (a.Kind)
            {
                case ActionKind.GiveItem:
                    sb.Append(pad).Append(item + " := create_object_sid(").Append(a.Ref).Append(", 0, 0, -1);\r\n");
                    sb.Append(pad).Append(a.Value == 1 ? "add_obj_to_inven(dude_obj, " + item + ");\r\n" : "add_mult_objs_to_inven(dude_obj, " + item + ", " + a.Value + ");\r\n"); break;
                case ActionKind.TakeItem:
                    if (a.Extra == 1 && a.Value == 1) { sb.Append(pad).Append(item + " := obj_carrying_pid_obj(dude_obj, " + a.Ref + ");\r\n" + pad + "rm_obj_from_inven(dude_obj, " + item + ");\r\n" + pad + "destroy_object(" + item + ");\r\n"); break; }
                    sb.Append(pad).Append("if (obj_is_carrying_obj_pid(dude_obj, ").Append(a.Ref).Append(") > 0) then begin\r\n");
                    sb.Append(pad).Append("   " + item + " := obj_carrying_pid_obj(dude_obj, ").Append(a.Ref).Append(");\r\n");
                    sb.Append(pad).Append(a.Value == 1 ? "   rm_obj_from_inven(dude_obj, " + item + ");\r\n" : "   item_count := rm_mult_objs_from_inven(dude_obj, " + item + ", " + a.Value + ");\r\n");
                    sb.Append(pad).Append("   destroy_object(" + item + ");\r\n").Append(pad).Append("end\r\n"); break;
                case ActionKind.HandOver:
                    // Extra 1: written without looking first, as the game's own scripts do.
                    string inner = a.Extra == 1 ? pad : pad + "   ";
                    if (a.Extra != 1) sb.Append(pad).Append("if (obj_is_carrying_obj_pid(self_obj, ").Append(a.Ref).Append(") > 0) then begin\r\n");
                    sb.Append(inner + item + " := obj_carrying_pid_obj(self_obj, " + a.Ref + ");\r\n" + inner + "rm_obj_from_inven(self_obj, " + item + ");\r\n" + inner + "add_obj_to_inven(dude_obj, " + item + ");\r\n");
                    if (a.Extra != 1) sb.Append(pad).Append("end\r\n");
                    break;
                case ActionKind.SetGlobal: case ActionKind.SetQuest: sb.Append(pad).Append("set_global_var(").Append(a.Ref).Append(", ").Append(set).Append(");\r\n"); break;
                case ActionKind.AddGlobal: sb.Append(pad).Append("set_global_var(").Append(a.Ref).Append(", global_var(").Append(a.Ref).Append(") + ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.SetLocal: sb.Append(pad).Append("set_local_var(").Append(a.Ref).Append(", ").Append(set).Append(");\r\n"); break;
                case ActionKind.AddLocal: sb.Append(pad).Append("set_local_var(").Append(a.Ref).Append(", local_var(").Append(a.Ref).Append(") + ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.Karma: sb.Append(pad).Append("set_global_var(0, global_var(0) + ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.GiveXp: sb.Append(pad).Append("give_exp_points(").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.Barter: sb.Append(pad).Append("gdialog_mod_barter(0);\r\n"); break;
                case ActionKind.Combat: sb.Append(pad).Append("fight_after := 1;\r\n"); break;
                case ActionKind.StopTalking: sb.Append(pad).Append("set_local_var(").Append(g.QuietVar).Append(", 1);\r\n").Append(pad).Append("quiet_now := 1;\r\n"); break;
                case ActionKind.BecomeFollower: case ActionKind.FollowerLeaves: case ActionKind.FollowerWaits: case ActionKind.FollowDistance: FollowerEffect(g, sb, pad, a); break;
                case ActionKind.RunScript: sb.Append(pad).Append("call ").Append(DialogueScript.ProcedureName(g, a)).Append(";\r\n"); break;
                case ActionKind.Message: sb.Append(pad).Append("display_msg(").Append(Words(t, a)).Append(");\r\n"); break;
                case ActionKind.SayAndWait: sb.Append(pad).Append("gSay_Message(NAME, ").Append(t.Of(a)).Append(", ").Append(Num(a.Value)).Append(");\r\n"); break;
                case ActionKind.FloatLine: sb.Append(pad).Append("float_msg(self_obj, ").Append(Words(t, a)).Append(", ").Append(Num(a.Value)).Append(");\r\n"); break;
                case ActionKind.SayLine: sb.Append(pad).Append("gSay_Reply(NAME, ").Append(t.Of(a)).Append(");\r\n"); break;
                case ActionKind.SetVariable: sb.Append(pad).Append(a.Text).Append(" := ").Append(set).Append(";\r\n"); break;
                case ActionKind.AddVariable: sb.Append(pad).Append(a.Text).Append(" := (").Append(a.Text).Append(" + ").Append(Num(a.Value)).Append(");\r\n"); break;
                case ActionKind.Remember: sb.Append(pad).Append(a.Text).Append(" := (").Append(All(a.Tests)).Append(");\r\n"); break;
                case ActionKind.RandomVariable: sb.Append(pad).Append(a.Text).Append(" := random(").Append(Num(a.Extra)).Append(", ").Append(Num(a.Value)).Append(");\r\n"); break;
                case ActionKind.RollVariable: sb.Append(pad).Append(a.Text).Append(" := is_success(roll_vs_skill(dude_obj, ").Append(a.Ref).Append(", ").Append(Num(a.Extra)).Append("));\r\n"); break;
                case ActionKind.CallPart: sb.Append(pad).Append("call ").Append(a.Text).Append(";\r\n"); break;
                case ActionKind.DebugNote: sb.Append(pad).Append("debug_msg(").Append(DialogueScript.Tidy(a.Script)).Append(");\r\n"); break;
                default:
                    if (DialogueTerms.Actions.TryGetValue(a.Kind, out DialogueTerm term)) foreach (string line in term.Write(a.Ref, a.Extra, a.Value, DialogueTexts.Clean(a.Text).Replace("\"", "")).Split((char)10)) sb.Append(pad).Append(line).Append("\r\n");
                    break;
            }
        }
    }
}
