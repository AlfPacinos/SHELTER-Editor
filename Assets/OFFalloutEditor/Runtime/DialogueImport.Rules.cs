using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Script tests and statements as the designer's conditions and results.</summary>
    public sealed partial class DialogueImport
    {
        private static readonly Dictionary<string, CondOp> Compares = new Dictionary<string, CondOp>
            { { ">=", CondOp.AtLeast }, { "<=", CondOp.AtMost }, { "==", CondOp.Equal }, { "!=", CondOp.NotEqual }, { ">", CondOp.MoreThan }, { "<", CondOp.LessThan } };

        private static CondOp Opposite(CondOp op)
        {
            switch (op)
            {
                case CondOp.AtLeast: return CondOp.LessThan;
                case CondOp.AtMost: return CondOp.MoreThan;
                case CondOp.Equal: return CondOp.NotEqual;
                case CondOp.NotEqual: return CondOp.Equal;
                case CondOp.MoreThan: return CondOp.AtMost;
                default: return CondOp.AtLeast;
            }
        }

        /// <summary>Tests that must all pass, in groups of which one is enough. What the designer has no words for becomes a script condition.</summary>
        private void AddConditions(List<DialogueCondition> list, ScriptExpr test, bool no)
        {
            foreach (List<Guard> all in Groups(test, no))
            {
                // A test that is a plain number: always passes, or never.
                if (all.Any(g => g.Test.IsNumber(out int n) && n != 0 != g.No)) continue;
                List<Guard> group = all.Where(g => !g.Test.IsNumber(out _)).ToList();
                if (group.Count == 0) { list.Add(Script("0")); continue; }
                List<DialogueCondition> some = group.Select(g => One(g.Test, g.No)).ToList();
                if (some.Count > 1 && some.All(c => c.Kind == CondKind.Script)) some = new List<DialogueCondition> { Script(string.Join(" or ", some.Select(c => "(" + c.Text + ")"))) };
                for (int i = 0; i < some.Count - 1; i++) some[i].Or = true;
                list.AddRange(some);
            }
        }

        private static bool IsAnswer(ScriptExpr e) { return e.Kind == ExprKind.Command && (Compares.ContainsKey(e.Name) || e.Name == "and" || e.Name == "or" || e.Name == "not"); }

        /// <summary>"and" of "or": (a and b) or c is the same as (a or c) and (b or c).</summary>
        private List<List<Guard>> Groups(ScriptExpr e, bool no)
        {
            for (bool more = true; more;)
            {
                more = false;
                if (e.Is("not")) { e = e.Args[0]; no = !no; more = true; }
                else if ((e.Is("==") || e.Is("!=")) && IsAnswer(e.Args[0]) && e.Args[1].IsNumber(out int n) && (n == 0 || n == 1)) { no ^= e.Is("==") == (n == 0); e = e.Args[0]; more = true; }
            }
            var alone = new List<List<Guard>> { new List<Guard> { new Guard { Test = e, No = no } } };
            if (!e.Is("and") && !e.Is("or")) return alone;
            List<List<Guard>> a = Groups(e.Args[0], no), b = Groups(e.Args[1], no);
            if (e.Is(no ? "or" : "and")) return a.Concat(b).ToList();
            if (a.Count * b.Count > 4 || a.Concat(b).SelectMany(g => g).All(g => One(g.Test, g.No).Kind == CondKind.Script)) return alone;
            return a.SelectMany(x => b.Select(y => x.Concat(y).ToList())).ToList();
        }

        private static DialogueCondition Script(string test) { return new DialogueCondition { Kind = CondKind.Script, Op = CondOp.NotEqual, Text = test }; }

        private DialogueCondition One(ScriptExpr test, bool no)
        {
            // 5 < x is x > 5.
            if (test.Kind == ExprKind.Command && Compares.TryGetValue(test.Name, out CondOp turned) && test.Args[0].IsNumber(out _) && !test.Args[1].IsNumber(out _))
                test = ScriptExpr.Of(turned == CondOp.AtLeast ? "<=" : turned == CondOp.AtMost ? ">=" : turned == CondOp.MoreThan ? "<" : turned == CondOp.LessThan ? ">" : test.Name, test.Args[1], test.Args[0]);
            DialogueCondition c = YesOrNo(test, no);
            if (c != null) return c;
            if (test.Kind == ExprKind.Command && Compares.TryGetValue(test.Name, out CondOp op) && test.Args[1].IsNumber(out int value)) { c = Subject(test.Args[0]); if (c != null) { c.Op = no ? Opposite(op) : op; c.Value = value; } }
            else { c = Subject(test); if (c != null) { c.Op = no ? CondOp.Equal : CondOp.NotEqual; c.Value = 0; } }
            return c ?? Script(Bare(text.Expr(no ? ScriptExpr.Of("not", test) : test)));
        }

        /// <summary>A question of the table that is answered with yes or no, in any of the ways scripts ask it.</summary>
        private DialogueCondition YesOrNo(ScriptExpr test, bool no)
        {
            var ways = new List<KeyValuePair<string, bool>> { new KeyValuePair<string, bool>(text.Expr(test), no) };
            if (test.Is("==") || test.Is("!=")) ways.Add(new KeyValuePair<string, bool>(text.Expr(ScriptExpr.Of(test.Is("==") ? "!=" : "==", test.Args[0], test.Args[1])), !no));
            else if (!IsAnswer(test)) ways.Add(new KeyValuePair<string, bool>(text.Expr(ScriptExpr.Of("!=", test, ScriptExpr.Of(0))), no));
            foreach (var way in ways)
                foreach (var t in DialogueTerms.Conditions)
                    if (t.Value.YesNo && t.Value.Read(way.Key, out int about, out int extra, out _, out _)) return new DialogueCondition { Kind = t.Key, Ref = about, Extra = extra, Op = way.Value ? CondOp.Equal : CondOp.NotEqual, Value = 0 };
            return null;
        }

        private DialogueCondition Subject(ScriptExpr e)
        {
            if (e.Kind == ExprKind.Local || e.Kind == ExprKind.Global || e.Kind == ExprKind.Shared) return new DialogueCondition { Kind = CondKind.Variable, Text = text.Expr(e) };
            if (e.Kind != ExprKind.Command) return null;
            return Known(e) ?? Counted(text.Expr(e));
        }

        private static DialogueCondition Counted(string script)
        {
            foreach (var t in DialogueTerms.Conditions)
                if (!t.Value.YesNo && t.Value.Read(script, out int about, out int extra, out _, out _)) return new DialogueCondition { Kind = t.Key, Ref = about, Extra = extra };
            return null;
        }

        /// <summary>What the designer has kinds of its own for.</summary>
        private static DialogueCondition Known(ScriptExpr e)
        {
            if (e.Args.Count == 0) return null;
            ScriptExpr last = e.Args[e.Args.Count - 1];
            if (!last.IsNumber(out int n)) return null;
            bool player = e.Args[0].Is("dude_obj");
            if (e.Name == "local_var") return new DialogueCondition { Kind = CondKind.LocalVar, Ref = n };
            if (e.Name == "global_var") return new DialogueCondition { Kind = n == 0 ? CondKind.Karma : CondKind.GlobalVar, Ref = n };
            if (e.Name == "get_pc_stat" && n == 1) return new DialogueCondition { Kind = CondKind.Level };
            if (e.Name == "has_skill" && player && n < 18) return new DialogueCondition { Kind = CondKind.Skill, Ref = n };
            if (e.Name == "get_critter_stat" && player && (n < 7 || n == 34)) return new DialogueCondition { Kind = n == 34 ? CondKind.Gender : CondKind.Stat, Ref = n == 34 ? 0 : n };
            if (e.Name == "obj_is_carrying_obj_pid" && player) return new DialogueCondition { Kind = CondKind.Item, Ref = n };
            if (e.Name == "has_trait" && e.Args[1].Is("dude_obj") && e.Args[0].IsNumber(out int kind) && (kind == 0 || kind == 2)) return new DialogueCondition { Kind = kind == 0 ? CondKind.Perk : CondKind.Trait, Ref = n };
            return null;
        }

        /// <summary>Without the brackets around the whole.</summary>
        private static string Bare(string s)
        {
            if (s.Length < 2 || s[0] != '(' || s[s.Length - 1] != ')') return s;
            int depth = 0;
            bool quoted = false;
            for (int i = 0; i < s.Length - 1; i++)
            {
                if (s[i] == '"' && (i == 0 || s[i - 1] != '\\')) quoted = !quoted;
                if (quoted) continue;
                depth += s[i] == '(' ? 1 : s[i] == ')' ? -1 : 0;
                if (depth == 0) return s;
            }
            return s.Substring(1, s.Length - 2);
        }

        // ---- Texts ----

        /// <summary>True for a value that is a text, not the number of a line.</summary>
        private bool IsText(ScriptExpr e, int depth = 0)
        {
            if (e.Kind == ExprKind.Text || e.Is("message_str") || e.Is("obj_name") || e.Is("proto_data") || e.Is("sprintf") || e.Is("substr") || e.Is("critter_name")) return true;
            if (e.Is("+") || e.Kind == ExprKind.Either) return e.Args.Any(a => IsText(a, depth));
            if (depth > 2 || e.Kind != ExprKind.Local && e.Kind != ExprKind.Global) return false;
            IEnumerable<ScriptProcedure> where = e.Kind == ExprKind.Local ? new[] { current } : code.Procedures.AsEnumerable();
            return where.SelectMany(p => AllSteps(p.Steps)).Any(s => s.Kind == StepKind.Set && s.Target.Kind == e.Kind && s.Target.Name == e.Name && IsText(s.Value, depth + 1));
        }

        /// <summary>A line as the designer shows it, and its number.</summary>
        private string Words(ScriptExpr list, ScriptExpr line, out int number)
        {
            number = 0;
            bool mine = list.IsNumber(out int l) && l == own;
            if (IsText(line))
            {
                string words = Join(line, ref number);
                // Lines run together are a new line: the first one may be said somewhere else on its own.
                if (number > 0 && DialogueTexts.FirstWords(words) != Line(number)) number = 0;
                return words;
            }
            if (mine && line.IsNumber(out number)) return Line(number);
            return "{" + text.Expr(ScriptExpr.Of("message_str", list, line)) + "}";
        }

        private string Line(int number) { return lines.TryGetValue(number, out DialogueEntry e) ? DialogueTexts.Clean(e.Text) : ""; }

        private string Join(ScriptExpr e, ref int number)
        {
            if (e.Is("+") && IsText(e)) return Join(e.Args[0], ref number) + Join(e.Args[1], ref number);
            if (e.Is("obj_name") && e.Args[0].Is("dude_obj")) return DialogueTexts.Player;
            if (e.Is("message_str") && e.Args[0].IsNumber(out int l) && l == own && e.Args[1].IsNumber(out int n))
            {
                if (number == 0) number = n;
                return Line(n);
            }
            string s = text.Expr(e);
            return "{" + (s[0] == '(' || s.EndsWith(")") && e.Kind == ExprKind.Command ? s : "(" + s + ")") + "}";
        }

        private static IEnumerable<ScriptStep> AllSteps(IEnumerable<ScriptStep> steps)
        {
            foreach (ScriptStep s in steps)
            {
                yield return s;
                foreach (ScriptStep t in AllSteps(s.Then)) yield return t;
                foreach (ScriptStep t in AllSteps(s.Else)) yield return t;
            }
        }
    }
}
