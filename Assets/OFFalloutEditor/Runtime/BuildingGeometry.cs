using System;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Hex and square coordinates for buildings. Fallout walls run along a hex row (east-west, hx changes)
    /// or a hex column (north-south, hy changes). North-south walls stand on odd hx.
    /// </summary>
    public static class BuildingGeometry
    {
        public const int RayLength = 40;
        private static readonly Regex PrefixRegex = new Regex("^[a-z]+", RegexOptions.Compiled);

        public static int Tile(int hx, int hy) { return hy * MapConstants.HexWidth + (MapConstants.HexWidth - 1 - hx); }
        public static int Hx(int tile) { return MapConstants.HexWidth - 1 - tile % MapConstants.HexWidth; }
        public static int Hy(int tile) { return tile / MapConstants.HexWidth; }
        public static bool Inside(int hx, int hy) { return hx >= 0 && hy >= 0 && hx < MapConstants.HexWidth && hy < MapConstants.HexHeight; }

        /// <summary>The floor/roof square that holds a hex.</summary>
        public static int SquareOf(int hx, int hy) { return (hy / 2) * MapConstants.SquareWidth + (MapConstants.SquareWidth - 1 - hx / 2); }

        /// <summary>The four hexes of a square.</summary>
        public static int[] HexesOf(int square)
        {
            int baseX = 2 * (MapConstants.SquareWidth - 1 - square % MapConstants.SquareWidth), baseY = 2 * (square / MapConstants.SquareWidth);
            return new[] { Tile(baseX, baseY), Tile(baseX + 1, baseY), Tile(baseX, baseY + 1), Tile(baseX + 1, baseY + 1) };
        }

        /// <summary>North-south walls need an odd hx.</summary>
        public static int OddColumn(int hx) { return Math.Min(MapConstants.HexWidth - 1, hx | 1); }

        /// <summary>Style name of a wall art file: its leading letters, for example "nec" for nec096.frm.</summary>
        public static string StylePrefix(string artPath)
        {
            if (string.IsNullOrEmpty(artPath)) return null;
            string name = System.IO.Path.GetFileNameWithoutExtension(artPath).ToLowerInvariant();
            Match m = PrefixRegex.Match(name);
            return m.Success ? m.Value : name;
        }

        /// <summary>Special piece kind from a wall prototype name: "/Doorway", "/Window" or "".</summary>
        public static string SuffixOf(string protoName)
        {
            string n = (protoName ?? "").ToLowerInvariant();
            if (n.Contains("doorway") || n.Contains("door frame")) return "/Doorway";
            if (n.Contains("window")) return "/Window";
            return "";
        }

        /// <summary>
        /// Role of a wall piece: which neighbours are walls (W, E, N, S), the hx parity and, for straight pieces,
        /// the side the inside of the building is on (the nearer parallel wall). The same rule is used to learn
        /// styles from the original maps and to build, so pieces face the right way.
        /// </summary>
        public static string Role(Func<int, int, bool> isWall, int hx, int hy, string suffix, Func<int, int, bool> isInside = null)
        {
            bool w = isWall(hx - 1, hy), e = isWall(hx + 1, hy), n = isWall(hx, hy - 1), s = isWall(hx, hy + 1);
            string letters = (w ? "W" : "") + (e ? "E" : "") + (n ? "N" : "") + (s ? "S" : "");
            return letters + "/p" + (hx & 1) + Side(isWall, isInside, hx, hy, w || e, n || s) + (suffix ?? "");
        }

        private static string Side(Func<int, int, bool> isWall, Func<int, int, bool> isInside, int hx, int hy, bool alongRow, bool alongColumn)
        {
            if (alongRow == alongColumn) return "";
            // A closed building knows its inside exactly; this also works for buildings wider than the ray.
            if (isInside != null)
            {
                bool inBefore = alongRow ? isInside(hx, hy - 1) : isInside(hx - 1, hy), inAfter = alongRow ? isInside(hx, hy + 1) : isInside(hx + 1, hy);
                if (inBefore != inAfter) return alongRow ? (inBefore ? "/inN" : "/inS") : (inBefore ? "/inW" : "/inE");
            }
            int before = int.MaxValue, after = int.MaxValue;
            for (int d = 2; d <= RayLength; d++)
            {
                if (before == int.MaxValue && (alongRow ? isWall(hx, hy - d) : isWall(hx - d, hy))) before = d;
                if (after == int.MaxValue && (alongRow ? isWall(hx, hy + d) : isWall(hx + d, hy))) after = d;
            }
            if (before == after) return "";
            // Walls with walls on both sides are inner walls; keep them apart from the outer walls.
            if (before != int.MaxValue && after != int.MaxValue) return "/inB";
            if (alongRow) return before < after ? "/inN" : "/inS";
            return before < after ? "/inW" : "/inE";
        }

        /// <summary>Roles to try, most exact first, when a style has no piece for the exact role.</summary>
        public static string[] Fallbacks(string role)
        {
            string[] parts = role.Split('/');
            string letters = parts[0], parity = parts.Length > 1 ? parts[1] : "p1";
            string side = "", suffix = "";
            for (int i = 2; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("in")) side = "/" + parts[i];
                else suffix = "/" + parts[i];
            }
            bool row = letters.Contains("W") || letters.Contains("E"), column = letters.Contains("N") || letters.Contains("S");
            string straight = row || !column ? "WE/" + parity : "NS/" + parity;
            return new[]
            {
                role, letters + "/" + parity + suffix,
                straight + side + suffix, straight + suffix,
                straight + side, straight, row || !column ? "WE/p" + (1 - (parity == "p1" ? 1 : 0)) + side : "NS/p1" + side,
            };
        }
    }
}
