using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Takes a procedure apart into what it says, offers and does, each with the tests that lead to it, and sorts them into the
    /// parts of a node. When the parts of a node would not do exactly what the procedure does, it says so.
    /// </summary>
    public sealed partial class DialogueImport
    {
        private sealed class Tangled : Exception { public Tangled(string why) : base(why) { } }

        private enum AtomKind { Do, Go, Say, Option }
        private enum Part { Enter, Route, Line, Reply, Later }

        private sealed class Guard { public int Id, Time; public bool No; public ScriptExpr Test; }

        private sealed class Atom
        {
            public AtomKind Kind;
            public Part Part;
            public int Time;
            public ScriptStep Step;
            public List<Guard> Guards;
            public ScriptExpr E { get { return Step.Value; } }
            public HashSet<string> Reads, Writes;
        }

        private sealed class Atoms
        {
            public readonly List<Atom> List = new List<Atom>();
            public int Time, Tests;
        }

        private static bool IsSpeech(ScriptStep s) { return s.Kind == StepKind.Do && (s.Value.Is("gsay_reply") || s.Value.Is("gsay_message") || s.Value.Is("giq_option") || s.Value.Is("gsay_option")); }
        private bool CallsNode(ScriptStep s) { return s.Kind == StepKind.Do && s.Value.Kind == ExprKind.Procedure && speakers.Contains(s.Value.Name); }
        private bool Speaks(ScriptStep s) { return IsSpeech(s) || CallsNode(s) || s.Then.Any(Speaks) || s.Else.Any(Speaks); }
        private static bool Leaves(ScriptStep s) { return s.Kind == StepKind.Return || s.Then.Any(Leaves) || s.Else.Any(Leaves); }

        private void Flatten(Atoms to, List<ScriptStep> steps, List<Guard> guards)
        {
            foreach (ScriptStep s in steps)
            {
                to.Time++;
                if (!Speaks(s))
                {
                    if (Leaves(s)) throw new Tangled("leaves in the middle");
                    to.List.Add(new Atom { Kind = AtomKind.Do, Step = s, Time = to.Time, Guards = guards });
                    continue;
                }
                if (CallsNode(s))
                {
                    if (code.Find(s.Value.Name).ArgCount > 0) throw new Tangled("calls a node with values");
                    to.List.Add(new Atom { Kind = AtomKind.Go, Step = s, Time = to.Time, Guards = guards });
                    continue;
                }
                if (IsSpeech(s)) { to.List.Add(new Atom { Kind = s.Value.Name.EndsWith("option") ? AtomKind.Option : AtomKind.Say, Step = s, Time = to.Time, Guards = guards }); continue; }
                if (s.Kind != StepKind.If) throw new Tangled("speaks in a loop");
                ScriptExpr test = s.Value;
                if (keepAnswers || effects.Changes(test))
                {
                    // Dice are thrown once: the answer is kept in a variable. So is one that what follows would change.
                    var kept = new ScriptExpr { Kind = ExprKind.Local, Number = -1, Name = "test" + ++to.Tests };
                    newVariables.Add(text.Expr(kept));
                    to.List.Add(new Atom { Kind = AtomKind.Do, Step = new ScriptStep { Kind = StepKind.Set, Target = kept, Value = test }, Time = to.Time, Guards = guards });
                    test = kept;
                    to.Time++;
                }
                int id = ++guardCount, time = to.Time;
                Flatten(to, s.Then, new List<Guard>(guards) { new Guard { Id = id, Test = test, Time = time } });
                Flatten(to, s.Else, new List<Guard>(guards) { new Guard { Id = id, Test = test, Time = time, No = true } });
            }
        }

        private static bool Exclude(Atom a, Atom b) { return a.Guards.Any(g => b.Guards.Any(h => h.Id == g.Id && h.No != g.No)); }

        /// <summary>
        /// Leaves out tests that are already answered because none of the earlier ones was taken: "else" needs no test of its own.
        /// </summary>
        private static List<Guard> Reduce(Atom a, List<Atom> earlier)
        {
            var left = new List<Guard>(a.Guards);
            List<int> ids = earlier.SelectMany(e => e.Guards).Concat(a.Guards).Select(g => g.Id).Distinct().ToList();
            if (earlier.Count == 0 || ids.Count > 12) return left;
            Func<List<Guard>, int, bool> pass = (list, bits) => list.All(g => ((bits >> ids.IndexOf(g.Id) & 1) == 1) != g.No);
            List<int> open = Enumerable.Range(0, 1 << ids.Count).Where(bits => !earlier.Any(e => pass(e.Guards, bits))).ToList();
            foreach (Guard g in a.Guards.AsEnumerable().Reverse().Where(g => g.No).Concat(a.Guards.Where(g => !g.No)))
            {
                List<Guard> less = left.Where(x => x != g).ToList();
                if (open.All(bits => pass(less, bits) == pass(a.Guards, bits))) left = less;
            }
            return left;
        }

        /// <summary>Gives every atom its part of the node, and checks that this order does the same as the script's.</summary>
        private void Sort(List<Atom> list)
        {
            foreach (Atom a in list)
            {
                a.Reads = effects.Reads(a.Step);
                a.Writes = a.Kind == AtomKind.Do || a.Kind == AtomKind.Go ? effects.Writes(a.Step) : new HashSet<string>();
                a.Part = a.Kind == AtomKind.Go ? Part.Route : a.Kind == AtomKind.Say ? Part.Line : a.Kind == AtomKind.Option ? Part.Reply : Part.Enter;
            }
            // A line shown on its own takes its turn among the lines and replies.
            if (list.Any(a => a.Kind == AtomKind.Do && Speaks(a.Step))) foreach (Atom a in list.Where(a => a.Kind != AtomKind.Do || Speaks(a.Step))) a.Writes.Add("say");
            List<Atom> goes = list.Where(a => a.Kind == AtomKind.Go).ToList();
            foreach (Atom g in goes) if (list.Any(a => a != g && a.Kind != AtomKind.Do && !Exclude(a, g))) throw new Tangled("goes on to another node in the middle");
            List<Atom> says = list.Where(a => a.Kind == AtomKind.Say).ToList();
            for (int i = 0; i < says.Count; i++) for (int k = 0; k < i; k++) if (!Exclude(says[i], says[k])) throw new Tangled("says two things");
            int first = list.Where(a => a.Kind != AtomKind.Do).Select(a => a.Time).DefaultIfEmpty(int.MaxValue).Min();
            List<Atom> rest = list.Where(a => a.Kind == AtomKind.Do && (a.Time > first || a.Guards.Count > 0)).ToList();
            foreach (Atom a in rest.Where(a => a.Time > first)) a.Part = Part.Later;
            // Done in the node on the way to a route: it cannot wait until after the replies.
            foreach (Atom a in rest) if (goes.Any(g => !Exclude(a, g))) a.Part = Part.Enter;
            if (Holds(list)) return;
            // "The first time" marks itself as done before the line is said: that can wait until after it.
            foreach (Atom a in rest) a.Part = goes.Any(g => !Exclude(a, g)) ? Part.Enter : Part.Later;
            if (Holds(list)) return;
            foreach (Atom a in rest)
            {
                Part was = a.Part;
                a.Part = Part.Enter;
                if (!Holds(list, a)) a.Part = was;
            }
            if (!Holds(list)) throw new Tangled(goes.Any(g => list.Any(a => a.Time > g.Time && !Exclude(a, g))) ? "goes on to another node in the middle" : "changes what it asks about");
        }

        private bool Holds(List<Atom> list, Atom only = null)
        {
            foreach (Atom d in list.Where(a => a.Kind == AtomKind.Do || a.Kind == AtomKind.Go))
                foreach (Atom y in list)
                {
                    if (y == d || only != null && y != only && d != only || Exclude(d, y)) continue;
                    // A route is taken instead of all that comes later.
                    if (d.Part == Part.Later && y.Kind == AtomKind.Go) return false;
                    bool before = d.Part < y.Part || d.Part == y.Part && d.Time < y.Time;
                    if (before != d.Time < y.Time && (ScriptEffects.Meet(d.Writes, y.Reads) || ScriptEffects.Meet(d.Writes, y.Writes) || ScriptEffects.Meet(d.Reads, y.Writes))) return false;
                }
            foreach (Atom d in list.Where(a => a.Kind == AtomKind.Do || a.Kind == AtomKind.Go))
                foreach (Atom y in list)
                    foreach (Guard g in y.Guards)
                    {
                        if (d == y || only != null && y != only && d != only) continue;
                        bool before = d.Part < y.Part || d.Part == y.Part && d.Time < y.Time;
                        if (before != d.Time < g.Time && ScriptEffects.Meet(d.Writes, effects.Reads(g.Test))) return false;
                    }
            return true;
        }

        private static ScriptStep Guarded(Atom a)
        {
            ScriptExpr all = null;
            foreach (Guard g in a.Guards)
            {
                ScriptExpr t = g.No ? ScriptExpr.Of("not", g.Test) : g.Test;
                all = all == null ? t : ScriptExpr.Of("and", all, t);
            }
            return all == null ? a.Step : new ScriptStep { Kind = StepKind.If, Value = all, Then = { a.Step } };
        }
    }
}
