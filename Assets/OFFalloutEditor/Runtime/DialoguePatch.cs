using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The user's own changes to a dialogue of the game or of another mod, kept beside the script sources. With it the changes can be
    /// put into a newer version of that script, or taken out again.
    /// </summary>
    [Serializable]
    public sealed class DialoguePatch
    {
        public DialogueGraph Graph;
        /// <summary>The files as they were before the change.</summary>
        public string OldScript = "", OldWords = "";
        /// <summary>Marks of the files the patch wrote, to see whether something else changed them since.</summary>
        public string WroteScript = "", WroteWords = "";
        /// <summary>The files stood in the write folder before; if not, they come from the game or another mod.</summary>
        public bool HadScript, HadWords;

        /// <summary>The script and its text without the user's changes, and the patch that belongs to them.</summary>
        public sealed class Base
        {
            public byte[] Script, Words;
            public bool HadScript, HadWords;
            public DialoguePatch Patch;
            /// <summary>The script is another one than the patch was made for.</summary>
            public bool Newer;
        }

        private static string ScriptOf(string name) { return "scripts/" + name.ToLowerInvariant() + ".int"; }
        private static string WordsOf(string name) { return DialogueDocument.Folder + "/" + name.ToLowerInvariant() + ".msg"; }
        internal static string Folder(GameFileSystem fs) { return fs.OpenModName == null ? Path.Combine(fs.GameRoot, "scripts_src") : Path.Combine(fs.GameRoot, "scripts_src", fs.OpenModName); }
        public static string PathOf(GameFileSystem fs, string name) { return Path.Combine(Folder(fs), name.ToLowerInvariant() + ".patch.json"); }

        private static string MarkOf(byte[] data) { using (SHA256 h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(data)); }

        public static DialoguePatch Load(GameFileSystem fs, string name)
        {
            string path = PathOf(fs, name);
            if (!File.Exists(path)) return null;
            DialoguePatch p = null;
            try { p = JsonUtility.FromJson<DialoguePatch>(File.ReadAllText(path, Encoding.UTF8)); } catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
            if (p?.Graph == null || p.Graph.Nodes.Count == 0 || p.OldScript.Length == 0) throw new InvalidDataException("Your saved changes for " + name + " cannot be read:\n" + path + "\n\nMove that file away to open the dialogue without them.");
            return p;
        }

        public static Base Find(GameFileSystem fs, string name)
        {
            var b = new Base { Patch = Load(fs, name) };
            b.Script = Under(fs, ScriptOf(name), b.Patch?.WroteScript, b.Patch?.OldScript, b.Patch != null && b.Patch.HadScript, out b.HadScript);
            b.Words = Under(fs, WordsOf(name), b.Patch?.WroteWords, b.Patch?.OldWords, b.Patch != null && b.Patch.HadWords, out b.HadWords);
            if (b.Script == null) throw new FileNotFoundException("The game has no compiled script " + name + ".int.");
            if (b.Words == null) throw new FileNotFoundException("The game has no text file " + name + ".msg for this script.");
            b.Newer = b.Patch != null && (Convert.ToBase64String(b.Script) != b.Patch.OldScript || Convert.ToBase64String(b.Words) != b.Patch.OldWords);
            return b;
        }

        /// <summary>A file without the patch: what lies under the one the patch wrote, or the copy the patch kept.</summary>
        private static byte[] Under(GameFileSystem fs, string file, string wrote, string kept, bool had, out bool hasOwn)
        {
            string path = GameList.PathOf(fs, file);
            hasOwn = File.Exists(path);
            if (!hasOwn || wrote == null || MarkOf(File.ReadAllBytes(path)) != wrote) return fs.ReadFile(file);
            hasOwn = had;
            return (had ? null : fs.ReadUnderData(file)) ?? Convert.FromBase64String(kept);
        }

        public static DialogueGraph Open(Base b, int index, string line, out DialogueImport import) { return DialogueImport.Open(b.Script, b.Words, index, line, out import); }

        /// <summary>The nodes the user changed, for showing them.</summary>
        public static List<string> Changes(DialogueGraph g, DialogueGraph game)
        {
            List<string> list = DialogueExport.Changed(g, game, true, out List<string> gone);
            var old = new HashSet<string>(game.NodeProcedures, StringComparer.OrdinalIgnoreCase);
            list = list.Select(n => old.Contains(n) ? n : (g.Nodes.Find(x => DialogueExport.NodeName(g, x) == n)?.Title ?? n) + " (new)").Concat(gone.Select(n => n + " (deleted)")).ToList();
            if (g.Head != game.Head || g.Background != game.Background) list.Add("the talking head");
            if (g.UsesQuiet) list.Add("when the NPC stops talking");
            if (g.UsesFollower) list.Add("following the player");
            if (g.UsesShop) list.Add("what the NPC sells");
            return list;
        }

        /// <summary>
        /// Writes the changed nodes into the script and its text, and remembers how it was. Returns a report for the user, or throws
        /// with nothing written.
        /// </summary>
        public static string Export(GameFileSystem fs, DialogueGraph g, string line, string compilerPath)
        {
            Base b = Find(fs, g.ScriptName);
            DialogueGraph game = Open(b, g.ScriptIndex, line, out _);
            if (game.Rest != g.Rest || !game.NodeProcedures.SequenceEqual(g.NodeProcedures))
                throw new InvalidDataException("This dialogue was made from another version of the script " + g.ScriptName + ".\n\nOpen it again with From game... (your exported changes come along), or turn off \"Change only the nodes I edited\" to replace the whole dialogue.");
            List<string> changes = Changes(g, game);
            if (changes.Count == 0) throw new InvalidOperationException("Nothing to export: the dialogue is still as the game has it.");
            byte[] whole = DialogueExport.CompileWhole(g, Folder(fs), compilerPath, out string log);
            if (whole == null) throw new InvalidDataException("The compiler reported a problem, so the dialogue in the game did not change:\n" + log);
            byte[] script = DialogueExport.Patch(b.Script, whole, g, game), words = DialogueExport.PatchWords(b.Words, g, game);
            string textFile = GameList.PathOf(fs, WordsOf(g.ScriptName));
            DialogueDocument voiced = DialogueVoices.Keep(DialogueDocument.Read(g.ScriptName, words), textFile, out List<string> lost);
            if (voiced.Entries.Any(e => !string.IsNullOrEmpty(e.Sound))) words = voiced.WriteBytes();
            string list = DialogueSetup.List;
            bool locals = DialogueSetup.LocalsOf(line) < g.LocalVarCount();
            fs.NeedVisible(locals ? new[] { ScriptOf(g.ScriptName), WordsOf(g.ScriptName), list } : new[] { ScriptOf(g.ScriptName), WordsOf(g.ScriptName) });
            var patch = new DialoguePatch
            {
                Graph = g, OldScript = Convert.ToBase64String(b.Script), OldWords = Convert.ToBase64String(b.Words), HadScript = b.HadScript, HadWords = b.HadWords,
                WroteScript = MarkOf(script), WroteWords = MarkOf(words)
            };
            // First the way back, then the game's files.
            SafeFile.Write(PathOf(fs, g.ScriptName), new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(patch)), false);
            if (locals) DialogueSetup.RaiseLocals(fs, g);
            DialogueExport.WritePatched(GameList.PathOf(fs, WordsOf(g.ScriptName)), words);
            DialogueExport.WritePatched(GameList.PathOf(fs, ScriptOf(g.ScriptName)), script);
            return "Changed in " + g.ScriptName + ": " + string.Join(", ", changes) + ".\nEverything else in the script is as it was.\n\nWrote " + GameList.PathOf(fs, ScriptOf(g.ScriptName)) + "\nWrote " + GameList.PathOf(fs, WordsOf(g.ScriptName))
                + (locals ? "\nGave its line in scripts.lst room for " + g.LocalVarCount() + " local variables." : "") + (lost.Count > 0 ? "\nThe words of these recordings changed, so nobody says them now: " + string.Join(", ", lost) : "")
                + "\n\nYour changes are also kept in " + PathOf(fs, g.ScriptName) + ". If the mod gets a new version, open the dialogue with From game... and export again.";
        }

        /// <summary>The files of the write folder that Export would replace and that hold somebody else's work.</summary>
        public static List<string> WouldReplace(GameFileSystem fs, string name)
        {
            DialoguePatch p = Load(fs, name);
            bool Other(string file, string wrote) { string path = GameList.PathOf(fs, file); return File.Exists(path) && !DialogueExport.WroteIt(path) && (wrote == null || MarkOf(File.ReadAllBytes(path)) != wrote); }
            return new[] { new[] { ScriptOf(name), p?.WroteScript }, new[] { WordsOf(name), p?.WroteWords } }.Where(f => Other(f[0], f[1])).Select(f => GameList.PathOf(fs, f[0])).ToList();
        }

        /// <summary>Puts the script and its text back as they were. The changes stay in a file named .patch.json.old.</summary>
        public static void TakeOut(GameFileSystem fs, string name)
        {
            DialoguePatch p = Load(fs, name);
            if (p == null) return;
            Restore(GameList.PathOf(fs, ScriptOf(name)), p.WroteScript, p.OldScript, p.HadScript);
            string words = GameList.PathOf(fs, WordsOf(name));
            DialogueDocument old = DialogueDocument.Read(name, Convert.FromBase64String(p.OldWords));
            byte[] silent = old.WriteBytes(), voiced = DialogueVoices.Keep(old, words, out _).WriteBytes();
            // Voices of a talking head that came later stay with the old words.
            bool stay = File.Exists(words) && !silent.SequenceEqual(voiced);
            Restore(words, p.WroteWords, stay ? Convert.ToBase64String(voiced) : p.OldWords, p.HadWords || stay);
            SetAside(fs, name);
        }

        /// <summary>A talking head put the names of its sounds into the text the patch wrote. It is still the text of the patch.</summary>
        public static void Voiced(GameFileSystem fs, string file, byte[] before, byte[] after)
        {
            string path = PathOf(fs, Path.GetFileNameWithoutExtension(file));
            if (!File.Exists(path)) return;
            DialoguePatch p = JsonUtility.FromJson<DialoguePatch>(File.ReadAllText(path, Encoding.UTF8));
            if (p == null || p.WroteWords != MarkOf(before)) return;
            p.WroteWords = MarkOf(after);
            SafeFile.Write(path, new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(p)), false);
        }

        /// <summary>The whole script is the user's now, or their changes are out: the patch is not used any more.</summary>
        public static void SetAside(GameFileSystem fs, string name)
        {
            string path = PathOf(fs, name), aside = path + ".old";
            if (!File.Exists(path)) return;
            if (File.Exists(aside)) File.Delete(aside);
            File.Move(path, aside);
        }

        private static void Restore(string path, string wrote, string old, bool had)
        {
            // A file that something else changed since is not ours to put back.
            if (!File.Exists(path) || MarkOf(File.ReadAllBytes(path)) != wrote) return;
            if (had) SafeFile.Write(path, Convert.FromBase64String(old), false); else File.Delete(path);
        }
    }
}
