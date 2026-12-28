using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A folder with stamp files of Gecko or M.U.C.K., with one folder for each game they were cut from.</summary>
    public sealed class StampLibrary
    {
        public enum Fit { Yes, No, Unsaid }

        public sealed class Item
        {
            public string Path, Name, Shelf;
        }

        public sealed class Set
        {
            public string Name, Dir;
            public Fit Fit = Fit.Unsaid;
            /// <summary>A mod of its game: most pieces are the same, and some can be others.</summary>
            public bool Mostly;
            public readonly List<Item> Items = new List<Item>();
            public List<string> Shelves { get { return Items.Select(i => i.Shelf).Distinct().ToList(); } }
            /// <summary>If it was cut from this game. The answer for the open game stays as it is.</summary>
            public Fit In(GameFileSystem fs, ProtoDatabase db)
            {
                bool was = Mostly;
                Fit fit = FitOf(this, fs, db, new Dictionary<string, FalloutMap>());
                Mostly = was;
                return fit;
            }
        }

        private static readonly string[] Kinds = { "Buildings", "Graveyards", "Junkyards", "Ruins" };
        public string Root { get; private set; }
        public readonly List<Set> Sets = new List<Set>();
        public int Count { get { return Sets.Sum(s => s.Items.Count); } }

        /// <summary>Lists the files of a folder. The folder of the whole program and the one of a single game do as well.</summary>
        public static StampLibrary Open(string folder)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\', '/');
            if (Directory.Exists(Path.Combine(root, "stamps"))) root = Path.Combine(root, "stamps");
            var lib = new StampLibrary { Root = root };
            bool single = Directory.GetFiles(root, "*.json").Length > 0 || Kinds.Any(k => Directory.Exists(Path.Combine(root, k)));
            foreach (string dir in single ? new[] { root } : Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToArray())
            {
                var set = new Set { Name = Path.GetFileName(dir), Dir = dir };
                foreach (string file in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories).Where(IsStamp))
                {
                    string shelf = Path.GetDirectoryName(file).Substring(dir.Length).Trim('\\', '/').Replace('\\', '/');
                    set.Items.Add(new Item { Path = file, Name = Path.GetFileNameWithoutExtension(file), Shelf = shelf });
                }
                if (set.Items.Count == 0) continue;
                set.Items.Sort((a, b) => a.Shelf == b.Shelf ? Natural(a.Name, b.Name) : string.Compare(a.Shelf, b.Shelf, StringComparison.OrdinalIgnoreCase));
                lib.Sets.Add(set);
            }
            return lib;
        }

        /// <summary>Other programs have .json files too: a stamp has its variants near the beginning or the end.</summary>
        private static bool IsStamp(string file)
        {
            using (var reader = new StreamReader(file))
            {
                var start = new char[400];
                int n = reader.Read(start, 0, start.Length);
                return new string(start, 0, n).Contains("\"variants\"");
            }
        }

        /// <summary>#2 comes before #10.</summary>
        private static int Natural(string a, string b)
        {
            int x = a.LastIndexOf('#'), y = b.LastIndexOf('#');
            if (x > 0 && y > 0 && a.Substring(0, x) == b.Substring(0, y) && int.TryParse(a.Substring(x + 1), out int m)
                && int.TryParse(b.Substring(y + 1), out int n)) return m.CompareTo(n);
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Which sets were cut from the open game. The numbers of one game mean other pieces in another one, so a few stamps of each
        /// set are compared with the maps they came from. A set that names no maps goes with Fallout 2, for which such files are made.
        /// </summary>
        public void Compare(GameFileSystem fs, ProtoDatabase db)
        {
            var maps = new Dictionary<string, FalloutMap>();
            foreach (Set set in Sets) set.Fit = FitOf(set, fs, db, maps);
            Set main = Sets.FirstOrDefault(s => s.Fit == Fit.Yes);
            foreach (Set set in Sets.Where(s => s.Fit == Fit.Unsaid))
                if (fs.IsFallout1 || main != null && !main.Name.Equals("Fallout 2", StringComparison.OrdinalIgnoreCase)) set.Fit = Fit.No;
        }

        private static Fit FitOf(Set set, GameFileSystem fs, ProtoDatabase db, Dictionary<string, FalloutMap> maps)
        {
            int named = 0;
            float sum = 0f;
            int step = Math.Max(1, set.Items.Count / 12);
            for (int i = 0; i < set.Items.Count; i += step)
            {
                StampFile stamp;
                try { stamp = StampFile.Read(set.Items[i].Path); } catch (InvalidDataException) { continue; }
                // Some were carried over from another game: their map is not one of this game.
                if (stamp.source.map.Length == 0 || stamp.library.origin != stamp.library.game) continue;
                named++;
                string name = stamp.source.map.ToUpperInvariant() + ".MAP";
                if (!maps.TryGetValue(name, out FalloutMap map)) maps[name] = map = MapOf(fs, db, name);
                // A map that is missing speaks against the game: total conversions share a few old maps with the others.
                sum += Math.Max(0f, stamp.Matches(map));
            }
            // Measured: a set reaches 1 in its own game, 0.6 to 0.7 in large mods of that game, and at most 0.15 in another one.
            set.Mostly = named > 0 && sum / named < 0.95f;
            return named == 0 ? Fit.Unsaid : sum / named > 0.4f ? Fit.Yes : Fit.No;
        }

        private static FalloutMap MapOf(GameFileSystem fs, ProtoDatabase db, string name)
        {
            try
            {
                byte[] data = fs.ReadMapForEdit(name);
                return data == null ? null : FalloutMapIO.ReadBytes(data, db.SubtypeOf);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException) { return null; }
        }
    }
}
