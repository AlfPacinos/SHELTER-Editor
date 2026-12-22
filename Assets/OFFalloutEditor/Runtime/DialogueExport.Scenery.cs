using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The script of an object that items are used on.</summary>
    public static partial class DialogueExport
    {
        private static string WriteScenery(DialogueGraph g)
        {
            var sb = new StringBuilder();
            var t = new DialogueTexts(g);
            SceneryScript s = g.Uses;
            List<SceneryRule> items = s.Rules.Where(r => r.ByItem).ToList(), hands = s.Rules.Where(r => r.ByHand).ToList(), skills = s.Rules.Where(r => r.BySkill).ToList();
            bool looks = s.Look.Trim().Length > 0;
            sb.Append("/*\r\n   ").Append(s.Name).Append(" - using items on ").Append(DialogueTexts.Clean(s.Title).Replace("*/", "")).Append("\r\n   Written by S.H.E.L.T.E.R.. Messages are in ").Append(s.Name.ToUpperInvariant()).Append(".MSG.\r\n*/\r\n\r\n");
            sb.Append("#define NAME (").Append(g.ScriptIndex + 1).Append(")   // line in scripts.lst\r\n\r\nvariable item_obj;\r\nvariable item_count;\r\nvariable used_item;\r\nvariable used_pid;\r\n");
            DayVariables(s, sb);
            ExtraVariables(g, sb);
            sb.Append("\r\nprocedure start;\r\n");
            DayHeads(s, sb);
            if (items.Count > 0) sb.Append("procedure use_obj_on_p_proc;\r\n");
            if (hands.Count > 0) sb.Append("procedure use_p_proc;\r\n");
            if (skills.Count > 0) sb.Append("procedure use_skill_on_p_proc;\r\n");
            if (looks) sb.Append("procedure description_p_proc;\r\n");
            foreach (string p in SceneryProcedures(s).Where(p => Keeps(s, p))) sb.Append("procedure " + GamePrefix).Append(p).Append(";\r\n");
            foreach (SceneryRule r in s.Rules) sb.Append("procedure Rule").Append(r.Id).Append(";\r\n");
            ExtraProcedures(g, sb);
            sb.Append("\r\nprocedure start begin\r\nend\r\n");
            if (items.Count > 0)
            {
                sb.Append("\r\n// An item is used on it. Without script_overrides the game says that nothing happens.\r\nprocedure use_obj_on_p_proc begin\r\n   used_item := obj_being_used_with;\r\n   used_pid := obj_pid(used_item);\r\n");
                Choose(g, sb, items, "use_obj_on_p_proc");
            }
            if (hands.Count > 0) { sb.Append("\r\n// It is used with bare hands\r\nprocedure use_p_proc begin\r\n"); Choose(g, sb, hands, "use_p_proc"); }
            if (skills.Count > 0) { sb.Append("\r\n// A skill is used on it, or a tool of that skill\r\nprocedure use_skill_on_p_proc begin\r\n"); Choose(g, sb, skills, "use_skill_on_p_proc"); }
            // The linker puts the old script's own code here.
            foreach (string p in SceneryProcedures(s).Where(p => Keeps(s, p))) sb.Append("\r\nprocedure " + GamePrefix).Append(p).Append(" begin\r\nend\r\n");
            if (looks) sb.Append("\r\nprocedure description_p_proc begin\r\n   script_overrides;\r\n   display_msg(message_str(NAME, ").Append(RefuseMsg).Append("));\r\nend\r\n");
            foreach (SceneryRule r in s.Rules) WriteRule(g, sb, t, r);
            DayBodies(g, sb, t);
            ExtraBodies(g, sb, t);
            return sb.ToString();
        }

        /// <summary>The procedures of the game that the rules need.</summary>
        private static IEnumerable<string> SceneryProcedures(SceneryScript s)
        {
            if (s.Rules.Any(r => r.ByItem)) yield return "use_obj_on_p_proc";
            if (s.Rules.Any(r => r.ByHand)) yield return "use_p_proc";
            if (s.Rules.Any(r => r.BySkill)) yield return "use_skill_on_p_proc";
            foreach (string p in DayProcedures(s)) yield return p;
        }

        private static bool Had(SceneryScript s, string procedure) { return s.Base?.Find(procedure) != null && s.Base.Find(procedure).HasBody; }

        private static bool Keeps(SceneryScript s, string procedure) { return Had(s, procedure) && !(procedure == Always && s.Day.DropOld); }

        /// <summary>The object's old script with the uses in front of what it did.</summary>
        private static byte[] JoinScenery(DialogueGraph g, byte[] made)
        {
            SceneryScript s = g.Uses;
            ScriptCode all = ScriptCode.Read(made);
            CheckVariables(g, all);
            var link = new ScriptLink(s.Base, all);
            foreach (string p in SceneryProcedures(s))
            {
                if (!Had(s, p)) { link.Add(p); continue; }
                if (Keeps(s, p)) link.KeepAs(p, GamePrefix + p);
                link.Replace(p, p);
            }
            const string look = "description_p_proc";
            if (s.Look.Trim().Length > 0) { if (Keeps(s, look)) link.Replace(look, look); else link.Add(look); }
            byte[] result = link.Write();
            link.Check(result);
            return result;
        }

        /// <summary>The first rule that passes is the one that happens. The numbers of rules that worked are flags in one local variable.</summary>
        private static void Choose(DialogueGraph g, StringBuilder sb, List<SceneryRule> rules, string procedure)
        {
            string done = "local_var(" + g.DoneVar + ")", start = "   if (";
            foreach (SceneryRule r in rules)
            {
                var tests = new List<string> { "(source_obj == dude_obj)" };
                if (r.BySkill) tests.Add("(action_being_used == " + r.Skill + ")");
                if (r.ByItem) tests.Add("(used_pid == " + r.Pid + ")");
                if (r.Once) tests.Add("((" + done + " bwand " + Flag(r.Id) + ") == 0)");
                if (r.After != 0) tests.Add("((" + done + " bwand " + Flag(r.After) + ") != 0)");
                if (r.When.Count > 0) tests.Add(All(r.When));
                sb.Append(start).Append(string.Join(" and ", tests)).Append(") then begin\r\n      script_overrides;\r\n      call Rule").Append(r.Id).Append(";\r\n");
                start = "   end else if (";
            }
            if (Keeps(g.Uses, procedure)) sb.Append("   end else begin\r\n      call " + GamePrefix).Append(procedure).Append(";\r\n");
            sb.Append("   end\r\nend\r\n");
        }

        private static int Flag(int id) { return 1 << (id - 1); }

        private static void WriteRule(DialogueGraph g, StringBuilder sb, DialogueTexts t, SceneryRule r)
        {
            DialogueNode n = g.Find(r.Id);
            string pad = r.Check == CheckKind.None ? "   " : "      ";
            void Line(string s) { sb.Append(pad).Append(s).Append("\r\n"); }
            sb.Append("\r\nprocedure Rule").Append(r.Id).Append(" begin\r\n");
            if (r.Check != CheckKind.None)
                sb.Append("   if (is_success(").Append(r.Check == CheckKind.SkillRoll ? "roll_vs_skill" : "do_check").Append("(dude_obj, " + r.CheckRef + ", " + Num(r.CheckMod) + "))) then begin\r\n");
            Line("set_local_var(" + g.DoneVar + ", (local_var(" + g.DoneVar + ") bwor " + Flag(r.Id) + "));");
            if (r.ByItem && r.UsedUp) { Line("rm_obj_from_inven(dude_obj, used_item);"); Line("destroy_object(used_item);"); }
            if (r.Says.Trim().Length > 0) Line("display_msg(" + Shown(t, n) + ");");
            foreach (DialogueAction a in r.Results) Action(g, sb, t, pad, a);
            switch (r.Change)
            {
                case ObjectChange.Picture: Line("anim(self_obj, 1010, " + r.Frame + ");"); break;
                case ObjectChange.Locks: Line("obj_close(self_obj);"); Line("obj_lock(self_obj);"); break;
                case ObjectChange.Unlocks: Line("obj_unlock(self_obj);"); break;
                case ObjectChange.Opens: Line("obj_open(self_obj);"); break;
                case ObjectChange.UnlocksAndOpens: Line("obj_unlock(self_obj);"); Line("obj_open(self_obj);"); break;
            }
            if (r.Goes == PlayerGoes.Hex) Line("move_to(dude_obj, " + r.Hex + ", " + r.Level + ");");
            // The other map opens once the script is done, at its start.
            if (r.Goes == PlayerGoes.Map) Line("load_map(" + r.Map + ", 0);");
            // This one ends the script, so it comes last.
            if (r.Change == ObjectChange.Vanishes) Line("destroy_object(self_obj);");
            if (r.Check != CheckKind.None)
            {
                sb.Append("   end else begin\r\n");
                if (r.FailSays.Trim().Length > 0) Line("display_msg(" + Shown(t, n.Lines[0]) + ");");
                sb.Append("   end\r\n");
            }
            sb.Append("end\r\n");
        }

        private static string Shown(DialogueTexts t, object part) { string w = t.Of(part); return int.TryParse(w, out _) ? "message_str(NAME, " + w + ")" : w; }
    }
}
