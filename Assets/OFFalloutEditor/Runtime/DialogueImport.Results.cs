using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Script statements as the designer's results.</summary>
    public sealed partial class DialogueImport
    {
        /// <summary>One statement as a result of the designer, or null.</summary>
        private DialogueAction Result(ScriptStep s)
        {
            if (s.Kind == StepKind.Set) return Remembered(s);
            if (s.Kind != StepKind.Do) return null;
            ScriptExpr e = s.Value;
            if (e.Kind == ExprKind.Procedure)
            {
                ScriptProcedure p = e.Picked == null && e.Args.Count == 0 && !speakers.Contains(e.Name) ? code.Find(e.Name) : null;
                return p != null && p.HasBody && p.ArgCount == 0 && (p.Flags & (ScriptProcedure.Export | ScriptProcedure.Import)) == 0 ? new DialogueAction { Kind = ActionKind.CallPart, Text = p.Name } : null;
            }
            if (e.Kind != ExprKind.Command) return null;
            if (e.Is("gdialog_mod_barter") && e.Args[0].IsNumber(out int mod) && mod == 0) return new DialogueAction { Kind = ActionKind.Barter };
            if (e.Is("give_exp_points") && e.Args[0].IsNumber(out int xp)) return new DialogueAction { Kind = ActionKind.GiveXp, Value = xp };
            if (e.Is("debug_msg")) return new DialogueAction { Kind = ActionKind.DebugNote, Script = Bare(text.Expr(e.Args[0])) };
            if (e.Is("display_msg")) return Spoken(ActionKind.Message, ScriptExpr.Of(own), e.Args[0], 0);
            if (e.Is("float_msg") && e.Args[0].Is("self_obj") && e.Args[2].IsNumber(out int color)) return Spoken(ActionKind.FloatLine, ScriptExpr.Of(own), e.Args[1], color);
            if (e.Is("gsay_reply")) return Spoken(ActionKind.SayLine, e.Args[0], e.Args[1], 0);
            if (e.Is("gsay_message") && e.Args[2].IsNumber(out int mood)) return Spoken(ActionKind.SayAndWait, e.Args[0], e.Args[1], mood);
            string script = text.Steps(new[] { s });
            foreach (var t in DialogueTerms.Actions)
                if (t.Value.Read(script, out int about, out int extra, out int value, out string words)) return new DialogueAction { Kind = t.Key, Ref = about, Extra = extra, Value = value, Text = words };
            return Variable(e);
        }

        /// <summary>A change of a global or local variable.</summary>
        private DialogueAction Variable(ScriptExpr e)
        {
            bool local = e.Is("set_local_var");
            if (!local && !e.Is("set_global_var") || !e.Args[0].IsNumber(out int n)) return null;
            if (e.Args[1].IsNumber(out int value)) return new DialogueAction { Kind = local ? ActionKind.SetLocal : ActionKind.SetGlobal, Ref = n, Value = value };
            bool less = e.Args[1].Is("-", 2);
            if ((less || e.Args[1].Is("+")) && e.Args[1].Args[1].IsNumber(out int more))
            {
                ScriptExpr was = e.Args[1].Args[0];
                if (was.Is(local ? "local_var" : "global_var") && was.Args[0].IsNumber(out int same) && same == n)
                    return new DialogueAction { Kind = local ? ActionKind.AddLocal : n == 0 ? ActionKind.Karma : ActionKind.AddGlobal, Ref = n, Value = less ? -more : more };
            }
            return new DialogueAction { Kind = local ? ActionKind.SetLocal : ActionKind.SetGlobal, Ref = n, Value = 0, Script = Bare(text.Expr(e.Args[1])) };
        }

        /// <summary>Something the script puts in a variable.</summary>
        private DialogueAction Remembered(ScriptStep s)
        {
            var a = new DialogueAction { Kind = ActionKind.SetVariable, Text = text.Expr(s.Target), Value = 0 };
            ScriptExpr e = s.Value;
            if (e.IsNumber(out a.Value)) return a;
            a.Value = 0;
            if ((e.Is("+") || e.Is("-", 2)) && text.Expr(e.Args[0]) == a.Text && e.Args[1].IsNumber(out int more)) { a.Kind = ActionKind.AddVariable; a.Value = e.Is("+") ? more : -more; return a; }
            if (e.Is("random", 2) && e.Args[0].IsNumber(out int from) && e.Args[1].IsNumber(out int to)) { a.Kind = ActionKind.RandomVariable; a.Extra = from; a.Value = to; return a; }
            if (e.Is("is_success") && e.Args[0].Is("roll_vs_skill") && e.Args[0].Args[0].Is("dude_obj") && e.Args[0].Args[1].IsNumber(out int skill) && skill >= 0 && skill < GameNames.Skills.Length && e.Args[0].Args[2].IsNumber(out int mod))
            { a.Kind = ActionKind.RollVariable; a.Ref = skill; a.Extra = mod; return a; }
            if (IsAnswer(e) && !effects.Changes(e))
            {
                AddConditions(a.Tests, e, false);
                if (a.Tests.Count <= 6 && a.Tests.Any(c => c.Kind != CondKind.Script)) { a.Kind = ActionKind.Remember; return a; }
                a.Tests.Clear();
            }
            a.Script = Bare(text.Expr(e));
            return a;
        }

        /// <summary>A line the NPC says, or that is shown, as a result.</summary>
        private DialogueAction Spoken(ActionKind kind, ScriptExpr list, ScriptExpr line, int value)
        {
            if (kind != ActionKind.SayAndWait && kind != ActionKind.SayLine && !IsText(line)) return null;
            if (!OnlyDice(line) || text.Expr(line).IndexOfAny(new[] { '{', '}' }) >= 0) return null;
            var a = new DialogueAction { Kind = kind, Value = value };
            a.Text = Words(list, line, out a.Msg);
            return a.Msg > 0 && !lines.ContainsKey(a.Msg) || a.Text.Length == 0 ? null : a;
        }

        /// <summary>Statements as results. Those the designer has no words for go together into scripts.</summary>
        private List<DialogueAction> Results(IEnumerable<ScriptStep> all)
        {
            var list = new List<DialogueAction>();
            List<ScriptStep> steps = all.ToList();
            for (int i = 0; i < steps.Count; i++)
            {
                DialogueAction a = Together(steps, i, out int used) ?? Result(steps[i]);
                if (a != null) { list.Add(a); i += used; continue; }
                if (Split(steps[i]) is List<DialogueAction> parts) { list.AddRange(parts); continue; }
                string script = text.Steps(new[] { steps[i] });
                DialogueAction last = list.LastOrDefault();
                if (last != null && last.Kind == ActionKind.RunScript && last.When.Count == 0) last.Text += "\n" + script;
                else list.Add(new DialogueAction { Kind = ActionKind.RunScript, Text = script });
            }
            return list;
        }

        /// <summary>Statements that follow each other and are one result: an item is made and handed over. "used" counts the ones after the first.</summary>
        private DialogueAction Together(List<ScriptStep> steps, int i, out int used)
        {
            used = 0;
            ScriptStep first = steps[i], second = i + 1 < steps.Count ? steps[i + 1] : null, third = i + 2 < steps.Count ? steps[i + 2] : null;
            if (second == null || second.Kind != StepKind.Do) return null;
            string next = text.Steps(new[] { second });
            if (first.Kind == StepKind.Do)
            {
                used = 1;
                if (text.Steps(new[] { first, second }) == DialogueTerms.Actions[ActionKind.JoinParty].Script) return new DialogueAction { Kind = ActionKind.JoinParty };
            }
            else if (first.Kind == StepKind.Set)
            {
                string name = text.Expr(first.Target);
                ScriptExpr e = first.Value;
                if (e.Is("create_object_sid") && e.Args[0].IsNumber(out int pid) && text.Expr(e) == "create_object_sid(" + pid + ", 0, 0, (-1))")
                {
                    used = 1;
                    if (next == "add_obj_to_inven(dude_obj, " + name + ");") return new DialogueAction { Kind = ActionKind.GiveItem, Ref = pid, Text = name };
                    if (second.Value.Is("add_mult_objs_to_inven") && second.Value.Args[2].IsNumber(out int many) && many > 1 && next == "add_mult_objs_to_inven(dude_obj, " + name + ", " + many + ");") return new DialogueAction { Kind = ActionKind.GiveItem, Ref = pid, Value = many, Text = name };
                }
                if (third != null && third.Kind == StepKind.Do && e.Is("obj_carrying_pid_obj") && e.Args[0].Is("dude_obj") && e.Args[1].IsNumber(out pid) && next == "rm_obj_from_inven(dude_obj, " + name + ");" && text.Steps(new[] { third }) == "destroy_object(" + name + ");")
                {
                    used = 2;
                    // The game takes it without looking first.
                    return new DialogueAction { Kind = ActionKind.TakeItem, Ref = pid, Text = name, Extra = 1 };
                }
                if (third != null && third.Kind == StepKind.Do && e.Is("obj_carrying_pid_obj") && e.Args[0].Is("self_obj") && e.Args[1].IsNumber(out pid) && next == "rm_obj_from_inven(self_obj, " + name + ");" && text.Steps(new[] { third }) == "add_obj_to_inven(dude_obj, " + name + ");")
                {
                    used = 2;
                    return new DialogueAction { Kind = ActionKind.HandOver, Ref = pid, Text = name, Extra = 1 };
                }
            }
            used = 0;
            return null;
        }

        /// <summary>"if ... then ... else ..." as results that each have the conditions, when that does the same.</summary>
        private List<DialogueAction> Split(ScriptStep s)
        {
            if (s.Kind != StepKind.If || s.Then.Count + s.Else.Count > 6 || effects.Changes(s.Value)) return null;
            HashSet<string> asks = effects.Reads(s.Value);
            var list = new List<DialogueAction>();
            foreach (bool no in new[] { false, true })
            {
                List<ScriptStep> steps = no ? s.Else : s.Then;
                List<DialogueAction> parts = Results(steps);
                // The conditions are asked again for each result, so none before the last may change the answer.
                bool ends = no || s.Else.Count == 0, once = ends && parts.Count == 1, last = ends && steps.Count > 0 && steps[steps.Count - 1].Kind != StepKind.If;
                if (!once && steps.Take(last ? steps.Count - 1 : steps.Count).Any(t => ScriptEffects.Meet(effects.Writes(t), asks))) return null;
                foreach (DialogueAction a in parts)
                {
                    var when = new List<DialogueCondition>();
                    AddConditions(when, s.Value, no);
                    a.When.InsertRange(0, when);
                    if (a.When.Count > 6) return null;
                    list.Add(a);
                }
            }
            return list.Count == 0 || list.Count > 8 || list.All(a => a.Kind == ActionKind.RunScript) ? null : list;
        }
    }
}
