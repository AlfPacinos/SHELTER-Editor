using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Changing one node of a game script: only that part differs, it can be put on a newer script, and taken out again.</summary>
        private static void TestPatch(string root)
        {
            var bad = new List<string>();
            int joined = 0;
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                string[] lines = DialogueSetup.Lines(fs);
                foreach (string name in lines.Select(l => DialogueImport.NameOf(l ?? "")).Where((n, i) => n.Length > 0 && i % 6 == 0))
                {
                    byte[] d = fs.ReadFile("scripts/" + name + ".int");
                    if (d == null) continue;
                    ScriptCode code = ScriptCode.Read(d);
                    if (code.Unread.Any()) continue;
                    joined++;
                    if (!new ScriptLink(code, null).Write().SequenceEqual(d)) bad.Add(name);
                }
                Check(joined > 100 && bad.Count == 0, "Patch: " + joined + " game scripts taken apart and joined again are the same byte for byte" + (bad.Count > 0 ? ": not " + string.Join(", ", bad.Take(5)) : ""));
                string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
                if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) { Lines.Add("INFO set OF_SSLC to also test patching a node"); return; }
                int klint = Array.FindIndex(lines, l => l.StartsWith("acklint", StringComparison.OrdinalIgnoreCase));
                if (klint >= 0) TestPatchFiles(fs.ReadFile("scripts/acklint.int"), fs.ReadFile("text/english/dialog/acklint.msg"), sslc);
            }
        }

        private static void TestPatchFiles(byte[] script, byte[] words, string sslc)
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_patch_test_" + Guid.NewGuid().ToString("N"));
            string mod = Path.Combine(temp, "mods", "other"), data = Path.Combine(temp, "data"), mine = Path.Combine(data, "scripts", "acklint.int"), text = Path.Combine(data, "text",
                "english", "dialog", "acklint.msg");
            const string line = "acklint.int     ; Klint   # local_vars=12";
            void Put(byte[] s, byte[] w)
            {
                Directory.CreateDirectory(Path.Combine(mod, "scripts"));
                Directory.CreateDirectory(Path.Combine(mod, "text", "english", "dialog"));
                File.WriteAllBytes(Path.Combine(mod, "scripts", "acklint.int"), s);
                File.WriteAllBytes(Path.Combine(mod, "text", "english", "dialog", "acklint.msg"), w);
            }
            try
            {
                WriteTestDat(Path.Combine(temp, "master.dat"), "maps/one.map", "X");
                WriteTestText(Path.Combine(temp, "mods", "mods_order.txt"), "other\r\n");
                WriteTestText(Path.Combine(mod, "scripts", "scripts.lst"), line + "\r\n");
                Put(script, words);
                using (GameFileSystem fs = GameFileSystem.Open(temp))
                {
                    DialogueGraph game = DialogueImport.Open(script, words, 0, line, out _), g = DialogueImport.Open(script, words, 0, line, out _);
                    Check(DialoguePatch.Changes(g, game).Count == 0, "Patch: a dialogue just opened has no changes");
                    DialogueNode node = g.Nodes.First(n => n.Code.Length == 0 && n.Replies.Count > 1 && n.NpcText.Length > 0),
                        back = g.Nodes.First(n => n != node && n.Replies.Count > 0);
                    string words1 = node.Replies[0].Text;
                    DialogueNode extra = g.AddNode(0, 0);
                    extra.Title = "My node";
                    extra.NpcText = "This node is new.";
                    extra.Replies.Add(new DialogueReply { Text = "Back to the old talk.", Target = back.Id });
                    node.Replies[0].Text = "Tell me something new.";
                    node.Replies.Add(new DialogueReply { Text = "What else?", Target = extra.Id, Actions = { new DialogueAction { Kind = ActionKind.GiveXp,
                        Value = 77 } } });
                    List<string> changes = DialoguePatch.Changes(g, game);
                    Check(changes.Count == 2 && changes[0] == node.Procedure && changes[1] == "My node (new)", "Patch: the changed and the new node are found (" + string.Join(", ", changes) + ")");
                    DialoguePatch.Export(fs, g, line, sslc);
                    ScriptCode was = ScriptCode.Read(script), now = ScriptCode.Read(File.ReadAllBytes(mine));
                    Func<ScriptCode, string, string> says = (c, p) => { var sb = new StringBuilder(); new ScriptText().Procedure(sb,
                        c.Find(p)); return sb.ToString(); };
                    List<string> other = was.Procedures.Where(p => p.HasBody && says(was, p.Name) != says(now, p.Name)).Select(p => p.Name).ToList();
                    Check(other.Count == 1 && other[0] == node.Procedure && now.Procedures.Count > was.Procedures.Count + 1 &&
                        now.Procedures.Any(p => says2(p, says, now).Contains("give_exp_points(77)")), "Patch: only the changed node differs in the script, and the new parts are added (" + string.Join(", ", other) + ")");
                    string all = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(text)), old = Encoding.GetEncoding(28591).GetString(words);
                    Check(all.Contains("{This node is new.}") && all.Contains("{Tell me something new.}") && !all.Contains("{" + words1 + "}") && old.Split('\n').Except(all.Split('\n')).Count() <= 1, "Patch: only the changed line differs in the text file");
                    TestPatchPlays(now, File.ReadAllBytes(text), node.Procedure, back.Procedure, was, words);

                    DialoguePatch.Base b = DialoguePatch.Find(fs, "ACKLINT");
                    Check(b.Script.SequenceEqual(script) && b.Words.SequenceEqual(words) && !b.Newer && b.Patch != null, "Patch: the original is found under the changed files");
                    // The other mod gets a new version: another line, another node and one more variable.
                    DialogueGraph theirs = DialogueImport.Open(script, words, 0, line, out _);
                    DialogueNode touched = theirs.Nodes.First(n => n.Code.Length == 0 && n.Procedure != node.Procedure &&
                        n.Procedure != back.Procedure && n.Replies.Count > 0);
                    touched.Replies.Add(new DialogueReply { Text = "Added by the new version.", Actions = { new DialogueAction { Kind = ActionKind.AddVariable, Text = "their_new",
                        Value = 1 } } });
                    byte[] whole = DialogueExport.CompileWhole(theirs, temp, sslc, out _);
                    byte[] newer = DialogueExport.Patch(script, whole, theirs, game), newWords = DialogueExport.PatchWords(words, theirs, game);
                    Put(newer, newWords);
                    b = DialoguePatch.Find(fs, "ACKLINT");
                    var notes = new List<string>();
                    DialogueGraph next = DialogueImport.Open(b.Script, b.Words, 0, line, out _), merged = DialogueRebase.Apply(b.Patch.Graph, game,
                        next, notes);
                    Check(b.Newer && notes.Count == 0 && DialoguePatch.Changes(merged, next).SequenceEqual(changes), "Patch: the changes go into a newer version of the script (" + string.Join("; ",
                        notes.Concat(DialoguePatch.Changes(merged, next))) + ")");
                    DialoguePatch.Export(fs, merged, line, sslc);
                    all = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(text));
                    DialogueGraph read = DialogueImport.Open(File.ReadAllBytes(mine), File.ReadAllBytes(text), 0, line, out _);
                    Check(all.Contains("Added by the new version.") && all.Contains("This node is new.") && read.Nodes.Any(n => n.Replies.Any(r => r.Text == "What else?")) &&
                        read.Nodes.Any(n => n.Replies.Any(r => r.Text == "Added by the new version.")), "Patch: after that both changes are in the game");
                    // Both changed the same node.
                    notes.Clear();
                    DialogueGraph clash = DialogueImport.Open(script, words, 0, line, out _);
                    clash.Nodes.First(n => n.Procedure == node.Procedure).Replies.RemoveAt(1);
                    DialogueRebase.Apply(g, game, clash, notes);
                    Check(notes.Count == 1 && notes[0].Contains("changed in the new version too"), "Patch: a node that both changed is reported");
                    TestPatchVoice(fs, text, newWords);
                    DialoguePatch.TakeOut(fs, "ACKLINT");
                    Check(!File.Exists(mine) && !File.Exists(text) && fs.ReadFile("scripts/acklint.int").SequenceEqual(newer) && DialoguePatch.Load(fs, "ACKLINT") == null, "Patch: taking the changes out gives the mod's own files back");
                    TestPatchAround(script, words, line, temp, sslc);
                }
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }

        /// <summary>A talking head puts a sound into the changed text. Taking the changes out keeps it. After that all is as before.</summary>
        private static void TestPatchVoice(GameFileSystem fs, string text, byte[] old)
        {
            string file = DialogueDocument.Folder + "/acklint.msg", patch = DialoguePatch.PathOf(fs, "ACKLINT"), script = GameList.PathOf(fs, "scripts/acklint.int");
            byte[] before = File.ReadAllBytes(text), kept = File.ReadAllBytes(patch), code = File.ReadAllBytes(script);
            DialogueDocument doc = DialogueDocument.Read("ACKLINT.MSG", before);
            doc.Entries[0].Sound = "hello";
            byte[] after = doc.WriteBytes();
            File.WriteAllBytes(text, after);
            DialoguePatch.Voiced(fs, file, before, after);
            DialoguePatch.TakeOut(fs, "ACKLINT");
            DialogueDocument now = DialogueDocument.Read("ACKLINT.MSG", File.ReadAllBytes(text)), was = DialogueDocument.Read("ACKLINT.MSG", old);
            Check(now.Entries[0].Sound == "hello" && now.Entries.Select(e => e.Text).SequenceEqual(was.Entries.Select(e => e.Text)), "Patch: a voice added later stays when the changes are taken out");
            File.WriteAllBytes(text, before);
            File.WriteAllBytes(script, code);
            File.WriteAllBytes(patch, kept);
        }

        private static string says2(ScriptProcedure p, Func<ScriptCode, string, string> says, ScriptCode c) { return p.HasBody ? says(c, p.Name) : ""; }

        /// <summary>The changed script is played next to the old one: an untouched node says the same.</summary>
        private static void TestPatchPlays(ScriptCode now, byte[] text, string changed, string same, ScriptCode was, byte[] words)
        {
            Dictionary<int, string> before = Words(DialogueDocument.Read("A.MSG", words)), after = Words(DialogueDocument.Read("A.MSG", text));
            string Play(ScriptCode c, Dictionary<int, string> w, string node) { var p = new ScriptPlayer(c, 1, 1, n => w.TryGetValue(n,
                out string s) ? s : ""); p.Talk(node); return string.Join("\n", p.Report); }
            Check(Play(was, before, same) == Play(now, after, same) && Play(now, after, changed).Contains("Tell me something new."), "Patch: played, the changed node says the new line and the others say what they said");
        }

        /// <summary>Changes that reach outside the nodes: going back, a fight after the talk, an NPC that stops talking, another head.</summary>
        private static void TestPatchAround(byte[] script, byte[] words, string line, string temp, string sslc)
        {
            string failed = "";
            var tries = new Dictionary<string, Action<DialogueGraph>>
            {
                ["go back"] = g => g.Nodes.First(n => n.Code.Length == 0 && n.Replies.Count > 0).Replies[0].Target = DialogueReply.GoBack,
                ["fight"] = g => g.Nodes.First(n => n.Code.Length == 0 &&
                    n.Replies.Count > 0).Replies[0].Actions.Add(new DialogueAction { Kind = ActionKind.Combat }),
                ["stop talking"] = g => { DialogueGraph.SetStopsTalk(g.Nodes.First(n => n.Code.Length == 0 && n.Replies.Count > 0).Replies[0],
                    true); g.QuietWhenAttacked = g.QuietWhenRobbed = true; },
                ["head"] = g => { g.Head = 5; g.Background = 2; },
                ["head and fight"] = g => { g.Head = 5; g.Nodes.First(n => n.Code.Length == 0 &&
                    n.Replies.Count > 0).Replies[0].Actions.Add(new DialogueAction { Kind = ActionKind.Combat }); },
                ["delete a node"] = g => g.RemoveNode(g.Nodes.Last(n => n.Code.Length == 0).Id),
                ["own script"] = g => g.Nodes.First(n => n.Code.Length == 0 &&
                    n.Replies.Count > 0).Replies[0].Actions.Add(new DialogueAction { Kind = ActionKind.RunScript, Text = "display_msg(\"own\");" })
            };
            DialogueGraph game = DialogueImport.Open(script, words, 0, line, out _);
            foreach (var t in tries)
                try
                {
                    DialogueGraph g = DialogueImport.Open(script, words, 0, line, out _);
                    t.Value(g);
                    byte[] whole = DialogueExport.CompileWhole(g, temp, sslc, out string log);
                    if (whole == null) { failed += t.Key + " (" + log + ") "; continue; }
                    ScriptCode now = ScriptCode.Read(DialogueExport.Patch(script, whole, g, game));
                    var sb = new StringBuilder(new ScriptText().All(now));
                    string need = t.Key == "go back" ? "procedure GoBack" : t.Key == "fight" ? "attack_complex" : t.Key == "stop talking" ? "procedure FloatQuiet" : t.Key == "own script" ? "\"own\"" : "";
                    if (!sb.ToString().Contains(need)) failed += t.Key + " (missing) ";
                    if (t.Key.StartsWith("head") && !System.Text.RegularExpressions.Regex.IsMatch(sb.ToString(), @"start_gdialog\([^;]*, 5, ")) failed += t.Key + " (old head) ";
                }
                catch (Exception ex) { failed += t.Key + " (" + ex.Message + ") "; }
            Check(failed.Length == 0, "Patch: going back, fights, silence, heads, deleted nodes and own scripts work too " + failed);
        }
    }
}
