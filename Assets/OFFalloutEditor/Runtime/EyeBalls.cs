using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// Finds the eyes of a model by their shape: two loose pieces that are round, equally big and side by side. Most realistic models
    /// have such balls, also those without bones for the eyes.
    /// </summary>
    public static class EyeBalls
    {
        public struct Ball { public Vector3 At; public float Radius, Off; public int[] Points; }

        /// <summary>False when no such pair is there. Which one is the left eye is not known here.</summary>
        public static bool Find(Vector3[] points, int[] triangles, out Ball one, out Ball other)
        {
            one = other = default;
            if (triangles.Length == 0) return false;
            float low = float.MaxValue, high = float.MinValue;
            foreach (int i in triangles) { low = Math.Min(low, points[i].Y); high = Math.Max(high, points[i].Y); }
            float tall = high - low;
            List<Ball> balls = Pieces(points, triangles).Select(p => Fit(points, p)).Where(b => b.Off < 0.08f && b.Radius > tall * 0.002f
                && b.Radius < tall * 0.12f && b.At.Y > low + tall * 0.35f).ToList();
            float best = float.MaxValue;
            for (int i = 0; i < balls.Count; i++)
                for (int k = i + 1; k < balls.Count; k++)
                {
                    Ball a = balls[i], b = balls[k];
                    float r = (a.Radius + b.Radius) / 2, apart = (a.At - b.At).Length() / r, level = Math.Abs(a.At.Y - b.At.Y) / r,
                        same = Math.Abs(a.Radius - b.Radius) / r;
                    if (apart < 2.6f || apart > 8 || level > 0.5f || same > 0.15f) continue;
                    // People have their eyes about five times the size of a ball apart.
                    float off = a.Off + b.Off + level * 0.2f + same * 0.5f + Math.Abs(apart - 5.2f) * 0.03f;
                    if (off >= best) continue;
                    best = off;
                    one = a;
                    other = b;
                }
            return best < float.MaxValue;
        }

        /// <summary>The points of each loose piece. Points at one place count as one, so that seams do not cut a piece.</summary>
        private static IEnumerable<int[]> Pieces(Vector3[] points, int[] triangles)
        {
            var at = new Dictionary<Vector3, int>();
            var of = new int[points.Length];
            var up = new int[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                up[i] = i;
                if (!at.TryGetValue(points[i], out of[i])) at[points[i]] = of[i] = i;
            }
            int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = Root(of[triangles[i]]);
                up[Root(of[triangles[i + 1]])] = a;
                up[Root(of[triangles[i + 2]])] = a;
            }
            return triangles.Distinct().GroupBy(t => Root(of[t])).Where(g => g.Count() >= 12 && g.Count() < 4000).Select(g => g.ToArray()).ToList();
        }

        /// <summary>The ball that lies nearest to the points. Off: how far they are from it, in sizes of its radius.</summary>
        private static Ball Fit(Vector3[] points, int[] piece)
        {
            var no = new Ball { Off = 1 };
            Vector3 middle = Vector3.Zero, lo = new Vector3(float.MaxValue), hi = -lo;
            foreach (int i in piece) { middle += points[i] / piece.Length; lo = Vector3.Min(lo, points[i]); hi = Vector3.Max(hi, points[i]); }
            Vector3 box = hi - lo;
            float size = Math.Max(box.X, Math.Max(box.Y, box.Z));
            // Of a flat piece no ball can be told; half a ball is enough.
            if (size <= 0 || Math.Min(box.X, box.Y) < size * 0.6f || box.Z < size * 0.2f) return no;
            var m = new double[4, 5];
            foreach (int i in piece)
            {
                Vector3 p = (points[i] - middle) / size;
                double[] row = { p.X, p.Y, p.Z, 1, p.LengthSquared() };
                for (int r = 0; r < 4; r++) for (int c = 0; c < 5; c++) m[r, c] += row[r] * row[c];
            }
            for (int r = 0; r < 4; r++)
            {
                int top = Enumerable.Range(r, 4 - r).OrderByDescending(k => Math.Abs(m[k, r])).First();
                if (Math.Abs(m[top, r]) < 1e-9) return no;
                for (int c = 0; c < 5; c++) (m[r, c], m[top, c]) = (m[top, c], m[r, c]);
                for (int k = 0; k < 4; k++)
                {
                    if (k == r) continue;
                    double f = m[k, r] / m[r, r];
                    for (int c = r; c < 5; c++) m[k, c] -= f * m[r, c];
                }
            }
            var at = new Vector3((float)(m[0, 4] / m[0, 0]), (float)(m[1, 4] / m[1, 1]), (float)(m[2, 4] / m[2, 2])) / 2;
            double square = m[3, 4] / m[3, 3] + at.LengthSquared();
            if (square <= 0) return no;
            float radius = (float)Math.Sqrt(square);
            float off = piece.Average(i => Math.Abs(((points[i] - middle) / size - at).Length() - radius)) / radius;
            return new Ball { At = middle + at * size, Radius = radius * size, Off = off, Points = piece };
        }
    }
}
