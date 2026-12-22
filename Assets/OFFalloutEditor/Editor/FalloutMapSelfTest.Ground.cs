using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for Fill the ground: what is learned from the game, and that every joint is one of the game's own.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static int FloorAt(uint[] tiles, int s) { return (int)(tiles[s] & 0x0FFF); }

        private static void TestGround(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var watch = Stopwatch.StartNew();
            GroundLibrary lib = GroundLibrary.Learn(vfs, db);
            long ms = watch.ElapsedMilliseconds;
            Check(lib.Sand.Ready && lib.DesertLevels >= 100 && lib.Patches.Count >= 50 && lib.Patches.Any(p => p.Count >= 150) && lib.Patches.Count(p => p.Count < 25) >= 20,
                "Ground: " + lib.Patches.Count + " clean closed patches of rough ground in " + lib.Patches.Select(p => p.Shape).Distinct().Count() + " shapes (up to " + lib.Patches.Max(p => p.Count) + " squares) are learned from " + lib.DesertLevels + " desert levels in " + ms + " ms");
            var originals = new Dictionary<(string, int), List<uint[]>>();
            foreach ((string name, byte[] data) in vfs.EveryArchiveMap())
            {
                FalloutMap m = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                for (int e = 0; e < MapConstants.ElevationCount; e++)
                {
                    if (!m.HasElevation(e)) continue;
                    if (!originals.TryGetValue((name, e), out List<uint[]> versions)) originals[(name, e)] = versions = new List<uint[]>();
                    versions.Add(m.Tiles[e]);
                }
            }
            var names = new ArtNames(db, art);
            TestGroundPatterns(names, lib, originals.Values.SelectMany(v => v).ToList());
            TestDesertJoints(lib, originals);
            TestMovedDesert(lib, originals);
            TestGroundKeepsFloor(lib);
            TestSavedGround(names, originals[("klagraz.map", 0)][0]);
            TestGroundEditor(vfs, db, art, lib);
            var blend = new TileBlend(db.TileNames);
            foreach (uint[] tiles in originals.Values.SelectMany(v => v)) blend.Add(tiles);
            TestGroundJoins(blend, lib, art);
            TestJoinUndo(db, art, blend, lib);
        }

        /// <summary>
        /// Squares that are not as in the game: neither lined-up sand, nor part of a patch that stands in an original map with
        /// the same squares all around it, corners included.
        /// </summary>
        private static int DesertFaults(uint[] tiles, GroundLibrary lib, Dictionary<(string, int), List<uint[]>> originals, out int patches, out int inPatches)
        {
            (int x, int y) place = GroundLibrary.PlaceOf(lib.Sand, tiles, out _, out _);
            var bySquares = lib.Patches.ToLookup(p => p.Count);
            var done = new bool[tiles.Length];
            int faults = patches = inPatches = 0;
            for (int start = 0; start < tiles.Length; start++)
            {
                if (done[start] || FloorAt(tiles, start) == lib.Sand.TileAt(start, place)) continue;
                var piece = new List<int> { start };
                done[start] = true;
                for (int i = 0; i < piece.Count; i++)
                    foreach (int n in Around(piece[i]))
                        if (!done[n] && FloorAt(tiles, n) != lib.Sand.TileAt(n, place)) { done[n] = true; piece.Add(n); }
                List<int> all = piece.SelectMany(Around).Distinct().ToList();
                int x0 = piece.Min(s => s % 100), y0 = piece.Min(s => s / 100);
                bool found = bySquares[piece.Count].Any(p =>
                {
                    int dx = p.FromX + p.MinX - x0, dy = p.FromY + p.MinY - y0;
                    return originals[(p.Map, p.Level)].Any(from => all.All(s =>
                    {
                        int x = s % 100 + dx, y = s / 100 + dy;
                        return x >= 0 && y >= 0 && x < 100 && y < 100 && FloorAt(from, y * 100 + x) == FloorAt(tiles, s);
                    }));
                });
                if (!found) faults += piece.Count;
                else { patches++; inPatches += piece.Count; }
            }
            return faults;
        }

        /// <summary>A square and its up to eight neighbours.</summary>
        private static IEnumerable<int> Around(int s)
        {
            for (int y = Math.Max(0, s / 100 - 1); y <= Math.Min(99, s / 100 + 1); y++)
                for (int x = Math.Max(0, s % 100 - 1); x <= Math.Min(99, s % 100 + 1); x++) yield return y * 100 + x;
        }

        private static uint[] AsTiles(int[] floor) { return floor.Select(t => 0x00010000u | (uint)Math.Max(1, t)).ToArray(); }

        private static void TestDesertJoints(GroundLibrary lib, Dictionary<(string, int), List<uint[]>> originals)
        {
            uint[] empty = FalloutMap.CreateEmptyTileBlock();
            int faults = 0, holes = 0;
            var report = new List<string>();
            bool amounts = true, mixed = true;
            var watch = new Stopwatch();
            foreach (int amount in new[] { 0, 10, 20, 35 })
            {
                var covers = new List<double>();
                for (int seed = 1; seed <= 8; seed++)
                {
                    watch.Start();
                    int[] floor = GroundFill.Desert(empty, lib, seed, amount, true);
                    watch.Stop();
                    holes += floor.Count(t => t <= 1);
                    faults += DesertFaults(AsTiles(floor), lib, originals, out int patches, out int inPatches);
                    covers.Add(inPatches / 100.0);
                    if (amount >= 20) mixed &= patches >= 12;
                }
                amounts &= covers.All(c => c <= amount && c >= amount * 0.85);
                report.Add(amount + "%: " + covers.Min().ToString("0.0") + " to " + covers.Max().ToString("0.0"));
            }
            Check(faults == 0 && holes == 0, "Ground: in 32 generated deserts every joint and corner is lined-up sand or stands so in an original map (" + faults + " faults, " + holes + " holes, " + watch.ElapsedMilliseconds / 32 + " ms each)");
            Check(amounts && mixed, "Ground: the amount of rough patches is what was asked, in many patches (" + string.Join(", ", report) + ")");

            int[] a = GroundFill.Desert(empty, lib, 5, 20, true), again = GroundFill.Desert(empty, lib, 5, 20, true), other = GroundFill.Desert(empty, lib, 6, 20, true);
            Check(a.SequenceEqual(again) && a.Zip(other, (p, q) => p != q ? 1 : 0).Sum() > 500, "Ground: one seed gives the same ground each time, another seed another one");

            // The check itself must see a bad joint: a block of sand moved by one square.
            uint[] plain = AsTiles(GroundFill.Desert(empty, lib, 1, 0, true)), bad = (uint[])plain.Clone();
            for (int y = 40; y < 60; y++) for (int x = 40; x < 60; x++) bad[y * 100 + x] = plain[y * 100 + x + 1];
            int seen = DesertFaults(bad, lib, originals, out _, out _), before = DesertFaults(plain, lib, originals, out _, out _);
            Check(before == 0 && seen > 200, "Ground: 20 x 20 squares of sand moved by one square are found as a fault (" + seen + " squares)");
        }

        private static void TestMovedDesert(GroundLibrary lib, Dictionary<(string, int), List<uint[]>> originals)
        {
            int levels = 0, holes = 0, wrong = 0, faults = 0;
            foreach (uint[] tiles in originals.OrderBy(o => o.Key.Item1, StringComparer.Ordinal).SelectMany(o => o.Value))
            {
                (int x, int y) place = GroundLibrary.PlaceOf(lib.Sand, tiles, out float match, out int count);
                if (place == (0, 0) || match < 0.95f || count < 2000) continue;
                levels++;
                // Cut 20 x 20 squares out of the sand and fill them again.
                bool Sand(int s) { return FloorAt(tiles, s) == lib.Sand.TileAt(s, place); }
                int best = Enumerable.Range(0, 64).Select(i => i / 8 * 1000 + i % 8 * 10).OrderByDescending(c => Enumerable.Range(0, 400).Count(i => Sand(c + i / 20 * 100 + i % 20))).First();
                uint[] cut = (uint[])tiles.Clone();
                List<int> hole = Enumerable.Range(0, 400).Select(i => best + i / 20 * 100 + i % 20).ToList();
                foreach (int s in hole) cut[s] = MapConstants.EmptySquare;
                int[] floor = GroundFill.Desert(cut, lib, 1, 0, true);
                List<int> was = hole.Where(Sand).ToList();
                holes += was.Count;
                wrong += was.Count(s => floor[s] != FloorAt(tiles, s)) + Enumerable.Range(0, 10000).Except(hole).Count(s => floor[s] != GroundFill.Keep && !GroundFill.IsEmpty(tiles[s]));
                // Only a small piece of the moved desert is left: patches must follow it too.
                uint[] corner = FalloutMap.CreateEmptyTileBlock();
                foreach (int s in was.Where(s => s % 100 % 20 < 6 && s / 100 % 20 < 6)) corner[s] = tiles[s];
                if (corner.Count(v => !GroundFill.IsEmpty(v)) < 12) continue;
                int[] rest = GroundFill.Desert(corner, lib, levels, 20, true);
                faults += DesertFaults(AsTiles(rest.Select((t, s) => t == GroundFill.Keep ? FloorAt(corner, s) : t).ToArray()), lib, originals, out _, out _);
                if (GroundLibrary.PlaceOf(lib.Sand, corner, out _, out _) != place) faults++;
            }
            Check(levels >= 5 && holes > 1000 && wrong == 0 && faults == 0, "Ground: on " + levels + " original levels whose desert is moved, a hole gets back the same " + holes + " tiles, and patches follow the move (" + wrong + " wrong, " + faults + " faults)");
        }

        private static void TestGroundPatterns(ArtNames names, GroundLibrary lib, List<uint[]> levels)
        {
            List<FloorPattern> patterns = GroundPatterns.For(names);
            var own = new HashSet<int>(patterns.SelectMany(p => p.Tiles));
            var right = new HashSet<(int, int)>();
            var down = new HashSet<(int, int)>();
            foreach (uint[] t in levels)
                for (int s = 0; s < 10000; s++)
                {
                    int tile = FloorAt(t, s);
                    if (!own.Contains(tile)) continue;
                    if (s % 100 < 99) right.Add((tile, FloorAt(t, s + 1)));
                    if (s < 9900) down.Add((tile, FloorAt(t, s + 100)));
                }
            int Unseen(FloorPattern p) { return Enumerable.Range(0, 10000).Count(s => (s % 100 < 99 && !right.Contains((p.At(s), p.At(s + 1)))) || (s < 9900 && !down.Contains((p.At(s), p.At(s + 100))))); }
            List<string> bad = patterns.Where(p => Unseen(p) > 0).Select(p => p.Name).ToList();
            Check(patterns.Count == 11 && bad.Count == 0, "Ground: the " + patterns.Count + " ready-made floors join only tiles that lie side by side in the game" + (bad.Count > 0 ? " UNSEEN in " + string.Join(", ", bad) : ""));

            // Tiles that fit in pairs can still make a wrong picture: the block must be the one the game lays most.
            List<string> unlike = patterns.Where(p => p.W > 1 && p.W < 10 && !IsUsualBlock(p, levels)).Select(p => p.Name).ToList();
            Check(unlike.Count == 0, "Ground: each small block that repeats is the one the game's maps lay most often" + (unlike.Count > 0 ? " NOT " + string.Join(", ", unlike) : ""));

            // Rough ground: the whole picture against the levels that are mostly made of it.
            FloorPattern rough = patterns.First(p => p.Name == GroundPatterns.RoughGround);
            int inLine = 0, many = 0, large = 0, whole = 0;
            var votes = Enumerable.Range(0, 100).Select(i => new Dictionary<int, int>()).ToArray();
            foreach (uint[] t in levels)
            {
                List<int> stony = Enumerable.Range(0, 10000).Where(s => rough.Has(FloorAt(t, s))).ToList();
                (int x, int y) place = GroundLibrary.PlaceOf(lib.Sand, t, out float match, out int count);
                if (stony.Count < 500 || count < 200 || match < 0.8f) continue;
                int Fits(int x, int y) { rough.Move = (x, y); return stony.Count(s => rough.At(s) == FloorAt(t, s)); }
                many++;
                int here = Fits(place.x, place.y);
                if (Enumerable.Range(0, 100).All(o => (o % 10, o / 10) == place || Fits(o % 10, o / 10) < here)) inLine++;
                // Small patches are mostly edge tiles; large ones show the picture itself.
                if (stony.Count < 1500) continue;
                large++;
                if (here > stony.Count * 0.9) whole++;
                foreach (int s in stony)
                {
                    Dictionary<int, int> v = votes[(s / 100 + place.y) % 10 * 10 + (s % 100 + place.x) % 10];
                    v[FloorAt(t, s)] = v.TryGetValue(FloorAt(t, s), out int c) ? c + 1 : 1;
                }
            }
            int unlikeCells = Enumerable.Range(0, 100).Count(i => votes[i].OrderByDescending(v => v.Value).First().Key != rough.Tiles[i]);
            Check(many >= 100 && inLine >= many * 0.97 && large >= 5 && whole == large && unlikeCells == 0, "Ground: of 100 places for the rough ground picture, the desert's own place fits best on " + inLine + " of " + many + " levels; it is the game's picture on all " + whole + " of " + large + " levels with much of it (" + unlikeCells + " of 100 places differ)");
        }

        /// <summary>True when the block, begun at any of its squares, is the most common one of its size among these tiles.</summary>
        private static bool IsUsualBlock(FloorPattern p, List<uint[]> levels)
        {
            int[] kinds = p.Tiles.Distinct().ToArray();
            int Key(Func<int, int> tileAt, int s)
            {
                int key = 0;
                for (int i = 0; i < p.W * p.H; i++)
                {
                    int kind = Array.IndexOf(kinds, tileAt(s + i / p.W * 100 + i % p.W));
                    if (kind < 0) return -1;
                    key = key * 4 + kind;
                }
                return key;
            }
            var count = new Dictionary<int, int>();
            foreach (uint[] t in levels)
                for (int s = 0; s < 10000; s++)
                {
                    if (s % 100 + p.W > 100 || s / 100 + p.H > 100) continue;
                    int key = Key(q => FloorAt(t, q), s);
                    if (key >= 0) count[key] = count.TryGetValue(key, out int c) ? c + 1 : 1;
                }
            var own = new HashSet<int>(Enumerable.Range(0, p.W * p.H).Select(i => Key(p.At, i / p.W * 100 + i % p.W)));
            // Its shifts come first, all of them, before any other block.
            return count.OrderByDescending(c => c.Value).Take(own.Count).All(c => own.Contains(c.Key));
        }
    }
}
