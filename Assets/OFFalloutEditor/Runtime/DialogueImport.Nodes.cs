using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Makes nodes and replies out of the sorted parts of a procedure.</summary>
    public sealed partial class DialogueImport
    {
        private bool keepAnswers;
        private readonly Dictionary<DialogueReply, string> leadsTo = new Dictionary<DialogueReply, string>();
        private readonly List<KeyValuePair<DialogueStart, string>> routesTo = new List<KeyValuePair<DialogueStart, string>>();

        private void Add(ScriptProcedure p)
        {
            DialogueNode n = graph.AddNode(0, 0);
            n.Title = n.Procedure = p.Name;
            current = p;
            int variables = newVariables.Count;
            Tangled why = Try(n, p, variables, false);
            if (why != null) why = Try(n, p, variables, true) == null ? null : why;
            if (why != null)
            {
                // Kept as it is; only its words can be changed.
                Whole.Add(p.Name + ": " + why.Message);
                KeepWhole(n, p);
            }
            current = null;
        }

        private Tangled Try(DialogueNode n, ScriptProcedure p, int variables, bool keep)
        {
            keepAnswers = keep;
            try { Fill(n, p); return null; }
            catch (Tangled why)
            {
                newVariables.RemoveRange(variables, newVariables.Count - variables);
                routesTo.RemoveAll(r => n.Routes.Contains(r.Key));
                n.Lines.Clear(); n.Routes.Clear(); n.OnEnter.Clear(); n.Later.Clear(); n.Replies.Clear();
                n.NpcText = ""; n.Msg = 0; n.AnyLine = n.LineOnly = false;
                return why;
            }
        }

        private void Fill(DialogueNode n, ScriptProcedure p)
        {
            var atoms = new Atoms();
            // The procedure's own variables become variables of the script, set anew each time.
            for (int i = 0; i < p.Locals.Count; i++)
            {
                var v = new ScriptExpr { Kind = ExprKind.Local, Number = p.ArgCount + i, Name = p.LocalName(p.ArgCount + i) };
                if (!AllSteps(p.Steps).Any(s => effects.Reads(s).Contains("v:Local." + v.Name) || s.Kind == StepKind.Set && s.Target.Kind == ExprKind.Local && s.Target.Name == v.Name)) continue;
                newVariables.Add(text.Expr(v));
                ScriptStep first = p.Steps.FirstOrDefault(s => effects.Reads(s).Contains("v:Local." + v.Name) || effects.Writes(s).Contains("v:Local." + v.Name));
                if (first != null && first.Kind == StepKind.Set && !effects.Reads(first).Contains("v:Local." + v.Name)) continue;
                atoms.List.Add(new Atom { Kind = AtomKind.Do, Step = new ScriptStep { Kind = StepKind.Set, Target = v, Value = p.Locals[i] }, Time = ++atoms.Time, Guards = new List<Guard>() });
            }
            Flatten(atoms, p.Steps, new List<Guard>());
            List<Atom> list = atoms.List, says = list.Where(a => a.Kind == AtomKind.Say).ToList(), goes = list.Where(a => a.Kind == AtomKind.Go).ToList(), offers = list.Where(a => a.Kind == AtomKind.Option).ToList();
            bool message = says.Any(a => a.E.Is("gsay_message"));
            if (message && (offers.Count > 0 || says.Any(a => !a.E.Is("gsay_message") || !a.E.Args[2].IsNumber(out int mood) || mood != 50 || says.Any(b => b != a && !Exclude(a, b)))))
            {
                // The game shows a message and waits: more can be said after it.
                foreach (Atom a in says.Where(a => a.E.Is("gsay_message"))) a.Kind = AtomKind.Do;
                says.RemoveAll(a => a.Kind == AtomKind.Do);
                message = false;
            }
            // A line said before another node goes on with the replies, or before another line takes its place.
            foreach (Atom a in says.Where(a => goes.Any(g => !Exclude(a, g)) || says.Any(b => b.Time > a.Time && !Exclude(a, b))).ToList()) { a.Kind = AtomKind.Do; says.Remove(a); }
            if (says.Count == 0) message = false;
            n.LineOnly = says.Count > 0 && !message && offers.Count == 0;
            Sort(list);

            n.OnEnter = Results(list.Where(a => a.Part == Part.Enter).Select(Guarded));
            n.Later = Results(list.Where(a => a.Part == Part.Later).Select(a => Guarded(new Atom { Step = a.Step, Guards = Reduce(a, goes) })));
            for (int i = 0; i < goes.Count; i++)
            {
                var s = new DialogueStart { Node = -1 };
                foreach (Guard g in Reduce(goes[i], goes.Take(i).ToList())) AddConditions(s.Conditions, g.Test, g.No);
                n.Routes.Add(s);
                routesTo.Add(new KeyValuePair<DialogueStart, string>(s, goes[i].E.Name));
            }
            for (int i = 0; i < says.Count; i++) Say(n, says[i], Reduce(says[i], goes.Concat(says.Take(i)).ToList()), says.Count == 1);
            foreach (Atom a in offers)
            {
                DialogueReply r = Offer(a.E);
                foreach (Guard g in Reduce(a, goes)) AddConditions(r.Conditions, g.Test, g.No);
                n.Replies.Add(r);
            }
            if (n.Replies.Count > 19) throw new Tangled("offers too many replies");
        }

        private void Say(DialogueNode n, Atom a, List<Guard> guards, bool only)
        {
            ScriptExpr line = a.E.Args[1];
            if (effects.Changes(line))
            {
                // random(a, b): one of several lines.
                if (only && guards.Count == 0 && Several(a.E.Args[0], line, out int from, out int to))
                {
                    for (int i = from; i <= to; i++) n.Lines.Add(new DialogueLine { Text = Line(i), Msg = i });
                    n.AnyLine = true;
                    return;
                }
                if (!OnlyDice(line)) throw new Tangled("works out its line with a roll");
            }
            string words = Words(a.E.Args[0], line, out int number);
            if (guards.Count == 0) { n.NpcText = words; n.Msg = number; return; }
            var part = new DialogueLine { Text = words, Msg = number };
            foreach (Guard g in guards) AddConditions(part.Conditions, g.Test, g.No);
            n.Lines.Add(part);
        }

        /// <summary>random(a, b): one of several lines of the script's own list.</summary>
        private bool Several(ScriptExpr list, ScriptExpr line, out int from, out int to)
        {
            from = to = 0;
            return line.Is("random", 2) && list.IsNumber(out int l) && l == own && line.Args[0].IsNumber(out from) && line.Args[1].IsNumber(out to) && to > from && to - from <= 30;
        }

        /// <summary>True when nothing but "random" makes the value change each time.</summary>
        private bool OnlyDice(ScriptExpr e) { return !(e.Kind == ExprKind.Procedure && e.Number >= 0 || e.Kind == ExprKind.Command && e.Name != "random" && effects.Changes(new ScriptExpr { Kind = e.Kind, Name = e.Name })) && e.Args.All(OnlyDice); }

        private DialogueReply Offer(ScriptExpr e)
        {
            int at = e.Is("giq_option") ? 1 : 0, iq = 0;
            string worked = at == 1 && !e.Args[0].IsNumber(out iq) ? Bare(text.Expr(e.Args[0])) : "";
            if (worked.Length > 0 && effects.Changes(e.Args[0])) throw new Tangled("works out the Intelligence of a reply");
            if (!e.Args[at + 3].IsNumber(out int mood) || mood < 49 || mood > 51) throw new Tangled("has a reply with an unusual reaction");
            if (e.Args[at + 2].Kind != ExprKind.Procedure) throw new Tangled("works out where a reply goes");
            if (!OnlyDice(e.Args[at + 1])) throw new Tangled("works out a reply with a roll");
            var r = new DialogueReply { MinIq = iq, IqScript = worked, Reaction = mood == 49 ? Reaction.Good : mood == 51 ? Reaction.Bad : Reaction.Neutral };
            if (Several(e.Args[at], e.Args[at + 1], out int from, out int to))
            {
                r.Text = Line(r.Msg = from);
                for (int i = from + 1; i <= to; i++) r.Others.Add(new DialogueLine { Text = Line(i), Msg = i });
            }
            else r.Text = Words(e.Args[at], e.Args[at + 1], out r.Msg);
            leadsTo[r] = e.Args[at + 2].Name;
            return r;
        }

        /// <summary>The node as the game has it, with its words and arrows to look at.</summary>
        private void KeepWhole(DialogueNode n, ScriptProcedure p)
        {
            Func<ScriptExpr, ScriptExpr, int, int> plain = (list, line, number) => list.IsNumber(out int l) && l == own && line.IsNumber(out _) ? number : 0;
            var sb = new StringBuilder();
            inside = true;
            text.Procedure(sb, p);
            inside = false;
            n.Code = sb.ToString().Replace("\r\n", "\n").Trim();
            foreach (ScriptStep s in AllSteps(p.Steps).Where(IsSpeech))
            {
                ScriptExpr e = s.Value;
                if (e.Is("gsay_reply") || e.Is("gsay_message"))
                {
                    string words = Words(e.Args[0], e.Args[1], out int number);
                    number = plain(e.Args[0], e.Args[1], number);
                    if (n.NpcText.Length == 0) { n.NpcText = words; n.Msg = number; } else n.Lines.Add(new DialogueLine { Text = words, Msg = number });
                    continue;
                }
                int at = e.Is("giq_option") ? 1 : 0;
                var r = new DialogueReply();
                if (at == 1) e.Args[0].IsNumber(out r.MinIq); else r.MinIq = 0;
                if (e.Args[at + 3].IsNumber(out int mood)) r.Reaction = mood < 50 ? Reaction.Good : mood > 50 ? Reaction.Bad : Reaction.Neutral;
                r.Text = Words(e.Args[at], e.Args[at + 1], out r.Msg);
                r.Msg = plain(e.Args[at], e.Args[at + 1], r.Msg);
                if (e.Args[at + 2].Kind == ExprKind.Procedure && speakers.Contains(e.Args[at + 2].Name)) leadsTo[r] = e.Args[at + 2].Name;
                n.Replies.Add(r);
            }
        }

        private void LinkReplies()
        {
            foreach (var r in routesTo) r.Key.Node = NodeOf(r.Value).Id;
            foreach (DialogueNode n in graph.Nodes)
                foreach (DialogueReply r in n.Replies)
                {
                    if (!leadsTo.TryGetValue(r, out string name)) continue;
                    DialogueNode to = NodeOf(name);
                    if (to != null) { r.Target = to.Id; continue; }
                    ScriptProcedure p = code.Find(name);
                    if (n.Code.Length > 0 || p == null || p.Steps.Count == 0) continue;
                    // The talk ends here, after what this procedure does.
                    List<DialogueAction> does = p.Locals.Count > 0 ? null : Results(p.Steps);
                    r.Actions = does != null && does.All(a => a.Kind != ActionKind.RunScript) ? does : Results(new[] { new ScriptStep { Kind = StepKind.Do, Value = new ScriptExpr { Kind = ExprKind.Procedure, Name = p.Name } } });
                }
        }

        /// <summary>A procedure that only does something and goes on is part of the reply that leads to it.</summary>
        private void Fold()
        {
            for (int round = 0; round < 4; round++)
                foreach (DialogueNode n in graph.Nodes.Where(n => n.IsSilent && n.Later.Count == 0).ToList())
                {
                    List<DialogueReply> from = graph.Nodes.Where(o => o.Code.Length == 0).SelectMany(o => o.Replies).Where(r => r.Target == n.Id && r.Check == CheckKind.None).ToList();
                    if (from.Count == 0 || from.Count > 1 && n.OnEnter.Any(a => a.Kind == ActionKind.RunScript)) continue;
                    var roll = new DialogueReply();
                    if (n.Routes.Any(s => s.Node == n.Id) || !(n.Routes.Count == 1 && n.Routes[0].Conditions.Count == 0) && !IsRoll(n, roll)) continue;
                    foreach (DialogueReply r in from)
                    {
                        r.Actions.AddRange(n.OnEnter.Where(a => roll.Check == CheckKind.None || !Keeps(a, n)).Select(a => a.Copy()));
                        r.Target = roll.Check == CheckKind.None ? n.Routes[0].Node : roll.Target;
                        r.Check = roll.Check; r.CheckRef = roll.CheckRef; r.CheckMod = roll.CheckMod; r.FailTarget = roll.FailTarget;
                    }
                    if (graph.Starts.All(s => s.Node != n.Id) && graph.Nodes.All(o => o.Routes.All(s => s.Node != n.Id) && o.Replies.All(r => r.Target != n.Id && r.FailTarget != n.Id))) graph.Nodes.Remove(n);
                }
        }

        private static bool Keeps(DialogueAction a, DialogueNode n) { return a.HasVariable && a.Text == n.Procedure + "_test1"; }

        /// <summary>"if is_success(roll) then ... else ...": the roll of a reply.</summary>
        private bool IsRoll(DialogueNode n, DialogueReply r)
        {
            ScriptProcedure p = code.Find(n.Procedure);
            ScriptStep last = p.Steps[p.Steps.Count - 1];
            if (n.Routes.Count != 2 || n.Routes[1].Conditions.Count > 0 || last.Kind != StepKind.If || !last.Value.Is("is_success") || n.OnEnter.Count == 0) return false;
            // The dice must be thrown last, on their own.
            if (!Keeps(n.OnEnter[n.OnEnter.Count - 1], n) || last.Then.Count != 1 || last.Else.Count != 1) return false;
            ScriptExpr roll = last.Value.Args[0];
            if (!roll.Is("roll_vs_skill") && !roll.Is("do_check") || !roll.Args[0].Is("dude_obj") || !roll.Args[1].IsNumber(out r.CheckRef) || !roll.Args[2].IsNumber(out r.CheckMod)) return false;
            r.Check = roll.Is("do_check") ? CheckKind.StatRoll : CheckKind.SkillRoll;
            r.Target = n.Routes[0].Node;
            r.FailTarget = n.Routes[1].Node;
            return true;
        }
    }
}
