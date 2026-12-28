using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>A line across the face through three dots, as a height for each place between left and right.</summary>
    public struct HeadLine
    {
        public Vector3 Left, Middle, Right;

        public HeadLine(Vector3 left, Vector3 middle, Vector3 right) { Left = left; Middle = middle; Right = right; }

        /// <summary>0 in the middle, 1 at the left end, -1 at the right one.</summary>
        public float Along(float x)
        {
            float d = x - Middle.X;
            return d >= 0 ? d / Math.Max(1e-4f, Left.X - Middle.X) : d / Math.Max(1e-4f, Middle.X - Right.X);
        }

        public Vector3 At(float x)
        {
            float t = Along(x), k = Math.Min(1, t * t);
            return Vector3.Lerp(Middle, t >= 0 ? Left : Right, k);
        }
    }

    /// <summary>Opens the mouth of a head. Many models have closed lips that are one skin: they are cut along the line between them.</summary>
    public static class HeadLips
    {
        /// <summary>How far from the line the two lips are told apart.</summary>
        private const float Reach = 0.16f;

        /// <summary>Gives every point near the mouth its lip, and cuts them apart where they hang together. True when it had to cut.</summary>
        public static bool Open(HeadMesh m, HeadLine lips)
        {
            if (Apart(m, lips)) return false;
            var f = new HeadFine(m);
            float Over(Vector3 p) { return p.Y - lips.At(p.X).Y; }
            bool Near(Vector3 p) { return Math.Abs(lips.Along(p.X)) < 1 && Math.Abs(Over(p)) < Reach && p.Z > lips.At(p.X).Z - 0.12f; }
            var cut = new HashSet<int>(f.Split((a, b) =>
            {
                float x = Over(a), y = Over(b);
                if (x > 0 == y > 0 || !Near(a) && !Near(b)) return 0;
                // Found in steps, as the line is bent.
                float low = 0, high = 1;
                for (int i = 0; i < 12; i++)
                {
                    float mid = (low + high) / 2;
                    if (Over(Vector3.Lerp(a, b, mid)) > 0 == x > 0) low = mid; else high = mid;
                }
                float t = (low + high) / 2;
                return Near(Vector3.Lerp(a, b, t)) ? Math.Clamp(t, 0.001f, 0.999f) : 0;
            }));
            var twin = new Dictionary<int, int>();
            for (int i = 0; i < f.Triangles.Count; i += 3)
            {
                Vector3 middle = (f.Points[f.Triangles[i]] + f.Points[f.Triangles[i + 1]] + f.Points[f.Triangles[i + 2]]) / 3;
                if (!Near(middle)) continue;
                bool above = Over(middle) > 0;
                for (int k = i; k < i + 3; k++)
                {
                    int p = f.Triangles[k];
                    if (!cut.Contains(p))
                    {
                        if (f.Side[p] == 0 && Near(f.Points[p])) f.Side[p] = (byte)(above ? 1 : 2);
                        continue;
                    }
                    if (above) { f.Side[p] = 1; continue; }
                    if (!twin.TryGetValue(p, out int q))
                    {
                        twin[p] = q = f.Copy(p);
                        f.Side[q] = 2;
                    }
                    f.Triangles[k] = q;
                }
            }
            f.Put(m);
            return true;
        }

        /// <summary>Goes from the upper lip over the skin. When that never reaches the lower one, the lips are two already.</summary>
        private static bool Apart(HeadMesh m, HeadLine lips)
        {
            int[] one = m.Joined();
            bool In(Vector3 p) { return Math.Abs(p.X - lips.Middle.X) < 0.6f * (lips.Left.X - lips.Middle.X)
                && Math.Abs(p.Y - lips.At(p.X).Y) < Reach && p.Z > lips.At(p.X).Z - 0.1f; }
            var beside = new Dictionary<int, List<int>>();
            for (int i = 0; i < m.Triangles.Length; i++)
            {
                int a = one[m.Triangles[i]], b = one[m.Triangles[i % 3 == 2 ? i - 2 : i + 1]];
                if (m.Part[a] != HeadMesh.Skin || !In(m.Points[a]) || !In(m.Points[b])) continue;
                foreach (var (x, y) in new[] { (a, b), (b, a) })
                {
                    if (!beside.TryGetValue(x, out List<int> l)) beside[x] = l = new List<int>();
                    l.Add(y);
                }
            }
            int[] upper = beside.Keys.Where(i => m.Points[i].Y > lips.At(m.Points[i].X).Y + Reach * 0.6f).ToArray();
            int[] lower = beside.Keys.Where(i => m.Points[i].Y < lips.At(m.Points[i].X).Y - Reach * 0.6f).ToArray();
            if (upper.Length == 0 || lower.Length == 0) return false;
            var top = Reached(beside, upper);
            if (lower.Any(top.Contains)) return false;
            Tell(m, lips, one, top, Reached(beside, lower));
            return true;
        }

        /// <summary>Which lip each point belongs to, out to the ends of the mouth: the one that is nearer over the skin.</summary>
        private static void Tell(HeadMesh m, HeadLine lips, int[] one, HashSet<int> top, HashSet<int> under)
        {
            bool In(Vector3 p) { return Math.Abs(lips.Along(p.X)) < 1.02f && Math.Abs(p.Y - lips.At(p.X).Y) < Reach && p.Z > lips.At(p.X).Z - 0.35f; }
            var beside = new Dictionary<int, List<int>>();
            for (int i = 0; i < m.Triangles.Length; i++)
            {
                int a = one[m.Triangles[i]], b = one[m.Triangles[i % 3 == 2 ? i - 2 : i + 1]];
                if (m.Part[a] != HeadMesh.Skin || !In(m.Points[a]) || !In(m.Points[b])) continue;
                foreach (var (x, y) in new[] { (a, b), (b, a) })
                {
                    if (!beside.TryGetValue(x, out List<int> l)) beside[x] = l = new List<int>();
                    l.Add(y);
                }
            }
            var side = new byte[one.Length];
            var way = new Dictionary<int, float>();
            var todo = new SortedSet<(float, int)>();
            foreach (int i in top.Concat(under))
            {
                side[i] = (byte)(top.Contains(i) ? 1 : 2);
                way[i] = 0;
                if (beside.ContainsKey(i)) todo.Add((0, i));
            }
            while (todo.Count > 0)
            {
                (float far, int i) = todo.Min;
                todo.Remove((far, i));
                foreach (int k in beside[i])
                {
                    float d = far + (m.Points[i] - m.Points[k]).Length();
                    if (way.TryGetValue(k, out float old) && old <= d) continue;
                    if (old > 0) todo.Remove((old, k));
                    way[k] = d;
                    side[k] = side[i];
                    todo.Add((d, k));
                }
            }
            m.Side = new byte[one.Length];
            for (int i = 0; i < one.Length; i++) m.Side[i] = side[one[i]];
            m.Changed();
        }

        /// <summary>
        /// How much each point also moves like the other lip: a half where both lips are one skin, at the corners of the mouth, and
        /// nothing a little further on. Without it the corner would be torn when the mouth opens.
        /// </summary>
        public static float[] Corners(HeadMesh m)
        {
            const float Soft = 0.13f;
            int[] one = m.Joined();
            var beside = new Dictionary<int, HashSet<int>>();
            var far = new Dictionary<int, float>();
            for (int i = 0; i < m.Triangles.Length; i++)
            {
                int a = one[m.Triangles[i]], b = one[m.Triangles[i % 3 == 2 ? i - 2 : i + 1]];
                if (m.Side[a] + m.Side[b] == 0) continue;
                foreach (var (x, y) in new[] { (a, b), (b, a) })
                {
                    if (!beside.TryGetValue(x, out HashSet<int> l)) beside[x] = l = new HashSet<int>();
                    l.Add(y);
                }
                if (m.Side[a] + m.Side[b] == 3 && m.Side[a] != 0 && m.Side[b] != 0) far[a] = far[b] = 0;
            }
            var todo = new SortedSet<(float, int)>(far.Select(k => (k.Value, k.Key)));
            while (todo.Count > 0)
            {
                (float d, int i) = todo.Min;
                todo.Remove((d, i));
                if (!beside.TryGetValue(i, out HashSet<int> next)) continue;
                foreach (int k in next)
                {
                    float to = d + (m.Points[i] - m.Points[k]).Length();
                    if (to >= Soft || far.TryGetValue(k, out float old) && old <= to) continue;
                    if (far.ContainsKey(k)) todo.Remove((far[k], k));
                    far[k] = to;
                    todo.Add((to, k));
                }
            }
            return one.Select(i => far.TryGetValue(i, out float d) ? 0.5f * (1 - d / Soft) : 0).ToArray();
        }

        private static HashSet<int> Reached(Dictionary<int, List<int>> beside, int[] from)
        {
            var seen = new HashSet<int>(from);
            var todo = new Queue<int>(from);
            while (todo.Count > 0) foreach (int k in beside[todo.Dequeue()]) if (seen.Add(k)) todo.Enqueue(k);
            return seen;
        }
    }
}
