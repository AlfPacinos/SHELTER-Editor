using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The user's cave modules, kept in a folder: one small .MAP file per module and an index. A module can replace a
    /// piece cut from an original cave (its Origin) or be a new one; originals can also be hidden. Game files never change.
    /// </summary>
    public sealed class CaveModuleLibrary
    {
        /// <summary>Where the 10 x 10 frame lies in a module map, and how much rock around it belongs to the module.</summary>
        public const int FrameX = 45, FrameY = 45, Ring = 2;
        private const string IndexFile = "modules.txt";

        public sealed class Entry
        {
            /// <summary>File name without extension; empty when the entry only hides an original.</summary>
            public string Id = "";
            public string Family = "", Origin = "";
            public bool Hidden;
            public FalloutMap Map;
        }

        public readonly string Folder;
        public readonly List<Entry> Entries = new List<Entry>();
        /// <summary>What could not be read, for the module screen.</summary>
        public readonly List<string> Problems = new List<string>();

        public CaveModuleLibrary(string folder) { Folder = folder; }

        public static CaveModuleLibrary Load(string folder, Func<int, int?> resolver)
        {
            var lib = new CaveModuleLibrary(folder);
            string index = Path.Combine(folder, IndexFile);
            if (!File.Exists(index)) return lib;
            foreach (string line in File.ReadAllLines(index))
            {
                string[] f = line.Split('\t');
                if (f.Length < 4) continue;
                var e = new Entry { Id = f[0], Family = f[1], Origin = f[2], Hidden = f[3] == "1" };
                // Kept in the list even when its file cannot be read, so the next save does not lose it from the index.
                if (e.Id.Length > 0)
                    try { e.Map = FalloutMapIO.ReadBytes(File.ReadAllBytes(lib.PathOf(e)), resolver); }
                    catch (Exception ex) { lib.Problems.Add(e.Id + ".MAP could not be read: " + ex.Message); }
                lib.Entries.Add(e);
            }
            return lib;
        }

        public string PathOf(Entry e) { return Path.Combine(Folder, e.Id + ".MAP"); }

        public Entry ForOrigin(string origin) { return origin.Length == 0 ? null : Entries.FirstOrDefault(e => e.Origin == origin); }

        /// <summary>Writes a module's map. A new entry gets a file name of its own.</summary>
        public void Save(Entry e, FalloutMap map, Func<int, int?> resolver)
        {
            bool isNew = e.Id.Length == 0;
            if (isNew)
            {
                int n = 1;
                while (Entries.Any(x => x.Id == "CMOD" + n.ToString("0000")) || File.Exists(Path.Combine(Folder, "CMOD" + n.ToString("0000") + ".MAP"))) n++;
                e.Id = "CMOD" + n.ToString("0000");
            }
            try
            {
                FalloutMap copy = map.Clone();
                copy.Name = e.Id + ".MAP";
                SafeFile.Write(PathOf(e), FalloutMapIO.WriteBytes(copy, resolver), false);
                e.Map = copy;
            }
            catch { if (isNew) e.Id = ""; throw; }
            if (!Entries.Contains(e)) Entries.Add(e);
            WriteIndex();
        }

        public void SetHidden(string origin, string family, Entry e, bool hidden)
        {
            if (e == null) Entries.Add(e = new Entry { Family = family, Origin = origin });
            e.Hidden = hidden;
            if (!hidden && e.Id.Length == 0) Entries.Remove(e);
            WriteIndex();
        }

        /// <summary>Deletes a module of the user. When it replaced an original piece, the original is used again.</summary>
        public void Delete(Entry e)
        {
            Entries.Remove(e);
            WriteIndex();
            if (e.Id.Length > 0 && File.Exists(PathOf(e))) File.Delete(PathOf(e));
        }

        private void WriteIndex()
        {
            Directory.CreateDirectory(Folder);
            SafeFile.WriteText(Path.Combine(Folder, IndexFile), string.Concat(Entries.Select(e => e.Id + "\t" + e.Family + "\t" + e.Origin + "\t" + (e.Hidden ? "1" : "0") + "\r\n")), false);
        }

        /// <summary>A small map holding one module and the rock ring around it, to edit or to draw a picture of.</summary>
        public static FalloutMap ToMap(CaveGenerator.Kit kit, CaveModules.Module m, ProtoDatabase db)
        {
            if (m.Entry != null && m.Entry.Map != null) return m.Entry.Map.Clone();
            FalloutMap map = Empty();
            for (int y = -Ring; y < CaveModules.Size + Ring; y++)
                for (int x = -Ring; x < CaveModules.Size + Ring; x++)
                {
                    int sx = m.X0 + x, sy = m.Y0 + y, target = (FrameY + y) * 100 + FrameX + x;
                    SetFloor(map, target, kit.RockTiles[0]);
                    if (sx < 0 || sy < 0 || sx >= 100 || sy >= 100 || !kit.Sample.TryGetValue((m.Source, sy * 100 + sx), out int i)) continue;
                    CaveBrush.SquareSample s = kit.Style.Samples[i];
                    SetFloor(map, target, s.Floor);
                    foreach (MapObject o in s.Objects) CaveGenerator.Place(map, 0, o, (o.Tile / 200 - 2 * sy) * 200 + o.Tile % 200 - 2 * sx, FrameX + x, FrameY + y);
                }
            // The entrance marks which piece is the floor: the open square nearest the middle.
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            int best = int.MaxValue;
            for (int y = 0; y < CaveModules.Size; y++)
                for (int x = 0; x < CaveModules.Size; x++)
                {
                    if (!kit.Sample.TryGetValue((m.Source, (m.Y0 + y) * 100 + m.X0 + x), out int i) || (kit.Style.Samples[i].Key & 256) != 0) continue;
                    var free = CaveBrush.HexesOfSquare((FrameY + y) * 100 + FrameX + x).Where(h => !blocked.Contains(h)).ToList();
                    int far = (2 * x - 9) * (2 * x - 9) + (2 * y - 9) * (2 * y - 9);
                    if (free.Count < 2 || far >= best) continue;
                    best = far;
                    map.EnteringTile = free[0];
                }
            return map;
        }

        /// <summary>A new module: plain floor in the frame, rock around it.</summary>
        public static FalloutMap Blank(CaveGenerator.Kit kit)
        {
            FalloutMap map = Empty();
            for (int y = -Ring; y < CaveModules.Size + Ring; y++)
                for (int x = -Ring; x < CaveModules.Size + Ring; x++)
                    SetFloor(map, (FrameY + y) * 100 + FrameX + x, x >= 0 && y >= 0 && x < CaveModules.Size && y < CaveModules.Size ? kit.FloorTile : kit.RockTiles[0]);
            return map;
        }

        private static FalloutMap Empty()
        {
            FalloutMap map = FalloutMap.CreateNew("MODULE.MAP", FalloutGame.Fallout2);
            map.EnteringTile = CaveBrush.HexesOfSquare((FrameY + 5) * 100 + FrameX + 5).First();
            return map;
        }

        private static void SetFloor(FalloutMap map, int square, int tile) { map.Tiles[0][square] = ((uint)MapConstants.NoTile << 16) | (uint)tile; }

        /// <summary>
        /// Reads a module map: which squares are walkable, where it opens, and every square ready to copy. Returns null and
        /// says why when it cannot be used. The samples go into the style given, under the source number given.
        /// </summary>
        public static CaveModules.Module Read(FalloutMap map, ProtoDatabase db, ICollection<int> rockTiles, int source, CaveBrush.Style into, out string why)
        {
            var area = new List<int>();
            for (int y = -Ring; y < CaveModules.Size + Ring; y++) for (int x = -Ring; x < CaveModules.Size + Ring; x++) area.Add((FrameY + y) * 100 + FrameX + x);
            HashSet<int> open = OpenSquares(map, db, rockTiles, area);
            var flags = new bool[10000];
            foreach (int s in open) flags[s] = true;
            CaveModules.Module m = CaveModules.Try(source, FrameX, FrameY, flags, true, out _, out why);
            if (m == null || into == null) return m;
            // Everything that belongs to the place is copied; people, items and exit grids do not repeat with the module.
            var on = map.Objects[0].Where(o => o.Tile >= 0 && o.Pid != 0x0500000C && !PidUtil.IsExitGrid(o.Pid) && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery || o.ObjectType == ObjectType.Misc))
                .ToLookup(o => CaveBrush.SquareOf(o.Tile));
            foreach (int s in area)
            {
                int floor = (int)(map.Tiles[0][s] & 0x0FFF);
                if (floor <= 1) continue;
                var sample = new CaveBrush.SquareSample { Source = source, Square = s, Key = CaveBrush.KeyOf(s, q => !open.Contains(q)), Floor = floor };
                foreach (MapObject o in on[s]) sample.Objects.Add(o.Clone());
                into.Samples.Add(sample);
            }
            return m;
        }

        /// <summary>The floor of a module map: the piece the entrance stands on, else the biggest. Rock tops are never floor, and a square counts with two free hexes.</summary>
        internal static HashSet<int> OpenSquares(FalloutMap map, ProtoDatabase db, ICollection<int> rockTiles, IEnumerable<int> area)
        {
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            var free = new HashSet<int>();
            foreach (int s in area)
            {
                int floor = (int)(map.Tiles[0][s] & 0x0FFF);
                if (floor > 1 && !rockTiles.Contains(floor)) foreach (int h in CaveBrush.HexesOfSquare(s)) if (!blocked.Contains(h)) free.Add(h);
            }
            var best = new HashSet<int>();
            var seen = new HashSet<int>();
            foreach (int h in free)
            {
                if (!seen.Add(h)) continue;
                var piece = new HashSet<int> { h };
                var queue = new Queue<int>();
                queue.Enqueue(h);
                while (queue.Count > 0) foreach (int n in HexLattice.Ring1(queue.Dequeue())) if (free.Contains(n) && seen.Add(n)) { piece.Add(n); queue.Enqueue(n); }
                if (piece.Contains(map.EnteringTile)) { best = piece; break; }
                if (piece.Count > best.Count) best = piece;
            }
            return new HashSet<int>(best.GroupBy(CaveBrush.SquareOf).Where(g => g.Count() >= 2).Select(g => g.Key));
        }
    }
}
