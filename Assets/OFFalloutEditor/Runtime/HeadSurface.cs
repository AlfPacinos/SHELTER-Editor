using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Finds the nearest place on a surface of triangles, quickly: the space around it is cut into boxes, and each box knows
    /// its triangles. Unity works slowly with vectors, so the part that runs millions of times counts with plain numbers.</summary>
    public sealed class HeadSurface
    {
        public struct Hit
        {
            /// <summary>The place in the list of triangles, three points each; -1 for nothing found.</summary>
            public int Triangle;
            public float U, V, W, Distance;
            public Vector3 Place, Normal;
        }

        private const int MostCells = 3000000;
        private readonly Vector3[] a, b, c, normals;
        /// <summary>Where the triangles of each cell begin in "of".</summary>
        private readonly int[] first, of;
        private readonly int nx, ny, nz;
        private readonly Vector3 low;
        private readonly float cell;

        public HeadSurface(Vector3[] points, IList<int> triangles, float cell = 0.08f)
        {
            int count = triangles.Count / 3;
            a = new Vector3[count];
            b = new Vector3[count];
            c = new Vector3[count];
            normals = new Vector3[count];
            low = new Vector3(float.MaxValue);
            Vector3 high = -low;
            for (int i = 0; i < count; i++)
            {
                a[i] = points[triangles[i * 3]];
                b[i] = points[triangles[i * 3 + 1]];
                c[i] = points[triangles[i * 3 + 2]];
                Vector3 n = Vector3.Cross(b[i] - a[i], c[i] - a[i]);
                float size = n.Length();
                normals[i] = size < 1e-12f ? Vector3.Zero : n / size;
                low = Vector3.Min(low, Vector3.Min(a[i], Vector3.Min(b[i], c[i])));
                high = Vector3.Max(high, Vector3.Max(a[i], Vector3.Max(b[i], c[i])));
            }
            if (count == 0) low = high = Vector3.Zero;
            Vector3 box = high - low;
            while ((double)(box.X / cell + 1) * (box.Y / cell + 1) * (box.Z / cell + 1) > MostCells) cell *= 1.25f;
            this.cell = cell;
            nx = (int)(box.X / cell) + 1;
            ny = (int)(box.Y / cell) + 1;
            nz = (int)(box.Z / cell) + 1;
            first = new int[nx * ny * nz + 1];
            // Once to count, once to fill.
            for (int i = 0; i < count; i++) Each(i, at => first[at + 1]++);
            for (int i = 1; i < first.Length; i++) first[i] += first[i - 1];
            of = new int[first[first.Length - 1]];
            var next = (int[])first.Clone();
            for (int i = 0; i < count; i++) { int t = i; Each(i, at => of[next[at]++] = t); }
        }

        private static int In(float v, float cell, int most) { return Math.Min(most - 1, Math.Max(0, (int)(v / cell))); }

        private void Each(int i, Action<int> cellOf)
        {
            if (normals[i] == Vector3.Zero) return;
            Vector3 lo = Vector3.Min(a[i], Vector3.Min(b[i], c[i])) - low, hi = Vector3.Max(a[i], Vector3.Max(b[i], c[i])) - low;
            for (int x = In(lo.X, cell, nx); x <= In(hi.X, cell, nx); x++)
                for (int y = In(lo.Y, cell, ny); y <= In(hi.Y, cell, ny); y++)
                    for (int z = In(lo.Z, cell, nz); z <= In(hi.Z, cell, nz); z++) cellOf((x * ny + y) * nz + z);
        }

        private static int Floor(float v, float cell) { return (int)MathF.Floor(Math.Clamp(v / cell, -100000, 100000)); }

        /// <summary>The nearest place within "reach" whose side looks about the same way as "normal" (zero: any way).</summary>
        public Hit Near(Vector3 p, Vector3 normal, float reach, float alike = 0.2f)
        {
            var best = new Hit { Triangle = -1, Distance = reach };
            bool any = normal == Vector3.Zero;
            int rings = (int)MathF.Ceiling(reach / cell), cx = Floor(p.X - low.X, cell), cy = Floor(p.Y - low.Y, cell), cz = Floor(p.Z - low.Z, cell);
            for (int r = 0; r <= rings; r++)
            {
                if (best.Triangle >= 0 && best.Distance < (r - 1) * cell) break;
                int x0 = Math.Max(cx - r, 0), x1 = Math.Min(cx + r, nx - 1), y0 = Math.Max(cy - r, 0), y1 = Math.Min(cy + r, ny - 1);
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                    {
                        bool side = x - cx == r || cx - x == r || y - cy == r || cy - y == r;
                        for (int z = cz - r; z <= cz + r; z += side || r == 0 ? 1 : 2 * r)
                        {
                            if (z < 0 || z >= nz) continue;
                            int at = (x * ny + y) * nz + z;
                            for (int i = first[at]; i < first[at + 1]; i++)
                            {
                                int t = of[i];
                                Vector3 n = normals[t];
                                if (!any && n.X * normal.X + n.Y * normal.Y + n.Z * normal.Z < alike) continue;
                                Vector3 q = a[t];
                                float off = (p.X - q.X) * n.X + (p.Y - q.Y) * n.Y + (p.Z - q.Z) * n.Z;
                                if (off < best.Distance && -off < best.Distance) Try(t, p, ref best);
                            }
                        }
                    }
            }
            return best;
        }

        private void Try(int t, Vector3 p, ref Hit best)
        {
            Closest(p, a[t], b[t], c[t], out float u, out float v, out float w);
            Vector3 q = a[t] * u + b[t] * v + c[t] * w;
            float d = (q - p).Length();
            if (d >= best.Distance) return;
            best = new Hit { Triangle = t * 3, U = u, V = v, W = w, Distance = d, Place = q, Normal = normals[t] };
        }

        /// <summary>The place of a triangle nearest to p, as parts of its three corners.</summary>
        private static void Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float u, out float v, out float w)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a, bp = p - b, cp = p - c;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap), d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp), va = d3 * d6 - d5 * d4, vb = d5 * d2 - d1 * d6, vc = d1 * d4 - d3 * d2;
            if (d1 <= 0 && d2 <= 0) { v = w = 0; }
            else if (d3 >= 0 && d4 <= d3) { v = 1; w = 0; }
            else if (d6 >= 0 && d5 <= d6) { v = 0; w = 1; }
            else if (vc <= 0 && d1 >= 0 && d3 <= 0) { v = d1 / (d1 - d3); w = 0; }
            else if (vb <= 0 && d2 >= 0 && d6 <= 0) { v = 0; w = d2 / (d2 - d6); }
            else if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { w = (d4 - d3) / (d4 - d3 + (d5 - d6)); v = 1 - w; }
            else
            {
                float all = va + vb + vc;
                v = vb / all;
                w = vc / all;
            }
            u = 1 - v - w;
        }
    }
}
