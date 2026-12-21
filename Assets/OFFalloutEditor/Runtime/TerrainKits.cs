using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Cave walls and ruin rubble learned from the game's maps. A cave kit knows, for each pattern of open floor
    /// around a hex at the cave's edge, which rock piece the original maps put there (or only a blocker).
    /// </summary>
    public sealed class TerrainKits
    {
        public sealed class CaveKit
        {
            public string Family = "";
            public int Pieces;
            /// <summary>Open-floor signature -> wall PID (0 = no piece, only a blocker) -> count.</summary>
            public readonly Dictionary<int, Dictionary<int, int>> BySignature = new Dictionary<int, Dictionary<int, int>>();
            public readonly Dictionary<int, int> Floor = new Dictionary<int, int>();
            public readonly Dictionary<int, int> Rocks = new Dictionary<int, int>();
            /// <summary>(PID, offset index) -> PID of the piece at that offset -> count: which pieces stand together.</summary>
            public readonly Dictionary<(int, int), Dictionary<int, int>> Pairs = new Dictionary<(int, int), Dictionary<int, int>>();
            public readonly Dictionary<int, int> PieceCount = new Dictionary<int, int>();
            public readonly List<Sample> Samples = new List<Sample>();
            /// <summary>Neighbour mask (8 squares, set = rock) -> floor tile on rock (dark rock tops) or in the open -> count.</summary>
            public readonly Dictionary<int, Dictionary<int, int>> RockByMask = new Dictionary<int, Dictionary<int, int>>();
            public readonly Dictionary<int, Dictionary<int, int>> FloorByMask = new Dictionary<int, Dictionary<int, int>>();
            public readonly Dictionary<(int, int), int> SampleAt = new Dictionary<(int, int), int>();
            public readonly Dictionary<int, List<int>> SamplesBySig = new Dictionary<int, List<int>>();
            public string Label { get { return Family + " (" + Pieces + " pieces)"; } }
        }

        public sealed class Sample { public int Source, Tile, Sig, Pid; }
        private int sources;

        public readonly List<CaveKit> Caves = new List<CaveKit>();
        /// <summary>Rubble and weeds from the city ruins: scenery PID -> count.</summary>
        public readonly Dictionary<int, int> Rubble = new Dictionary<int, int>();
        public int CaveMaps, CityMaps;

        private static readonly string[] CaveMapNames = { "CAVE", "ABB", "V13ENT", "ARCAVES", "GSTCAV", "KLARATCV", "KLATOXCV", "REDDTUN", "REDMTUN", "GECKTUNL", "MOUNTN", "BHRNDMTN" };
        private static readonly string[] CityMapNames = { "CITY", "VCTYDWTN" };

        private static bool IsBlocker(ProtoDatabase db, int pid) { return BuildingTemplate.IsBlocker(db, pid); }

        public static TerrainKits Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var kits = new TerrainKits();
            var byFamily = new Dictionary<string, CaveKit>();
            foreach (string name in vfs.ListMapNames())
            {
                string upper = name.ToUpperInvariant();
                bool cave = CaveMapNames.Any(p => upper.StartsWith(p)), city = CityMapNames.Any(p => upper.StartsWith(p));
                if (!cave && !city) continue;
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { continue; }
                if (cave) kits.CaveMaps++; else kits.CityMaps++;
                foreach (int e in map.PresentElevations())
                {
                    if (city)
                    {
                        foreach (MapObject o in map.Objects[e].Where(o => o.ObjectType == ObjectType.Scenery && IsRubble(db, art, o)))
                            kits.Rubble[o.Pid] = kits.Rubble.TryGetValue(o.Pid, out int c) ? c + 1 : 1;
                        continue;
                    }
                    kits.LearnCave(map, e, db, art, byFamily);
                }
            }
            kits.Caves.AddRange(byFamily.Values.Where(k => k.Pieces >= 20).OrderByDescending(k => k.Pieces));
            // Cave floor: only the main floor family (no grates or paving from the rooms next to the caves).
            foreach (CaveKit kit in kits.Caves)
            {
                Func<int, string> fam = t => t >= 0 && t < db.TileNames.Length ? TileBlend.Family(db.TileNames[t]) : "";
                string main = kit.Floor.GroupBy(kv => fam(kv.Key)).OrderByDescending(g => g.Sum(kv => kv.Value)).Select(g => g.Key).FirstOrDefault();
                int total = kit.Floor.Values.Sum();
                foreach (int t in kit.Floor.Keys.ToList()) if (fam(t) != main || kit.Floor[t] * 100 < total) kit.Floor.Remove(t);
            }
            return kits;
        }

        /// <summary>Loose scenery that is not a blocker, light marker, door or container: rocks, weeds, junk.</summary>
        private static bool IsRubble(ProtoDatabase db, GameArt art, MapObject o)
        {
            if (IsBlocker(db, o.Pid) || o.Pid == 0x0500000C || PidUtil.IsExitGrid(o.Pid)) return false;
            string a = Path.GetFileNameWithoutExtension(art.ResolveObjectArt(o.Fid) ?? "").ToLowerInvariant();
            if (a.Length == 0 || a.StartsWith("egg") || a.StartsWith("block") || a.StartsWith("black") || a.Contains("door")) return false;
            return db.TryGet(o.Pid, out ProtoInfo p) && p.Sid < 0;
        }

        private void LearnCave(FalloutMap map, int e, ProtoDatabase db, GameArt art, Dictionary<string, CaveKit> byFamily)
        {
            var blocked = new HashSet<int>();
            var pieces = new Dictionary<int, MapObject>();
            foreach (MapObject o in map.Objects[e])
            {
                if (o.Tile < 0) continue;
                if (o.ObjectType == ObjectType.Wall || IsBlocker(db, o.Pid)) blocked.Add(o.Tile);
                if (o.ObjectType == ObjectType.Wall && !IsBlocker(db, o.Pid)) pieces[o.Tile] = o;
            }
            uint[] tiles = map.Tiles[e];
            // Open floor: what the player can walk to from the map entrance. Rock tops look like floor but cannot be reached.
            if (e != map.EnteringElevation || map.EnteringTile < 0 || map.EnteringTile >= MapConstants.HexCount) return;
            var reach = new HashSet<int> { map.EnteringTile };
            var walk = new Queue<int>();
            walk.Enqueue(map.EnteringTile);
            while (walk.Count > 0)
                foreach (int n in HexLattice.Ring1(walk.Dequeue()))
                    if (!blocked.Contains(n) && (tiles[SquareOf(n)] & 0x0FFF) > 1 && reach.Add(n)) walk.Enqueue(n);
            if (reach.Count < 200) return;
            Func<int, bool> open = reach.Contains;
            var openSquares = new HashSet<int>(reach.Select(SquareOf));
            foreach (var kv in pieces)
            {
                string family = TileBlend.Family(Path.GetFileName(art.ResolveObjectArt(kv.Value.Fid) ?? ""));
                if (family.Length == 0) continue;
                if (!byFamily.TryGetValue(family, out CaveKit kit)) byFamily[family] = kit = new CaveKit { Family = family };
                kit.Pieces++;
                Count(kit, HexLattice.Signature(kv.Key, open), kv.Value.Pid);
                kit.PieceCount[kv.Value.Pid] = kit.PieceCount.TryGetValue(kv.Value.Pid, out int pc) ? pc + 1 : 1;
                for (int k = 0; k < HexLattice.Offsets.Length; k++)
                {
                    int n = HexLattice.Step(kv.Key, HexLattice.Offsets[k]);
                    if (n < 0 || !pieces.TryGetValue(n, out MapObject other)) continue;
                    if (!kit.Pairs.TryGetValue((kv.Value.Pid, k), out var d)) kit.Pairs[(kv.Value.Pid, k)] = d = new Dictionary<int, int>();
                    d[other.Pid] = d.TryGetValue(other.Pid, out int c) ? c + 1 : 1;
                }
            }
            // Edge hexes with only a blocker, and what floor and rocks the cave has.
            string main = pieces.Count == 0 ? "" : pieces.Values.GroupBy(o => TileBlend.Family(Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? ""))).OrderByDescending(g => g.Count()).First().Key;
            if (!byFamily.TryGetValue(main, out CaveKit mainKit)) return;
            foreach (int t in blocked)
                if (!pieces.ContainsKey(t) && HexLattice.Ring1(t).Any(open)) Count(mainKit, HexLattice.Signature(t, open), 0);
            // Floor tiles on the rock and in the open, by which of the 8 squares around are rock.
            for (int s = 0; s < 10000; s++)
            {
                int floor = (int)(tiles[s] & 0x0FFF);
                if (floor <= 1) continue;
                int mask = RockMask(s, q => !openSquares.Contains(q));
                Inc(openSquares.Contains(s) ? mainKit.FloorByMask : mainKit.RockByMask, mask, floor);
            }
            // Every rock hex near the open floor, with its piece (0 = blocker only), to copy runs of pieces from.
            int source = ++sources;
            foreach (int t in blocked)
            {
                int sig = HexLattice.Signature(t, open);
                if (sig == 0) continue;
                int pid = pieces.TryGetValue(t, out MapObject piece) && TileBlend.Family(Path.GetFileName(art.ResolveObjectArt(piece.Fid) ?? "")) == main ? piece.Pid : 0;
                mainKit.SampleAt[(source, t)] = mainKit.Samples.Count;
                if (!mainKit.SamplesBySig.TryGetValue(sig, out var list)) mainKit.SamplesBySig[sig] = list = new List<int>();
                list.Add(mainKit.Samples.Count);
                mainKit.Samples.Add(new Sample { Source = source, Tile = t, Sig = sig, Pid = pid });
            }
            for (int t = 0; t < MapConstants.HexCount; t += 2)
                if (open(t)) { int f = (int)(tiles[SquareOf(t)] & 0x0FFF); mainKit.Floor[f] = mainKit.Floor.TryGetValue(f, out int c) ? c + 1 : 1; }
            foreach (MapObject o in map.Objects[e].Where(o => o.ObjectType == ObjectType.Scenery && IsRubble(db, art, o)))
                mainKit.Rocks[o.Pid] = mainKit.Rocks.TryGetValue(o.Pid, out int c) ? c + 1 : 1;
        }

        private static readonly int[] Dx = { -1, 0, 1, -1, 1, -1, 0, 1 }, Dy = { -1, -1, -1, 0, 0, 1, 1, 1 };

        /// <summary>One bit per square around (8), set where the test is true; off the map counts as rock.</summary>
        public static int RockMask(int square, Func<int, bool> rock)
        {
            int mask = 0, x = square % 100, y = square / 100;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + Dx[k], ny = y + Dy[k];
                if (nx < 0 || ny < 0 || nx >= 100 || ny >= 100 || rock(ny * 100 + nx)) mask |= 1 << k;
            }
            return mask;
        }

        private static void Inc(Dictionary<int, Dictionary<int, int>> table, int mask, int tile)
        {
            if (!table.TryGetValue(mask, out var d)) table[mask] = d = new Dictionary<int, int>();
            d[tile] = d.TryGetValue(tile, out int c) ? c + 1 : 1;
        }

        /// <summary>A tile for this rock pattern: from the same pattern in the originals, or the nearest one.</summary>
        public static int ByMask(Dictionary<int, Dictionary<int, int>> table, int mask, Random random, int fallback)
        {
            Dictionary<int, int> best = null;
            int bestD = int.MaxValue;
            foreach (var kv in table)
            {
                int d = BitCount(kv.Key ^ mask);
                if (d < bestD || (d == bestD && kv.Value.Values.Sum() > best.Values.Sum())) { bestD = d; best = kv.Value; }
            }
            if (best == null) return fallback;
            int total = best.Values.Sum();
            var usable = best.Where(kv => kv.Value * 10 >= total).ToDictionary(kv => kv.Key, kv => kv.Value);
            return Weighted(usable.Count > 0 ? usable : best, random, fallback);
        }

        private static void Count(CaveKit kit, int sig, int pid)
        {
            if (!kit.BySignature.TryGetValue(sig, out var d)) kit.BySignature[sig] = d = new Dictionary<int, int>();
            d[pid] = d.TryGetValue(pid, out int c) ? c + 1 : 1;
        }

        /// <summary>The floor square a hex stands on.</summary>
        public static int SquareOf(int tile)
        {
            return (tile / 400) * MapConstants.SquareWidth + (tile % 200) / 2;
        }

        private static int BitCount(int v) { int c = 0; while (v != 0) { c += v & 1; v >>= 1; } return c; }

        /// <summary>
        /// The piece for an edge hex (0 = only a blocker): among the pieces the original caves use for the nearest
        /// edge shapes, the one that best fits the pieces already placed around it.
        /// </summary>
        public static int PieceFor(CaveKit kit, int tile, int sig, Dictionary<int, int> placed, Random random)
        {
            var candidates = new Dictionary<int, double>();
            foreach (var kv in kit.BySignature.Select(kv => (kv, d: Distance(kv.Key, sig))).OrderBy(x => x.d).ThenByDescending(x => x.kv.Value.Values.Sum()).Take(4))
            {
                double total = kv.kv.Value.Values.Sum(), weight = 1.0 / (1 + kv.d);
                foreach (var pc in kv.kv.Value) candidates[pc.Key] = (candidates.TryGetValue(pc.Key, out double w) ? w : 0) + weight * pc.Value / total;
            }
            if (candidates.Count == 0) return 0;
            int best = 0;
            double bestScore = double.MinValue;
            foreach (var c in candidates)
            {
                double score = Math.Log(c.Value + 1e-3);
                for (int k = 0; k < HexLattice.Offsets.Length; k++)
                {
                    int n = HexLattice.Step(tile, HexLattice.Offsets[k]);
                    if (n < 0 || !placed.TryGetValue(n, out int other) || other == 0) continue;
                    // How often the original caves have this piece (or no piece) at this place beside the neighbour.
                    double occ = kit.PieceCount.TryGetValue(other, out int oc) ? oc : 1;
                    kit.Pairs.TryGetValue((other, Opposite(k)), out var d);
                    double all = d != null ? d.Values.Sum() : 0;
                    double p = c.Key == 0 ? Math.Max(0.02, 1 - all / occ) : ((d != null && d.TryGetValue(c.Key, out int cnt) ? cnt : 0) + 0.05) / (occ + 1);
                    score += Math.Log(p) * (k < 6 ? 1.0 : 0.5);
                }
                score += random.NextDouble() * 0.3;
                if (score > bestScore) { bestScore = score; best = c.Key; }
            }
            return best;
        }

        /// <summary>
        /// The original rock hex to copy for a hex: going on along the original cave from the hexes already copied
        /// when its shape still fits, else the closest shape anywhere. This keeps runs of pieces that belong together.
        /// </summary>
        public static Sample Choose(CaveKit kit, int tile, int sig, Dictionary<int, Sample> chosen, Random random)
        {
            Sample best = null;
            double bestScore = double.MaxValue;
            for (int k = 0; k < HexLattice.Offsets.Length; k++)
            {
                int n = HexLattice.Step(tile, HexLattice.Offsets[k]);
                if (n < 0 || !chosen.TryGetValue(n, out Sample from)) continue;
                int src = HexLattice.Step(from.Tile, HexLattice.Offsets[Opposite(k)]);
                if (src < 0 || !kit.SampleAt.TryGetValue((from.Source, src), out int idx)) continue;
                Sample s = kit.Samples[idx];
                double score = Distance(s.Sig, sig) - (k < 6 ? 3.0 : 1.5);
                if (score < bestScore) { bestScore = score; best = s; }
            }
            int bestKey = 0, bestDistance = int.MaxValue;
            foreach (int key in kit.SamplesBySig.Keys)
            {
                int d = Distance(key, sig);
                if (d < bestDistance) { bestDistance = d; bestKey = key; }
            }
            if (bestDistance < bestScore && kit.SamplesBySig.TryGetValue(bestKey, out var list))
                best = kit.Samples[list[random.Next(list.Count)]];
            return best;
        }

        private static int Distance(int a, int b) { int diff = a ^ b; return BitCount(diff & 0x3F) * 3 + BitCount(diff >> 6); }

        private static int Opposite(int k)
        {
            var o = HexLattice.Offsets[k];
            for (int i = 0; i < HexLattice.Offsets.Length; i++) if (HexLattice.Offsets[i] == -o) return i;
            return k;
        }

        public static int Weighted(Dictionary<int, int> counts, Random random, int fallback)
        {
            if (counts.Count == 0) return fallback;
            int roll = random.Next(counts.Values.Sum());
            foreach (var kv in counts) { roll -= kv.Value; if (roll < 0) return kv.Key; }
            return fallback;
        }
    }
}
