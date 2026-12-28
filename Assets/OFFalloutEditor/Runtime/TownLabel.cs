using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Draws the name plate of a town for the list on the right of the world map: pale letters pressed into blue tape, as the game has them.
    /// The letters are lines, so a long name gets narrow ones. Measured on the labels of the game: 82 x 18, palette colours 33 to 47 and 104 to 111.
    /// </summary>
    public static class TownLabel
    {
        public const int Width = 82, Height = 18, LongestName = 18;
        private const float Top = 4.6f, LetterHeight = 8.2f, Room = 74f, Widest = 6.2f, Narrowest = 2.3f;

        /// <summary>Points of each letter on a grid of 5 x 7, first the column and then the row. A slash lifts the pen.</summary>
        private static readonly Dictionary<char, string> Letters = new Dictionary<char, string>
        {
            ['A'] = "06 20 46/14 34", ['B'] = "06 00 30 41 42 33 03/33 44 45 36 06", ['C'] = "41 30 10 01 05 16 36 45", ['D'] = "00 20 42 44 26 06 00",
            ['E'] = "40 00 06 46/03 33", ['F'] = "40 00 06/03 33", ['G'] = "41 30 10 01 05 16 36 45 43 23", ['H'] = "00 06/40 46/03 43", ['I'] = "20 26",
            ['J'] = "40 45 36 16 05", ['K'] = "00 06/40 03 46", ['L'] = "00 06 46", ['M'] = "06 00 23 40 46", ['N'] = "06 00 46 40",
            ['O'] = "10 30 41 45 36 16 05 01 10", ['P'] = "06 00 30 41 42 33 03", ['Q'] = "10 30 41 45 36 16 05 01 10/24 46", ['R'] = "06 00 30 41 42 33 03/23 46",
            ['S'] = "41 30 10 01 02 13 33 44 45 36 16 05", ['T'] = "00 40/20 26", ['U'] = "00 05 16 36 45 40", ['V'] = "00 26 40", ['W'] = "00 16 22 36 40",
            ['X'] = "00 46/40 06", ['Y'] = "00 23 40/23 26", ['Z'] = "00 40 06 46", ['0'] = "10 30 41 45 36 16 05 01 10", ['1'] = "11 20 26/16 36",
            ['2'] = "01 10 30 41 42 06 46", ['3'] = "01 10 30 41 42 33 13/33 44 45 36 16 05", ['4'] = "36 30 04 44", ['5'] = "40 00 02 32 43 45 36 06",
            ['6'] = "41 30 10 01 05 16 36 45 44 33 03", ['7'] = "00 40 16", ['8'] = "10 30 41 42 33 13 02 01 10/13 04 05 16 36 45 44 33 13",
            ['9'] = "05 16 36 45 41 30 10 01 02 13 43", ['-'] = "13 33", ['.'] = "25 26", ['\''] = "20 21", [' '] = "",
        };

        /// <summary>Capital letters without accents, as they stand on the label.</summary>
        public static string Clean(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in (text ?? "").Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Why this text cannot be a label; null when it can.</summary>
        public static string Problem(string text)
        {
            string s = Clean(text);
            if (s.Length == 0) return "Type the name that should stand on the label.";
            string strange = new string(s.Where(c => !Letters.ContainsKey(c)).Distinct().ToArray());
            if (strange.Length > 0) return "A label can have letters from A to Z, numbers, spaces, - . and '. It cannot have: " + strange;
            return LetterWidth(s) < Narrowest ? "This name is too long for the label. Use at most about " + LongestName + " letters." : null;
        }

        private static float Units(char c) { return c == 'I' || c == '.' || c == '\'' ? 0.25f : c == ' ' ? 0.5f : c == '1' ? 0.7f : 1f; }

        private static float Gap(float letter) { return 1.4f + letter * 0.28f; }

        private static float Wide(string s, float letter) { return s.Sum(c => Units(c) * letter + Gap(letter)) - Gap(letter); }

        private static float LetterWidth(string s)
        {
            float w = Widest;
            while (w > 1f && Wide(s, w) > Room) w -= 0.1f;
            return w;
        }

        /// <summary>The picture as palette numbers, row by row from the top.</summary>
        public static byte[] Draw(string text, uint[] palette)
        {
            string s = Clean(text);
            float letter = LetterWidth(s), x = (Width - Wide(s, letter)) * 0.5f;
            var lines = new List<float[]>();
            foreach (char c in s)
            {
                float wide = Units(c) * letter;
                foreach (string part in Letters[c].Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    float[][] p = part.Split(' ').Select(n => new[] { Across(c, n[0] - '0', x, wide), Top + (n[1] - '0') / 6f * LetterHeight }).ToArray();
                    for (int i = 1; i < p.Length; i++) lines.Add(new[] { p[i - 1][0], p[i - 1][1], p[i][0], p[i][1] });
                }
                x += wide + Gap(letter);
            }
            // Always the same scratches for the same name.
            var random = new Random(s.Aggregate(17, (h, c) => h * 31 + c));
            var grain = new float[Width * Height];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)random.NextDouble() - 0.5f;
            var picture = new byte[Width * Height];
            for (int y = 0; y < Height; y++)
                for (int px = 0; px < Width; px++)
                {
                    float on = Ink(lines, px + 0.5f, y + 0.5f), shade = Ink(lines, px - 0.7f, y - 0.7f), shine = Ink(lines, px + 1.5f, y + 1.5f);
                    float g = (grain[y * Width + px] + grain[y * Width + (px + 1) % Width]) * 5f - (y > Height / 2 ? 3f : 0f);
                    float edge = y == 0 || px == 0 ? 18f : y == Height - 1 || px == Width - 1 ? -14f : y == 1 ? 8f : 0f;
                    float r = 32f + g + edge, gr = 56f + g + edge, b = 93f + g + edge;
                    Mix(ref r, ref gr, ref b, 58f, 96f, 146f, shine * 0.5f);
                    Mix(ref r, ref gr, ref b, 14f, 18f, 34f, shade * 0.75f);
                    Mix(ref r, ref gr, ref b, 205f, 208f, 226f, on);
                    // The tape keeps to the blues of the game, the letters to its pale greys.
                    picture[y * Width + px] = on < 0.25f ? Closest(palette, r, gr, b, 104, 111) : Closest(palette, r, gr, b, 33, 43);
                }
            return picture;
        }

        private static float Across(char c, int column, float x, float wide)
        {
            // Narrow letters use only the middle of the grid.
            float at = Units(c) <= 0.25f ? 0.5f : c == '1' ? (column - 1) / 2f : column / 4f;
            return x + at * wide;
        }

        private static void Mix(ref float r, ref float g, ref float b, float toR, float toG, float toB, float k)
        {
            r += (toR - r) * k; g += (toG - g) * k; b += (toB - b) * k;
        }

        /// <summary>How much of the pixel at this place the lines cover.</summary>
        private static float Ink(List<float[]> lines, float x, float y)
        {
            float near = 99f;
            foreach (float[] l in lines)
            {
                float dx = l[2] - l[0], dy = l[3] - l[1], len = dx * dx + dy * dy;
                float t = len <= 0f ? 0f : Math.Max(0f, Math.Min(1f, ((x - l[0]) * dx + (y - l[1]) * dy) / len));
                float ax = l[0] + t * dx - x, ay = l[1] + t * dy - y;
                near = Math.Min(near, (float)Math.Sqrt(ax * ax + ay * ay));
            }
            return Math.Max(0f, Math.Min(1f, 1.15f - near));
        }

        private static byte Closest(uint[] palette, float r, float g, float b, int from, int to)
        {
            int best = from;
            float least = float.MaxValue;
            for (int i = from; i <= to; i++)
            {
                float dr = (palette[i] >> 16 & 255) - r, dg = (palette[i] >> 8 & 255) - g, db = (palette[i] & 255) - b, d = dr * dr + dg * dg + db * db;
                if (d < least) { least = d; best = i; }
            }
            return (byte)best;
        }
    }
}
