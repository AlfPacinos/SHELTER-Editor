using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Streets as the game's towns have them: a road between two sidewalks two squares wide, with a yellow line on the wide
    /// ones, round corners where streets meet and broken ends in the desert. Drawn with RoadPainter; roads of the user are
    /// laid tile by tile.
    /// </summary>
    public sealed partial class StreetStyles
    {
        /// <summary>The tiles across a street, for one direction.</summary>
        public sealed class Profile
        {
            public string Side = "", Name = "";
            public int Dir, Left, Width, Right;
            /// <summary>The tile of each place, "Repeat" rows of Span tiles.</summary>
            public int[] Fixed;
            public int Repeat = 1;
            /// <summary>For roads of the user: which tiles are road.</summary>
            public readonly HashSet<int> RoadTiles = new HashSet<int>();
            public bool Line, Worn;
            public int Span { get { return Left + Width + Right; } }
            public string Label { get { return Name.Length > 0 ? Name : "* " + Side; } }
            public int Usual(int across, int along) { return Fixed[along % Repeat * Span + across]; }
        }

        private const int Sidewalk = 2;
        private static readonly (string name, int width, bool line, bool worn)[] Made =
        {
            ("Street with yellow line, 5 wide", 5, true, false), ("Street, 5 wide", 5, false, false), ("Side street, 3 wide", 3, false, false),
            ("Main street with yellow line, 7 wide", 7, true, false), ("Old street, 5 wide, worn by sand", 5, true, true), ("Old side street, 3 wide, worn by sand", 3, false, true)
        };

        private readonly RoadTiles table;
        private readonly SandBlock sand;
        private readonly Dictionary<string, Profile[]> made = new Dictionary<string, Profile[]>();

        public StreetStyles(RoadTiles table, SandBlock sand)
        {
            this.table = table; this.sand = sand;
            // No street without all its tiles.
            if (table == null || !new[] { "RRRR", "CCCC", "CKCK", "KCKC", "CCKK", "KKCC", "KRKR", "RKRK", "KKRR", "RRKK" }.All(table.Has)) return;
            foreach (var m in Made) made[m.name] = new[] { Make(m.name, 0, m.width, m.line, m.worn), Make(m.name, 1, m.width, m.line, m.worn) };
        }

        private Profile Make(string name, int dir, int width, bool line, bool worn)
        {
            var p = new Profile { Name = name, Side = name, Dir = dir, Left = Sidewalk, Width = width, Right = Sidewalk, Line = line && table.Lines[dir].Length > 0, Worn = worn };
            string[] across = dir == 0 ? new[] { "CCCC", "CCKK", "KKRR", "RRRR", "RRKK", "KKCC" } : new[] { "CCCC", "CKCK", "KRKR", "RRRR", "RKRK", "KCKC" };
            p.Fixed = Enumerable.Range(0, p.Span).Select(i => i == Sidewalk + width / 2 && p.Line ? table.Lines[dir][0]
                : table.Usual(across[i < Sidewalk - 1 || i > Sidewalk + width ? 0 : i == Sidewalk - 1 ? 1 : i == Sidewalk ? 2 : i == Sidewalk + width - 1 ? 4 : i == Sidewalk + width ? 5 : 3])).ToArray();
            return p;
        }

        private static int Sq(int dir, int along, int cross) { return dir == 0 ? cross * 100 + along : along * 100 + cross; }

        /// <summary>The names of the streets to draw: those of the user first.</summary>
        public List<string> Kinds() { return OwnKinds.Concat(made.Keys).ToList(); }

        public Profile Best(string kind, int dir)
        {
            return own.TryGetValue(kind ?? "", out Profile[] mine) || made.TryGetValue(kind ?? "", out mine) ? mine[dir] : null;
        }

        public string Label(string kind) { Profile p = Best(kind, 0); return p != null ? p.Label : kind; }

        /// <summary>The road band (along a row or a column of squares) a drag from one square to another covers.</summary>
        public static void Line(int fromSquare, int toSquare, out int dir, out int along0, out int along1, out int cross)
        {
            int ax = fromSquare % 100, ay = fromSquare / 100, bx = toSquare % 100, by = toSquare / 100;
            dir = Math.Abs(bx - ax) >= Math.Abs(by - ay) ? 0 : 1;
            along0 = dir == 0 ? Math.Min(ax, bx) : Math.Min(ay, by);
            along1 = dir == 0 ? Math.Max(ax, bx) : Math.Max(ay, by);
            cross = dir == 0 ? ay : ax;
        }

        /// <summary>The squares a street drawn on the drag would cover, for the preview.</summary>
        public List<int> Squares(string kind, int fromSquare, int toSquare)
        {
            var list = new List<int>();
            Line(fromSquare, toSquare, out int dir, out int a0, out int a1, out int cross);
            Profile p = Best(kind, dir);
            if (p == null) return list;
            int start = cross - p.Left - p.Width / 2;
            for (int a = a0; a <= a1; a++)
                for (int i = 0; i < p.Span; i++)
                    if (start + i >= 0 && start + i < 100) list.Add(Sq(dir, a, start + i));
            return list;
        }

        /// <summary>
        /// Draws a street centred on the drag. Where it meets another road, the road goes on and the curbs turn round the corner.
        /// Returns the squares changed.
        /// </summary>
        public int Draw(FalloutMap map, int elevation, string kind, int fromSquare, int toSquare, Random random)
        {
            Line(fromSquare, toSquare, out int dir, out int a0, out int a1, out int cross);
            Profile p = Best(kind, dir);
            if (p == null) return 0;
            map.EnsureElevation(elevation);
            uint[] tiles = map.Tiles[elevation];
            return IsOwn(kind) ? DrawOwn(tiles, p, a0, a1, cross) : DrawMade(tiles, p, a0, a1, cross, random);
        }

        private int DrawMade(uint[] tiles, Profile p, int a0, int a1, int cross, Random random)
        {
            var painter = new RoadPainter(table, sand, tiles, random);
            int dir = p.Dir, half = p.Width / 2, r0 = cross - half, r1 = r0 + p.Width - 1;
            // An end on another road that stops there too makes a bend: the road goes on to the far side of the other one.
            int b0 = a0 - Bend(painter, dir, a0, -1, cross), b1 = a1 + Bend(painter, dir, a1, 1, cross);
            int c0 = b0 < a0 ? b0 - p.Left : a0, c1 = b1 > a1 ? b1 + p.Right : a1;
            for (int a = Math.Max(0, c0); a <= Math.Min(99, c1); a++)
                for (int c = Math.Max(0, r0 - p.Left); c <= Math.Min(99, r1 + p.Right); c++)
                {
                    int s = Sq(dir, a, c);
                    if (a >= b0 && a <= b1 && c >= r0 && c <= r1) painter.Set(s, 'R');
                    else if (!painter.IsRoad(s)) painter.Set(s, 'C');
                }
            painter.Lay();
            if (p.Worn) Wear(painter, dir, a0, a1, r0 - p.Left, r1 + p.Right, random);
            List<int> changed = painter.Finish();
            if (p.Line)
                for (int a = Math.Max(0, a0); a <= Math.Min(99, a1); a++)
                {
                    // Only where both curbs run beside the road, so the line stops at a crossing.
                    int s = Sq(dir, a, cross);
                    if (Line(painter, dir, a, r0) && Line(painter, dir, a, r1 + 1) && (int)(tiles[s] & 0x0FFF) is int now && table.CornersOf(now) == "RRRR")
                        tiles[s] = tiles[s] & 0xFFFFF000u | (uint)table.Lines[dir][random.Next(table.Lines[dir].Length)];
                }
            return changed.Count;
        }

        /// <summary>True when the curb runs along this side of the road here.</summary>
        private static bool Line(RoadPainter painter, int dir, int along, int side)
        {
            return dir == 0 ? painter.CornerAt(along, side) == 'K' && painter.CornerAt(along + 1, side) == 'K' : painter.CornerAt(side, along) == 'K' && painter.CornerAt(side, along + 1) == 'K';
        }

        /// <summary>How far a street goes on over the road it ends on: up to the far side when that is near, else not at all.</summary>
        private static int Bend(RoadPainter painter, int dir, int end, int step, int cross)
        {
            if (cross < 0 || cross > 99 || !painter.IsRoad(Sq(dir, end, cross))) return 0;
            for (int n = 1; n <= 4; n++)
            {
                int a = end + n * step;
                if (a < 0 || a > 99) return 0;
                if (!painter.IsRoad(Sq(dir, a, cross))) return n - 1;
            }
            return 0;
        }

        /// <summary>Takes patches out of a street, as in the ruined towns: sand lies over it there. Its ends are ragged.</summary>
        private static void Wear(RoadPainter painter, int dir, int a0, int a1, int c0, int c1, Random random)
        {
            void Take(int a, int c) { if (a >= 0 && c >= 0 && a <= 100 && c <= 100) painter.Wear(dir == 0 ? RoadPainter.Corner(a, c) : RoadPainter.Corner(c, a)); }
            int patches = (a1 - a0 + 1) * (c1 - c0 + 1) / 28;
            for (int i = 0; i < patches; i++)
            {
                int a = random.Next(a0, a1 + 2), c = random.Next(c0, c1 + 2);
                for (int n = random.Next(2, 8); n > 0; n--) { Take(a, c); if (random.Next(2) == 0) a += random.Next(3) - 1; else c += random.Next(3) - 1; }
            }
            for (int c = c0; c <= c1 + 1; c++) { if (random.Next(5) < 2) Take(a0, c); if (random.Next(5) < 2) Take(a1 + 1, c); }
        }
    }
}
