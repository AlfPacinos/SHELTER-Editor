using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// Looks for the joints of a body without a skeleton in its outline from the front. It works for a person who stands with
    /// the arms away from the body; everything can be put right by hand afterwards.
    /// </summary>
    public static class ModelGuess
    {
        private const int Size = 200;

        /// <summary>The outline from the front: which squares, a 200th of the height wide, the body covers. The middle is column 200.</summary>
        private static bool[,] Outline(ModelBody b)
        {
            var on = new bool[Size * 2 + 1, Size + 1];
            int[] t = b.File.Triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 p = b.Points[t[i]], q = b.Points[t[i + 1]], r = b.Points[t[i + 2]];
                float longest = Math.Max(Flat(p, q), Math.Max(Flat(q, r), Flat(r, p)));
                int n = Math.Min(400, (int)(longest * Size * 1.5f) + 1);
                for (int u = 0; u <= n; u++)
                    for (int v = 0; v <= n - u; v++)
                    {
                        Vector3 s = (p * u + q * v + r * (n - u - v)) / n;
                        int x = (int)MathF.Round(s.X * Size) + Size, y = (int)MathF.Round(s.Y * Size);
                        if (x >= 0 && x <= Size * 2 && y >= 0 && y <= Size) on[x, y] = true;
                    }
            }
            return on;
        }

        private static float Flat(Vector3 a, Vector3 b) { return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }

        /// <summary>From the middle outwards: how far the body goes on in this row without a gap.</summary>
        private static float Half(bool[,] on, int y)
        {
            int x = Size;
            while (x < Size * 2 && (on[x + 1, y] || x + 2 <= Size * 2 && on[x + 2, y])) x++;
            return (x - Size) / (float)Size;
        }

        private static float Depth(ModelBody b, float x, float y, float near)
        {
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 p in b.Points)
            {
                if (Math.Abs(p.X - x) > near || Math.Abs(p.Y - y) > near) continue;
                low = Math.Min(low, p.Z);
                high = Math.Max(high, p.Z);
            }
            return low > high ? (near < 0.2f ? Depth(b, x, y, near * 2) : 0) : (low + high) / 2;
        }

        public static void Joints(ModelBody b)
        {
            bool[,] on = Outline(b);
            // The crotch: the lowest row where the body covers the middle.
            int crotch = Size * 47 / 100;
            for (int y = Size * 30 / 100; y < Size * 58 / 100; y++)
                if (on[Size, y] && on[Size, y + 2] && on[Size, y + 4]) { crotch = y; break; }
            float hipY = Math.Min(0.56f, Math.Max(0.45f, crotch / (float)Size + 0.045f));
            float waist = Enumerable.Range(Size * 58 / 100, Size * 8 / 100).Min(y => Half(on, y));
            waist = Math.Min(0.13f, Math.Max(0.07f, waist));
            Vector3 At(float x, float y, float near) { return new Vector3(x, y, Depth(b, x, y, near)); }
            Vector3[] j = b.Joints;
            j[ModelBones.Hips] = At(0, hipY + 0.02f, 0.03f);
            j[ModelBones.Neck] = At(0, 0.835f, 0.03f);
            j[ModelBones.Head] = At(0, 0.88f, 0.03f);
            j[ModelBones.Chest] = Vector3.Lerp(j[ModelBones.Hips], j[ModelBones.Neck], 0.6f);

            // The hand is the point furthest out; it tells whether the arms are held level or hang down.
            Vector3 tip = b.Points.Where(p => p.Y > 0.3f && p.Y < 0.95f).OrderByDescending(p => p.X).FirstOrDefault();
            var shoulder = At(waist * 0.95f + 0.015f, 0.8f, 0.03f);
            if (tip.X < waist + 0.05f) tip = new Vector3(waist + 0.05f, 0.42f, shoulder.Z);
            Vector3 wrist = Vector3.Lerp(shoulder, tip, 0.77f), elbow = Vector3.Lerp(shoulder, tip, 0.41f);
            j[ModelBones.ArmL] = shoulder;
            j[ModelBones.ForeL] = Middle(b, shoulder, tip, elbow);
            j[ModelBones.HandL] = Middle(b, shoulder, tip, wrist);

            float Leg(float y)
            {
                int row = (int)(y * Size), first = -1, last = -1;
                for (int x = Size; x <= Size * 3 / 2; x++) if (on[x, row]) { if (first < 0) first = x; last = x; } else if (first >= 0 && x > last + 3) break;
                return first < 0 ? 0.05f : Math.Max(0.02f, ((first + last) / 2f - Size) / Size);
            }
            float ankle = Leg(0.06f), knee = Leg(hipY * 0.54f);
            j[ModelBones.ThighL] = At(Math.Min(waist * 0.62f, Math.Max(0.045f, knee)), hipY, 0.03f);
            j[ModelBones.ShinL] = At(knee, hipY * 0.54f, 0.02f);
            float heel = b.Points.Where(p => p.Y < 0.05f && p.X > 0).Select(p => p.Z).DefaultIfEmpty(-0.04f).Min();
            float toe = b.Points.Where(p => p.Y < 0.05f && p.X > 0).Select(p => p.Z).DefaultIfEmpty(0.1f).Max();
            j[ModelBones.FootL] = new Vector3(ankle, 0.055f, heel + (toe - heel) * 0.28f);
            j[ModelBones.ToeL] = new Vector3(Leg(0.02f), 0.014f, heel + (toe - heel) * 0.72f);
            foreach (int left in new[] { ModelBones.ArmL, ModelBones.ForeL, ModelBones.HandL, ModelBones.ThighL, ModelBones.ShinL, ModelBones.FootL,
                ModelBones.ToeL })
                j[ModelBones.Twin(left)] = new Vector3(-j[left].X, j[left].Y, j[left].Z);
        }

        /// <summary>The middle of the arm where a plane across it cuts it.</summary>
        private static Vector3 Middle(ModelBody b, Vector3 from, Vector3 to, Vector3 at)
        {
            Vector3 way = ModelBones.Way(from, to), low = new Vector3(9), high = new Vector3(-9);
            foreach (Vector3 p in b.Points)
            {
                if (Math.Abs(Vector3.Dot(p - at, way)) > 0.02f || Vector3.Distance(p, at) > 0.09f) continue;
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }
            return low.X > high.X ? at : (low + high) / 2;
        }
    }
}
