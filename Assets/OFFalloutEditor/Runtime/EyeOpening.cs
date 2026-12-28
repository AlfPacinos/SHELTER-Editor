using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// Reads the corners and the lids of the eyes from the model itself: looked at from the front, an eye is where the ball shows
    /// between the lids. The free face alone puts the eyes too low on people with deep or old faces.
    /// </summary>
    public static class EyeOpening
    {
        private const int Side = 96;
        private const float Reach = 1.7f;

        /// <summary>The dots of both eyes in units of the place, NaN for all others. Null when the model has no balls, or the lids are shut.</summary>
        public static Vector3[] Dots(ModelFile file, HeadPlace at)
        {
            if (!EyeBalls.Find(file.Points, file.Triangles, out EyeBalls.Ball a, out EyeBalls.Ball b)) return null;
            if (at.In(a.At).X < at.In(b.At).X) (a, b) = (b, a);
            Vector3 left = at.In(a.At), right = at.In(b.At);
            // Both eyes have to be where this face has its own, or it is another pair of balls.
            if (left.X < 0.05f || right.X > -0.05f || Math.Abs(left.Y) > 0.4f || Math.Abs(right.Y) > 0.4f) return null;
            var dots = Enumerable.Repeat(new Vector3(float.NaN), HeadDots.Count).ToArray();
            if (!Read(file, at, a, dots, false) || !Read(file, at, b, dots, true)) return null;
            return dots;
        }

        private static bool Read(ModelFile file, HeadPlace at, EyeBalls.Ball ball, Vector3[] dots, bool other)
        {
            Vector3 c = at.In(ball.At);
            float r = ball.Radius / at.Size, step = 2 * Reach * r / Side;
            var depth = new float[Side * Side];
            var eye = new bool[Side * Side];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
            var own = new HashSet<int>(ball.Points);
            for (int t = 0; t < file.Triangles.Length; t += 3)
            {
                Vector3 p = at.In(file.Points[file.Triangles[t]]), q = at.In(file.Points[file.Triangles[t + 1]]), s = at.In(file.Points[file.Triangles[t + 2]]);
                if (Math.Min(p.X, Math.Min(q.X, s.X)) > c.X + Reach * r || Math.Max(p.X, Math.Max(q.X, s.X)) < c.X - Reach * r) continue;
                if (Math.Min(p.Y, Math.Min(q.Y, s.Y)) > c.Y + Reach * r || Math.Max(p.Y, Math.Max(q.Y, s.Y)) < c.Y - Reach * r) continue;
                if (Math.Max(p.Z, Math.Max(q.Z, s.Z)) < c.Z) continue;
                bool mine = Math.Max((p - c).Length(), Math.Max((q - c).Length(), (s - c).Length())) < 1.25f * r
                    && (own.Contains(file.Triangles[t]) || Loose(file, t, at, c, r));
                // Lashes, glasses and brows on sheets of glass do not hide an eye.
                if (!mine && file.Materials[file.TriangleMaterial[t / 3]].CutOff > 0) continue;
                Paint(p, q, s, c, r, step, depth, eye, mine);
            }
            return Take(depth, eye, c, r, step, dots, other);
        }

        /// <summary>A second skin of the eye, such as the wet one over it: it lies on the ball, and looks away from its middle.</summary>
        private static bool Loose(ModelFile file, int t, HeadPlace at, Vector3 c, float r)
        {
            for (int k = 0; k < 3; k++)
            {
                int i = file.Triangles[t + k];
                Vector3 out1 = at.In(file.Points[i]) - c;
                if (Math.Abs(out1.Length() / r - 1) > 0.06f || Vector3.Dot(Vector3.Normalize(out1), at.Way(file.Normals[i])) < 0.97f) return false;
            }
            return true;
        }

        private static void Paint(Vector3 p, Vector3 q, Vector3 s, Vector3 c, float r, float step, float[] depth, bool[] eye, bool mine)
        {
            float area = (q.X - p.X) * (s.Y - p.Y) - (q.Y - p.Y) * (s.X - p.X);
            if (Math.Abs(area) < 1e-12f) return;
            float x0 = c.X - Reach * r, y0 = c.Y - Reach * r;
            int left = Math.Max(0, (int)((Math.Min(p.X, Math.Min(q.X, s.X)) - x0) / step)), right = Math.Min(Side - 1, (int)((Math.Max(p.X,
                Math.Max(q.X, s.X)) - x0) / step));
            int low = Math.Max(0, (int)((Math.Min(p.Y, Math.Min(q.Y, s.Y)) - y0) / step)), high = Math.Min(Side - 1, (int)((Math.Max(p.Y,
                Math.Max(q.Y, s.Y)) - y0) / step));
            for (int y = low; y <= high; y++)
                for (int x = left; x <= right; x++)
                {
                    float px = x0 + (x + 0.5f) * step, py = y0 + (y + 0.5f) * step;
                    float u = ((s.X - q.X) * (py - q.Y) - (s.Y - q.Y) * (px - q.X)) / area,
                        v = ((p.X - s.X) * (py - s.Y) - (p.Y - s.Y) * (px - s.X)) / area, w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    float z = u * p.Z + v * q.Z + w * s.Z;
                    int i = y * Side + x;
                    // Something far in front of the face, such as a visor, says nothing about the lids.
                    if (z <= depth[i] || !mine && z > c.Z + 2.2f * r) continue;
                    depth[i] = z;
                    eye[i] = mine;
                }
        }

        /// <summary>The ends of the spot where the ball shows.</summary>
        private static bool Take(float[] depth, bool[] eye, Vector3 c, float r, float step, Vector3[] dots, bool other)
        {
            var columns = new List<(int x, int low, int high)>();
            for (int x = 0; x < Side; x++)
            {
                // The longest run in each column: a gap in the skin elsewhere does not count.
                int from = -1, best = 0, low = 0;
                for (int y = 0; y <= Side; y++)
                {
                    if (y < Side && eye[y * Side + x]) { if (from < 0) from = y; continue; }
                    if (from >= 0 && y - from > best) { best = y - from; low = from; }
                    from = -1;
                }
                if (best >= 2) columns.Add((x, low, low + best - 1));
            }
            if (columns.Count < 4) return false;
            int wide = columns[columns.Count - 1].x - columns[0].x + 1, tall = columns.Max(k => k.high - k.low + 1);
            float across = wide * step / r, up = tall * step / r;
            // Without lids the whole ball shows, and with shut ones nothing: then the free face knows better.
            if (across < 0.8f || across > 2.3f || up < 0.15f || up > 1.75f || wide != columns.Count && columns.Count < wide * 0.8f) return false;
            Vector3 At(int x, float y)
            {
                int row = Math.Clamp((int)Math.Round(y), 0, Side - 1);
                float z = depth[row * Side + x];
                return new Vector3(c.X + (x + 0.5f - Side / 2f) * step, c.Y + (y + 0.5f - Side / 2f) * step, z);
            }
            var a = columns[0];
            var b = columns[columns.Count - 1];
            var m = columns[columns.Count / 2];
            Vector3 first = At(a.x, (a.low + a.high) / 2f), last = At(b.x, (b.low + b.high) / 2f);
            int half = other ? HeadDots.Sides : 0;
            // The left eye of the head has its inner corner at the smaller X.
            dots[half + HeadDots.EyeIn] = other ? last : first;
            dots[half + HeadDots.EyeOut] = other ? first : last;
            dots[half + HeadDots.EyeTop] = At(m.x, m.high);
            dots[half + HeadDots.EyeLow] = At(m.x, m.low);
            return true;
        }

        /// <summary>Dots of the user stay; the eyes that were read fill in the others.</summary>
        public static Vector3[] With(Vector3[] byHand, Vector3[] read)
        {
            if (read == null || byHand == null) return read ?? byHand;
            int[] eyes = Enumerable.Range(0, HeadDots.EyeLow + 1).SelectMany(i => new[] { i, i + HeadDots.Sides }).ToArray();
            // Somebody who moved one eye dot means the eyes to be elsewhere.
            if (eyes.Any(i => !float.IsNaN(byHand[i].X))) return byHand;
            return byHand.Select((d, i) => float.IsNaN(d.X) ? read[i] : d).ToArray();
        }
    }
}
