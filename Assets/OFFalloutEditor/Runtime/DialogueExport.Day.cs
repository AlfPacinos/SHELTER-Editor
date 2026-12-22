using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The part of a critter's script that moves it through its day and lets it guard a place.</summary>
    public static partial class DialogueExport
    {
        private const string Always = "critter_p_proc", Arrives = "map_enter_p_proc";
        private const string IsMate = "(party_member_obj(obj_pid(self_obj)) != 0)";

        private static IEnumerable<string> DayProcedures(SceneryScript s)
        {
            if (!s.Day.On) yield break;
            yield return Always;
            if (s.Day.Parts.Count > 0) yield return Arrives;
        }

        private static void DayVariables(SceneryScript s, StringBuilder sb)
        {
            if (!s.Day.On) return;
            foreach (string v in new[] { "day_now", "day_part", "day_step", "day_to", "day_next", "day_tries", "guard_count", "guard_next" }) sb.Append("variable ").Append(v).Append(";\r\n");
        }

        private static void DayHeads(SceneryScript s, StringBuilder sb)
        {
            foreach (string p in DayProcedures(s)) sb.Append("procedure ").Append(p).Append(";\r\n");
            if (!s.Day.On || s.Day.Parts.Count == 0) return;
            sb.Append("procedure DayPlan;\r\n");
            for (int i = 0; i < s.Day.Parts.Count; i++) sb.Append("procedure DayPart").Append(i).Append(";\r\n");
        }

        private static void DayBodies(DialogueGraph g, StringBuilder sb, DialogueTexts t)
        {
            CritterDay d = g.Uses.Day;
            if (!d.On) return;
            List<DayPart> parts = d.InOrder.ToList();
            void Line(string s) { sb.Append(s).Append("\r\n"); }

            Line("\r\n// The game runs this all the time, but not in a fight\r\nprocedure " + Always + " begin");
            Line("   if (" + IsMate + " == 0) then begin");
            if (d.Guards) Guard(g, d, sb, t);
            if (parts.Count > 0)
            {
                Line("      if ((guard_count == 0) and (game_time >= day_next) and (anim_busy(self_obj) == 0)) then begin\r\n         call DayPlan;");
                Line("         if (day_now != day_part) then begin\r\n            day_part := day_now;\r\n            day_step := 0;\r\n            day_tries := 0;\r\n         end");
                for (int i = 0; i < parts.Count; i++) Line("         if (day_part == " + i + ") then call DayPart" + i + ";");
                Line("      end");
            }
            Line("   end");
            if (Keeps(g.Uses, Always)) Line("   call " + GamePrefix + Always + ";");
            Line("end");
            if (parts.Count == 0) return;

            Line("\r\n// The player arrives: the critter is where it should be at this hour\r\nprocedure " + Arrives + " begin");
            if (Keeps(g.Uses, Arrives)) Line("   call " + GamePrefix + Arrives + ";");
            Line("   if ((" + IsMate + " == 0) and (critter_state(self_obj) != 1)) then begin\r\n      call DayPlan;\r\n      day_part := day_now;");
            for (int i = 0; i < parts.Count; i++)
            {
                Line("      if (day_part == " + i + ") then begin\r\n         move_to(self_obj, " + parts[i].Hexes.FirstOrDefault() + ", " + d.Level + ");");
                if (parts.Any(p => p.Kind == DayKind.Away)) Line("         set_obj_visibility(self_obj, " + (parts[i].Kind == DayKind.Away ? 1 : 0) + ");");
                Line("      end");
            }
            Line("   end\r\nend");

            Line("\r\nprocedure DayPlan begin\r\n   day_now := " + (parts.Count - 1) + ";");
            for (int i = 0; i < parts.Count; i++) Line("   if (game_time_hour >= " + parts[i].Hour * 100 + ") then day_now := " + i + ";");
            Line("end");
            for (int i = 0; i < parts.Count; i++) Part(parts[i], i, parts.Any(p => p.Kind == DayKind.Away), sb);
        }

        private static void Part(DayPart p, int number, bool someAway, StringBuilder sb)
        {
            const string walk = "animate_move_obj_to_tile(self_obj, day_to, 0);", here = "tile_num(self_obj)";
            void Line(string s) { sb.Append("   ").Append(s).Append("\r\n"); }
            sb.Append("\r\n// From ").Append(p.Hour).Append(":00\r\nprocedure DayPart").Append(number).Append(" begin\r\n");
            if (someAway && p.Kind != DayKind.Away) Line("set_obj_visibility(self_obj, 0);");
            Line("day_next := game_time + 30;");
            if (p.Kind == DayKind.Wander)
            {
                Line("day_to := " + p.Hexes.FirstOrDefault() + ";");
                // When it is far away, it comes back first.
                Line("if (tile_distance(" + here + ", day_to) <= " + p.Radius + ") then begin\r\n      day_to := tile_num_in_direction(day_to, random(0, 5), random(1, " + p.Radius + "));");
                Line("   day_next := game_time + random(" + p.Wait * 10 + ", " + (p.Wait * 20 + 10) + ");\r\n   end");
                Line(walk);
                sb.Append("end\r\n");
                return;
            }
            for (int i = 0; i < p.Hexes.Count && (i == 0 || p.Kind == DayKind.Round); i++) Line((p.Kind == DayKind.Round ? "if (day_step == " + i + ") then " : "") + "day_to := " + p.Hexes[i] + ";");
            if (p.Kind == DayKind.Round)
            {
                // Somebody may stand on the hex. After some tries it goes on to the next one.
                Line("day_tries := day_tries + 1;");
                Line("if ((" + here + " == day_to) or (day_tries > 12)) then begin\r\n      day_step := (day_step + 1) % " + p.Hexes.Count + ";\r\n      day_tries := 0;\r\n      day_next := game_time + " + (p.Wait * 10 + 1) + ";");
                Line("end else " + walk);
            }
            else
            {
                Line("if (" + here + " != day_to) then " + walk);
                if (p.Kind == DayKind.Away) Line("else set_obj_visibility(self_obj, 1);");
                else if (p.Facing >= 0) Line("else if (has_trait(1, self_obj, 10) != " + p.Facing + ") then anim(self_obj, 1000, " + p.Facing + ");");
            }
            sb.Append("end\r\n");
        }

        private static void Guard(DialogueGraph g, CritterDay d, StringBuilder sb, DialogueTexts t)
        {
            void Line(string s) { sb.Append("      ").Append(s).Append("\r\n"); }
            string far = d.GuardHex < 0 ? "tile_distance_objs(self_obj, dude_obj)" : "tile_distance(" + d.GuardHex + ", tile_num(dude_obj))";
            string near = "(elevation(self_obj) == elevation(dude_obj)) and (" + far + " <= " + d.GuardRadius + ")";
            string pass = d.MayPass.Count == 0 ? "" : " and ((" + All(d.MayPass) + ") == 0)";
            Line("if (" + near + " and (obj_can_see_obj(self_obj, dude_obj) != 0)" + pass + ") then begin");
            Line("   if (game_time >= guard_next) then begin\r\n            guard_next := game_time + " + d.GuardWait * 10 + ";\r\n            guard_count := guard_count + 1;");
            Line("      if (guard_count > " + d.Warnings + ") then begin");
            if (d.FightSays.Trim().Length > 0) Line("         float_msg(self_obj, " + Shown(t, g.Find(CritterDay.FightNode)) + ", 2);");
            Line("         attack_complex(dude_obj, 0, 1, 0, 0, 30000, 0, 0);\r\n            end else begin\r\n               float_msg(self_obj, " + (d.WarnSays.Trim().Length > 0 ? Shown(t, g.Find(CritterDay.WarnNode)) : "\"\"") + ", 0);\r\n            end\r\n         end");
            // A little further than the edge, so that it does not start again with every step.
            Line("end else if ((" + near.Replace("<= " + d.GuardRadius, "<= " + (d.GuardRadius + 2)) + ") == 0) then guard_count := 0;");
        }
    }
}
