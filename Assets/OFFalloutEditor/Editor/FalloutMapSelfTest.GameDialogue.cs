using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>Self tests for opening the game's own dialogues: read, change, write, and play both to compare.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGameDialogues(string root)
        {
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                string[] lines = Encoding.GetEncoding(28591).GetString(fs.ReadFile("scripts/scripts.lst")).Replace("\r", "").Split('\n');
                TestGameDialogueSample(fs, lines);
                int klint = Array.FindIndex(lines, l => l.StartsWith("acklint", StringComparison.OrdinalIgnoreCase));
                if (klint < 0) { Lines.Add("INFO this game has no Klint; the edit test is skipped"); return; }
                TestGameDialogueEdit(fs, klint, lines[klint]);
            }
        }

        /// <summary>Every eighth script that talks: opened, checked, saved and loaded, and played next to the original.</summary>
        private static void TestGameDialogueSample(GameFileSystem fs, string[] lines)
        {
            var talking = new List<int>();
            for (int i = 0; i < lines.Length; i++)
            {
                string name = DialogueImport.NameOf(lines[i]);
                if (name.Length > 0 && DialogueImport.HasDialogue(fs, name) && fs.FileExists(DialogueDocument.Folder + "/" + name + ".msg")) talking.Add(i);
            }
            Check(talking.Count > 100, "The game's scripts that talk are found (" + talking.Count + ")");
            var bad = new List<string>();
            var different = new List<string>();
            int nodes = 0, compared = 0;
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            bool compile = !string.IsNullOrEmpty(sslc) && File.Exists(sslc);
            foreach (int i in talking.Where((_, at) => at % 8 == 0))
            {
                string name = DialogueImport.NameOf(lines[i]);
                try
                {
                    DialogueGraph g = DialogueImport.Open(fs, i, lines[i]);
                    nodes += g.Nodes.Count;
                    string issue = g.Validate().FirstOrDefault(), source = DialogueExport.WriteSsl(g);
                    if (issue != null) bad.Add(name + ": " + issue);
                    string lost = LostText(fs.ReadFile(DialogueDocument.Folder + "/" + name + ".msg"), DialogueExport.WriteMsg(g).WriteBytes());
                    if (lost != null) bad.Add(name + ": " + lost);
                    if (DialogueExport.WriteSsl(DialogueGraph.FromJson(g.ToJson())) != source) bad.Add(name + ": saving changes it");
                    if (compile && compared < 12) compared += PlayBoth(fs, name, g, source, sslc, different) ? 1 : 0;
                }
                catch (InvalidDataException) { }
                catch (Exception ex) { bad.Add(name + ": " + ex.Message); }
            }
            Check(bad.Count == 0 && nodes > 500, "Game dialogues open, pass the checks and save without a change: " + nodes + " nodes" + (bad.Count > 0 ? ". " + string.Join("; ", bad.Take(3)) : ""));
            if (compile) Check(compared > 5 && different.Count == 0, "Exported again, " + compared + " game dialogues play as the originals" + (different.Count > 0 ? ". Different: " + string.Join("; ", different.Take(3)) : ""));
            else Lines.Add("INFO set OF_SSLC to sfall's sslc.exe to also play the exported game dialogues");
        }

        private static bool PlayBoth(GameFileSystem fs, string name, DialogueGraph g, string source, string sslc, List<string> different)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_selftest_talks"), made = Path.Combine(dir, name + ".int");
            Directory.CreateDirectory(dir);
            Compile(sslc, dir, name, source, out bool ok);
            if (!ok) return false;
            ScriptCode was = ScriptCode.Read(fs.ReadFile("scripts/" + name + ".int")), now = ScriptCode.Read(File.ReadAllBytes(made));
            Dictionary<int, string> before = Words(DialogueDocument.Read("A.MSG", fs.ReadFile(DialogueDocument.Folder + "/" + name + ".msg"))), after = Words(DialogueExport.WriteMsg(g));
            foreach (string node in g.NodeProcedures)
                for (int seed = 1; seed <= 3; seed++)
                {
                    var a = new ScriptPlayer(was, seed, g.ScriptIndex + 1, n => before.TryGetValue(n, out string s) ? s : "");
                    var b = new ScriptPlayer(now, seed, g.ScriptIndex + 1, n => after.TryGetValue(n, out string s) ? s : "");
                    a.Talk(node);
                    b.Talk(node);
                    if (a.Report.Contains("STOP") || b.Report.Contains("STOP") || InTurns(a.Report).SequenceEqual(InTurns(b.Report))) continue;
                    different.Add(name + " " + node);
                    break;
                }
            return true;
        }

        /// <summary>Compares two text files byte by byte, without the editor's own reader: every line must still be there, spaces included.</summary>
        private static string LostText(byte[] was, byte[] now)
        {
            Dictionary<int, string> Raw(byte[] data)
            {
                var found = new Dictionary<int, string>();
                foreach (Match m in Regex.Matches(Encoding.GetEncoding(28591).GetString(data), @"\{\s*(\d+)\s*\}\s*\{([^{}]*)\}\s*\{([^{}]*)\}"))
                    if (int.TryParse(m.Groups[1].Value, out int id) && !found.ContainsKey(id)) found[id] = m.Groups[2].Value + "|" + m.Groups[3].Value;
                return found;
            }
            Dictionary<int, string> a = Raw(was), b = Raw(now);
            foreach (KeyValuePair<int, string> line in a)
                if (line.Value.IndexOf('\n') < 0 && (!b.TryGetValue(line.Key, out string text) || text != line.Value)) return "line " + line.Key + " \"" + line.Value + "\" became \"" + (b.ContainsKey(line.Key) ? b[line.Key] : "nothing") + "\"";
            return null;
        }

        private static Dictionary<int, string> Words(DialogueDocument d) { return d.Entries.GroupBy(e => e.Id).ToDictionary(e => e.Key, e => DialogueTexts.Clean(e.First().Text)); }

        /// <summary>What is said keeps its order; what is done within one turn may come in any order.</summary>
        private static List<string> InTurns(List<string> report)
        {
            var result = new List<string>();
            var turn = new List<string>();
            foreach (string line in report.Concat(new[] { "PICK" }))
            {
                if (line != "PICK") { turn.Add(line); continue; }
                bool Said(string s) { return s.StartsWith("gsay_") || s.StartsWith("option "); }
                result.AddRange(turn.Where(Said));
                result.AddRange(turn.Where(s => !Said(s)).OrderBy(s => s, StringComparer.Ordinal));
                result.Add(line);
                turn.Clear();
            }
            return result;
        }

        private static void TestGameDialogueEdit(GameFileSystem fs, int index, string line)
        {
            DialogueGraph g = DialogueImport.Open(fs, index, line);
            DialogueNode first = g.Nodes.First(n => n.Procedure == "Node001");
            Check(first.NpcText.StartsWith("Good day to you, Chosen") && first.Replies.Count == 4 && first.Replies[0].MinIq < 0 && g.Starts.Count > 0, "Klint opens with his line, four replies and his opening nodes");
            DialogueDocument plain = DialogueExport.WriteMsg(g);
            first.NpcText = "Stop there.";
            first.Replies.Add(new DialogueReply { Text = "I will come back.", Target = -1 });
            Dictionary<int, string> now = Words(DialogueExport.WriteMsg(g)), was = Words(plain);
            Check(now[first.Msg] == "Stop there." && now.Values.Contains("I will come back.") && was.Keys.Count(k => now[k] != was[k]) == 1, "A changed line keeps its number, a new reply gets a new one, and no other line changes");
            string source = DialogueExport.WriteSsl(g);
            Check(source.Contains("procedure Node001") && source.Contains("game_talk_p_proc") && g.Rest.Length > 0, "The rest of the script is kept");
            int gone = g.Nodes.First(n => n.Procedure == "Node005").Id;
            g.RemoveNode(gone);
            Check(g.Nodes.All(n => n.Replies.All(r => r.Target != gone)) && g.Validate().Count == 0, "A node of a game dialogue can be deleted (" + string.Join("; ", g.Validate()) + ")");

            var sim = new DialogueSim(g, new TestCharacter(), 1);
            sim.StartAt(first);
            Check(sim.Current == first && sim.Options().Count == 5 && sim.Transcript.Any(t => t.EndsWith("Stop there.")), "The test can start at any node of a game dialogue");
            var route = new DialogueStart { Node = g.Nodes.First(n => n.Procedure == "Node003").Id };
            route.Conditions.Add(new DialogueCondition { Kind = CondKind.Script, Text = "local_var(1) == 1", Op = CondOp.NotEqual });
            first.Routes.Add(route);
            sim = new DialogueSim(g, new TestCharacter(), 1);
            sim.StartAt(first);
            bool stays = sim.Current == first;
            var other = new TestCharacter();
            other.Tests.Add("local_var(1) == 1");
            sim = new DialogueSim(g, other, 1);
            sim.StartAt(first);
            Check(stays && sim.Current != null && sim.Current.Id == route.Node, "A rule that goes on at once is followed only when its script condition is ticked");
            Check(DialogueScript.TestProblem("local_var(1) == 1") == null && DialogueScript.TestProblem("(local_var(1)") != null && DialogueScript.TestProblem("") != null, "A script condition that cannot run is reported");
        }
    }
}
