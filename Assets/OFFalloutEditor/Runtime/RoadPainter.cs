using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Paints roads, sidewalks and earth on a level. It sets what lies at the corners of the squares, reads the rest from the map,
    /// and then gives every square touched the tile that fits its four corners.
    /// </summary>
    public sealed class RoadPainter
    {
        private const int Across = 101;
        private readonly RoadTiles table;
        private readonly SandBlock sand;
        private readonly uint[] tiles;
        private readonly Random random;
        /// <summary>The kind painted on a square: R, C, E or D.</summary>
        private readonly Dictionary<int, char> painted = new Dictionary<int, char>();
        private readonly Dictionary<int, char> now = new Dictionary<int, char>(), before = new Dictionary<int, char>();
        /// <summary>Squares that get this very tile. The squares beside them are made to fit.</summary>
        private readonly Dictionary<int, int> kept = new Dictionary<int, int>();
        /// <summary>Squares left without a tile that fits all four corners.</summary>
        public int Misfits { get; private set; }

        public RoadPainter(RoadTiles table, SandBlock sand, uint[] tiles, Random random)
        {
            this.table = table; this.sand = sand; this.tiles = tiles; this.random = random;
        }

        public static int Corner(int x, int y) { return y * Across + x; }
        private static bool OnMap(int corner, int dx, int dy) { int x = corner % Across + dx, y = corner / Across + dy; return x >= 0 && y >= 0 && x <= 100 && y <= 100; }
        private static int CornerOf(int square, int k) { return Corner(square % 100 + k % 2, square / 100 + k / 2); }

        /// <summary>The squares round a corner, with which of their corners it is.</summary>
        private static IEnumerable<(int square, int k)> Around(int corner)
        {
            int x = corner % Across, y = corner / Across;
            for (int k = 0; k < 4; k++)
            {
                int sx = x - k % 2, sy = y - k / 2;
                if (sx >= 0 && sy >= 0 && sx < 100 && sy < 100) yield return (sy * 100 + sx, k);
            }
        }

        private int TileOf(int square) { return (int)(tiles[square] & 0x0FFF); }
        /// <summary>A floor that is no road, sidewalk or desert, such as the floor of a house. It stays as it is.</summary>
        private bool OtherFloor(int square) { return TileOf(square) > MapConstants.NoTile && table.CornersOf(TileOf(square)) == null; }
        private bool HasRoad(int square) { string c = table.CornersOf(TileOf(square)); return c != null && !c.Contains('C') && c.Contains('R'); }

        /// <summary>True on a road of the map, also where sand lies over it: road on both sides, near.</summary>
        public bool IsRoad(int square)
        {
            if (HasRoad(square)) return true;
            string c = table.CornersOf(TileOf(square));
            if (c == null || c.Contains('C') || c.Contains('E')) return false;
            int x = square % 100, y = square / 100;
            bool Near(int dx, int dy) { return Enumerable.Range(1, 3).Any(n => x + n * dx >= 0 && x + n * dx < 100 && y + n * dy >= 0 && y + n * dy < 100 && HasRoad((y + n * dy) * 100 + x + n * dx)); }
            return Near(1, 0) && Near(-1, 0) && Near(0, 1) && Near(0, -1);
        }

        public void Set(int square, char kind) { painted[square] = kind; }
        /// <summary>Squares of new ground: beside a road or sidewalk that was there, they get its broken edge.</summary>
        private readonly HashSet<int> joined = new HashSet<int>();
        public void Join(int square) { joined.Add(square); }
        public void Keep(int square, int tile) { kept[square] = tile; }
        /// <summary>True for desert, or a square with no floor.</summary>
        public bool IsGround(int square) { string c = table.CornersOf(TileOf(square)); return c == null ? TileOf(square) <= MapConstants.NoTile : RoadTiles.AllGround(c); }

        private char Before(int corner)
        {
            return before.TryGetValue(corner, out char known) ? known : before[corner] = MostOf(corner, TileOf);
        }

        /// <summary>What most of the tiles round a corner have there.</summary>
        private char MostOf(int corner, Func<int, int> tileOf)
        {
            const string order = "SDTERCK";
            var votes = new int[order.Length];
            foreach ((int square, int k) in Around(corner)) { string c = table.CornersOf(tileOf(square)); if (c != null) votes[order.IndexOf(c[k])]++; }
            int most = votes.Max();
            return most == 0 ? RoadTiles.Unknown : order[Array.LastIndexOf(votes, most)];
        }

        private char At(int corner) { return now.TryGetValue(corner, out char c) ? c : Before(corner); }
        public char CornerAt(int x, int y) { return At(Corner(x, y)); }
        public void Wear(int corner) { if (now.ContainsKey(corner)) now[corner] = 'D'; }
        private string Corners(int square) { return new string(new[] { At(CornerOf(square, 0)), At(CornerOf(square, 1)), At(CornerOf(square, 2)), At(CornerOf(square, 3)) }); }

        /// <summary>Works out the corners of the painted squares.</summary>
        public void Lay()
        {
            foreach (int corner in kept.Keys.SelectMany(s => Enumerable.Range(0, 4).Select(k => CornerOf(s, k))).Distinct().ToList())
            {
                char most = MostOf(corner, s => kept.TryGetValue(s, out int t) ? t : MapConstants.NoTile);
                if (most != RoadTiles.Unknown) now[corner] = most;
            }
            foreach (int corner in joined.SelectMany(s => Enumerable.Range(0, 4).Select(k => CornerOf(s, k))).Distinct().ToList())
            {
                // A whole house floor breaks off only where it is broken already: there is a wall between it and the ground.
                char there = MostOf(corner, s => joined.Contains(s) || table.CornersOf(TileOf(s)) == "TTTT" ? MapConstants.NoTile : TileOf(s));
                if (!RoadTiles.IsGround(there)) now[corner] = there;
            }
            foreach (int corner in painted.Keys.SelectMany(s => Enumerable.Range(0, 4).Select(k => CornerOf(s, k))).Distinct().ToList())
            {
                int road = 0, walk = 0, earth = 0, ground = 0;
                foreach ((int square, int k) in Around(corner))
                {
                    if (!painted.TryGetValue(square, out char kind))
                    {
                        string c = table.CornersOf(TileOf(square));
                        if (c == null) continue;
                        kind = c[k] == 'K' ? c.Contains('C') ? 'C' : 'R' : c[k];
                        if (RoadTiles.IsGround(kind) || kind == 'T') continue;
                    }
                    if (kind == 'R') road++; else if (kind == 'C') walk++; else if (kind == 'E') earth++; else ground++;
                }
                // The outer corner of a sidewalk is round: road reaches it.
                now[corner] = ground > 0 ? 'D' : walk == 0 ? road > 0 ? 'R' : 'E' : road == 0 ? 'C' : walk == 1 && road == 3 ? 'R' : 'K';
            }
        }

        /// <summary>Gives every square touched its tile. Returns the squares changed.</summary>
        public List<int> Finish()
        {
            // Rough ground lies between a road and sand.
            foreach (int corner in now.Where(c => !RoadTiles.IsGround(c.Value) && (c.Value != Before(c.Key) || joined.Count > 0)).Select(c => c.Key).ToList())
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (OnMap(corner, dx, dy) && At(corner + dy * Across + dx) == 'S' && !IsKept(corner + dy * Across + dx)) now[corner + dy * Across + dx] = 'D';
            Repair();
            var touched = new HashSet<int>(painted.Keys.Concat(kept.Keys));
            foreach (var c in now) if (c.Value != Before(c.Key)) touched.UnionWith(Around(c.Key).Select(a => a.square));
            // New ground changes only itself, not what it joins.
            touched.UnionWith(joined.Where(s => Enumerable.Range(0, 4).Any(k => now.ContainsKey(CornerOf(s, k)))));
            if (joined.Count > 0) touched.IntersectWith(joined);
            var changed = new List<int>();
            (int x, int y)? place = null;
            foreach (int s in touched.OrderBy(s => s))
            {
                if (kept.TryGetValue(s, out int fix)) { if (Put(s, fix)) changed.Add(s); continue; }
                bool mine = painted.ContainsKey(s);
                string corners = Corners(s), old = table.CornersOf(TileOf(s));
                if (!mine && (OtherFloor(s) || RoadTiles.AllGround(corners) && corners.Contains(RoadTiles.Unknown))) continue;
                if (old != null && RoadTiles.Key(old) == RoadTiles.Key(corners) && !table.Lines.Any(l => l.Contains(TileOf(s)))) continue;
                int tile;
                if (corners == "SSSS")
                {
                    if (!sand.Ready) continue;
                    if (place == null) place = sand.OffsetOf(tiles, out _);
                    tile = sand.TileAt(s, place.Value);
                }
                else
                {
                    int beside = s % 100 + (corners.IndexOf('K') % 2 == 0 ? -1 : 1);
                    tile = table.BesideCorner(corners, beside >= 0 && beside < 100 && Corners(s / 100 * 100 + beside).Contains('C'));
                    if (tile < 0) tile = table.Pick(corners.Replace(RoadTiles.Unknown, 'D'), random);
                }
                if (tile < 0) { Misfits++; tile = table.Pick(corners.Replace(RoadTiles.Unknown, 'D'), random, true); }
                if (tile > 0 && Put(s, tile)) changed.Add(s);
            }
            return changed;
        }

        private bool Put(int square, int tile)
        {
            if (tile == TileOf(square)) return false;
            tiles[square] = tiles[square] & 0xFFFFF000u | (uint)tile;
            return true;
        }

        private bool IsKept(int corner) { return kept.Count > 0 && Around(corner).Any(a => kept.ContainsKey(a.square)); }

        private bool Bad(int square)
        {
            if (kept.ContainsKey(square) || joined.Count > 0 && !joined.Contains(square)) return false;
            if (!painted.ContainsKey(square))
            {
                if (OtherFloor(square)) return false;
                if (Enumerable.Range(0, 4).All(k => !now.ContainsKey(CornerOf(square, k)) || At(CornerOf(square, k)) == Before(CornerOf(square, k)) && joined.Count == 0)) return false;
            }
            string c = Corners(square).Replace(RoadTiles.Unknown, 'D');
            return !table.Has(c);
        }

        /// <summary>Where the game has no tile for four corners, one of them changes, until all squares have one.</summary>
        private void Repair()
        {
            for (int round = 0; round < (joined.Count > 0 ? 20 : 60); round++)
            {
                List<int> bad = now.Keys.SelectMany(c => Around(c).Select(a => a.square)).Distinct().Where(Bad).OrderBy(s => s).ToList();
                if (bad.Count == 0) return;
                foreach (int s in bad.Where(Bad))
                {
                    var tries = new List<(int cost, int order, int corner, char to)>();
                    string corners = Corners(s);
                    for (int k = 0; k < 4; k++)
                    {
                        int corner = CornerOf(s, k);
                        if (IsKept(corner) || joined.Count > 0 && Around(corner).Any(a => !joined.Contains(a.square) && !RoadTiles.IsGround(Before(corner)))) continue;
                        char was = At(corner);
                        bool had = now.ContainsKey(corner);
                        foreach (char to in (corners + "D").Distinct().Where(c => c != was && c != 'S' && c != RoadTiles.Unknown))
                        {
                            now[corner] = to;
                            tries.Add((Around(corner).Count(a => Bad(a.square)) * 4 + (to == 'D' ? 1 : 0) + (had ? 0 : 1), random.Next(1000), corner, to));
                        }
                        if (had) now[corner] = was; else now.Remove(corner);
                    }
                    if (tries.Count == 0) continue;
                    // Mostly the best change; now and then another one, so that two squares do not undo each other for ever.
                    tries.Sort();
                    var pick = round > 8 && random.Next(4) == 0 ? tries[random.Next(tries.Count)] : tries[0];
                    now[pick.corner] = pick.to;
                }
            }
        }
    }
}
