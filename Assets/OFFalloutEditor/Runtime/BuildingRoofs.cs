using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The roofs of the game's houses, written down whole: corners, edges, eaves and the plain middle. Real roofs also carry
    /// skylights, vents, notches and porches of one owner, and those must not be repeated over a house of another size.
    /// </summary>
    public static class BuildingRoofs
    {
        /// <summary>A house of the table starts here; walls stand on odd hexes.</summary>
        private const int HouseAt = 91;

        /// <summary>
        /// One line per row of squares, from the eave behind the back wall to the eave before the front wall; lines that start with "*"
        /// repeat. In a line: the left end (its first tile hangs over the wall), the tiles that repeat, the right end (its last tile
        /// hangs over). "-" is no roof.
        /// </summary>
        private const string Grass = @"
            - | tp019 tp020 tp023 tp024 | tp028
            tp031 tp164 | tp157 | tp161 tp029
            *tp032 tp160 | tp153 tp154 tp155 tp156 | tp158 tp030
            *tp033 tp160 | tp155 tp156 tp153 tp154 | tp158 tp029
            *tp031 tp160 | tp154 tp155 tp156 tp153 | tp158 tp030
            *tp032 tp160 | tp156 tp153 tp154 tp155 | tp158 tp029
            tp033 tp163 | tp159 | tp162 tp030
            - | tp018 tp021 tp022 tp025 | -";
        private const string Parapet = @"
            - redbrk01 redbrk02 | redbrk03 | redbrk04
            - redbrk12 | tp157 | tp161 redbrk05
            *- redbrk13 | tp153 tp154 tp155 tp156 | tp158 redbrk06
            *- redbrk14 | tp155 tp156 tp153 tp154 | tp158 redbrk05
            *- redbrk12 | tp154 tp155 tp156 tp153 | tp158 redbrk06
            - redbrk13 | tp156 tp153 tp154 tp155 | tp158 redbrk07
            - redbrk11 | redbrk09 redbrk10 | redbrk08
            -";
        private const string Clay = @"
            -
            - adb001 | adb002 adb003 adb004 adb005 | adb006 -
            *- adb007 | adb029 adb030 adb031 adb032 adb033 adb034 adb035 adb028 | adb013 -
            *- adb008 | adb033 adb034 adb035 adb028 adb029 adb030 adb031 adb032 | adb014 -
            *- adb009 | adb031 adb032 adb033 adb034 adb035 adb028 adb029 adb030 | adb015 -
            *- adb010 | adb035 adb028 adb029 adb030 adb031 adb032 adb033 adb034 | adb016 -
            *- adb011 | adb030 adb031 adb032 adb033 adb034 adb035 adb028 adb029 | adb017 -
            *- adb012 | adb034 adb035 adb028 adb029 adb030 adb031 adb032 adb033 | adb018 -
            - adb019 | adb020 adb021 adb022 adb023 | adb024 -
            -";
        private const string Flat = @"
            - wroof01 | wroof02 | wroof15
            *- wroof04 | wroof06 wroof08 wroof07 | wroof05
            *- wroof04 | wroof08 wroof07 wroof06 | wroof05
            *- wroof04 | wroof07 wroof06 wroof08 | wroof05
            - wroof10 | wroof11 | wroof12
            -";
        private const string Concrete = @"
            - vrof001 | vrof002 vrof003 vrof001 | vrof004
            - vrof016 | vrof013 vrof014 vrof015 | vrof009 vrof005
            *- vrof026 | vrof017 vrof020 vrof018 vrof021 vrof023 vrof024 | vrof010 vrof006
            *- vrof027 | vrof021 vrof023 vrof024 vrof017 vrof020 vrof018 | vrof011 vrof007
            *- vrof026 | vrof018 vrof024 vrof020 vrof023 vrof021 vrof017 | vrof010 vrof008
            *- vrof027 | vrof023 vrof017 vrof021 vrof024 vrof018 vrof020 | vrof011 vrof005
            - vrof028 | vrof019 vrof022 vrof025 | vrof012 vrof008
            -";

        /// <summary>Styles by the roof their houses have in the game. The others stand under the ground there, or keep the roof of one real house.</summary>
        private static readonly Dictionary<string, string> ByStyle = new Dictionary<string, string>
        {
            { "brick", Parapet }, { "brickworn", Grass }, { "plaster", Grass }, { "panel", Grass }, { "dark", Grass },
            { "adobe", Clay }, { "ware", Flat }, { "vault", Concrete }, { "base", Concrete },
        };

        /// <summary>Gives a style the roof of the table. False when the table has none, or the game lacks a tile of it.</summary>
        public static bool Apply(BuildingTemplate style, ProtoDatabase db)
        {
            if (style.Kit == null || !ByStyle.TryGetValue(style.Kit.Key, out string text)) return false;
            var ids = new Dictionary<string, uint>();
            for (int i = 2; i < db.TileNames.Length && i < 4096; i++)
            {
                string n = System.IO.Path.GetFileNameWithoutExtension(db.TileNames[i] ?? "").ToLowerInvariant();
                if (n.Length > 0 && !ids.ContainsKey(n)) ids[n] = (uint)i;
            }
            List<Row> rows = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Select(l => new Row(l)).ToList();
            if (rows.SelectMany(r => r.Left.Concat(r.Middle).Concat(r.Right)).Any(n => n != "-" && !ids.ContainsKey(n))) return false;
            // A house whose middle holds every repeating tile once: stretching repeats the whole middle.
            int wide = Math.Max(2, rows.Select(r => r.Middle.Length).Aggregate(1, Lcm)), high = rows.Count(r => r.Repeats);
            int first = rows.FindIndex(r => r.Repeats), after = rows.Count - first - high;
            style.X0 = HouseAt; style.Y0 = HouseAt; style.W = 2 * wide + 9; style.H = 2 * high + 9;
            style.Roof.Clear();
            int columns = (style.W - 1) / 2 + 2, lines = (style.H - 1) / 2 + 2;
            for (int y = 0; y < lines; y++)
            {
                Row r = y < first ? rows[y] : y >= lines - after ? rows[rows.Count - (lines - y)] : rows[first + (y - first) % high];
                for (int x = 0; x < columns; x++)
                {
                    string n = r.At(x, columns);
                    if (n != "-") style.Roof[BuildingGeometry.SquareOf(HouseAt + 2 * x - 1, HouseAt + 2 * y - 1)] = ids[n];
                }
            }
            return true;
        }

        private static int Lcm(int a, int b) { int x = a, y = b; while (y != 0) { int t = x % y; x = y; y = t; } return a / x * b; }

        private sealed class Row
        {
            public readonly bool Repeats;
            public readonly string[] Left, Middle, Right;

            public Row(string line)
            {
                Repeats = line[0] == '*';
                string[][] parts = line.TrimStart('*').Split('|').Select(p => p.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).ToArray();
                Left = parts[0];
                Middle = parts.Length > 1 ? parts[1] : new[] { "-" };
                Right = parts.Length > 2 ? parts[2] : new[] { "-" };
            }

            public string At(int x, int columns)
            {
                if (x < Left.Length) return Left[x];
                return x >= columns - Right.Length ? Right[x - (columns - Right.Length)] : Middle[(x - Left.Length) % Middle.Length];
            }
        }
    }
}
