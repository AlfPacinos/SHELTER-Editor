using System;

namespace OFFalloutEditor
{
    /// <summary>How the coasts of a game look: how much lighter or darker water and land are, by how far away the other is.</summary>
    public sealed class WorldCoast
    {
        public const int Most = 40;
        /// <summary>For each point of distance, red, green and blue to add.</summary>
        public readonly float[] Water = new float[(Most + 1) * 3], Land = new float[(Most + 1) * 3];
        /// <summary>The usual colour of water, or null.</summary>
        public float[] Middle { get; private set; }
        /// <summary>False when the game has no coast to learn from.</summary>
        public bool Known { get; private set; }

        public static WorldCoast Learn(byte[] rgb, int w, int h, bool[] sea)
        {
            var c = new WorldCoast();
            if (sea == null) return c;
            var toLand = new float[w * h];
            var toSea = new float[w * h];
            for (int i = 0; i < sea.Length; i++) { toLand[i] = sea[i] ? 999 : 0; toSea[i] = sea[i] ? 0 : 999; }
            Far(toLand, w, h);
            Far(toSea, w, h);
            c.Middle = Usual(rgb, toLand);
            c.Known = Measure(rgb, toLand, c.Water) & Measure(rgb, toSea, c.Land);
            return c;
        }

        private static float[] Usual(byte[] rgb, float[] far)
        {
            var o = new float[3];
            for (int k = 0; k < 3; k++)
            {
                var n = new int[256];
                int all = 0;
                for (int i = 0; i < far.Length; i++) if (far[i] >= 6) { n[rgb[i * 3 + k]]++; all++; }
                if (all < 2000) return null;
                for (int v = 0, sum = 0; v < 256; v++) { sum += n[v]; if (sum * 2 >= all) { o[k] = v; break; } }
            }
            return o;
        }

        private static bool Measure(byte[] rgb, float[] far, float[] into)
        {
            var sum = new double[into.Length];
            var n = new int[Most + 1];
            for (int i = 0; i < far.Length; i++)
            {
                if (far[i] <= 0 || far[i] >= Most + 1) continue;
                int d = (int)far[i];
                n[d]++;
                for (int k = 0; k < 3; k++) sum[d * 3 + k] += rgb[i * 3 + k];
            }
            n[0] = n[1];
            for (int k = 0; k < 3; k++) sum[k] = sum[3 + k];
            if (Array.Exists(n, v => v < 200)) return false;
            // Far out is the open sea, or the inner land.
            for (int k = 0; k < 3; k++)
            {
                double open = 0;
                for (int d = Most - 7; d <= Most; d++) open += sum[d * 3 + k] / n[d] / 8;
                for (int d = 0; d <= Most; d++) into[d * 3 + k] = (float)(sum[d * 3 + k] / n[d] - open) * WorldNoise.Soft(Most, Most - 12, d);
            }
            // A coast changes most at its edge. Else there are two kinds of water here, and no rule.
            int most = 0;
            for (int d = 1; d <= Most; d++) if (Math.Abs(into[d * 3 + 1]) > Math.Abs(into[most * 3 + 1])) most = d;
            return most <= 10;
        }

        /// <summary>Adds what belongs to this distance.</summary>
        public static void Add(float[] to, float[] of, float far, float much)
        {
            if (far >= Most) return;
            int d = (int)far;
            float part = far - d;
            for (int k = 0; k < 3; k++) to[k] += (of[d * 3 + k] * (1 - part) + of[d * 3 + 3 + k] * part) * much;
        }

        /// <summary>How far each point is from the nearest zero, in two passes.</summary>
        public static void Far(float[] d, int w, int h)
        {
            const float slant = 1.40625f;
            for (int i = 0; i < d.Length; i++)
            {
                int x = i % w;
                float v = d[i];
                if (x > 0) v = Math.Min(v, d[i - 1] + 1);
                if (i >= w)
                {
                    v = Math.Min(v, d[i - w] + 1);
                    if (x > 0) v = Math.Min(v, d[i - w - 1] + slant);
                    if (x < w - 1) v = Math.Min(v, d[i - w + 1] + slant);
                }
                d[i] = v;
            }
            for (int i = d.Length - 1; i >= 0; i--)
            {
                int x = i % w;
                float v = d[i];
                if (x < w - 1) v = Math.Min(v, d[i + 1] + 1);
                if (i < d.Length - w)
                {
                    v = Math.Min(v, d[i + w] + 1);
                    if (x < w - 1) v = Math.Min(v, d[i + w + 1] + slant);
                    if (x > 0) v = Math.Min(v, d[i + w - 1] + slant);
                }
                d[i] = v;
            }
        }
    }
}
