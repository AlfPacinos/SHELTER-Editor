using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// For tests: runs a script with a made-up world and writes down what the player would see and what changes. The same seed
    /// gives the same world, so two scripts that do the same give the same report.
    /// </summary>
    public sealed class ScriptPlayer
    {
        private static readonly int[] Likely = { 0, 1, 2, 3, 4, 5, 10, 30, 60, 100, 300, 1000, -1, -100, -600 };
        public readonly List<string> Report = new List<string>();
        private readonly ScriptCode code;
        private readonly int seed, own;
        private readonly Func<int, string> line;
        private readonly Dictionary<string, object> values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> options = new List<string>();
        private int world, steps;
        private readonly Dictionary<string, int> dice = new Dictionary<string, int>();
        /// <summary>Throws do not depend on each other, so each kind of throw is counted on its own: their order does not matter.</summary>
        private int Throw(string kind) { dice.TryGetValue(kind, out int n); dice[kind] = n + 1; return Hash("dice" + kind + ":" + n); }

        /// <summary>A world of the test's own: gives the answer of a command, or null to leave it to this class.</summary>
        public Func<string, List<object>, object> World;
        public void Do(string procedure) { steps = 0; Run(procedure, new List<object>()); }
        /// <summary>The player guesses variables that were never set. The game starts them at 0.</summary>
        public void Set(string variable, object value) { values["v:" + variable] = value; }

        private sealed class Leave : Exception { public object Value; }
        private sealed class Stop : Exception { }
        private sealed class LoopJump : Exception { public bool Out; }

        public ScriptPlayer(ScriptCode script, int seed, int ownList, Func<int, string> words) { code = script; this.seed = seed; own = ownList; line = words; }

        /// <summary>Starts at a node and picks replies until the talk ends.</summary>
        public void Talk(string procedure, int picks = 6)
        {
            try
            {
                Run(procedure, new List<object>());
                for (int i = 0; i < picks && options.Count > 0; i++)
                {
                    string next = options[Hash("pick" + i) % options.Count];
                    options.Clear();
                    Report.Add("PICK");
                    Run(next, new List<object>());
                }
            }
            catch (Stop) { Report.Add("STOP"); }
        }

        private int Hash(string s) { unchecked { uint h = 2166136261u ^ (uint)seed * 7919u; foreach (char c in s.ToLowerInvariant()) h = (h ^ c) * 16777619u; h ^= h >> 13; h *= 1274126177u; return (int)((h ^ h >> 16) & 0x7FFFFFFF); } }
        private int Guess(string s) { return Likely[Hash(s) % Likely.Length]; }

        private object Run(string name, List<object> args)
        {
            ScriptProcedure p = code.Find(name);
            if (p == null || !p.HasBody) { Report.Add("outside " + name); return 0; }
            var frame = new List<object>(args);
            foreach (ScriptExpr e in p.Locals) frame.Add(Value(e, null));
            try { Steps(p.Steps, frame); } catch (Leave l) { return l.Value; }
            return 0;
        }

        private void Steps(List<ScriptStep> list, List<object> frame)
        {
            foreach (ScriptStep s in list)
            {
                if (++steps > 4000) throw new Stop();
                switch (s.Kind)
                {
                    case StepKind.Set: { object v = Value(s.Value, frame); if (s.Target.Kind == ExprKind.Local) frame[s.Target.Number] = v; else values["v:" + s.Target.Name] = v; break; }
                    case StepKind.Return: throw new Leave { Value = Value(s.Value, frame) };
                    case StepKind.Break: throw new LoopJump { Out = true };
                    case StepKind.Continue: throw new LoopJump();
                    case StepKind.CallLater: Report.Add("later " + s.Value.Name + " " + Value(s.Target, frame)); break;
                    case StepKind.If: Steps(True(Value(s.Value, frame)) ? s.Then : s.Else, frame); break;
                    case StepKind.While:
                        while (True(Value(s.Value, frame))) { if (++steps > 4000) throw new Stop(); try { Steps(s.Then, frame); } catch (LoopJump j) { if (j.Out) break; } }
                        break;
                    default: Value(s.Value, frame); break;
                }
            }
        }

        private static bool True(object v) { return v is string s ? s.Length > 0 : v is float f ? f != 0f : (int)v != 0; }
        private static float Num(object v) { return v is float f ? f : v is int i ? i : 0f; }
        private string Words(object list, object n) { return n is string s ? s : list is int l && l == own ? line((int)Num(n)) : "<" + list + ":" + n + ">"; }

        private object Value(ScriptExpr e, List<object> frame)
        {
            switch (e.Kind)
            {
                case ExprKind.Number: return e.Number;
                case ExprKind.Decimal: return e.Decimal;
                case ExprKind.Text: return e.Name;
                case ExprKind.Local: return frame[e.Number];
                case ExprKind.Global: case ExprKind.Shared: return values.TryGetValue("v:" + e.Name, out object v) ? v : values["v:" + e.Name] = Guess(e.Name.EndsWith("_game") ? e.Name.Substring(0, e.Name.Length - 5) : e.Name);
                case ExprKind.Procedure when Stands(e.Name) is ScriptCommand c: return Command(c.Name, c, e.Args.Select(a => Value(a, frame)).ToList());
                case ExprKind.Procedure: return e.Number < 0 ? (object)e.Name : Run(e.Name, e.Args.Select(a => Value(a, frame)).ToList());
                case ExprKind.Either: return Value(True(Value(e.Args[1], frame)) ? e.Args[0] : e.Args[2], frame);
                case ExprKind.AndAlso: { object a = Value(e.Args[0], frame); return True(a) ? Value(e.Args[1], frame) : a; }
                case ExprKind.OrElse: { object a = Value(e.Args[0], frame); return True(a) ? a : Value(e.Args[1], frame); }
            }
            return Command(e.Name, e.Command, e.Args.Select(a => Value(a, frame)).ToList());
        }

        /// <summary>An older compiler does not know sfall's commands: a test may declare them as empty procedures.</summary>
        private ScriptCommand Stands(string name) { return code.Find(name)?.Steps.Count == 0 ? ScriptCommands.All.Values.FirstOrDefault(c => c.Name == name) : null; }

        private object Command(string name, ScriptCommand c, List<object> a)
        {
            if (c.Infix || name == "not" || name == "-" || name == "bwnot" || name == "floor") return Work(name, a);
            if (World?.Invoke(name, a) is object answer) return answer;
            string all = name + "(" + string.Join(",", a) + ")";
            switch (name)
            {
                case "local_var": case "global_var": case "map_var": { string k = name + a[0]; return values.TryGetValue(k, out object v) ? v : values[k] = Guess(k); }
                case "set_local_var": case "set_global_var": case "set_map_var": values[name.Substring(4) + a[0]] = a[1]; Report.Add(all); return 0;
                case "message_str": return Words(a[0], a[1]);
                case "sprintf": return "<" + all + ">";
                case "obj_name": return "<name of " + a[0] + ">";
                case "random": { int from = (int)Num(a[0]), to = (int)Num(a[1]); return from + Throw(all) % Math.Max(1, to - from + 1); }
                case "roll_vs_skill": case "do_check": case "skill_contest": return Throw(all) % 4;
                case "gsay_reply": case "gsay_message": Report.Add(name + " " + Words(a[0], a[1])); return 0;
                case "gsay_option": Offer(0, a, 0); return 0;
                case "giq_option": Offer((int)Num(a[0]), a, 1); return 0;
            }
            if (c.Gives) return name == "dude_obj" || name == "self_obj" ? "<" + name + ">" : (object)Guess(all + world);
            if (name != "debug_msg") world++;
            Report.Add(all);
            return 0;
        }

        private void Offer(int iq, List<object> a, int at)
        {
            Report.Add("option " + iq + " " + Words(a[at], a[at + 1]) + " " + a[at + 3]);
            options.Add(a[at + 2].ToString());
        }

        private static object Work(string op, List<object> a)
        {
            if (op == "not") return True(a[0]) ? 0 : 1;
            if (op == "-" && a.Count == 1) return a[0] is float f ? -f : (object)(int)-Num(a[0]);
            if (op == "bwnot") return ~(int)Num(a[0]);
            if (op == "floor") return (int)Num(a[0]);
            if (op == "and") return True(a[0]) && True(a[1]) ? 1 : 0;
            if (op == "or") return True(a[0]) || True(a[1]) ? 1 : 0;
            if (a[0] is string || a[1] is string)
            {
                if (op == "+") return a[0].ToString() + a[1];
                int d = string.CompareOrdinal(a[0].ToString(), a[1].ToString());
                return op == "==" ? (d == 0 ? 1 : 0) : op == "!=" ? (d != 0 ? 1 : 0) : 0;
            }
            float x = Num(a[0]), y = Num(a[1]);
            switch (op)
            {
                case "==": return x == y ? 1 : 0;
                case "!=": return x != y ? 1 : 0;
                case "<=": return x <= y ? 1 : 0;
                case ">=": return x >= y ? 1 : 0;
                case "<": return x < y ? 1 : 0;
                case ">": return x > y ? 1 : 0;
                case "bwand": return (int)x & (int)y;
                case "bwor": return (int)x | (int)y;
                case "bwxor": return (int)x ^ (int)y;
                case "%": return y == 0 ? 0 : (int)x % (int)y;
            }
            float r = op == "+" ? x + y : op == "-" ? x - y : op == "*" ? x * y : y == 0 ? 0 : x / y;
            return a[0] is float || a[1] is float ? r : (object)(int)r;
        }
    }
}
