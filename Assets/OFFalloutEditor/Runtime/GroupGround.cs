using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The ground around a selected area: what fills the hole when the area goes, and which of its squares are only that ground.</summary>
    public sealed class GroupGround
    {
        private const float Most = 0.9f;
        /// <summary>The tile for each square of the area once it is gone; no tile where the ground around it is mixed.</summary>
        public readonly Dictionary<int, int> Fill = new Dictionary<int, int>();
        /// <summary>Squares at the edge of the area that are the same ground as around it.</summary>
        public readonly HashSet<int> Plain = new HashSet<int>();

        private static int Floor(uint value) { return GroundFill.Floor(value); }

        /// <param name="learned">Gives the desert block of the game, when this map has too little sand to show it.</param>
        public static GroupGround Around(uint[] tiles, HashSet<int> squares, string[] tileNames, Func<SandBlock> learned = null)
        {
            var ground = new GroupGround();
            var left = new HashSet<int>(squares);
            SandBlock sand = null;
            while (left.Count > 0)
            {
                var part = new List<int> { left.First() };
                left.Remove(part[0]);
                for (int i = 0; i < part.Count; i++) foreach (int n in Near(part[i], false)) if (left.Remove(n)) part.Add(n);
                var ring = new HashSet<int>(part.SelectMany(s => Near(s, true)).Where(s => !squares.Contains(s)));
                List<int> laid = ring.Where(s => !GroundFill.IsEmpty(tiles[s])).ToList();
                Func<int, int> fill = null;
                Func<int, bool> same = null;
                if (laid.Count > 0 && laid.Count * 2 >= ring.Count)
                {
                    var most = laid.GroupBy(s => Floor(tiles[s])).OrderByDescending(g => g.Count()).First();
                    if (sand == null && tileNames != null) { sand = new SandBlock(tileNames); sand.Add(tiles); }
                    if (most.Count() >= laid.Count * Most) { int tile = most.Key; fill = s => tile; same = t => t == tile; }
                    else if (sand != null && laid.Count(s => sand.IsSand(Floor(tiles[s]))) >= laid.Count * Most) { fill = SandAt(tiles, laid, sand, learned); same = sand.IsSand; }
                }
                foreach (int s in part) ground.Fill[s] = fill == null ? MapConstants.NoTile : fill(s);
                if (fill != null) ground.Spread(tiles, part, squares, same);
            }
            return ground;
        }

        /// <summary>The desert picture as it lies on this map, or null when the sand here follows none.</summary>
        private static Func<int, int> SandAt(uint[] tiles, List<int> ring, SandBlock here, Func<SandBlock> learned)
        {
            List<int> sand = ring.Where(s => here.IsSand(Floor(tiles[s]))).ToList();
            bool Fits(SandBlock b, (int, int) place) { return sand.Count(s => b.TileAt(s, place) == Floor(tiles[s])) >= sand.Count * 0.8f; }
            if (here.Ready && Fits(here, (0, 0))) return s => here.TileAt(s, (0, 0));
            SandBlock game = learned?.Invoke();
            if (game == null || !game.Ready) return null;
            (int x, int y) at = GroundLibrary.PlaceOf(game, tiles, out _, out _);
            return Fits(game, at) ? s => game.TileAt(s, at) : (Func<int, int>)null;
        }

        /// <summary>Walks in from the edge of the area over the same ground.</summary>
        private void Spread(uint[] tiles, List<int> part, HashSet<int> squares, Func<int, bool> same)
        {
            bool Ground(int s) { return GroundFill.IsEmpty(tiles[s]) || same(Floor(tiles[s])); }
            var inside = new HashSet<int>(part);
            var queue = new List<int>(part.Where(s => Ground(s) && (Near(s, false).Count() < 4 || Near(s, false).Any(n => !squares.Contains(n)))));
            foreach (int s in queue) Plain.Add(s);
            for (int i = 0; i < queue.Count; i++)
                foreach (int n in Near(queue[i], false)) if (inside.Contains(n) && Ground(n) && Plain.Add(n)) queue.Add(n);
        }

        /// <summary>The squares that touch a square: 4 by their sides, 8 with corners.</summary>
        public static IEnumerable<int> Near(int square, bool corners)
        {
            int x = square % 100, y = square / 100;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && (corners || dx == 0 || dy == 0) && x + dx >= 0 && y + dy >= 0 && x + dx < 100 && y + dy < 100) yield return (y + dy) * 100 + x + dx;
        }
    }
}
