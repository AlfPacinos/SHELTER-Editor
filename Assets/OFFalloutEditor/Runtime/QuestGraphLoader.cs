using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Loads every dialogue of the game into graphs, for quest stage discovery.</summary>
    public static class QuestGraphLoader
    {
        public static string LastError = "";

        public static List<DialogueGraph> Load(GameFileSystem gameFs)
        {
            var graphs = new List<DialogueGraph>();
            LastError = "";
            if (gameFs == null) { LastError = "no game folder"; return graphs; }
            string[] lines;
            try { lines = Encoding.GetEncoding(28591).GetString(gameFs.ReadFile("scripts/scripts.lst")).Replace("\r", "").Split('\n'); }
            catch (Exception ex) { LastError = "scripts.lst: " + ex.Message; return graphs; }
            int loaded = 0, failed = 0;
            string firstFail = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                string name = DialogueImport.NameOf(line);
                if (name.Length == 0) continue;
                string scriptPath = "scripts/" + name + ".int";
                if (!gameFs.FileExists(scriptPath)) continue;
                byte[] script = gameFs.ReadFile(scriptPath);
                byte[] words = gameFs.FileExists("text/english/dialog/" + name + ".msg")
                    ? gameFs.ReadFile("text/english/dialog/" + name + ".msg") : null;
                try
                {
                    DialogueGraph g = DialogueImport.Open(script, words ?? new byte[0], i, line, out _);
                    if (g != null) { graphs.Add(g); loaded++; }
                }
                catch (Exception ex)
                {
                    failed++;
                    if (firstFail.Length == 0) firstFail = name + ": " + ex.Message;
                }
            }
            LastError = "loaded " + loaded + ", failed " + failed + (firstFail.Length > 0 ? "; first: " + firstFail : "");
            return graphs;
        }

        /// <summary>Scans every dialogue once and returns the quest stage values each quest's global variable is checked or set to.</summary>
        public static Dictionary<int, HashSet<int>> LoadQuestStageValues(GameFileSystem gameFs, int[] gvars)
        {
            var result = new Dictionary<int, HashSet<int>>();
            if (gvars != null)
                foreach (int g in gvars) result[g] = new HashSet<int>();
            if (gameFs == null || gvars == null || gvars.Length == 0) return result;
            string[] lines;
            try { lines = Encoding.GetEncoding(28591).GetString(gameFs.ReadFile("scripts/scripts.lst")).Replace("\r", "").Split('\n'); }
            catch { return result; }
            foreach (string raw in lines)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string name = DialogueImport.NameOf(raw);
                if (name.Length == 0) continue;
                string scriptPath = "scripts/" + name + ".int";
                if (!gameFs.FileExists(scriptPath)) continue;
                byte[] script = gameFs.ReadFile(scriptPath);
                byte[] words = gameFs.FileExists("text/english/dialog/" + name + ".msg")
                    ? gameFs.ReadFile("text/english/dialog/" + name + ".msg") : null;
                DialogueGraph g;
                try { g = DialogueImport.Open(script, words ?? new byte[0], 0, raw, out _); }
                catch { continue; }
                if (g == null) continue;
                foreach (int gv in gvars)
                {
                    var q = new Quest { Gvar = gv };
                    foreach (QuestStageUse u in QuestInsights.StageUses(q, new[] { g }))
                        result[gv].Add(u.Stage);
                }
            }
            return result;
        }
    }
}