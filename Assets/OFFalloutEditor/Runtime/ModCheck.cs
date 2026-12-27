using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed class ModFinding
    {
        public bool Error;
        /// <summary>The file or quest it is about.</summary>
        public string Where = "", Text = "";
        /// <summary>The place on the map, when it is about one: Hex -1 for none.</summary>
        public int Hex = -1, Level;
        public bool IsMap { get { return Where.EndsWith(".MAP", StringComparison.Ordinal); } }
    }

    /// <summary>Checks everything the user changed, together: maps, scripts, texts and quests, and that they fit the rest of the game. It writes nothing.</summary>
    public sealed class ModCheck
    {
        public readonly List<ModFinding> Findings = new List<ModFinding>();
        public int Maps, Scripts, Quests;
        public bool Done;
        public QuestPaths Paths;
        private readonly GameFileSystem fs;
        private readonly CompatibilityOptions compat;
        private readonly string openMap;
        private ProtoDatabase db;
        private GameNames names;
        private MapNumbers numbers;
        private string[] scripts;
        private readonly Dictionary<int, HashSet<int>> texts = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<string, FalloutMap> targets = new Dictionary<string, FalloutMap>(StringComparer.OrdinalIgnoreCase);

        /// <summary>paths: the game's scripts when they were read before, or null.</summary>
        public ModCheck(GameFileSystem fs, CompatibilityOptions compat, string openMap, QuestPaths paths) { this.fs = fs; this.compat = compat; this.openMap = openMap; Paths = paths; }

        private void Say(bool error, string where, string text, int hex = -1, int level = 0) { Findings.Add(new ModFinding { Error = error, Where = where, Text = text, Hex = hex, Level = level }); }

        /// <summary>all: check the whole game, not only what the user changed.</summary>
        public IEnumerator<string> Run(bool all = false)
        {
            var mapFiles = new List<string>();
            var scriptFiles = new List<string>();
            ModScan scan = null;
            bool quests = all;
            if (all)
            {
                mapFiles.AddRange(fs.ListMapNames());
                scriptFiles.AddRange(DialogueSetup.Lines(fs).Select(DialogueImport.NameOf).Where(n => n.Length > 0 && fs.FileExists("scripts/" + n + ".int")));
            }
            else
            {
                scan = new ModScan(fs, openMap);
                for (IEnumerator<string> run = scan.Run(); run.MoveNext();) yield return run.Current;
                foreach (ModFile f in scan.Files.Where(f => !f.Foreign))
                {
                    if (f.Kind == ModKind.Map && f.Rel.EndsWith(".map", StringComparison.Ordinal)) mapFiles.Add(Path.GetFileName(f.Rel));
                    else if (f.Kind == ModKind.Script && f.Rel.EndsWith(".int", StringComparison.Ordinal)) scriptFiles.Add(Path.GetFileNameWithoutExtension(f.Rel));
                    quests |= f.Rel == QuestBook.ListPath.Substring(5) || f.Rel == QuestBook.TextPath;
                }
                foreach (var m in scan.Missing) foreach (string what in m.Value) Say(true, m.Key.ToUpperInvariant(), what.Contains(" ") ? "It " + what + "." : "It needs " + what + ", which is nowhere in the game.");
                foreach (string p in scan.Problems) Say(false, "Files", p);
            }
            yield return "Reading the game's lists";
            db = ProtoDatabase.Load(fs);
            names = GameNames.Load(fs);
            numbers = MapNumbers.Build(fs);
            scripts = DialogueSetup.Lines(fs);
            foreach (string name in mapFiles.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            {
                yield return "Checking " + name.ToUpperInvariant();
                Maps++;
                CheckMap(name.ToUpperInvariant());
            }
            if (Paths == null || !Paths.Done)
            {
                Paths = new QuestPaths(fs);
                for (IEnumerator<string> run = Paths.Run(); run.MoveNext();) yield return run.Current;
            }
            yield return "Checking the scripts";
            var mine = new HashSet<string>(scriptFiles, StringComparer.OrdinalIgnoreCase);
            foreach (ScriptFacts f in Paths.Scripts.Where(f => mine.Contains(f.Name))) { Scripts++; CheckScript(f); }
            foreach (string lost in mine.Where(n => Paths.Scripts.All(f => !f.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) && !n.StartsWith("gl", StringComparison.OrdinalIgnoreCase)))
                Say(true, lost.ToUpperInvariant() + ".INT", "It has no line in scripts.lst, so the game never runs it.");
            yield return "Checking the quests";
            CheckQuests(quests, all, mine);
            ModDeps.Check(fs, Findings, all, scan);
            Findings.Sort((a, b) => a.Error != b.Error ? (a.Error ? -1 : 1) : string.CompareOrdinal(a.Where, b.Where));
            Done = true;
        }

        private FalloutMap Open(string file)
        {
            if (targets.TryGetValue(file, out FalloutMap m)) return m;
            try { byte[] d = fs.ReadMapForEdit(file); m = d == null ? null : FalloutMapIO.ReadBytes(d, db.SubtypeOf); }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            // Only the last few stay in memory.
            if (targets.Count > 12) targets.Clear();
            return targets[file] = m;
        }

        private void CheckMap(string name)
        {
            FalloutMap map = Open(name);
            if (map == null) { Say(true, name, "The map cannot be opened."); return; }
            foreach (ValidationIssue i in MapValidator.Validate(map, compat, db).Where(i => i.Severity == IssueSeverity.Error)) Say(true, name, i.Message, i.Object != null ? i.Object.Tile : i.Tile, i.Object != null ? i.Object.Elevation : i.Elevation);
            if (map.ScriptIndex > 0) CheckIndex(name, map.ScriptIndex - 1, "The map's own script", -1, 0);
            var said = new HashSet<string>();
            int own = numbers.NumberOf(name);
            if (own < 0 && numbers.FromList) Say(false, name, "It has no entry in maps.txt, so no exit and no script can lead to it. Choose its music in the Map tab to add one.");
            foreach (MapObject o in map.AllTopLevelObjects())
            {
                if (o.Sid != -1 && o.ScriptIndex >= 0 && said.Add("script " + o.ScriptIndex)) CheckIndex(name, o.ScriptIndex, "An object's script", o.Tile, o.Elevation);
                if (!MapLink.TryRead(o, db, map.Version, out MapLink link) || link.ToWorld || link.ToTown) continue;
                string what = link.IsExit ? "An exit" : link.Kind == MapLink.LinkKind.Stairs ? "Stairs" : "A ladder", leads = link.Kind == MapLink.LinkKind.Stairs && !link.IsExit ? " lead " : " leads ";
                if (link.Nowhere) { if (said.Add("nowhere " + o.Tile)) Say(false, name, what + leads + "nowhere.", o.Tile, o.Elevation); continue; }
                bool here = link.StaysOn(own < 0 ? map.MapIndex : own);
                string to = here ? name : numbers.FileFor(link.Map);
                FalloutMap target = to == null ? null : here ? map : Open(to);
                string bad = to == null ? "to map number " + link.Map + ", which is not in the game's list." : target == null ? "to " + to + ", which the game does not have."
                    : !target.HasElevation(link.Level) ? "to elevation " + link.Level + " of " + to + ", which is not there." : null;
                if (bad != null && said.Add(bad)) Say(true, name, what + leads + bad, o.Tile, o.Elevation);
            }
        }

        private void CheckIndex(string map, int index, string what, int hex, int level)
        {
            string name = index < scripts.Length ? DialogueImport.NameOf(scripts[index]) : "";
            if (name.Length == 0) Say(true, map, what + " has number " + index + ", which is not in scripts.lst.", hex, level);
            else if (!fs.FileExists("scripts/" + name + ".int")) Say(true, map, what + ", " + name + ".int, is not in the game.", hex, level);
        }

        private HashSet<int> TextOf(int list)
        {
            if (texts.TryGetValue(list, out HashSet<int> ids)) return ids;
            string name = list > 0 && list <= scripts.Length ? DialogueImport.NameOf(scripts[list - 1]) : "";
            byte[] d = name.Length == 0 ? null : fs.ReadFile(DialogueDocument.Folder + "/" + name + ".msg");
            try { if (d != null) ids = new HashSet<int>(DialogueDocument.Read(name, d).Entries.Select(e => e.Id)); }
            catch (InvalidDataException ex) { Debug.LogWarning(ex.Message); }
            return texts[list] = ids;
        }

        private void CheckScript(ScriptFacts f)
        {
            string name = f.Name.ToUpperInvariant() + ".INT";
            foreach (var g in f.Lines.GroupBy(l => l.list))
            {
                HashSet<int> has = TextOf(g.Key);
                string file = g.Key > 0 && g.Key <= scripts.Length ? DialogueImport.NameOf(scripts[g.Key - 1]) + ".msg" : "text file " + g.Key;
                if (has == null) { Say(true, name, "It shows words from " + file + ", which is not there."); continue; }
                List<int> lost = g.Select(l => l.line).Where(l => !has.Contains(l)).OrderBy(l => l).ToList();
                if (lost.Count > 0) Say(true, name, "It shows line " + string.Join(", ", lost.Take(8)) + (lost.Count > 8 ? " and more" : "") + " of " + file + ", which " + (lost.Count == 1 ? "is" : "are") + " not there. The player reads \"Error\".");
            }
            foreach (int pid in f.Pids.Where(p => p > 0 && !db.TryGet(p, out _))) Say(true, name, "It makes an object with prototype " + pid + ", which this game does not have.");
            foreach (int map in f.Maps.Where(m => m >= 0 && numbers.FileFor(m) == null)) Say(true, name, "It sends the player to map number " + map + ", which is not in the game's list.");
            foreach (int g in f.Globals.Where(g => names.Globals.Count > 0 && (g < 0 || g >= names.Globals.Count))) Say(true, name, "It uses global variable " + g + ", which does not exist.");
        }

        private void CheckQuests(bool listChanged, bool all, HashSet<string> mine)
        {
            QuestBook book = QuestBook.Load(fs), before = new QuestBook();
            GameFileSystem.Copy old = fs.Under(QuestBook.ListPath).FirstOrDefault(c => c.Owner == FileOwner.Game);
            if (old != null && !all) before.ReadList(Encoding.GetEncoding(28591).GetString(old.Read()));
            var used = new HashSet<int>(Paths.Scripts.Where(s => mine.Contains(s.Name)).SelectMany(s => s.Globals));
            foreach (Quest q in book.Quests)
            {
                bool changed = listChanged && !before.Quests.Any(o => o.Gvar == q.Gvar && o.Display == q.Display && o.Completed == q.Completed && o.Location == q.Location);
                if (!all && !changed && !used.Contains(q.Gvar)) continue;
                Quests++;
                string label = "Quest: " + (q.Description.Trim().Length == 0 ? names.Global(q.Gvar) : q.Description.Length > 60 ? q.Description.Substring(0, 60) + "..." : q.Description);
                foreach (string p in Paths.Of(q, q.Gvar >= 0 && q.Gvar < names.GlobalStarts.Count ? names.GlobalStarts[q.Gvar] : 0).Problems) Say(false, label, p);
            }
            if (listChanged) foreach (string p in book.Validate(names)) Say(true, "Quests", p);
        }
    }
}
