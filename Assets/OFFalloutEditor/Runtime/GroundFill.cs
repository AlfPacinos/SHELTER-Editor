using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Makes the floor of a whole level. The result has one number for each square: a tile, no tile, or Keep. The map itself
    /// is not touched here.
    /// </summary>
    public static class GroundFill
    {
        public const int Keep = -1, MaxAmount = 35;
        /// <summary>Patches from this many squares on are large, and small under the other one.</summary>
        private const int Large = 100, Small = 25;
        /// <summary>How far from a road the new ground may change to join it.</summary>
        private const int Near = 5;

        public static int Floor(uint value) { return (int)(value & 0x0FFF); }
        public static bool IsEmpty(uint value) { return Floor(value) <= MapConstants.NoTile; }

        public static int[] Pattern(uint[] now, FloorPattern pattern, bool onlyEmpty)
        {
            return Enumerable.Range(0, now.Length).Select(s => onlyEmpty && !IsEmpty(now[s]) ? Keep : pattern.At(s)).ToArray();
        }

        /// <summary>The floor of another level, each square in its own place. When it replaces, its empty squares become empty here too.</summary>
        public static int[] Copy(uint[] now, uint[] from, bool onlyEmpty)
        {
            return Enumerable.Range(0, now.Length).Select(s => onlyEmpty && (!IsEmpty(now[s]) || IsEmpty(from[s])) ? Keep : IsEmpty(from[s]) ? MapConstants.NoTile : Floor(from[s])).ToArray();
        }

        /// <summary>
        /// Gives the filled squares beside roads and sidewalks that were there the broken edges of the game. The tiles hold the
        /// finished fill; floor says which squares are new. Returns the squares changed.
        /// </summary>
        public static int JoinRoads(uint[] tiles, int[] floor, RoadTiles roads, SandBlock sand, int seed)
        {
            var painter = new RoadPainter(roads, sand, tiles, new Random(seed));
            for (int s = 0; s < floor.Length; s++)
            {
                if (floor[s] != Keep) continue;
                string corners = roads.CornersOf(Floor(tiles[s]));
                if (corners == null || RoadTiles.AllGround(corners)) continue;
                // Only the squares near what was there: a whole level would take too long while a slider is dragged.
                for (int y = Math.Max(0, s / 100 - Near); y <= Math.Min(99, s / 100 + Near); y++)
                    for (int x = Math.Max(0, s % 100 - Near); x <= Math.Min(99, s % 100 + Near); x++)
                        if (floor[y * 100 + x] != Keep) painter.Join(y * 100 + x);
            }
            painter.Lay();
            return painter.Finish().Count;
        }

        /// <summary>
        /// Lined-up desert with whole patches of rough ground on it. A patch moves by steps of 10 squares, and all squares
        /// around it stay lined-up sand. So every joint, corners included, is the one of the original map.
        /// </summary>
        public static int[] Desert(uint[] now, GroundLibrary lib, int seed, int amount, bool onlyEmpty)
        {
            return Desert(now, lib, seed, amount, onlyEmpty, GroundLibrary.PlaceOf(lib.Sand, now, out _, out _), null);
        }

        /// <summary>The same, with the desert picture at a known place. The list gets each patch and the square it is counted from.</summary>
        public static int[] Desert(uint[] now, GroundLibrary lib, int seed, int amount, bool onlyEmpty, (int x, int y) place, List<(GroundPatch patch, int x, int y)> laidAt)
        {
            var floor = new int[now.Length];
            var closed = new bool[now.Length];   // no patch may cover this square
            var foreign = new bool[now.Length];  // no patch may stand beside this square either
            int free = 0;
            for (int s = 0; s < now.Length; s++)
            {
                int sand = lib.Sand.TileAt(s, place);
                bool keep = onlyEmpty && !IsEmpty(now[s]);
                floor[s] = keep ? Keep : sand;
                closed[s] = keep;
                foreign[s] = keep && Floor(now[s]) != sand;
                if (!keep) free++;
            }
            int target = free * Math.Max(0, Math.Min(MaxAmount, amount)) / 100;
            if (target == 0 || lib.Patches.Count == 0) return floor;

            var random = new Random(seed);
            var used = new Dictionary<int, int>();
            int left = target;
            // Large ones first, while there is room; then smaller ones between them. Each size gets a share of the area.
            left -= Lay(p => p.Count >= Large, target * 45 / 100, target);
            left -= Lay(p => p.Count >= Small && p.Count < Large, target * 35 / 100, left);
            left -= Lay(p => p.Count < Small, target * 12 / 100, left);
            Lay(p => true, left, left);
            return floor;

            int Lay(Func<GroundPatch, bool> size, int share, int most)
            {
                List<GroundPatch> list = lib.Patches.Where(size).ToList();
                int laid = 0;
                while (laid < share && list.Count > 0)
                {
                    // The least used shapes go first, so the same shape does not come back soon.
                    list.RemoveAll(p => p.Count > most - laid);
                    if (list.Count == 0) break;
                    int least = list.Min(Uses);
                    List<GroundPatch> next = list.Where(p => Uses(p) == least).ToList();
                    GroundPatch patch = next[random.Next(next.Count)];
                    if (!TryLay(patch)) { list.Remove(patch); continue; }
                    used[patch.Shape] = least + 1;
                    laid += patch.Count;
                }
                return laid;
            }

            int Uses(GroundPatch p) { return used.TryGetValue(p.Shape, out int n) ? n : 0; }

            bool TryLay(GroundPatch p)
            {
                var spots = new List<(int x, int y)>();
                for (int y = -place.y; y + p.H <= MapConstants.SquareWidth; y += SandBlock.Size)
                    for (int x = -place.x; x + p.W <= MapConstants.SquareWidth; x += SandBlock.Size)
                        if (x + p.MinX >= 0 && y + p.MinY >= 0) spots.Add((x, y));
                while (spots.Count > 0)
                {
                    int at = random.Next(spots.Count);
                    (int x, int y) = spots[at];
                    spots.RemoveAt(at);
                    if (!Fits(p, x, y)) continue;
                    for (int i = 0; i < p.Count; i++)
                    {
                        int s = (y + p.Y[i]) * MapConstants.SquareWidth + x + p.X[i];
                        floor[s] = p.Tiles[i];
                        closed[s] = foreign[s] = true;
                    }
                    laidAt?.Add((p, x, y));
                    return true;
                }
                return false;
            }

            bool Fits(GroundPatch p, int x, int y)
            {
                for (int i = 0; i < p.Count; i++) if (closed[(y + p.Y[i]) * MapConstants.SquareWidth + x + p.X[i]]) return false;
                foreach ((int rx, int ry) in p.Ring)
                {
                    int sx = x + rx, sy = y + ry;
                    if (sx >= 0 && sy >= 0 && sx < MapConstants.SquareWidth && sy < MapConstants.SquareWidth && foreign[sy * MapConstants.SquareWidth + sx]) return false;
                }
                return true;
            }
        }
    }
}
