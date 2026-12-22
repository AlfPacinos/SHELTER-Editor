using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The files a map uses: art, prototypes, scripts with their dialogue, talking heads, music and the maps behind its exits.</summary>
    public sealed class ModRefs
    {
        private static readonly string[] Folders = { "items", "critters", "scenery", "walls", "tiles", "misc" };
        private readonly GameFileSystem fs;
        private readonly ProtoDatabase db;
        private readonly GameArt art;
        private readonly Dictionary<int, string> mapFiles = new Dictionary<int, string>();
        private readonly Dictionary<string, HashSet<string>> folders = new Dictionary<string, HashSet<string>>();
        private readonly Dictionary<string, List<string>> moves = new Dictionary<string, List<string>>();
        private readonly string[] heads, backgrounds;

        public ModRefs(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            this.fs = fs; this.db = db; this.art = art;
            foreach (WorldMapEntry m in WorldLocations.Load(fs).Maps) if (!string.IsNullOrEmpty(m.File)) mapFiles[m.Index] = m.File;
            heads = Words("art/heads/heads.lst");
            backgrounds = Words("art/backgrnd/backgrnd.lst");
        }

        private string[] Words(string list) { return ProtoDatabase.SplitLines(fs.ReadFile(list)).Select(l => l.Split(',', ';', ' ', '\t')[0].Trim().ToLowerInvariant()).ToArray(); }

        private HashSet<string> In(string folder)
        {
            if (!folders.TryGetValue(folder, out HashSet<string> names)) folders[folder] = names = fs.NamesIn(folder);
            return names;
        }

        /// <summary>Paths below the data folder. Problems gets what the lists of this game do not know.</summary>
        public HashSet<string> Of(FalloutMap map, ICollection<string> problems)
        {
            var files = new HashSet<string>(StringComparer.Ordinal);
            foreach (uint[] tiles in map.Tiles.Where(t => t != null))
                foreach (int id in tiles.SelectMany(v => new[] { (int)(v & 0xFFF), (int)((v >> 16) & 0xFFF) }).Distinct())
                    if (id != MapConstants.NoTile) Add(files, art.ResolveTileArt(id));
            foreach (MapObject o in map.AllTopLevelObjects()) AddObject(files, map, o, problems);
            foreach (int index in map.Scripts.SelectMany(l => l).Select(s => s.Index).Concat(new[] { map.ScriptIndex - 1 }).Distinct()) AddScript(files, index);
            return files;
        }

        private static void Add(HashSet<string> files, string path) { if (path != null) files.Add(path.ToLowerInvariant()); }

        private void AddObject(HashSet<string> files, FalloutMap map, MapObject o, ICollection<string> problems)
        {
            AddArt(files, o.Fid);
            int type = PidUtil.TypeOf(o.Pid);
            if (!db.TryGet(o.Pid, out ProtoInfo p)) problems.Add("uses prototype 0x" + ((uint)o.Pid).ToString("X8") + ", which this game does not have");
            else if (!p.FileName.StartsWith("(", StringComparison.Ordinal) && type < Folders.Length)
            {
                string file = "proto/" + Folders[type] + "/" + p.FileName.ToLowerInvariant();
                if (files.Add(file))
                {
                    AddArt(files, p.Fid);
                    byte[] raw = type == (int)ObjectType.Item ? fs.ReadFile(file) : null;
                    if (raw != null && raw.Length >= 0x38) AddArt(files, raw[0x34] << 24 | raw[0x35] << 16 | raw[0x36] << 8 | raw[0x37]);
                    if (p.Sid != -1) AddScript(files, PidUtil.Low24(p.Sid));
                }
            }
            AddScript(files, o.ScriptIndex);
            string[] words = ObjectLayouts.Labels(o.Pid, db.SubtypeOf(o.Pid), map.Version);
            int to = Array.IndexOf(words, "Destination map");
            if (to >= 0 && o.Data != null && to < o.Data.Length && o.Data[to] > 0 && mapFiles.TryGetValue(o.Data[to], out string target)) files.Add("maps/" + target.ToLowerInvariant());
            foreach (InventoryEntry e in o.Inventory) if (e.Item != null) AddObject(files, map, e.Item, problems);
        }

        private void AddArt(HashSet<string> files, int fid)
        {
            string path = fid == -1 ? null : art.ResolveObjectArt(fid);
            Add(files, path);
            // A critter needs all its moves, not only the one on the map.
            if (path == null || ((fid >> 24) & 0xF) != (int)ObjectType.Critter) return;
            string name = art.ListOf(1)[fid & 0xFFF].Split(',')[0].Trim().ToLowerInvariant();
            if (!moves.TryGetValue(name, out List<string> all))
                moves[name] = all = In("art/critters").Where(n => n.Length == name.Length + 6 && n.StartsWith(name, StringComparison.Ordinal)).Select(n => "art/critters/" + n).ToList();
            files.UnionWith(all);
        }

        private void AddScript(HashSet<string> files, int index)
        {
            string name = db.ScriptName(index);
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name.Trim().ToLowerInvariant();
            if (!files.Add("scripts/" + name + ".int")) return;
            if (fs.FileExists("text/english/dialog/" + name + ".msg")) files.Add("text/english/dialog/" + name + ".msg");
            foreach (string f in Pictures(fs.ReadFile("scripts/" + name + ".int"))) files.Add(f);
        }

        /// <summary>The talking heads and backgrounds a compiled script asks for.</summary>
        public IEnumerable<string> Pictures(byte[] script)
        {
            foreach (ScriptHead.Call c in ScriptHead.Find(script))
            {
                if (c.HeadFixed && c.Head > 0 && c.Head < heads.Length && heads[c.Head].Length > 0)
                    foreach (string n in In("art/heads")) if (n.StartsWith(heads[c.Head], StringComparison.Ordinal) && n.EndsWith(".frm", StringComparison.Ordinal) && n.Length <= heads[c.Head].Length + 7) yield return "art/heads/" + n;
                if (c.BackgroundFixed && c.Background > 0 && c.Background < backgrounds.Length && backgrounds[c.Background].Length > 0) yield return "art/backgrnd/" + backgrounds[c.Background];
            }
        }
    }
}
