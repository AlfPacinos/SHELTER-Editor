using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Finds what the user changed: every file in the game's data folder that is not the same, byte by byte, as the one the game
    /// and its mods bring. Run goes in small steps, so that the screen can show how far it is. It writes nothing.
    /// </summary>
    public sealed partial class ModScan
    {
        public readonly List<ModFile> Files = new List<ModFile>();
        /// <summary>What a map uses and nobody has, by map.</summary>
        public readonly SortedDictionary<string, SortedSet<string>> Missing = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        public readonly List<string> Problems = new List<string>();
        /// <summary>Files that are the same as the game's, and files that never go into a mod.</summary>
        public int Same, Skipped;
        public bool Done;

        private readonly GameFileSystem fs;
        private readonly string openMap;
        private readonly Dictionary<string, ModFile> byRel = new Dictionary<string, ModFile>(StringComparer.Ordinal);
        private readonly Dictionary<ModFile, FalloutMap> maps = new Dictionary<ModFile, FalloutMap>();
        private readonly HashSet<string> testFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private ProtoDatabase db;
        private ModRefs refs;

        /// <summary>openMapPath: the map on screen, when it was saved outside the game folder; or null.</summary>
        public ModScan(GameFileSystem fs, string openMapPath) { this.fs = fs; openMap = openMapPath; }

        public IEnumerator<string> Run()
        {
            yield return "Reading the game's lists";
            db = ProtoDatabase.Load(fs);
            refs = new ModRefs(fs, db, new GameArt(fs));
            ReadTestFiles();
            var found = new List<string>();
            Collect(fs.WriteFolder, found);
            for (int i = 0; i < found.Count; i++)
            {
                yield return "Comparing file " + (i + 1) + " of " + found.Count;
                string path = found[i];
                Try(path, () => Look(path, path.Substring(Path.GetFullPath(fs.WriteFolder).TrimEnd('\\', '/').Length + 1).Replace('\\', '/').ToLowerInvariant()));
            }
            Try(openMap, AddOpenMap);
            foreach (ModFile f in Files.Where(f => f.Rel.EndsWith(".edg", StringComparison.Ordinal))) JudgeEdges(f);
            yield return "Looking for music and sources";
            Try(MapMusic.ListPath, AddMusic);
            AddSources();
            foreach (var m in maps.OrderBy(m => m.Key.Rel, StringComparer.Ordinal).ToList())
            {
                yield return "Looking what " + m.Key.Name.ToUpperInvariant() + " uses";
                Try(m.Key.Rel, () => Follow(m.Key, m.Value));
            }
            foreach (ModFile s in Files.Where(f => f.Kind == ModKind.Script).ToList()) Try(s.Rel, () => { foreach (string rel in refs.Pictures(s.Read(fs)).ToList()) Use(rel, s.Name); });
            Files.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(a.Rel, b.Rel));
            maps.Clear();
            Done = true;
        }

        /// <summary>One file that cannot be read must not stop the others.</summary>
        private void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception ex) { Problems.Add(Path.GetFileName(what ?? "") + ": " + ex.Message); }
        }

        private void Collect(string dir, List<string> into)
        {
            if (!Directory.Exists(dir)) return;
            Try(dir, () =>
            {
                into.AddRange(Directory.GetFiles(dir).Select(Path.GetFullPath).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
                foreach (string sub in Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                    if (!Path.GetFileName(sub).Equals("SAVEGAME", StringComparison.OrdinalIgnoreCase)) Collect(sub, into);
            });
        }

        private void ReadTestFiles()
        {
            string list = GameTestRunner.ManifestPath(fs.GameRoot);
            if (File.Exists(list)) Try(list, () => { foreach (string line in File.ReadAllLines(list)) if (line.Contains("|")) testFiles.Add(Path.GetFullPath(line.Split('|')[0])); });
        }

        private ModFile Add(ModFile f) { Files.Add(f); return byRel[f.Rel] = f; }

        /// <summary>Compares one file and adds it when it is new or different.</summary>
        private ModFile Look(string path, string rel)
        {
            if (ModFile.Never(rel)) { Skipped++; return null; }
            ModKind kind = ModFile.KindOf(rel);
            if (kind == ModKind.Music && StockMusic.Contains(Path.GetFileNameWithoutExtension(rel))) { Same++; return null; }
            var f = new ModFile { Rel = rel, Path = path, Kind = kind, On = true, AtRoot = kind == ModKind.Music };
            byte[] data = File.ReadAllBytes(path), first = null;
            f.Size = data.Length;
            string firstName = "";
            foreach (GameFileSystem.Copy copy in fs.Under(rel))
            {
                byte[] old = copy.Read();
                if (old == null) continue;
                bool same = old.AsSpan().SequenceEqual(data);
                if (first == null)
                {
                    if (same) { Same++; return null; }
                    first = old;
                    firstName = copy.Name;
                    f.Why = "Changed: not the same as in " + copy.Name + ".";
                    if (copy.Owner == FileOwner.Mod) { f.Mod = copy.Name; f.Warn = "Made from a file of the mod " + copy.Name + "."; }
                    continue;
                }
                if (!same) continue;
                f.Why = "The same file as in " + copy.Name + ", used instead of the one in " + firstName + ".";
                f.Mod = copy.Owner == FileOwner.Mod ? copy.Name : "";
                f.Warn = "";
                if (copy.Owner == FileOwner.Mod) Foreign(f, "This is a file of the mod " + copy.Name + ".");
                break;
            }
            f.New = first == null;
            if (f.New) f.Why = "New: the game has no file with this name.";
            Judge(f, data, first);
            return Add(f);
        }

        private static void Foreign(ModFile f, string why) { f.On = false; f.Foreign = true; f.Warn = why + " It is somebody else's work: ask before you share it."; }
        private static void Doubt(ModFile f, string why) { f.On = false; f.Warn = why; }
        /// <summary>In the data folder a file can come from anywhere. What is in the folder of the open mod belongs to the mod.</summary>
        private void Unsure(ModFile f, string why) { if (fs.OpenModName == null) Doubt(f, why + " It may come from another mod. Tick it if it is yours."); }

        /// <summary>The editor cannot know who made a file. Where something speaks against the user, the file starts without a tick.</summary>
        private void Judge(ModFile f, byte[] data, byte[] old)
        {
            if (f.Foreign) return;
            bool backup = File.Exists(f.Path + ".bak");
            if (f.IsMap)
            {
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(data, db.SubtypeOf); }
                catch (Exception) { Doubt(f, "The editor cannot open this map."); return; }
                maps[f] = map;
                // Every map this editor saves comes out the same when it is saved again.
                if (!FalloutMapIO.WriteBytes(map, db.SubtypeOf).AsSpan().SequenceEqual(data)) Unsure(f, "This editor did not save this map.");
                else if (old != null && Rewritten(old).AsSpan().SequenceEqual(data)) Doubt(f, "You saved it, but nothing in it changed.");
            }
            else if (f.Kind == ModKind.Script)
            {
                if (File.Exists(SourceOf(f))) f.Why += " Made with the dialogue designer.";
                else if (OnlyHeadChanged(data, old)) f.Why += " Only the talking head is another one.";
                else if (!backup) Unsure(f, "There is no source for it in scripts_src, so the dialogue designer did not make it.");
            }
            else if (f.Kind == ModKind.Proto && GameList.MustBeReadOnly(f.Rel) && (File.GetAttributes(f.Path) & FileAttributes.ReadOnly) == 0) Unsure(f, "It is not read-only, so this editor did not write it.");
            else if (f.Kind == ModKind.Text && !f.Rel.StartsWith("text/english/", StringComparison.Ordinal)) Unsure(f, "The editor writes only English texts.");
            else if (f.Kind == ModKind.Other) Unsure(f, "The editor does not write files like this.");
            else if (f.Kind == ModKind.Source) Doubt(f, "The game does not need it. Tick it to let others change your work.");
            if (testFiles.Contains(Path.GetFullPath(f.Path)) && !SavedBeforeTest(f, data)) Doubt(f, "Left by Test in Game. Save the map in the game to make it yours.");
        }

        /// <summary>Test in Game wrote the same bytes over a file the user had saved: it is still the user's.</summary>
        private static bool SavedBeforeTest(ModFile f, byte[] data)
        {
            string kept = f.Path + GameTestRunner.BackupSuffix;
            return File.Exists(kept) && File.ReadAllBytes(kept).AsSpan().SequenceEqual(data);
        }

        /// <summary>The editor changes the head inside the game's compiled script, without a source or a backup.</summary>
        private static bool OnlyHeadChanged(byte[] data, byte[] old)
        {
            ScriptHead.Call c = old == null || old.Length != data.Length ? null : ScriptHead.Find(data).FirstOrDefault(x => x.HeadFixed);
            byte[] made = c == null ? null : ScriptHead.Set(old, c.Head, c.Background);
            return made != null && made.AsSpan().SequenceEqual(data);
        }

        private byte[] Rewritten(byte[] map)
        {
            try { return FalloutMapIO.WriteBytes(FalloutMapIO.ReadBytes(map, db.SubtypeOf), db.SubtypeOf); }
            catch (Exception) { return new byte[0]; }
        }

        private string SourceOf(ModFile script) { return Path.Combine(fs.GameRoot, "scripts_src", Path.GetFileNameWithoutExtension(script.Rel) + ".ssl"); }
    }
}
