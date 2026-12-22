using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Reading procedures: the file keeps values on a stack and jumps over what is skipped; here they become statements again.</summary>
    public sealed partial class ScriptCode
    {
        private const int Noop = 0x8000, CriticalStart = 0x8002, CriticalDone = 0x8003, Jump = 0x8004, Call = 0x8005, CallAt = 0x8006, AToD = 0x800C, DToA = 0x800D,
            FetchGlobal = 0x8012, StoreGlobal = 0x8013, FetchExternal = 0x8014, StoreExternal = 0x8015, ExportVariable = 0x8016, ExportProcedure = 0x8017,
            Swap = 0x8018, SwapA = 0x8019, Pop = 0x801A, Dup = 0x801B, PopReturn = 0x801C, CheckArgs = 0x8027, Lookup = 0x8028, PopBase = 0x8029, PopToBase = 0x802A, PushBase = 0x802B,
            SetGlobal = 0x802C, If = 0x802F, While = 0x8030, Store = 0x8031, Fetch = 0x8032, Not = 0x8045, Negate = 0x8046;

        /// <summary>Where "leave the loop" and "next round" jump to.</summary>
        private struct Loop { public int Start, End; }

        private void ReadProcedure(ScriptProcedure p, int end)
        {
            int at = p.Body;
            while (Op(at) == PushBase || Op(at) == CriticalStart) at += 2;
            // The end of every procedure: clean up and go back.
            foreach (int op in new[] { PopReturn, CriticalDone, PopBase, PopToBase }) if (end - 2 >= at && Op(end - 2) == op) end -= 2;
            var stack = new List<ScriptExpr>();
            var steps = new List<ScriptStep>();
            Read(p, at, end, stack, steps, default(Loop), true);
            if (steps.Count > 0 && steps[steps.Count - 1].Kind == StepKind.Return && steps[steps.Count - 1].Value.IsNumber(out int zero) && zero == 0) steps.RemoveAt(steps.Count - 1);
            DoUnused(stack, steps, 1);
            if (stack.Count > 0) p.Locals.AddRange(stack);
            p.Steps = steps;
        }

        private static NotSupportedException Bad(string what, int at) { return new NotSupportedException(what + " at " + at.ToString("X")); }

        private static ScriptExpr Take(List<ScriptExpr> stack, int at)
        {
            if (stack.Count == 0) throw Bad("A value is missing", at);
            ScriptExpr e = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            return e;
        }

        private static List<ScriptExpr> Take(List<ScriptExpr> stack, int count, int at)
        {
            if (count < 0 || stack.Count < count) throw Bad("Values are missing", at);
            List<ScriptExpr> list = stack.GetRange(stack.Count - count, count);
            stack.RemoveRange(stack.Count - count, count);
            return list;
        }

        private static int Address(ScriptExpr e, int at) { return e.Kind == ExprKind.Number ? e.Number : throw Bad("A jump to nowhere", at); }

        private void Read(ScriptProcedure p, int at, int end, List<ScriptExpr> stack, List<ScriptStep> steps, Loop loop, bool top)
        {
            while (at < end)
            {
                int op = Op(at), here = at;
                at += Size(at);
                if (IsPush(op)) { stack.Add(Push(here)); continue; }
                switch (op)
                {
                    case Noop: case CriticalStart: case CriticalDone: break;
                    case DToA:
                        if (Op(at) != SwapA) { Address(Is(Mark.Address, Take(stack, here)), here); break; }
                        steps.Add(new ScriptStep { Kind = StepKind.Return, Value = Take(stack, here) });
                        while (Op(at) != PopReturn) at += 2;
                        at += 2;
                        break;
                    case Call:
                    {
                        ScriptExpr which = Take(stack, here);
                        if (which.Kind == ExprKind.Number) Is(Mark.Procedure, which);
                        int count = Address(Take(stack, here), here);
                        var call = new ScriptExpr { Kind = ExprKind.Procedure, Args = Take(stack, count, here) };
                        if (which.Kind == ExprKind.Number) call.Name = Procedures[which.Number].Name;
                        else call.Picked = which;
                        call.After = steps.Count;
                        stack.Add(call);
                        break;
                    }
                    case CallAt:
                    {
                        ScriptExpr which = Take(stack, here);
                        if (which.Kind == ExprKind.Number) Is(Mark.Procedure, which);
                        steps.Add(new ScriptStep { Kind = StepKind.CallLater, Value = new ScriptExpr { Kind = ExprKind.Procedure, Name = Procedures[Address(which, here)].Name }, Target = Take(stack, here) });
                        break;
                    }
                    case Pop: steps.Add(new ScriptStep { Kind = StepKind.Do, Value = Take(stack, here) }); break;
                    case Lookup: { ScriptExpr name = Take(stack, here); stack.Add(name.Kind == ExprKind.Text && Find(name.Name) != null ? new ScriptExpr { Kind = ExprKind.Procedure, Name = Find(name.Name).Name, Number = -1 } : name); break; }
                    case Fetch: { int i = Address(Take(stack, here), here); stack.Add(new ScriptExpr { Kind = ExprKind.Local, Number = i, Name = p.LocalName(i) }); break; }
                    case Store: { int i = Address(Take(stack, here), here); steps.Add(new ScriptStep { Kind = StepKind.Set, Target = new ScriptExpr { Kind = ExprKind.Local, Number = i, Name = p.LocalName(i) }, Value = Take(stack, here) }); break; }
                    case FetchGlobal: { int i = Address(Is(Mark.Global, Take(stack, here)), here); stack.Add(new ScriptExpr { Kind = ExprKind.Global, Number = i, Name = Globals[i].Name }); break; }
                    case StoreGlobal: { int i = Address(Is(Mark.Global, Take(stack, here)), here); steps.Add(new ScriptStep { Kind = StepKind.Set, Target = new ScriptExpr { Kind = ExprKind.Global, Number = i, Name = Globals[i].Name }, Value = Take(stack, here) }); break; }
                    case FetchExternal: stack.Add(SharedVariable(Take(stack, here))); break;
                    case StoreExternal: { ScriptExpr v = SharedVariable(Take(stack, here)); steps.Add(new ScriptStep { Kind = StepKind.Set, Target = v, Value = Take(stack, here) }); break; }
                    case Dup:
                        // Before a call the file may check how many values it takes.
                        if (IsPush(Op(at)) && Op(at + 6) == CheckArgs) { at += 8; break; }
                        at = ReadShort(p, at, stack, loop);
                        break;
                    case If: at = ReadIf(p, here, at, end, stack, steps, loop); break;
                    case While:
                    {
                        ScriptExpr test = Take(stack, here), exit = Take(stack, here);
                        int after = Address(Is(Mark.Address, exit), here);
                        var s = new ScriptStep { Kind = StepKind.While, Value = test };
                        if (after > end || Op(after - 2) != Jump) throw Bad("A loop without an end", here);
                        Is(Mark.Address, Push(after - 8));
                        Block(p, at, after - 8, s.Then, new Loop { Start = exit.At, End = after });
                        steps.Add(s);
                        at = after;
                        break;
                    }
                    case Jump:
                    {
                        int to = Address(Is(Mark.Address, Take(stack, here)), here);
                        if (to == 0) throw Bad("A broken jump to the start of the file", here);
                        if (loop.End == 0 || (to != loop.End && to != loop.Start)) throw Bad("A jump that is not part of a loop", here);
                        steps.Add(new ScriptStep { Kind = to == loop.End ? StepKind.Break : StepKind.Continue });
                        break;
                    }
                    default:
                    {
                        if (!ScriptCommands.All.TryGetValue(op, out ScriptCommand c)) throw Bad("An unknown command (" + op.ToString("X") + ")", here);
                        var e = new ScriptExpr { Kind = ExprKind.Command, Command = c, Name = c.Name, Args = Take(stack, c.Args, here) };
                        int procedure = ScriptCommands.ProcedureArg(c.Name);
                        if (procedure >= 0 && e.Args[procedure].Kind == ExprKind.Number && e.Args[procedure].Number >= 0 && e.Args[procedure].Number < Procedures.Count)
                            {
                                Is(Mark.Procedure, e.Args[procedure]);
                            e.Args[procedure] = new ScriptExpr { Kind = ExprKind.Procedure, Name = Procedures[e.Args[procedure].Number].Name, Number = -1 };
                            }
                        e.After = steps.Count;
                        if (c.Gives) stack.Add(e); else steps.Add(new ScriptStep { Kind = StepKind.Do, Value = e });
                        break;
                    }
                }
            }
        }

        private ScriptExpr SharedVariable(ScriptExpr name)
        {
            string n = SharedName(Is(Mark.Name, name));
            if (Exported.All(v => v.Name != n)) Imported.Add(n);
            return new ScriptExpr { Kind = ExprKind.Shared, Name = n };
        }

        private void Block(ScriptProcedure p, int at, int end, List<ScriptStep> steps, Loop loop)
        {
            var stack = new List<ScriptExpr>();
            Read(p, at, end, stack, steps, loop, false);
            DoUnused(stack, steps, 0);
            if (stack.Count > 0) throw Bad("Values are left over", end);
        }

        /// <summary>"andalso" and "orelse" of sfall's compiler: the second value is only worked out when it matters.</summary>
        private int ReadShort(ScriptProcedure p, int at, List<ScriptExpr> stack, Loop loop)
        {
            if (!IsPush(Op(at)) || Op(at + 6) != Swap) throw Bad("A value used twice", at);
            int skip = Is(Mark.Address, Push(at)).Number;
            at += 8;
            bool or = Op(at) == Not;
            if (or) at += 2;
            if (Op(at) != If || Op(at + 2) != Pop) throw Bad("A value used twice", at);
            var right = new List<ScriptExpr>();
            var none = new List<ScriptStep>();
            Read(p, at + 4, skip, right, none, loop, false);
            if (right.Count != 1 || none.Count > 0) throw Bad("A test that cannot be read", at);
            stack.Add(new ScriptExpr { Kind = or ? ExprKind.OrElse : ExprKind.AndAlso, Args = { Take(stack, at), right[0] } });
            return skip;
        }

        private int ReadIf(ScriptProcedure p, int here, int at, int end, List<ScriptExpr> stack, List<ScriptStep> steps, Loop loop)
        {
            ScriptExpr test = Take(stack, here);
            int no = Address(Is(Mark.Address, Take(stack, here)), here), after = no, yesEnd = no;
            if (no == 0) throw Bad("A broken jump to the start of the file", here);
            if (no > end || no < at) throw Bad("A test that jumps out of its place", here);
            if (no - 8 >= at && Op(no - 2) == Jump && IsPush(Op(no - 8)))
            {
                // A jump at the end of the first part goes over the second. Past the end it leaves a loop.
                int to = Push(no - 8).Number;
                if (to >= no && to <= end && !(loop.End > 0 && to == loop.End)) { Is(Mark.Address, Push(no - 8)); yesEnd = no - 8; after = to; }
            }
            if (yesEnd != no) at = SharedExit(p, at, yesEnd, no, loop, ref test);
            var s = new ScriptStep { Kind = StepKind.If, Value = test };
            var yes = new List<ScriptExpr>();
            var other = new List<ScriptExpr>();
            Read(p, at, yesEnd, yes, s.Then, loop, false);
            Read(p, no, after, other, s.Else, loop, false);
            if (yes.Count == 1 && other.Count == 1 && s.Then.Count == 0 && s.Else.Count == 0) stack.Add(new ScriptExpr { Kind = ExprKind.Either, Args = { yes[0], test, other[0] } });
            else
            {
                DoUnused(yes, s.Then, 0);
                DoUnused(other, s.Else, 0);
                if (yes.Count > 0 || other.Count > 0) throw Bad("Values are left over", here);
                steps.Add(s);
            }
            return after;
        }
    }
}
