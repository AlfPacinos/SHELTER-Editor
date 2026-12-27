using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>What the changed files need: the open map, view edges, music, sources, and everything the maps use.</summary>
    public sealed partial class ModScan
    {
        // Music has no original to compare with: the game keeps it outside its .dat files.
        private static readonly HashSet<string> StockMusic = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "01hub", "02mstrlr", "03world", "03wrldmp", "04brthrh", "05raider", "06vault", "07desert", "08vats", "09glow", "10labone", "11chilrn", "12junktn", "13carvrn", "14necro",
            "15cathedr", "15shady", "16follow", "17arroyo", "18modoc", "19reno", "20car", "21sf", "22vcity", "23world", "24redd", "akiss", "maybe", "wind1", "wind2"
        };

        /// <summary>The map on screen when it lives outside the data folder, with its .edg file.</summary>
        private void AddOpenMap()
        {
            if (string.IsNullOrEmpty(openMap) || !File.Exists(openMap) || !openMap.EndsWith(".map", StringComparison.OrdinalIgnoreCase)) return;
            string rel = "maps/" + Path.GetFileName(openMap).ToLowerInvariant();
            if (ModPackage.Inside(openMap, fs.WriteFolder)) return;
            if (byRel.ContainsKey(rel)) { Problems.Add("The open map is in another folder, and the game has a file with the same name. The one in the game's data\\maps folder is in the list."); return; }
            foreach (string path in new[] { openMap, MapEdgeFile.GetEdgePath(openMap) })
            {
                if (!File.Exists(path)) continue;
                ModFile f = Look(path, "maps/" + Path.GetFileName(path).ToLowerInvariant());
                if (f != null) f.Why += " It belongs to the open map, which is in another folder.";
            }
        }

        /// <summary>The view edges go with their map.</summary>
        private void JudgeEdges(ModFile f)
        {
            if (!f.On || !byRel.TryGetValue(Path.ChangeExtension(f.Rel, ".map").Replace('\\', '/'), out ModFile map)) return;
            f.Why += " View edges of " + map.Name.ToUpperInvariant() + ".";
            if (map.On) return;
            f.On = false;
            f.Warn = map.Warn;
        }

        private static IEnumerable<string> MusicIn(byte[] list) { return list == null ? new string[0] : new MapMusic(Encoding.GetEncoding(28591).GetString(list)).Used(); }

        private void AddMusic()
        {
            var used = new HashSet<string>(MusicIn(fs.ReadFile(MapMusic.ListPath)).Where(m => !StockMusic.Contains(m)), StringComparer.OrdinalIgnoreCase);
            var mods = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (GameFileSystem.Copy c in fs.Under(MapMusic.ListPath))
                foreach (string m in MusicIn(c.Read()))
                    if (c.Owner == FileOwner.Game) used.Remove(m); else mods[m] = c.Name;
            foreach (ModFile f in Files.Where(f => f.Kind == ModKind.Music))
                if (!used.Contains(Path.GetFileNameWithoutExtension(f.Rel))) Doubt(f, "No map in the game's list of maps plays it.");
            MapMusic list = MapMusic.Load(fs);
            var mine = new HashSet<string>(Files.Where(f => f.IsMap && f.On && list != null).Select(f => list.Of(f.Name)), StringComparer.OrdinalIgnoreCase);
            foreach (string name in used)
            {
                string rel = "sound/music/" + name.ToLowerInvariant() + ".acm";
                bool listed = byRel.TryGetValue(rel, out ModFile f);
                if (!listed && mods.ContainsKey(name) && !mine.Contains(name)) continue;
                if (!listed)
                {
                    string path = MapMusic.Folders(fs.GameRoot).Select(d => Path.Combine(d, name + ".acm")).FirstOrDefault(File.Exists);
                    if (path == null && fs.MusicFolders().Any(d => File.Exists(Path.Combine(d, name + ".acm")))) continue; // A source of the project has it.
                    if (path == null) { if (!mods.ContainsKey(name)) Lacks("maps.txt", rel); continue; }
                    f = Add(new ModFile { Rel = rel, AtRoot = true, Path = path, Kind = ModKind.Music, Size = new FileInfo(path).Length, On = true, New = true });
                }
                f.Why = "New: a map in the game's list of maps plays it.";
                if (mods.TryGetValue(name, out string mod)) { f.Mod = mod; Foreign(f, "The mod " + mod + " plays it."); }
            }
        }

        private void AddSources()
        {
            foreach (ModFile s in Files.Where(f => f.Kind == ModKind.Script && File.Exists(SourceOf(f))).ToList())
                Add(new ModFile { Rel = "scripts_src/" + Path.GetFileNameWithoutExtension(s.Rel) + ".ssl", AtRoot = true, Path = SourceOf(s), Kind = ModKind.Source, Size = new FileInfo(SourceOf(s)).Length, New = true, Why = "The source of " + s.Name + ".", Warn = "The game does not need it. Tick it to let others change your work." });
        }

        private void Follow(ModFile file, FalloutMap map)
        {
            var unknown = new HashSet<string>();
            foreach (string rel in refs.Of(map, unknown)) Use(rel, file.Name);
            foreach (string u in unknown) Lacks(file.Name, u);
        }

        private void Lacks(string user, string what)
        {
            if (!Missing.TryGetValue(user, out SortedSet<string> list)) Missing[user] = list = new SortedSet<string>(StringComparer.Ordinal);
            list.Add(what);
        }

        /// <summary>Notes that a map or script uses a file, and adds it when it belongs to an installed mod.</summary>
        private void Use(string rel, string user)
        {
            if (!byRel.TryGetValue(rel, out ModFile f))
            {
                FileOwner owner = fs.OwnerOf(rel, out string mod);
                if (owner == FileOwner.None) Lacks(user, rel);
                if (owner != FileOwner.Mod) return;
                f = Add(new ModFile { Rel = rel, Kind = ModKind.OtherMod, Size = -1, Mod = mod, Why = "In " + mod + ", not in the original game." });
                Foreign(f, "This is a file of the mod " + mod + ".");
                // A mod that only changes a file of the game, or gives a critter of the game more moves: the map also works without it.
                if (fs.Under(rel).Any(c => c.Owner == FileOwner.Game)) { f.Why = "In " + mod + ". The original game has its own version."; f.InGame = true; }
                else if (rel.StartsWith("art/critters/", StringComparison.Ordinal) && fs.Under(System.Text.RegularExpressions.Regex.Replace(rel, @"..\.fr.$", "aa.frm")).Any(c => c.Owner == FileOwner.Game)) { f.Why = "In " + mod + ": one more move for a critter of the original game."; f.InGame = true; }
            }
            f.UsedBy.Add(user);
        }
    }
}
