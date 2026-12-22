using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The script of a follower. Joining the party alone does not make an NPC walk along: in this game each companion's own script
    /// does that, and also remembers its old team and whether it was told to wait.
    /// </summary>
    public static partial class DialogueExport
    {
        private const string InParty = "(party_member_obj(obj_pid(self_obj)) == self_obj)";
        private static readonly string[] FollowerParts = { "BecomeFollower", "FollowerLeaves", "FollowPlayer" };

        private static string Following(DialogueGraph g) { return "((local_var(" + g.FollowVar + ") > 0) and " + InParty + ")"; }

        private static void FollowerProcedures(DialogueGraph g, StringBuilder sb)
        {
            if (!g.UsesFollower) return;
            if (!g.IsFromGame) sb.Append("procedure critter_p_proc;\r\n");
            foreach (string p in FollowerParts) sb.Append("procedure ").Append(Own(g, p)).Append(";\r\n");
        }

        /// <summary>The talk of a follower opens at a node of its own. True when it opened an "if".</summary>
        private static bool StartFollower(DialogueGraph g, StringBuilder sb, bool open)
        {
            if (!g.UsesFollower) return open;
            foreach (bool waits in new[] { false, true })
            {
                DialogueNode n = g.Find(waits ? g.WaitNode : g.FollowNode);
                if (n == null) continue;
                sb.Append(open ? "   end else if (" : "   if (").Append(waits ? "(local_var(" + g.FollowVar + ") < 0)" : Following(g)).Append(") then begin\r\n");
                sb.Append("      start_gdialog(NAME, self_obj, 4, " + g.Head + ", " + (g.Head < 0 ? -1 : g.Background) + ");\r\n      gSay_Start;\r\n         call ").Append(Proc(g, n.Id)).Append(";\r\n      gSay_End;\r\n      end_dialogue;\r\n");
                open = true;
            }
            return open;
        }

        private static void FollowerEffect(DialogueGraph g, StringBuilder sb, string pad, DialogueAction a)
        {
            string way = "local_var(" + g.FollowVar + ")", set = "set_local_var(" + g.FollowVar + ", ";
            switch (a.Kind)
            {
                case ActionKind.BecomeFollower:
                    // One that waited keeps the distance it had.
                    sb.Append(pad).Append("if (" + way + " < 0) then " + set + "(0 - " + way + "));\r\n");
                    sb.Append(pad).Append("else " + set + DistanceOf(a) + ");\r\n");
                    sb.Append(pad).Append("call " + Own(g, FollowerParts[0]) + ";\r\n"); break;
                case ActionKind.FollowerWaits:
                    sb.Append(pad).Append("if " + Following(g) + " then begin\r\n");
                    sb.Append(pad).Append("   " + set + "(0 - " + way + "));\r\n" + pad + "   party_remove(self_obj);\r\n" + pad + "end\r\n"); break;
                case ActionKind.FollowDistance: sb.Append(pad).Append("if (" + way + " > 0) then " + set + DistanceOf(a) + ");\r\n"); break;
                default: sb.Append(pad).Append("call " + Own(g, FollowerParts[1]) + ";\r\n"); break;
            }
        }

        private static int DistanceOf(DialogueAction a) { return a.Value < 2 ? DialogueGraph.Middle : a.Value; }

        private static void FollowerBodies(DialogueGraph g, StringBuilder sb)
        {
            if (!g.UsesFollower) return;
            string way = "local_var(" + g.FollowVar + ")", team = "local_var(" + g.TeamVar + ")", leaves = Own(g, FollowerParts[1]), walks = Own(g, FollowerParts[2]);
            sb.Append("\r\n// The NPC joins the player's party and team\r\nprocedure " + Own(g, FollowerParts[0]) + " begin\r\n");
            sb.Append("   if (" + team + " == 0) then set_local_var(" + g.TeamVar + ", (has_trait(1, self_obj, 6) + 1));\r\n");
            sb.Append("   critter_add_trait(self_obj, 1, 6, 0);\r\n   party_add(self_obj);\r\n");
            sb.Append("   // The game takes only one member of each kind of critter\r\n   if (not " + InParty + ") then call " + leaves + ";\r\nend\r\n");

            sb.Append("\r\n// The NPC leaves the player and gets its old team back\r\nprocedure " + leaves + " begin\r\n");
            sb.Append("   if " + InParty + " then party_remove(self_obj);\r\n");
            sb.Append("   if (" + team + " > 0) then critter_add_trait(self_obj, 1, 6, (" + team + " - 1));\r\n");
            sb.Append("   set_local_var(" + g.TeamVar + ", 0);\r\n   set_local_var(" + g.FollowVar + ", 0);\r\nend\r\n");

            string far = "tile_distance_objs(self_obj, dude_obj)";
            sb.Append("\r\n// The NPC walks after the player, and runs when it is far behind\r\nprocedure " + walks + " begin\r\n");
            sb.Append("   if (" + far + " > ((3 * " + way + ") / 2)) then begin\r\n      if (anim_busy(self_obj) == 0) then begin\r\n");
            sb.Append("         follow_to := tile_num_in_direction(tile_num(dude_obj), rotation_to_tile(tile_num(dude_obj), tile_num(self_obj)), " + way + ");\r\n");
            sb.Append("         follow_to := tile_num_in_direction(follow_to, random(0, 5), random(0, 2));\r\n");
            sb.Append("         if (" + far + " > (3 * " + way + ")) then animate_move_obj_to_tile(self_obj, follow_to, 1);\r\n         else animate_move_obj_to_tile(self_obj, follow_to, 0);\r\n");
            sb.Append("      end else if (" + far + " < tile_distance(tile_num(self_obj), follow_to)) then reg_anim_func(2, self_obj);\r\n   end\r\nend\r\n");

            sb.Append("\r\n// Runs all the time\r\nprocedure critter_p_proc begin\r\n   if " + Following(g) + " then begin\r\n");
            if (g.UsesQuiet) sb.Append("      if (local_var(" + g.QuietVar + ") != 0) then call " + leaves + ";\r\n      else call " + walks + ";\r\n");
            else sb.Append("      call " + walks + ";\r\n");
            string game = WasGame(g, "critter_p_proc");
            sb.Append(game.Length > 0 ? "   end else begin\r\n   " + game + "   end\r\nend\r\n" : "   end\r\nend\r\n");
        }
    }
}
