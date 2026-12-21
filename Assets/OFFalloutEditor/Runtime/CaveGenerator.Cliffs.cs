using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Cliffs drawn whole across the seams between copied blocks, and no small rock islands in the floor.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>A copied cliff piece: where it came from in the original, and how far it moved.</summary>
        internal struct CliffCopy { public int Source, From, Delta, Step; }

        /// <summary>Where a cut cliff could not be finished, its cut end is taken back, up to three pieces, so the row ends cleanly.</summary>
        private static int TrimCutCliffs(FalloutMap map, int elevation, Kit kit, List<CliffCopy> copies)
        {
            int removed = 0;
            for (int round = 0; round < 3; round++)
            {
                var walls = map.Objects[elevation].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Wall).GroupBy(o => o.Tile).ToDictionary(g => g.Key, g => g.First());
                var cut = new List<MapObject>();
                foreach (CliffCopy c in copies)
                {
                    if (!walls.TryGetValue(c.From + c.Delta, out MapObject piece) || kit.Keep.Contains(CaveBrush.SquareOf(piece.Tile))) continue;
                    bool open = HexLattice.Ring1(c.From).Any(n => kit.WallAt.ContainsKey((c.Source, n)) && n + c.Delta >= 0 && n + c.Delta < MapConstants.HexCount && !walls.ContainsKey(n + c.Delta));
                    if (open) cut.Add(piece);
                }
                if (cut.Count == 0) break;
                foreach (MapObject piece in cut.Distinct()) { map.RemoveObject(piece); removed++; }
            }
            return removed;
        }

        /// <summary>Cliff pieces of the original that stand right beside a copied piece but are missing from the map: gaps in a cliff.</summary>
        internal static int CountCliffGaps(FalloutMap map, int elevation, Kit kit, List<CliffCopy> copies)
        {
            var wallAt = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Wall).Select(o => o.Tile));
            var gaps = new HashSet<int>();
            foreach (CliffCopy c in copies)
            {
                if (!wallAt.Contains(c.From + c.Delta)) continue;
                foreach (int n in HexLattice.Ring1(c.From))
                {
                    int t = n + c.Delta;
                    if (kit.WallAt.ContainsKey((c.Source, n)) && t >= 0 && t < MapConstants.HexCount && t % 200 - n % 200 == ((c.Delta % 200) + 300) % 200 - 100 && !wallAt.Contains(t)) gaps.Add(t);
                }
            }
            return gaps.Count;
        }

        /// <summary>
        /// A cliff in the original is a row of pieces side by side. Where a block seam cut the row, the missing pieces of
        /// the original are copied in too, as long as they stand on rock, not on floor. Returns the pieces added.
        /// </summary>
        private static int FinishCliffs(FalloutMap map, int elevation, Kit kit, List<CliffCopy> copies, HashSet<int> open)
        {
            var wallAt = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Wall).Select(o => o.Tile));
            var todo = new Queue<CliffCopy>(copies);
            int added = 0, guard = 0;
            while (todo.Count > 0 && guard++ < 20000)
            {
                CliffCopy c = todo.Dequeue();
                foreach (int n in HexLattice.Ring1(c.From).Concat(HexLattice.Ring1(c.From).SelectMany(HexLattice.Ring1)).Distinct())
                {
                    if (!kit.WallAt.TryGetValue((c.Source, n), out MapObject original)) continue;
                    int target = n + c.Delta;
                    if (target < 0 || target >= MapConstants.HexCount || wallAt.Contains(target)) continue;
                    // The move is whole squares: the column must not wrap round the edge of the map.
                    if (target % 200 - n % 200 != ((c.Delta % 200) + 300) % 200 - 100) continue;
                    // Only cliffs at the edge of the floor, and only a few pieces on from the cut.
                    int ts = CaveBrush.SquareOf(target);
                    if ((open.Contains(ts) && Near8(ts).All(open.Contains)) || !Near8(ts).Concat(new[] { ts }).Any(open.Contains) || c.Step >= 4) continue;
                    MapObject copy = original.Clone();
                    copy.Tile = target;
                    copy.Elevation = elevation;
                    copy.Id = map.AllocateObjectId();
                    copy.Sid = -1;
                    copy.ScriptIndex = -1;
                    map.Objects[elevation].Add(copy);
                    wallAt.Add(target);
                    added++;
                    todo.Enqueue(new CliffCopy { Source = c.Source, From = n, Delta = c.Delta, Step = c.Step + 1 });
                    copies.Add(new CliffCopy { Source = c.Source, From = n, Delta = c.Delta, Step = c.Step + 1 });
                }
            }
            return added;
        }

        /// <summary>Rock pockets of up to eight squares with floor all round become floor, with their cliffs and rocks taken away.</summary>
        private static int FillIslands(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, HashSet<int> open)
        {
            int filled = 0;
            var seen = new HashSet<int>();
            for (int s = 0; s < 10000; s++)
            {
                if (open.Contains(s) || seen.Contains(s)) continue;
                var pocket = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(s);
                seen.Add(s);
                bool small = true;
                while (queue.Count > 0)
                {
                    int p = queue.Dequeue();
                    pocket.Add(p);
                    if (pocket.Count > 8) small = false;
                    foreach (int n in Near(p)) if (!open.Contains(n) && seen.Add(n)) queue.Enqueue(n);
                }
                if (!small || pocket.Any(kit.Keep.Contains) || pocket.Any(p => p % 100 == 0 || p % 100 == 99 || p < 100 || p >= 9900)) continue;
                foreach (int p in pocket)
                {
                    OpenSquareFloor(map, elevation, db, kit, p);
                    open.Add(p);
                    filled++;
                }
            }
            return filled;
        }

        /// <summary>Cliff pieces in the middle of the floor (floor on every side of their square) and cliff pieces with no other cliff piece within two hexes go.</summary>
        private static int RemoveStrayCliffs(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, HashSet<int> open)
        {
            var walls = map.Objects[elevation].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid)).ToList();
            var wallHexes = new HashSet<int>(walls.Select(o => o.Tile));
            int removed = 0;
            foreach (MapObject w in walls)
            {
                int s = CaveBrush.SquareOf(w.Tile);
                if (kit.Keep.Contains(s)) continue;
                // In the floor: floor all round, or floor on two opposite sides (a cliff splitting a passage).
                bool inFloor = open.Contains(s) && Near8(s).All(open.Contains);
                bool alone = !HexLattice.Ring1(w.Tile).Concat(HexLattice.Ring1(w.Tile).SelectMany(HexLattice.Ring1)).Any(n => n != w.Tile && wallHexes.Contains(n));
                if (!inFloor && !alone) continue;
                map.RemoveObject(w);
                wallHexes.Remove(w.Tile);
                removed++;
            }
            return removed;
        }

        /// <summary>Rocks and cliff pieces standing deep in the rock, with no floor within two squares, are never seen next to the cave: they go.</summary>
        private static int RemoveFarPieces(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, HashSet<int> open)
        {
            bool Near(int s) { for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int x = s % 100 + dx, y = s / 100 + dy; if (x >= 0 && y >= 0 && x < 100 && y < 100 && open.Contains(y * 100 + x)) return true; } return false; }
            var far = map.Objects[elevation].Where(o => o.Tile >= 0 && CaveBrush.Removable(db, o) && !BuildingTemplate.IsBlocker(db, o.Pid) && !kit.Keep.Contains(CaveBrush.SquareOf(o.Tile)) && !Near(CaveBrush.SquareOf(o.Tile))).ToList();
            foreach (MapObject o in far) map.RemoveObject(o);
            return far.Count;
        }

        public static bool Splits(int s, ICollection<int> open)
        {
            int x = s % 100;
            bool ns = s >= 100 && s < 9900 && open.Contains(s - 100) && open.Contains(s + 100);
            bool ew = x > 0 && x < 99 && open.Contains(s - 1) && open.Contains(s + 1);
            return ns || ew;
        }

        private static IEnumerable<int> Near8(int s)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = s % 100 + dx, y = s / 100 + dy;
                    if ((dx != 0 || dy != 0) && x >= 0 && y >= 0 && x < 100 && y < 100) yield return y * 100 + x;
                }
        }

        private static IEnumerable<int> Near(int s)
        {
            if (s % 100 > 0) yield return s - 1;
            if (s % 100 < 99) yield return s + 1;
            if (s >= 100) yield return s - 100;
            if (s < 9900) yield return s + 100;
        }

        /// <summary>Turns one square into plain cave floor: the most common floor of the style, with its walls and rocks taken away.</summary>
        private static void OpenSquareFloor(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, int square)
        {
            map.Tiles[elevation][square] = ((uint)MapConstants.NoTile << 16) | (uint)kit.FloorTile;
            var hexes = new HashSet<int>(CaveBrush.HexesOfSquare(square));
            foreach (MapObject gone in map.Objects[elevation].Where(o => hexes.Contains(o.Tile) && CaveBrush.Removable(db, o)).ToList()) map.RemoveObject(gone);
        }
    }
}
