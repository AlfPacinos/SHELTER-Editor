using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Writes what was read from a compiled script as script source (SSL).</summary>
    public sealed class ScriptText
    {
        /// <summary>The script's own text list, written as NAME; -1 writes plain numbers.</summary>
        public int OwnList = -1;
        /// <summary>Other names for variables: a node keeps its procedure's variables as variables of the whole script.</summary>
        public Func<ScriptExpr, string> LocalName, GlobalName;

        public string Expr(ScriptExpr e)
        {
            switch (e.Kind)
            {
                case ExprKind.Number: return e.Number < 0 ? "(" + Number(e.Number) + ")" : Number(e.Number);
                case ExprKind.Decimal:
                {
                    string s = e.Decimal.ToString("0.0#####", CultureInfo.InvariantCulture);
                    return e.Decimal < 0 ? "(" + s + ")" : s;
                }
                case ExprKind.Text: return "\"" + Quote(e.Name) + "\"";
                case ExprKind.Local: return LocalName != null ? LocalName(e) : e.Name;
                case ExprKind.Global: case ExprKind.Shared: return GlobalName != null ? GlobalName(e) : e.Name;
                case ExprKind.Procedure: return e.Args.Count == 0 ? e.Name + (e.Number < 0 ? "" : "()") : e.Name + "(" + List(e) + ")";
                case ExprKind.Either: return "(" + Expr(e.Args[0]) + " if " + Expr(e.Args[1]) + " else " + Expr(e.Args[2]) + ")";
                case ExprKind.AndAlso: return "(" + Expr(e.Args[0]) + " andalso " + Expr(e.Args[1]) + ")";
                case ExprKind.OrElse: return "(" + Expr(e.Args[0]) + " orelse " + Expr(e.Args[1]) + ")";
            }
            if (e.Command.Infix) return "(" + Expr(e.Args[0]) + " " + e.Name + " " + Expr(e.Args[1]) + ")";
            if (e.Name == "-") return "(-" + Expr(e.Args[0]) + ")";
            if (e.Name == "not" || e.Name == "bwnot") return "(" + e.Name + " " + Expr(e.Args[0]) + ")";
            return e.Args.Count == 0 ? e.Name : e.Name + "(" + List(e) + ")";
        }

        private string List(ScriptExpr e)
        {
            int own = e.Kind == ExprKind.Command && OwnList > 0 ? ScriptCommands.TextListArg(e.Name) : -1;
            return string.Join(", ", e.Args.Select((a, i) => i == own && a.Kind == ExprKind.Number && a.Number == OwnList ? "NAME" : Expr(a)));
        }

        private static string Number(int n) { return n == int.MinValue ? "0x80000000" : n.ToString(CultureInfo.InvariantCulture); }
        private static string Quote(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t"); }

        public void Steps(StringBuilder sb, IEnumerable<ScriptStep> steps, string pad)
        {
            foreach (ScriptStep s in steps) Step(sb, s, pad);
        }

        public string Steps(IEnumerable<ScriptStep> steps)
        {
            var sb = new StringBuilder();
            Steps(sb, steps, "");
            return sb.ToString().Replace("\r\n", "\n").TrimEnd('\n');
        }

        private void Step(StringBuilder sb, ScriptStep s, string pad)
        {
            sb.Append(pad);
            switch (s.Kind)
            {
                case StepKind.Set: sb.Append(Expr(s.Target)).Append(" := ").Append(Expr(s.Value)).Append(";\r\n"); return;
                case StepKind.Return: sb.Append("return ").Append(Expr(s.Value)).Append(";\r\n"); return;
                case StepKind.Break: sb.Append("break;\r\n"); return;
                case StepKind.Continue: sb.Append("continue;\r\n"); return;
                case StepKind.CallLater: sb.Append("call ").Append(s.Value.Name).Append(" in ").Append(Expr(s.Target)).Append(";\r\n"); return;
                case StepKind.Do:
                    if (s.Value.Kind == ExprKind.Procedure) sb.Append("call ").Append(s.Value.Picked != null ? Expr(s.Value.Picked) : s.Value.Name).Append(s.Value.Args.Count > 0 ? "(" + List(s.Value) + ")" : "").Append(";\r\n");
                    else if (s.Value.Kind == ExprKind.Command && !s.Value.Command.Infix) sb.Append(Expr(s.Value)).Append(";\r\n");
                    else sb.Append("unused_value := ").Append(Expr(s.Value)).Append(";\r\n");
                    return;
                case StepKind.While:
                    sb.Append("while (").Append(Expr(s.Value)).Append(") do begin\r\n");
                    Steps(sb, s.Then, pad + "   ");
                    sb.Append(pad).Append("end\r\n");
                    return;
            }
            sb.Append("if (").Append(Expr(s.Value)).Append(") then begin\r\n");
            Steps(sb, s.Then, pad + "   ");
            sb.Append(pad).Append("end\r\n");
            if (s.Else.Count == 0) return;
            sb.Append(pad).Append("else begin\r\n");
            Steps(sb, s.Else, pad + "   ");
            sb.Append(pad).Append("end\r\n");
        }

        public string Head(ScriptProcedure p)
        {
            string words = ((p.Flags & ScriptProcedure.Import) != 0 ? "import " : (p.Flags & ScriptProcedure.Export) != 0 ? "export " : "") + ((p.Flags & ScriptProcedure.Critical) != 0 ? "critical " : "");
            return words + "procedure " + p.Name + (p.ArgCount > 0 ? "(" + string.Join(", ", Enumerable.Range(0, p.ArgCount).Select(i => "variable " + p.LocalName(i))) + ")" : "");
        }

        public void Procedure(StringBuilder sb, ScriptProcedure p)
        {
            sb.Append("\r\n").Append(Head(p)).Append(" begin\r\n");
            for (int i = 0; i < p.Locals.Count; i++) sb.Append("   variable ").Append(p.LocalName(p.ArgCount + i)).Append(" := ").Append(Expr(p.Locals[i])).Append(";\r\n");
            Steps(sb, p.Steps, "   ");
            sb.Append("end\r\n");
        }

        /// <summary>The script's variables, first the ones it shares with other scripts.</summary>
        public void Variables(StringBuilder sb, ScriptCode code)
        {
            foreach (string n in code.Imported) sb.Append("import variable ").Append(n).Append(";\r\n");
            foreach (ScriptVariable v in code.Exported) Variable(sb, "export variable ", v);
            for (int i = 0; i < code.Globals.Count; i++) Variable(sb, "variable ", new ScriptVariable { Name = Expr(new ScriptExpr { Kind = ExprKind.Global, Number = i, Name = code.Globals[i].Name }), First = code.Globals[i].First });
        }

        private void Variable(StringBuilder sb, string words, ScriptVariable v)
        {
            sb.Append(words).Append(v.Name);
            if (v.First != null && !(v.First.IsNumber(out int zero) && zero == 0)) sb.Append(" := ").Append(v.First.IsNumber(out int n) ? Number(n) : Expr(v.First));
            sb.Append(";\r\n");
        }

        /// <summary>The whole script.</summary>
        public string All(ScriptCode code)
        {
            var sb = new StringBuilder();
            if (OwnList > 0) sb.Append("#define NAME (").Append(OwnList).Append(")\r\n\r\n");
            Variables(sb, code);
            sb.Append("\r\n");
            foreach (ScriptProcedure p in code.Procedures.Where(p => p.IsNamed)) sb.Append(Head(p)).Append(";\r\n");
            foreach (ScriptProcedure p in code.Procedures.Where(p => p.HasBody)) Procedure(sb, p);
            return sb.ToString();
        }
    }
}
