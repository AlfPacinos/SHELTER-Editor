using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes a dialogue as a Fallout 2 script source (.SSL) and its text (.MSG). The script uses only built-in
    /// commands and numbers, so it compiles without the game's header files.
    /// </summary>
    public static partial class DialogueExport
    {
        public const int RefuseMsg = 100, QuietMsg = 101;
        /// <summary>Names the export uses itself in a script.</summary>
        public const string OwnNames = @"(item_obj|item_count|fight_after|quiet_now|going_back|back_to|back_\d|line_pick|NAME|NodeEnd|GoBack|RememberNode|FloatQuiet|follow_to|BecomeFollower|FollowerLeaves|FollowPlayer|FillShop|used_item|used_pid|OwnScript\d+)";

        public static int NodeMsg(DialogueGraph g, DialogueNode n) { return 200 + g.Nodes.IndexOf(n) * 20; }
        public static int ReplyMsg(DialogueGraph g, DialogueNode n, int i) { return NodeMsg(g, n) + 1 + i; }
        /// <summary>Some scripts of the game have a procedure NodeEnd themselves.</summary>
        private static string EndName(DialogueGraph g) { return g.IsFromGame ? Own(g, "NodeEnd_new") : "NodeEnd"; }

        /// <summary>A name for a part the export adds. A script that this editor made before can have that name already.</summary>
        internal static string Own(DialogueGraph g, string name)
        {
            if (!g.IsFromGame) return name;
            string free = name;
            for (int i = 2; g.HasPart(free); i++) free = name + "_" + i;
            return free;
        }

        private static string Proc(DialogueGraph g, int nodeId)
        {
            if (nodeId < 0) return EndName(g);
            DialogueNode n = g.Find(nodeId);
            return n != null && n.Procedure.Length > 0 ? n.Procedure : Own(g, "Node" + nodeId + (g.IsFromGame ? "_new" : ""));
        }

        public static DialogueDocument WriteMsg(DialogueGraph g) { return new DialogueTexts(g).Doc; }

        private static string SslPath(DialogueGraph g, string root) { return Path.Combine(root, "scripts_src", g.ScriptName.ToLowerInvariant() + ".ssl"); }
        private static string MsgPath(DialogueGraph g, string root, string data) { return Path.Combine(data ?? Path.Combine(root, "data"), "text", "english", "dialog", g.ScriptName.ToUpperInvariant() + ".MSG"); }
        private static string IntPath(DialogueGraph g, string root, string data) { return Path.Combine(data ?? Path.Combine(root, "data"), "scripts", g.ScriptName.ToLowerInvariant() + ".int"); }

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
        public static List<string> WouldReplace(DialogueGraph g, string gameRoot, string compilerPath, string data = null)
        {
            var paths = new List<string> { SslPath(g, gameRoot), MsgPath(g, gameRoot, data) };
            if (!string.IsNullOrEmpty(compilerPath) && File.Exists(compilerPath)) paths.Add(IntPath(g, gameRoot, data));
            return paths.Where(p => File.Exists(p) && !IsOwn(p)).ToList();
        }

        /// <summary>
        /// Writes NAME.ssl to &lt;game&gt;\scripts_src and NAME.MSG to the game's dialog folder; compiles to scripts\NAME.int in the data folder, or in the folder given as data,
        /// when the path of sfall's script compiler (sslc) is given. Returns a report for the user.
        /// </summary>
        public static string Export(DialogueGraph g, string gameRoot, string compilerPath) { return Export(g, gameRoot, compilerPath, null, out _); }

        /// <summary>With the text of scripts.lst as it will be, when that is known. Tells whether the game has a compiled script now.</summary>
        public static string Export(DialogueGraph g, string gameRoot, string compilerPath, string scriptsLst, out bool compiled, string data = null)
        {
            compiled = false;
            if (g.ScriptIndex < 0) throw new InvalidOperationException("Set the scripts.lst line first: the game finds the dialogue text by it.");
            string name = g.ScriptName.ToLowerInvariant(), intDir = Path.Combine(data ?? Path.Combine(gameRoot, "data"), "scripts");
            string ssl = SslPath(g, gameRoot), msg = MsgPath(g, gameRoot, data);
            WriteOwn(ssl, Encoding.GetEncoding(28591).GetBytes(WriteSsl(g)));
            string report = "Wrote " + ssl;
            void WriteText()
            {
                DialogueDocument text = DialogueVoices.Keep(WriteMsg(g), msg, out List<string> lost);
                WriteOwn(msg, text.WriteBytes());
                report += "\nWrote " + msg;
                if (lost.Count > 0) report += "\nThe words of these recordings changed, so nobody says them now: " + string.Join(", ", lost);
            }
            // A loose scripts.lst lets us check its "# local_vars=" count; otherwise the warning just says what it must be.
            string lst = Path.Combine(intDir, "scripts.lst");
            foreach (string w in g.Warnings(scriptsLst ?? (File.Exists(lst) ? File.ReadAllText(lst) : null))) report += "\nWarning: " + w;
            if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath))
            {
                WriteText();
                return report + "\nNo script compiler set: compile the .ssl with sfall's sslc to make " + name + ".int.";
            }
            // The script finds its lines by number, so the game gets the new text only together with the new script.
            string output = IntPath(g, gameRoot, data), made = Path.Combine(Path.GetDirectoryName(ssl), name + ".new.int");
            string log;
            try
            {
                if (File.Exists(made)) File.Delete(made);
                log = RunCompiler(compilerPath, ssl, made, out compiled, 30000, g.Uses?.Base != null ? 0 : 2);
                if (compiled)
                {
                    WriteOwn(output, g.Uses?.Base != null ? JoinScenery(g, File.ReadAllBytes(made)) : File.ReadAllBytes(made));
                    WriteText();
                }
            }
            finally { if (File.Exists(made)) File.Delete(made); }
            return report + (compiled ? "\nCompiled " + output : "\nThe compiler reported a problem, so the dialogue in the game did not change:\n" + log);
        }

        public static string RunCompiler(string compilerPath, string ssl, string output, out bool ok, int limitMs = 30000, int optimize = 2)
        {
            string args = "-q -p -l -O" + optimize + " " + Quote(ssl) + " -o " + Quote(output);
            var info = new ProcessStartInfo(compilerPath, args)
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
                    try { p.Kill(); } catch (Exception ex) { UnityEngine.Debug.LogWarning(ex.Message); }
                    ok = false;
                    return "The compiler did not finish in " + limitMs / 1000 + " seconds.";
                }
                Task.WaitAll(new Task[] { text, problems }, 2000);
                ok = p.ExitCode == 0 && File.Exists(output);
                return ((text.IsCompleted ? text.Result : "") + (problems.IsCompleted ? problems.Result : "")).Trim();
            }
        }

        /// <summary>Puts a file path in quotes for a Windows command line, so spaces and quotes in it do not break the call.</summary>
        private static string Quote(string path)
        {
            if (path == null) path = "";
            var sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in path)
            {
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    sb.Append('\\', backslashes);
                    backslashes = 0;
                    sb.Append(c);
                }
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }
    }
}
