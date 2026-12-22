using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Two habits of other script compilers, seen in Fallout Nevada, Sonora and Resurrection.</summary>
    public sealed partial class ScriptCode
    {
        /// <summary>
        /// A command that gives a value, used only for what it does: this file never throws the value away. It becomes a statement,
        /// at the place where it was done. Values from before the first statements can be the first values of variables.
        /// </summary>
        private static void DoUnused(List<ScriptExpr> stack, List<ScriptStep> steps, int from)
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                ScriptExpr e = stack[i];
                if ((e.Kind != ExprKind.Command && e.Kind != ExprKind.Procedure) || e.After < from || e.After > steps.Count) continue;
                steps.Insert(e.After, new ScriptStep { Kind = StepKind.Do, Value = e });
                stack.RemoveAt(i);
            }
        }

        /// <summary>
        /// "if A then if B then X, else Y" where both tests jump to Y: it says "if A and B". Returns where X starts.
        /// </summary>
        private int SharedExit(ScriptProcedure p, int at, int end, int no, Loop loop, ref ScriptExpr test)
        {
            while (IsPush(Op(at)) && Push(at).Kind == ExprKind.Number && Push(at).Number == no)
            {
                int next = -1;
                ScriptExpr second = null;
                for (int i = at + Size(at); i < end && next < 0; i += Size(i))
                {
                    if (Op(i) != If) continue;
                    var values = new List<ScriptExpr>();
                    var none = new List<ScriptStep>();
                    try { Read(p, at + Size(at), i, values, none, loop, false); }
                    catch (NotSupportedException) { continue; }
                    if (values.Count != 1 || none.Count > 0) return at;
                    second = values[0];
                    Is(Mark.Address, Push(at));
                    next = i + 2;
                }
                if (next < 0) return at;
                test = new ScriptExpr { Kind = ExprKind.AndAlso, Args = { test, second } };
                at = next;
            }
            return at;
        }
    }
}
