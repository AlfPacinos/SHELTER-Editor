using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes a dialogue as a Fallout 2 script source (.SSL) and its text (.MSG). The script uses only built-in
    /// commands and numbers, so it compiles without the game's header files.
    /// </summary>
    public static class DialogueExport
    {
        public const int RefuseMsg = 100;
        private static readonly string[] Ops = { ">=", "<=", "==", "!=", ">", "<" };

        public static int NodeMsg(DialogueGraph g, DialogueNode n) { return 200 + g.Nodes.IndexOf(n) * 20; }
        public static int ReplyMsg(DialogueGraph g, DialogueNode n, int i) { return NodeMsg(g, n) + 1 + i; }
        private static string Proc(int nodeId) { return nodeId < 0 ? "NodeEnd" : "Node" + nodeId; }

        public static DialogueDocument WriteMsg(DialogueGraph g)
        {
            var doc = DialogueDocument.CreateNew(g.ScriptName.ToUpperInvariant() + ".MSG");
            doc.Entries.Clear();
            doc.Entries.Add(new DialogueEntry { Id = RefuseMsg, Text = Clean(g.RefuseText) });
            foreach (DialogueNode n in g.Nodes)
            {
                doc.Entries.Add(new DialogueEntry { Id = NodeMsg(g, n), Text = Clean(n.NpcText) });
                for (int i = 0; i < n.Replies.Count; i++) doc.Entries.Add(new DialogueEntry { Id = ReplyMsg(g, n, i), Text = Clean(n.Replies[i].Text) });
            }
            return doc;
        }

        /// <summary>Braces end a message in the .MSG format, so they become brackets.</summary>
        private static string Clean(string s) { return (s ?? "").Replace('{', '(').Replace('}', ')').Replace("\r", "").Replace("\n", " "); }

        public static string Expr(DialogueCondition c)
        {
            string left;
            switch (c.Kind)
            {
                case CondKind.Skill: left = "has_skill(dude_obj, " + c.Ref + ")"; break;
                case CondKind.Stat: left = "get_critter_stat(dude_obj, " + c.Ref + ")"; break;
                case CondKind.Level: left = "get_pc_stat(1)"; break;
                case CondKind.Gender: left = "get_critter_stat(dude_obj, 34)"; break;
                case CondKind.Item: left = "obj_is_carrying_obj_pid(dude_obj, " + c.Ref + ")"; break;
                case CondKind.LocalVar: left = "local_var(" + c.Ref + ")"; break;
                case CondKind.Karma: left = "global_var(0)"; break;
                case CondKind.Perk: left = "has_trait(0, dude_obj, " + c.Ref + ")"; break;
                case CondKind.Trait: left = "has_trait(2, dude_obj, " + c.Ref + ")"; break;
                default: left = "global_var(" + c.Ref + ")"; break;
            }
            return "(" + left + " " + Ops[(int)c.Op] + " " + c.Value + ")";
        }

        private static string All(List<DialogueCondition> list) { return string.Join(" and ", list.Select(Expr)); }

        private static void Action(StringBuilder sb, string pad, DialogueAction a)
        {
            switch (a.Kind)
            {
                case ActionKind.GiveItem:
                    sb.Append(pad).Append("item_obj := create_object_sid(").Append(a.Ref).Append(", 0, 0, -1);\r\n");
                    sb.Append(pad).Append("add_mult_objs_to_inven(dude_obj, item_obj, ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.TakeItem:
                    sb.Append(pad).Append("if (obj_is_carrying_obj_pid(dude_obj, ").Append(a.Ref).Append(") > 0) then begin\r\n");
                    sb.Append(pad).Append("   item_obj := obj_carrying_pid_obj(dude_obj, ").Append(a.Ref).Append(");\r\n");
                    sb.Append(pad).Append("   item_count := rm_mult_objs_from_inven(dude_obj, item_obj, ").Append(a.Value).Append(");\r\n");
                    sb.Append(pad).Append("   destroy_object(item_obj);\r\n").Append(pad).Append("end\r\n"); break;
                case ActionKind.SetGlobal: case ActionKind.SetQuest: sb.Append(pad).Append("set_global_var(").Append(a.Ref).Append(", ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.AddGlobal: sb.Append(pad).Append("set_global_var(").Append(a.Ref).Append(", global_var(").Append(a.Ref).Append(") + ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.SetLocal: sb.Append(pad).Append("set_local_var(").Append(a.Ref).Append(", ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.AddLocal: sb.Append(pad).Append("set_local_var(").Append(a.Ref).Append(", local_var(").Append(a.Ref).Append(") + ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.Karma: sb.Append(pad).Append("set_global_var(0, global_var(0) + ").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.GiveXp: sb.Append(pad).Append("give_exp_points(").Append(a.Value).Append(");\r\n"); break;
                case ActionKind.Barter: sb.Append(pad).Append("gdialog_mod_barter(0);\r\n"); break;
                case ActionKind.Combat: sb.Append(pad).Append("fight_after := 1;\r\n"); break;
            }
        }

        public static string WriteSsl(DialogueGraph g)
        {
            var sb = new StringBuilder();
            sb.Append("/*\r\n   ").Append(g.ScriptName).Append(" - dialogue for ").Append(g.NpcName).Append("\r\n   Written by S.H.E.L.T.E.R.. Messages are in ").Append(g.ScriptName.ToUpperInvariant()).Append(".MSG.\r\n*/\r\n\r\n");
            // The game numbers scripts.lst lines from 1 (as scripts.h does); ScriptIndex counts from 0.
            sb.Append("#define NAME (").Append(g.ScriptIndex + 1).Append(")   // line in scripts.lst\r\n\r\n");
            sb.Append("variable item_obj;\r\nvariable item_count;\r\nvariable fight_after;\r\n\r\n");
            sb.Append("procedure start;\r\nprocedure talk_p_proc;\r\nprocedure NodeEnd;\r\n");
            foreach (DialogueNode n in g.Nodes)
            {
                sb.Append("procedure ").Append(Proc(n.Id)).Append(";\r\n");
                for (int i = 0; i < n.Replies.Count; i++) sb.Append("procedure ").Append(Proc(n.Id)).Append("_").Append(i).Append(";\r\n");
            }
            sb.Append("\r\nprocedure start begin\r\nend\r\n\r\nprocedure talk_p_proc begin\r\n   fight_after := 0;\r\n");
            string keyword = "   if ";
            foreach (DialogueStart s in g.Starts)
            {
                string test = s.Conditions.Count == 0 ? "(1)" : All(s.Conditions);
                sb.Append(keyword).Append("(").Append(test).Append(") then begin\r\n");
                sb.Append("      start_gdialog(NAME, self_obj, 4, -1, -1);\r\n      gSay_Start;\r\n         call ").Append(Proc(s.Node)).Append(";\r\n      gSay_End;\r\n      end_dialogue;\r\n");
                keyword = "   end else if ";
            }
            sb.Append(g.Starts.Count == 0 ? "   begin\r\n" : "   end else begin\r\n");
            sb.Append("      float_msg(self_obj, message_str(NAME, ").Append(RefuseMsg).Append("), 0);\r\n   end\r\n");
            sb.Append("   if (fight_after) then attack_complex(dude_obj, 0, 1, 0, 0, 30000, 0, 0);\r\nend\r\n\r\nprocedure NodeEnd begin\r\nend\r\n");
            foreach (DialogueNode n in g.Nodes)
            {
                sb.Append("\r\n// ").Append(Clean(n.Title)).Append("\r\nprocedure ").Append(Proc(n.Id)).Append(" begin\r\n");
                foreach (DialogueAction a in n.OnEnter) Action(sb, "   ", a);
                sb.Append("   gSay_Reply(NAME, ").Append(NodeMsg(g, n)).Append(");\r\n");
                for (int i = 0; i < n.Replies.Count; i++)
                {
                    DialogueReply r = n.Replies[i];
                    int reaction = r.Reaction == Reaction.Good ? 49 : r.Reaction == Reaction.Bad ? 51 : 50;
                    string option = "giQ_Option(" + r.MinIq + ", NAME, " + ReplyMsg(g, n, i) + ", " + Proc(n.Id) + "_" + i + ", " + reaction + ");";
                    if (r.Conditions.Count > 0) sb.Append("   if (").Append(All(r.Conditions)).Append(") then\r\n      ").Append(option).Append("\r\n");
                    else sb.Append("   ").Append(option).Append("\r\n");
                }
                sb.Append("end\r\n");
                for (int i = 0; i < n.Replies.Count; i++)
                {
                    DialogueReply r = n.Replies[i];
                    sb.Append("\r\nprocedure ").Append(Proc(n.Id)).Append("_").Append(i).Append(" begin\r\n");
                    foreach (DialogueAction a in r.Actions) Action(sb, "   ", a);
                    if (r.Check == CheckKind.None) sb.Append("   call ").Append(Proc(r.Target)).Append(";\r\n");
                    else
                    {
                        string roll = r.Check == CheckKind.SkillRoll ? "roll_vs_skill(dude_obj, " + r.CheckRef + ", " + r.CheckMod + ")" : "do_check(dude_obj, " + r.CheckRef + ", " + r.CheckMod + ")";
                        sb.Append("   if (is_success(").Append(roll).Append(")) then\r\n      call ").Append(Proc(r.Target)).Append(";\r\n   else\r\n      call ").Append(Proc(r.FailTarget)).Append(";\r\n");
                    }
                    sb.Append("end\r\n");
                }
            }
            return sb.ToString();
        }

        private static string SslPath(DialogueGraph g, string root) { return Path.Combine(root, "scripts_src", g.ScriptName.ToLowerInvariant() + ".ssl"); }
        private static string MsgPath(DialogueGraph g, string root) { return Path.Combine(root, "data", "text", "english", "dialog", g.ScriptName.ToUpperInvariant() + ".MSG"); }
        private static string IntPath(DialogueGraph g, string root) { return Path.Combine(root, "data", "scripts", g.ScriptName.ToLowerInvariant() + ".int"); }

        // What Export wrote since the editor started. A file that still looks like that holds nobody else's work.
        private static readonly Dictionary<string, byte[]> own = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private static void Remember(string path, byte[] data) { own[Path.GetFullPath(path)] = data; }
        private static bool IsOwn(string path) { return own.TryGetValue(Path.GetFullPath(path), out byte[] data) && File.Exists(path) && data.SequenceEqual(File.ReadAllBytes(path)); }

        private static void WriteOwn(string path, byte[] data)
        {
            SafeFile.Write(path, data, !IsOwn(path));
            Remember(path, data);
        }

        /// <summary>The files Export would replace that it did not write itself: ask before losing them.</summary>
        public static List<string> WouldReplace(DialogueGraph g, string gameRoot, string compilerPath)
        {
            var paths = new List<string> { SslPath(g, gameRoot), MsgPath(g, gameRoot) };
            if (!string.IsNullOrEmpty(compilerPath) && File.Exists(compilerPath)) paths.Add(IntPath(g, gameRoot));
            return paths.Where(p => File.Exists(p) && !IsOwn(p)).ToList();
        }

        /// <summary>
        /// Writes NAME.ssl to &lt;game&gt;\scripts_src and NAME.MSG to the game's dialog folder; compiles to data\scripts\NAME.int
        /// when the path of sfall's script compiler (sslc) is given. Returns a report for the user.
        /// </summary>
        public static string Export(DialogueGraph g, string gameRoot, string compilerPath)
        {
            if (g.ScriptIndex < 0) throw new InvalidOperationException("Set the scripts.lst line first: the game finds the dialogue text by it.");
            string name = g.ScriptName.ToLowerInvariant(), intDir = Path.Combine(gameRoot, "data", "scripts");
            string ssl = SslPath(g, gameRoot), msg = MsgPath(g, gameRoot);
            WriteOwn(ssl, Encoding.ASCII.GetBytes(WriteSsl(g)));
            WriteOwn(msg, WriteMsg(g).WriteBytes());
            string report = "Wrote " + ssl + "\nWrote " + msg;
            // A loose scripts.lst lets us check its "# local_vars=" count; otherwise the warning just says what it must be.
            string lst = Path.Combine(intDir, "scripts.lst");
            foreach (string w in g.Warnings(File.Exists(lst) ? File.ReadAllText(lst) : null)) report += "\nWarning: " + w;
            if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath))
                return report + "\nNo script compiler set: compile the .ssl with sfall's sslc to make " + name + ".int.";
            Directory.CreateDirectory(intDir);
            string output = IntPath(g, gameRoot);
            if (!IsOwn(output)) SafeFile.KeepBackup(output);
            string log = RunCompiler(compilerPath, ssl, output, out bool ok);
            if (ok) Remember(output, File.ReadAllBytes(output));
            return report + (ok ? "\nCompiled " + output : "\nThe compiler reported a problem:\n" + log);
        }

        public static string RunCompiler(string compilerPath, string ssl, string output, out bool ok, int limitMs = 30000)
        {
            var info = new ProcessStartInfo(compilerPath, "-q -p -l -O2 \"" + ssl + "\" -o \"" + output + "\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(ssl)
            };
            using (Process p = Process.Start(info))
            {
                // Read both outputs while it runs: a full one would stop the compiler, and a stuck compiler would stop the editor.
                Task<string> text = p.StandardOutput.ReadToEndAsync(), problems = p.StandardError.ReadToEndAsync();
                p.StandardInput.Close(); // nobody is there to press a key
                if (!p.WaitForExit(limitMs))
                {
                    try { p.Kill(); } catch (Exception) { }
                    ok = false;
                    return "The compiler did not finish in " + limitMs / 1000 + " seconds.";
                }
                Task.WaitAll(new Task[] { text, problems }, 2000);
                ok = p.ExitCode == 0 && File.Exists(output);
                return ((text.IsCompleted ? text.Result : "") + (problems.IsCompleted ? problems.Result : "")).Trim();
            }
        }
    }
}
