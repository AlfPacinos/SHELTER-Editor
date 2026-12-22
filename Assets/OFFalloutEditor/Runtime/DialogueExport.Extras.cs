using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>Script parts for Go back and for an NPC that stops talking. Written only when the dialogue uses them.</summary>
    public static partial class DialogueExport
    {
        private static void ExtraVariables(DialogueGraph g, StringBuilder sb)
        {
            foreach (string v in DialogueAction.VariablesOf(g))
                if (!Regex.IsMatch(g.Rest, @"^\s*(import |export )?variable " + Regex.Escape(v) + @"\b", RegexOptions.Multiline | RegexOptions.IgnoreCase)) sb.Append("variable ").Append(v).Append(";\r\n");
            if (g.UsesQuiet) sb.Append("variable quiet_now;\r\n");
            if (g.UsesFollower) sb.Append("variable follow_to;\r\n");
            if (!g.UsesGoBack) return;
            sb.Append("variable going_back;\r\nvariable back_to;\r\n");
            for (int i = 1; i <= DialogueSim.BackSteps; i++) sb.Append("variable back_").Append(i).Append(";\r\n");
        }

        private static void ExtraProcedures(DialogueGraph g, StringBuilder sb)
        {
            foreach (var p in DialogueScript.All(g)) sb.Append("procedure ").Append(DialogueScript.ProcedureName(g, p.Value)).Append(";\r\n");
            if (g.UsesQuiet) sb.Append("procedure " + Own(g, "FloatQuiet") + ";\r\n");
            if (g.QuietWhenAttacked && !g.IsFromGame) sb.Append("procedure damage_p_proc;\r\n");
            if (g.QuietWhenRobbed && !g.IsFromGame) sb.Append("procedure pickup_p_proc;\r\n");
            FollowerProcedures(g, sb);
            if (g.UsesShop) sb.Append("procedure " + Own(g, FillShop) + ";\r\n");
            if (g.UsesGoBack) sb.Append("procedure " + Own(g, "RememberNode") + ";\r\nprocedure " + Own(g, "GoBack") + ";\r\n");
        }

        /// <summary>The start of talk_p_proc. True when it opened an "if": the NPC only floats its line once it has stopped talking.</summary>
        private static bool StartQuiet(DialogueGraph g, StringBuilder sb)
        {
            if (g.UsesGoBack) for (int i = 1; i <= DialogueSim.BackSteps; i++) sb.Append("   back_").Append(i).Append(" := 0;\r\n");
            if (!g.UsesQuiet) return false;
            sb.Append("   quiet_now := 0;\r\n");
            if (g.QuietConditions.Count > 0) sb.Append("   if (").Append(All(g.QuietConditions)).Append(") then set_local_var(").Append(g.QuietVar).Append(", 1);\r\n");
            sb.Append("   if (local_var(").Append(g.QuietVar).Append(") != 0) then begin\r\n      call " + Own(g, "FloatQuiet") + ";\r\n");
            return true;
        }

        /// <summary>Follows a reply: remembers this node, goes on to the next one, or back.</summary>
        private static string Go(DialogueGraph g, DialogueNode from, int target, string pad)
        {
            if (target == DialogueReply.GoBack) return pad + "call " + Own(g, "GoBack") + ";\r\n";
            string remember = g.UsesGoBack && target >= 0 && target != from.Id ? pad + "back_to := " + from.Id + ";\r\n" + pad + "call " + Own(g, "RememberNode") + ";\r\n" : "";
            return remember + pad + "call " + Proc(g, target) + ";\r\n";
        }

        private static void ExtraBodies(DialogueGraph g, StringBuilder sb, DialogueTexts t)
        {
            DialogueScript.WriteBodies(g, sb);
            ShopBody(g, sb);
            if (g.UsesQuiet)
            {
                sb.Append("\r\n// The NPC does not talk to the player any more\r\nprocedure " + Own(g, "FloatQuiet") + " begin\r\n");
                if (!string.IsNullOrWhiteSpace(g.QuietText)) sb.Append("   float_msg(self_obj, message_str(NAME, ").Append(t.Quiet).Append("), 0);\r\n");
                sb.Append("end\r\n");
            }
            if (g.QuietWhenAttacked) Outside(g, sb, "damage_p_proc", "The player hits the NPC");
            // The game runs this one when the player is caught stealing, and also when the body is searched.
            if (g.QuietWhenRobbed) Outside(g, sb, "pickup_p_proc", "The player is caught stealing");
            FollowerBodies(g, sb);
            if (!g.UsesGoBack) return;
            int steps = DialogueSim.BackSteps;
            sb.Append("\r\n// Keeps the last nodes, for Go back\r\nprocedure " + Own(g, "RememberNode") + " begin\r\n");
            for (int i = steps; i > 1; i--) sb.Append("   back_").Append(i).Append(" := back_").Append(i - 1).Append(";\r\n");
            sb.Append("   back_1 := back_to;\r\nend\r\n\r\nprocedure " + Own(g, "GoBack") + " begin\r\n   back_to := back_1;\r\n");
            for (int i = 1; i < steps; i++) sb.Append("   back_").Append(i).Append(" := back_").Append(i + 1).Append(";\r\n");
            sb.Append("   back_").Append(steps).Append(" := 0;\r\n   going_back := 1;\r\n");
            foreach (DialogueNode n in g.Nodes) sb.Append("   if (back_to == ").Append(n.Id).Append(") then call ").Append(Proc(g, n.Id)).Append(";\r\n");
            sb.Append("   going_back := 0;\r\nend\r\n");
        }

        private static void Outside(DialogueGraph g, StringBuilder sb, string procedure, string what)
        {
            sb.Append("\r\n// ").Append(what).Append("\r\nprocedure ").Append(procedure).Append(" begin\r\n");
            sb.Append("   if ((source_obj == dude_obj) and (local_var(").Append(g.QuietVar).Append(") == 0) and ((critter_state(self_obj) bwand 1) == 0)) then begin\r\n");
            sb.Append("      set_local_var(").Append(g.QuietVar).Append(", 1);\r\n      call " + Own(g, "FloatQuiet") + ";\r\n   end\r\n").Append(WasGame(g, procedure)).Append("end\r\n");
        }
    }
}
