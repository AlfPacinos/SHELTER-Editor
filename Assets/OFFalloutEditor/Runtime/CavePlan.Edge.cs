using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// A way out stands at the edge of its cave. In the game's own caves nothing but a few steps of ground lies behind the
    /// exit grids, and the map ends there in a straight line on the screen.
    /// </summary>
    public sealed partial class CavePlan
    {
        /// <summary>How far to both sides nothing may lie behind a way out, and how far inside the line other floor has to end, in pixels.</summary>
        internal const float FreeSide = 300f, FreeSideFlat = 420f, FreeFront = 70f, FreeFrontFlat = 170f;

        /// <summary>How far out a place on the screen is, seen from a mouth, and where it is along the edge of the map.</summary>
        public static (float Out, float Along) FromMouth(int dir, float x, float y)
        {
            return dir == 1 ? (-x, y) : dir == 0 ? (x, y) : dir == 2 ? (-y, x) : (y, x);
        }

        private static (float Out, float Along) OfSquare(int dir, int x, int y)
        {
            MapScenePainter.SquareTopLeft(y * Size + x, out float px, out float py);
            return FromMouth(dir, px + 40f, py + 18f);
        }

        /// <summary>The squares behind a way out that have to be on the map, so that its passage can lead off it.</summary>
        internal static int RoomBehind(CaveMouth m) { return m.Way != null ? 0 : m.Dir <= 1 ? 4 : 9; }

        private static List<(float Out, float Along)> Exits(CaveMouth m, int x, int y)
        {
            return m.Squares.Where(s => s.objects.Any(o => PidUtil.IsExitGrid(o.Pid))).Select(s => OfSquare(m.Dir, x + s.dx, y + s.dy)).ToList();
        }

        /// <summary>Whether other floor lies beside or behind a way out placed here.</summary>
        private bool Shut(CaveMouth mouth, int x, int y, HashSet<int> own)
        {
            var exits = Exits(mouth, x, y);
            if (exits.Count == 0) return false;
            // The rock round a passage with sand must not take painted floor away.
            bool Takes(int sx, int sy) { return Get(sx, sy) == Floor && !own.Contains(sy * Size + sx); }
            if (mouth.HasSand && mouth.Squares.Any(s => !s.open && Takes(x + s.dx, y + s.dy))) return true;
            float line = exits.Average(p => p.Out), at = exits.Average(p => p.Along);
            for (int s = 0; s < Cells.Length; s++)
            {
                if (Cells[s] == Rock || own.Contains(s)) continue;
                (float o, float a) = OfSquare(mouth.Dir, s % Size, s / Size);
                if (o > line - (mouth.Dir <= 1 ? FreeFront : FreeFrontFlat) && Math.Abs(a - at) < (mouth.Dir <= 1 ? FreeSide : FreeSideFlat)) return true;
            }
            return false;
        }

        /// <summary>The nearest place further out where a mouth stands at the edge of the cave. False when the map ends before.</summary>
        public bool ToEdge(CaveMouth mouth, ref int x, ref int y, Entrance self = null)
        {
            if (mouth.Way != null) return true;
            int stepX = mouth.Dir == 1 ? 1 : mouth.Dir == 0 ? -1 : 0, stepY = mouth.Dir == 3 ? 1 : mouth.Dir == 2 ? -1 : 0, room = RoomBehind(mouth);
            int minX = -mouth.Squares.Min(s => s.dx), maxX = Size - 1 - mouth.Squares.Max(s => s.dx);
            int minY = -mouth.Squares.Min(s => s.dy), maxY = Size - 1 - mouth.Squares.Max(s => s.dy);
            if (stepX > 0) maxX -= room; else if (stepX < 0) minX += room; else if (stepY > 0) maxY -= room; else minY += room;
            x = Math.Max(minX, Math.Min(maxX, x));
            y = Math.Max(minY, Math.Min(maxY, y));
            var own = new HashSet<int>();
            if (self != null) foreach (var s in self.Footprint()) if (s.open && s.x >= 0 && s.y >= 0 && s.x < Size && s.y < Size) own.Add(s.y * Size + s.x);
            for (int nx = x, ny = y; nx >= minX && nx <= maxX && ny >= minY && ny <= maxY; nx += stepX, ny += stepY)
                if (!Shut(mouth, nx, ny, own)) { x = nx; y = ny; return true; }
            return false;
        }

        /// <summary>Moves the ways out that got floor behind them to the new edge of the cave. Their old opening becomes floor.</summary>
        public void SettleEntrances()
        {
            for (int i = 0; i < Entrances.Count; i++)
            {
                Entrance e = Entrances[i];
                int x = e.X, y = e.Y;
                if (!ToEdge(e.Mouth, ref x, ref y, e) || x == e.X && y == e.Y) continue;
                foreach (var s in e.Footprint()) if (Get(s.x, s.y) == Exit) Set(s.x, s.y, Floor);
                Entrances.RemoveAt(i);
                Entrances.Insert(i, PlaceEntrance(e.Mouth, x, y));
                Entrances.RemoveAt(Entrances.Count - 1);
            }
        }

        /// <summary>The ways out that have floor behind them and no room to move further out.</summary>
        public List<Entrance> ShutEntrances()
        {
            return Entrances.Where(e => { int x = e.X, y = e.Y; return !ToEdge(e.Mouth, ref x, ref y, e) || x != e.X || y != e.Y; }).ToList();
        }

        /// <summary>Takes away floor that this shape has more than the plan it was made from, beside and behind the ways out.</summary>
        internal void OpenBehind(CavePlan painted)
        {
            foreach (Entrance e in painted.Entrances.Where(e => e.Mouth.Way == null))
            {
                var exits = Exits(e.Mouth, e.X, e.Y);
                float line = exits.Average(p => p.Out), at = exits.Average(p => p.Along);
                for (int s = 0; s < Cells.Length; s++)
                {
                    if (Cells[s] != Floor || painted.Cells[s] != Rock) continue;
                    (float o, float a) = OfSquare(e.Mouth.Dir, s % Size, s / Size);
                    if (o > line - FreeFront && Math.Abs(a - at) < (e.Mouth.Dir <= 1 ? FreeSide : FreeSideFlat)) Cells[s] = Rock;
                }
            }
        }
    }
}
