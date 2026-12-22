using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Cave brush. Caves in the game are drawn on floor squares: walkable cave floor, dark rock tops, and cliff faces and
    /// boulders where they meet. The brush learns every square near a cave's walkable floor in the original maps: which of
    /// its 8 neighbours are rock, its floor tile and the objects standing on it. Painting copies, for each square, an
    /// original square with the same rock around it, going on along the same original cave while it fits.
    /// </summary>
    public sealed partial class CaveBrush
    {
        public sealed class SquareSample
        {
            public int Source, Square, Key, Floor;
            public readonly List<MapObject> Objects = new List<MapObject>();
        }

        public sealed class Style
        {
            public string Family = "";
            /// <summary>Walkable squares left out because they are desert or shore.</summary>
            public int Outdoor;
            public readonly SortedSet<string> Maps = new SortedSet<string>();
            public readonly List<SquareSample> Samples = new List<SquareSample>();
            public readonly Dictionary<int, List<int>> ByKey = new Dictionary<int, List<int>>();
            public readonly Dictionary<(int, int), int> At = new Dictionary<(int, int), int>();
            /// <summary>The dark rock tops (black002, black003) that draw the near edges of the rock. They only fit where the rock around them is the same as in the original.</summary>
            public readonly HashSet<int> DarkPids = new HashSet<int>();
            /// <summary>The walls drawn with the cave's own art: cliffs, but no fences or houses that stand in the cave.</summary>
            public readonly HashSet<int> CliffPids = new HashSet<int>();
            /// <summary>Made by the user, and the name it then has in lists.</summary>
            public bool Mine;
            public string Title;
            public string Label { get { return Title ?? string.Join(", ", Maps) + " (" + Family + ")"; } }

            internal void Add(SquareSample sample)
            {
                At[(sample.Source, sample.Square)] = Samples.Count;
                if (!ByKey.TryGetValue(sample.Key, out List<int> keyed)) ByKey[sample.Key] = keyed = new List<int>();
                keyed.Add(Samples.Count);
                Samples.Add(sample);
            }
        }

        public readonly List<Style> Styles = new List<Style>();
        /// <summary>Modules cut from the caves of each family, kept so that editing one does not cut them all again.</summary>
        internal readonly Dictionary<string, List<CaveModules.Module>> FamilyCuts = new Dictionary<string, List<CaveModules.Module>>();
        /// <summary>Cave mouths around the exit grids of the Vault 13 entrance, the Broken Hills mine and the Umbra cave.</summary>
        public readonly List<CaveMouth> Mouths = new List<CaveMouth>();
        public int MapsRead;
        public static readonly List<string> LastReport = new List<string>();
        private static readonly string[] Favourites = { "CAVE6", "CAVE7", "V13ENT", "ABBASEM", "GSTCAV1", "REDDTUN" };

        internal static bool IsOutdoor(ProtoDatabase db, int floor)
        {
            string n = floor < db.TileNames.Length ? (db.TileNames[floor] ?? "").ToLowerInvariant() : "";
            return n.StartsWith("edg") || n.StartsWith("shore") || n.StartsWith("des") || n.StartsWith("dirt") || n.StartsWith("grs");
        }
        /// <summary>Floor tiles of the rock tops (dark ground nobody walks on).</summary>
        public readonly HashSet<int> RockTiles = new HashSet<int>();
        internal GameArt Art;
        private int sources;
        private const int Margin = 3;
        /// <summary>How far into the rock squares are learned: far enough to take the dark rock tops that hide the near cliffs.</summary>
        private const int LearnMargin = 8;
        /// <summary>The game's own caves, by exact name: maps saved by the user (CAVEROTO) are never learned.</summary>
        private static readonly string[] CaveMaps = { "CAVE0", "CAVE1", "CAVE2", "CAVE3", "CAVE4", "CAVE5", "CAVE6", "CAVE7", "ABBASEM", "ABBEY", "V13ENT", "ARCAVES", "GSTCAV1", "GSTCAV2", "KLARATCV", "KLATOXCV", "REDDTUN", "REDMTUN", "GECKTUNL", "BROKEN2", "TRIBE02", "DESRT13" };
        private static readonly int[] Dx = { -1, 0, 1, -1, 1, -1, 0, 1 }, Dy = { -1, -1, -1, 0, 0, 1, 1, 1 };

        /// <summary>The floor square a hex stands on.</summary>
        public static int SquareOf(int tile) { return (tile / 400) * 100 + (tile % 200) / 2; }

        /// <summary>The 4 hexes on a floor square.</summary>
        public static IEnumerable<int> HexesOfSquare(int square)
        {
            int rx = square % 100, sy = square / 100;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++) yield return (2 * sy + j) * 200 + 2 * rx + i;
        }

        /// <summary>Key of a square: 8 bits for rock neighbours (off the map counts as rock), bit 8 when the square is rock.</summary>
        public static int KeyOf(int square, Func<int, bool> rock)
        {
            int key = rock(square) ? 256 : 0, x = square % 100, y = square / 100;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + Dx[k], ny = y + Dy[k];
                if (nx < 0 || ny < 0 || nx >= 100 || ny >= 100 || rock(ny * 100 + nx)) key |= 1 << k;
            }
            return key;
        }

        private static readonly string[] RockArt = { "rock", "rok", "stal", "boul", "rubl", "stone", "pebl", "cav" };

        /// <summary>Cliff pieces, blockers and loose rocks: what a cave square is made of (no barrels, beams or black fillers).</summary>
        internal static bool Copyable(ProtoDatabase db, GameArt art, MapObject o)
        {
            if (o.Tile < 0 || PidUtil.IsExitGrid(o.Pid) || o.Pid == 0x0500000C) return false;
            if (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)) return true;
            if (o.ObjectType != ObjectType.Scenery || o.Sid >= 0 || art == null) return false;
            string a = Path.GetFileNameWithoutExtension(art.ResolveObjectArt(o.Fid) ?? "").ToLowerInvariant();
            return RockArt.Any(a.StartsWith);
        }

        public static bool Removable(ProtoDatabase db, MapObject o)
        {
            if (o.Tile < 0 || PidUtil.IsExitGrid(o.Pid) || o.Pid == 0x0500000C) return false;
            return o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid) || (o.ObjectType == ObjectType.Scenery && o.Sid < 0);
        }

        public static CaveBrush Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            LastReport.Clear();
            var brush = new CaveBrush { Art = art };
            var byFamily = new Dictionary<string, Style>();
            var maps = new List<(string, FalloutMap)>();
            foreach (string name in vfs.ListMapNames().Where(n => CaveMaps.Contains(Path.GetFileNameWithoutExtension(n).ToUpperInvariant())))
            {
                try { maps.Add((Path.GetFileNameWithoutExtension(name).ToUpperInvariant(), FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf))); } catch (Exception) { }
            }
            // Rock tops: floor tiles common in the caves that no critter or item ever stands on.
            var count = new Dictionary<int, int>();
            var hosts = new HashSet<int>();
            int total = 0;
            foreach (var (_, map) in maps)
            for (int e = 0; e < 3; e++)
            {
                if (!map.HasElevation(e)) continue;
                for (int s = 0; s < 10000; s++) { int t = (int)(map.Tiles[e][s] & 0x0FFF); if (t > 1) { count[t] = count.TryGetValue(t, out int c) ? c + 1 : 1; total++; } }
                foreach (MapObject o in map.Objects[e].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Critter || o.ObjectType == ObjectType.Item)))
                    hosts.Add((int)(map.Tiles[e][SquareOf(o.Tile)] & 0x0FFF));
            }
            foreach (var kv in count) if (!hosts.Contains(kv.Key) && kv.Value * 50 >= total) brush.RockTiles.Add(kv.Key);
            // Every elevation: many caves are below a town or a desert (the Broken Hills mine, the Umbra cave).
            foreach (var (name, map) in maps)
            {
                bool any = false;
                for (int e = 0; e < 3; e++)
                    if (map.HasElevation(e) && brush.LearnMap(map, e == map.EnteringElevation ? name : name + " e" + e, e, db, art, byFamily)) any = true;
                if (any) brush.MapsRead++;
            }
            // Maps that are mostly desert with a cave mouth are not cave styles. The caves people know come first.
            brush.Styles.AddRange(byFamily.Values.Where(s => s.Samples.Count >= 150 && s.Outdoor * 3 < s.Samples.Count(x => (x.Key & 256) == 0))
                .OrderBy(s => Array.IndexOf(Favourites, s.Maps.FirstOrDefault()) is int f && f >= 0 ? f : 99).ThenByDescending(s => s.Samples.Count));
            brush.Mouths.AddRange(CaveMouth.Learn(maps, new HashSet<string>(brush.Styles.SelectMany(s => s.Maps)), db, art, brush.RockTiles));
            return brush;
        }

        private bool LearnMap(FalloutMap map, string mapName, int e, ProtoDatabase db, GameArt art, Dictionary<string, Style> byFamily)
        {
            if (!map.HasElevation(e)) return false;
            // Other elevations count only when they are mostly cave floor (not a town or a vault on top).
            if (e != map.EnteringElevation)
            {
                int used = 0, cave = 0;
                for (int s = 0; s < 10000; s++)
                {
                    int t = (int)(map.Tiles[e][s] & 0x0FFF);
                    if (t <= 1 || t >= db.TileNames.Length) continue;
                    used++;
                    if ((db.TileNames[t] ?? "").StartsWith("cav", StringComparison.OrdinalIgnoreCase)) cave++;
                }
                if (used == 0 || cave * 2 < used) return false;
            }
            uint[] tiles = map.Tiles[e];
            // Walkable floor: squares a critter can really reach in the original (boulders and cliffs block), else floor that is not a rock top.
            var open = WalkableSquares(map, e, db);
            // The player can step onto some rock tops in the originals, but they are not floor: the generator closes them.
            open.RemoveWhere(s => RockTiles.Contains((int)(tiles[s] & 0x0FFF)));
            if (open.Count < 50) open = new HashSet<int>(Enumerable.Range(0, 10000).Where(s => (tiles[s] & 0x0FFF) > 1 && !RockTiles.Contains((int)(tiles[s] & 0x0FFF))));
            if (open.Count < 50 || open.Count > 9000) return false;
            LastReport.Add(mapName + " walkable squares " + open.Count);
            var walls = map.Objects[e].Where(o => o.ObjectType == ObjectType.Wall && o.Tile >= 0 && !BuildingTemplate.IsBlocker(db, o.Pid)).ToList();
            if (walls.Count < 20) return false;
            string family = walls.GroupBy(o => TileBlend.Family(Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? ""))).OrderByDescending(g => g.Count()).First().Key;
            // One style per original cave, so floor colours and cliffs match.
            if (!byFamily.TryGetValue(mapName, out Style style)) byFamily[mapName] = style = new Style { Family = family };
            style.Maps.Add(mapName);
            foreach (MapObject o in walls.Where(o => TileBlend.Family(Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? "")) == family)) style.CliffPids.Add(o.Pid);
            var objectsOn = new Dictionary<int, List<MapObject>>();
            foreach (MapObject o in map.Objects[e].Where(o => Copyable(db, art, o)))
            {
                if (Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? "").StartsWith("black", StringComparison.OrdinalIgnoreCase)) style.DarkPids.Add(o.Pid);
                int s = SquareOf(o.Tile);
                if (!objectsOn.TryGetValue(s, out var list)) objectsOn[s] = list = new List<MapObject>();
                list.Add(o);
            }
            int source = ++sources;
            foreach (int s in Around(open, LearnMargin))
            {
                int floor = (int)(tiles[s] & 0x0FFF);
                if (floor <= 1) continue;
                // Desert and shore squares near the cave mouth are outside: not cave.
                if (open.Contains(s) && IsOutdoor(db, floor)) { style.Outdoor++; continue; }
                var sample = new SquareSample { Source = source, Square = s, Key = KeyOf(s, q => !open.Contains(q)), Floor = floor };
                if (objectsOn.TryGetValue(s, out var on)) foreach (MapObject o in on) sample.Objects.Add(o.Clone());
                style.Add(sample);
            }
            return true;
        }

        private static int BitCount(int v) { int c = 0; while (v != 0) { c += v & 1; v >>= 1; } return c; }

        private static int Distance(int a, int b)
        {
            if ((a & 256) != (b & 256)) return 100;
            int diff = (a ^ b) & 255;
            // Side neighbours (left, right, up, down) matter more than corners.
            return BitCount(diff & 0x5A) * 2 + BitCount(diff & 0xA5);
        }

        /// <summary>
        /// Makes the open squares a cave: walkable cave floor, and around it rock tops, cliff faces, boulders and blockers
        /// copied square by square from the original caves. Squares within 3 of the cave are redone. Returns wall pieces placed.
        /// </summary>
        public int Paint(FalloutMap map, int elevation, ProtoDatabase db, Style style, HashSet<int> open, Random random)
        {
            map.EnsureElevation(elevation);
            HashSet<int> region = Around(open, Margin);
            var regionHexes = new HashSet<int>(region.SelectMany(HexesOfSquare));
            foreach (MapObject gone in map.Objects[elevation].Where(o => regionHexes.Contains(o.Tile) && Removable(db, o)).ToList()) map.RemoveObject(gone);

            var chosen = new Dictionary<int, SquareSample>();
            int pieces = 0;
            foreach (int s in region.OrderBy(s => s / 100).ThenBy(s => s % 100))
            {
                int key = KeyOf(s, q => !open.Contains(q));
                SquareSample pick = Choose(style, s, key, chosen, random);
                if (pick == null) continue;
                chosen[s] = pick;
                map.SetTileArtId(elevation, s, false, pick.Floor, 0, true);
                int bx = pick.Square % 100, by = pick.Square / 100, tx = s % 100, ty = s / 100;
                foreach (MapObject o in pick.Objects)
                {
                    int i = o.Tile % 200 - 2 * bx, j = o.Tile / 200 - 2 * by;
                    MapObject copy = o.Clone();
                    copy.Tile = (2 * ty + j) * 200 + 2 * tx + i;
                    copy.Elevation = elevation;
                    copy.Id = map.AllocateObjectId();
                    copy.Sid = -1;
                    copy.ScriptIndex = -1;
                    map.Objects[elevation].Add(copy);
                    if (copy.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, copy.Pid)) pieces++;
                }
            }
            // Close the cave: rock hexes beside walkable ones always block.
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            var taken = new HashSet<int>(map.Objects[elevation].Where(o => o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
            if (blocker != null)
                foreach (int t in regionHexes.Where(t => !open.Contains(SquareOf(t)) && !taken.Contains(t) && HexLattice.Ring1(t).Any(n => open.Contains(SquareOf(n)))))
                    map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, blocker, t, elevation, 0, false));
            return pieces;
        }

        /// <summary>An original square for this one: going on along the original cave of a square already copied when
        /// its rock pattern fits, else one with the same (or the nearest) pattern anywhere.</summary>
        private static SquareSample Choose(Style style, int s, int key, Dictionary<int, SquareSample> chosen, Random random)
        {
            SquareSample best = null;
            double bestScore = double.MaxValue;
            int x = s % 100, y = s / 100;
            for (int k = 0; k < 8; k++)
            {
                int n = (y + Dy[k]) * 100 + (x + Dx[k]);
                if (x + Dx[k] < 0 || y + Dy[k] < 0 || x + Dx[k] >= 100 || y + Dy[k] >= 100 || !chosen.TryGetValue(n, out SquareSample from)) continue;
                int sx = from.Square % 100 - Dx[k], sy = from.Square / 100 - Dy[k];
                if (sx < 0 || sy < 0 || sx >= 100 || sy >= 100 || !style.At.TryGetValue((from.Source, sy * 100 + sx), out int idx)) continue;
                SquareSample c = style.Samples[idx];
                double score = Distance(c.Key, key) - 2.5;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            if (bestScore <= -2.5) return best;
            int bestKey = -1, bestDistance = int.MaxValue;
            if (style.ByKey.ContainsKey(key)) { bestKey = key; bestDistance = 0; }
            else
                foreach (int k in style.ByKey.Keys)
                {
                    int d = Distance(k, key);
                    if (d < bestDistance) { bestDistance = d; bestKey = k; }
                }
            if (bestKey >= 0 && bestDistance < bestScore)
            {
                List<int> list = style.ByKey[bestKey];
                best = style.Samples[list[random.Next(list.Count)]];
            }
            return best;
        }
    }
}
