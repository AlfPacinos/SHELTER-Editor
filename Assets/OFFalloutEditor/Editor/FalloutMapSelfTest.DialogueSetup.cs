using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for adding a new dialogue to the game: its line in scripts.lst is needed once, and only when it compiled.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestDialogueSetup(GameFileSystem vfs)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_minisetup"), scripts = Path.Combine(root, "data", "scripts"), lst = Path.Combine(scripts, "scripts.lst");
            DeleteGameFolder(root);
            Directory.CreateDirectory(scripts);
            File.WriteAllBytes(Path.Combine(root, "data", "color.pal"), vfs.ReadFile("color.pal"));
            // No line end after the last line, and a name that starts like the new one.
            const string old = "obj_dude.int    ; Player # local_vars=1\r\nNEWNPC2.int ; Other\r\nACKLINT.int ; Klint # local_vars=8";
            File.WriteAllText(lst, old);
            // Stands in for the compiler: one copies the source, one always fails.
            string good = Path.Combine(root, "good.cmd"), bad = Path.Combine(root, "bad.cmd");
            File.WriteAllText(good, "@copy /y %5 %7 >nul\r\n");
            File.WriteAllText(bad, "@echo wrong line\r\n@exit /b 1\r\n");
            using (GameFileSystem game = GameFileSystem.Open(root))
            {
                DialogueGraph g = DialogueGraph.CreateNew("NEWNPC");
                g.NpcName = "Old; man #1 \u00e9";
                string report = DialogueSetup.Export(game, g, root, bad);
                Check(g.ScriptIndex == -1 && File.ReadAllText(lst) == old && report.Contains("did not compile"), "A new dialogue that does not compile is not added to the game's list");

                report = DialogueSetup.Export(game, g, root, good);
                string[] lines = DialogueSetup.Lines(game);
                string source = File.ReadAllText(Path.Combine(root, "scripts_src", "newnpc.ssl"));
                Check(g.ScriptIndex == 3 && lines.Length == 4 && File.ReadAllText(lst).StartsWith(old + "\r\n") && File.ReadAllText(lst + ".bak") == old && report.Contains("only once"), "A new dialogue gets its line at the end of scripts.lst; the lines before it stay the same");
                Check(lines[3].StartsWith("NEWNPC.int ") && lines[3].Count(c => c == ';') == 1 && lines[3].Count(c => c == '#') == 1 && lines[3].Length < 260 && lines[3].All(c => c < 128) && source.Contains("#define NAME (4)"), "The new line can be read by the game, and the script asks for the same line (" + lines[3] + ")");

                byte[] list = File.ReadAllBytes(lst);
                report = DialogueSetup.Export(game, g, root, good);
                Check(File.ReadAllBytes(lst).SequenceEqual(list) && !report.Contains("Added"), "Exporting it again needs no change in scripts.lst");

                g.Nodes[0].OnEnter.Add(new DialogueAction { Kind = ActionKind.SetLocal, Ref = 6, Value = 1 });
                report = DialogueSetup.Export(game, g, root, good);
                string[] now = DialogueSetup.Lines(game);
                Check(DialogueSetup.LocalsOf(now[3]) == 7 && now.Take(3).SequenceEqual(lines.Take(3)) && now.Length == 4 && !report.Contains("Warning: The dialogue uses"), "When the NPC remembers more, its line gets more local variables and no other line changes");
                g.Nodes[0].OnEnter.Clear();
                Check(!DialogueSetup.RaiseLocals(game, g) && DialogueSetup.LocalsOf(DialogueSetup.Lines(game)[3]) == 7, "The number of local variables never goes down");

                // The text and the script belong together: numbers move when a node is added.
                string msgFile = Directory.GetFiles(Path.Combine(root, "data", "text"), "NEWNPC.MSG", SearchOption.AllDirectories)[0], text = File.ReadAllText(msgFile);
                byte[] script = File.ReadAllBytes(Path.Combine(scripts, "newnpc.int"));
                g.Nodes[0].NpcText = "Something else.";
                report = DialogueSetup.Export(game, g, root, bad, out bool compiled);
                Check(!compiled && report.Contains("did not change") && File.ReadAllText(msgFile) == text && File.ReadAllBytes(Path.Combine(scripts, "newnpc.int")).SequenceEqual(script), "An export that does not compile leaves the old text and script in the game");

                // A failed save must not take the read-only mark away: the game deletes items without it.
                string item = Path.Combine(root, "data", "locked.pro");
                File.WriteAllText(item, "old"); File.SetAttributes(item, FileAttributes.ReadOnly);
                bool failed = false;
                using (new FileStream(item, FileMode.Open, FileAccess.Read, FileShare.Read)) { try { SafeFile.Write(item, new byte[3], false); } catch (Exception) { failed = true; } }
                Check(failed && File.ReadAllText(item) == "old" && (File.GetAttributes(item) & FileAttributes.ReadOnly) != 0 && !File.Exists(item + ".tmp"), "A failed save leaves the old file as it was, still read-only");

                DialogueGraph same = DialogueGraph.CreateNew("ACKLINT");
                bool refused = false;
                try { DialogueSetup.Export(game, same, root, good); } catch (InvalidOperationException) { refused = true; }
                Check(refused && !File.Exists(Path.Combine(scripts, "acklint.int")) && DialogueSetup.Lines(game).Length == 4, "A new dialogue cannot take the name of a script the game has");
            }
            DeleteGameFolder(root);
        }
    }
}
