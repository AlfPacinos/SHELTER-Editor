using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>Writes the script source: the start of the talk, and one procedure for each node and reply.</summary>
    public static partial class DialogueExport
    {
        // The game starts these itself. In a script of the game the export puts its own in front, and calls the old one from there.
        private static readonly string[] Wrapped = { "talk_p_proc", "damage_p_proc", "pickup_p_proc", "critter_p_proc" };
        private const string GamePrefix = "game_";

        internal static bool HasProcedure(DialogueGraph g, string name) { return Regex.IsMatch(g.Rest, @"^(critical )?procedure " + name + @" begin", RegexOptions.Multiline | RegexOptions.IgnoreCase); }
        private static bool Wraps(DialogueGraph g, string name) { return g.IsFromGame && (name == "talk_p_proc" ? HasProcedure(g, name) : name == "damage_p_proc" ? g.QuietWhenAttacked : name == "pickup_p_proc" ? g.QuietWhenRobbed : g.UsesFollower); }
        private static string WasGame(DialogueGraph g, string name) { return g.IsFromGame && HasProcedure(g, name) ? "   call " + Own(g, GamePrefix + name) + ";\r\n" : ""; }

        public static string WriteSsl(DialogueGraph g)
        {
            if (g.Uses != null) return WriteScenery(g);
            var sb = new StringBuilder();
            var t = new DialogueTexts(g);
            sb.Append("/*\r\n   ").Append(g.ScriptName).Append(" - dialogue for ").Append(g.NpcName).Append("\r\n   Written by S.H.E.L.T.E.R.. Messages are in ").Append(g.ScriptName.ToUpperInvariant()).Append(".MSG.\r\n*/\r\n\r\n");
            // The game numbers scripts.lst lines from 1 (as scripts.h does); ScriptIndex counts from 0.
            sb.Append("#define NAME (").Append(g.ScriptIndex + 1).Append(")   // line in scripts.lst\r\n");
            if (g.IsFromGame) sb.Append("#define " + DialogueImport.HeadName + " (").Append(g.Head).Append(")\r\n#define " + DialogueImport.BackName + " (").Append(g.Background).Append(")\r\n");
            sb.Append("\r\nvariable item_obj;\r\nvariable item_count;\r\nvariable fight_after;\r\n");
            if (g.Nodes.Any(n => n.AnyLine && !InARow(g, t, n) || n.Replies.Any(r => r.Others.Count > 0 && !InARow(t, r)))) sb.Append("variable line_pick;\r\n");
            ExtraVariables(g, sb);
            sb.Append(g.IsFromGame ? "\r\n" : "\r\nprocedure start;\r\n");
            if (!g.IsFromGame || HasProcedure(g, "talk_p_proc")) sb.Append("procedure talk_p_proc;\r\n");
            sb.Append("procedure ").Append(EndName(g)).Append(";\r\n");
            ExtraProcedures(g, sb);
            List<string> gone = g.NodeProcedures.Where(p => g.Nodes.All(n => !Same(n.Procedure, p))).ToList();
            foreach (string p in gone) sb.Append("procedure ").Append(p).Append(";\r\n");
            foreach (DialogueNode n in g.Nodes)
            {
                sb.Append("procedure ").Append(Proc(g, n.Id)).Append(";\r\n");
                for (int i = 0; i < n.Replies.Count; i++) if (NeedsProcedure(g, n, n.Replies[i])) sb.Append("procedure ").Append(ReplyProc(g, n, i)).Append(";\r\n");
            }
            if (g.IsFromGame) WriteGame(g, sb); else WriteStart(g, sb);
            sb.Append("\r\nprocedure ").Append(EndName(g)).Append(" begin\r\nend\r\n");
            ExtraBodies(g, sb, t);
            foreach (string p in gone) sb.Append("\r\n// Deleted node\r\nprocedure ").Append(p).Append(" begin\r\nend\r\n");
            foreach (DialogueNode n in g.Nodes) WriteNode(g, sb, t, n);
            return sb.ToString();
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        private static void WriteStart(DialogueGraph g, StringBuilder sb)
        {
            sb.Append("\r\nprocedure start begin\r\nend\r\n\r\nprocedure talk_p_proc begin\r\n   fight_after := 0;\r\n");
            CallShop(g, sb);
            string keyword = StartFollower(g, sb, StartQuiet(g, sb)) ? "   end else if " : "   if ";
            bool branch = keyword.StartsWith("   end");
            foreach (DialogueStart s in g.Starts)
            {
                string test = s.Conditions.Count == 0 ? "(1)" : All(s.Conditions);
                sb.Append(keyword).Append("(").Append(test).Append(") then begin\r\n");
                sb.Append("      start_gdialog(NAME, self_obj, 4, " + g.Head + ", " + (g.Head < 0 ? -1 : g.Background) + ");\r\n      gSay_Start;\r\n         call ").Append(Proc(g, s.Node)).Append(";\r\n      gSay_End;\r\n      end_dialogue;\r\n");
                keyword = "   end else if ";
            }
            sb.Append(g.Starts.Count == 0 && !branch ? "   begin\r\n" : "   end else begin\r\n");
            sb.Append("      float_msg(self_obj, message_str(NAME, ").Append(RefuseMsg).Append("), 0);\r\n   end\r\n");
            EndStart(g, sb);
        }

        private static void EndStart(DialogueGraph g, StringBuilder sb)
        {
            sb.Append("   if (fight_after) then attack_complex(dude_obj, 0, 1, 0, 0, 30000, 0, 0);\r\n");
            if (g.UsesQuiet) sb.Append("   if (quiet_now) then call " + Own(g, "FloatQuiet") + ";\r\n");
            sb.Append("end\r\n");
        }

        /// <summary>The rest of the game's script, with the export's own start of the talk in front of the old one.</summary>
        private static void WriteGame(DialogueGraph g, StringBuilder sb)
        {
            string rest = g.Rest;
            foreach (string p in Wrapped) if (Wraps(g, p)) rest = Regex.Replace(rest, @"\b" + p + @"\b", Own(g, GamePrefix + p), RegexOptions.IgnoreCase);
            foreach (string p in Wrapped.Skip(1)) if (Wraps(g, p)) sb.Append("procedure ").Append(p).Append(";\r\n");
            sb.Append("\r\n// ---- The rest of the script, as the game has it ----\r\n").Append(rest.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            if (!Wraps(g, "talk_p_proc")) return;
            sb.Append("\r\n// ---- The dialogue ----\r\nprocedure talk_p_proc begin\r\n   fight_after := 0;\r\n");
            CallShop(g, sb);
            if (StartFollower(g, sb, StartQuiet(g, sb))) sb.Append("   end else begin\r\n      call " + Own(g, GamePrefix + "talk_p_proc") + ";\r\n   end\r\n");
            else sb.Append("   call " + Own(g, GamePrefix + "talk_p_proc") + ";\r\n");
            EndStart(g, sb);
        }

        private static string ReplyProc(DialogueGraph g, DialogueNode n, int i) { return Own(g, Proc(g, n.Id) + "_" + i); }

        /// <summary>A reply that only goes on needs no procedure of its own.</summary>
        private static bool NeedsProcedure(DialogueGraph g, DialogueNode n, DialogueReply r)
        {
            if (n.Code.Length > 0) return false;
            return !g.IsFromGame || r.Actions.Count > 0 || r.Check != CheckKind.None || r.Target == DialogueReply.GoBack || r.Target >= 0 && g.UsesGoBack;
        }

        private static void WriteNode(DialogueGraph g, StringBuilder sb, DialogueTexts t, DialogueNode n)
        {
            sb.Append("\r\n// ").Append(DialogueTexts.Clean(n.Title)).Append("\r\n");
            if (n.Code.Length > 0) { sb.Append(n.Code.Replace("\n", "\r\n")).Append("\r\n"); return; }
            sb.Append("procedure ").Append(Proc(g, n.Id)).Append(" begin\r\n");
            Once(g, sb, t, n.OnEnter);
            int open = 0;
            bool goesOn = true;
            foreach (DialogueStart s in n.Routes)
            {
                string go = s.Node < 0 ? "" : "call " + Proc(g, s.Node) + ";";
                if (s.Conditions.Count == 0) { sb.Append("   ").Append(go).Append("\r\n"); goesOn = false; break; }
                sb.Append("   if (").Append(All(s.Conditions)).Append(") then begin\r\n      ").Append(go).Append("\r\n   end else begin\r\n");
                open++;
            }
            if (goesOn) WriteTalk(g, sb, t, n);
            for (int i = 0; i < open; i++) sb.Append("   end\r\n");
            sb.Append("end\r\n");
            for (int i = 0; i < n.Replies.Count; i++) if (NeedsProcedure(g, n, n.Replies[i])) WriteReply(g, sb, t, n, i);
        }

        /// <summary>What happens in a node does not happen again when the player comes back to it.</summary>
        private static void Once(DialogueGraph g, StringBuilder sb, DialogueTexts t, List<DialogueAction> actions)
        {
            bool once = g.UsesGoBack && actions.Count > 0;
            if (once) sb.Append("   if (going_back == 0) then begin\r\n");
            foreach (DialogueAction a in actions) Action(g, sb, t, once ? "      " : "   ", a);
            if (once) sb.Append("   end\r\n");
        }

        /// <summary>The numbers of the lines follow each other, so the game can pick one itself.</summary>
        private static bool InARow(DialogueGraph g, DialogueTexts t, DialogueNode n)
        {
            for (int i = 0; i < n.Lines.Count; i++) if (!int.TryParse(t.Of(n.Lines[i]), out int m) || m != int.Parse(t.Of(n.Lines[0])) + i) return false;
            return n.Lines.Count > 1;
        }

        private static void WriteTalk(DialogueGraph g, StringBuilder sb, DialogueTexts t, DialogueNode n)
        {
            // A node of the game that only decides or does something.
            if (g.IsFromGame && n.Replies.Count == 0 && n.Lines.Count == 0 && n.Msg == 0 && string.IsNullOrEmpty(n.NpcText)) { Once(g, sb, t, n.Later); return; }
            Func<object, string> say = o => n.Replies.Count == 0 && !n.LineOnly ? "gSay_Message(NAME, " + t.Of(o) + ", 50);\r\n" : "gSay_Reply(NAME, " + t.Of(o) + ");\r\n";
            bool plain = !string.IsNullOrEmpty(n.NpcText) || n.Msg > 0 || n.Lines.Count == 0 && !g.IsFromGame;
            if (n.AnyLine && InARow(g, t, n)) sb.Append(n.Replies.Count == 0 && !n.LineOnly ? "   gSay_Message(NAME, random(" : "   gSay_Reply(NAME, random(").Append(t.Of(n.Lines[0])).Append(", ").Append(t.Of(n.Lines[n.Lines.Count - 1])).Append(n.Replies.Count == 0 && !n.LineOnly ? "), 50);\r\n" : "));\r\n");
            else
            {
                if (n.AnyLine) sb.Append("   line_pick := random(1, ").Append(n.Lines.Count).Append(");\r\n");
                for (int i = 0; i < n.Lines.Count; i++)
                {
                    string test = n.AnyLine ? "line_pick == " + (i + 1) : n.Lines[i].Conditions.Count == 0 ? "1" : All(n.Lines[i].Conditions);
                    sb.Append(i == 0 ? "   if (" : "   end else if (").Append(test).Append(") then begin\r\n      ").Append(say(n.Lines[i]));
                }
                if (n.Lines.Count > 0 && plain && !n.AnyLine) sb.Append("   end else begin\r\n      ").Append(say(n)).Append("   end\r\n");
                else if (n.Lines.Count > 0) sb.Append("   end\r\n");
                else if (plain) sb.Append("   ").Append(say(n));
            }
            for (int i = 0; i < n.Replies.Count; i++)
            {
                DialogueReply r = n.Replies[i];
                int reaction = r.Reaction == Reaction.Good ? 49 : r.Reaction == Reaction.Bad ? 51 : 50;
                WriteOption(sb, t, r, NeedsProcedure(g, n, r) ? ReplyProc(g, n, i) : Proc(g, r.Target), reaction);
            }
            Once(g, sb, t, n.Later);
        }

        private static void WriteReply(DialogueGraph g, StringBuilder sb, DialogueTexts t, DialogueNode n, int i)
        {
            DialogueReply r = n.Replies[i];
            sb.Append("\r\nprocedure ").Append(ReplyProc(g, n, i)).Append(" begin\r\n");
            foreach (DialogueAction a in r.Actions) Action(g, sb, t, "   ", a);
            if (r.Check == CheckKind.None) sb.Append(Go(g, n, r.Target, "   "));
            else
            {
                string roll = r.Check == CheckKind.SkillRoll ? "roll_vs_skill(dude_obj, " + r.CheckRef + ", " + r.CheckMod + ")" : "do_check(dude_obj, " + r.CheckRef + ", " + r.CheckMod + ")";
                sb.Append("   if (is_success(").Append(roll).Append(")) then begin\r\n").Append(Go(g, n, r.Target, "      ")).Append("   end else begin\r\n").Append(Go(g, n, r.FailTarget, "      ")).Append("   end\r\n");
            }
            sb.Append("end\r\n");
        }
    }
}
