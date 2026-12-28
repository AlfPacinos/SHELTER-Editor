using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Evens out borrowed face shapes: points beside each other move nearly the same way, but never across the lips.</summary>
    public sealed class HeadCalm
    {
        private readonly HeadMesh m;
        private readonly int[] one;
        private readonly List<int>[] beside;

        public HeadCalm(HeadMesh m)
        {
            this.m = m;
            one = m.Joined();
            beside = new List<int>[one.Length];
            for (int i = 0; i < m.Triangles.Length; i++)
            {
                int a = one[m.Triangles[i]], b = one[m.Triangles[i % 3 == 2 ? i - 2 : i + 1]];
                Add(a, b);
                Add(b, a);
            }
        }

        private void Add(int a, int b)
        {
            if (beside[a] == null) beside[a] = new List<int>();
            if (a != b && !beside[a].Contains(b)) beside[a].Add(b);
        }

        public void Smooth(int rounds)
        {
            foreach (string name in m.Shapes.Keys.ToArray())
            {
                HeadShape s = m.Shapes[name];
                var now = new Dictionary<int, Vector3>();
                for (int i = 0; i < s.Points.Length; i++) now[one[s.Points[i]]] = s.Moves[i];
                for (int r = 0; r < rounds; r++)
                {
                    var next = new Dictionary<int, Vector3>();
                    foreach (int i in now.Keys.Concat(now.Keys.SelectMany(k => beside[k] ?? new List<int>())).Distinct().ToArray())
                    {
                        now.TryGetValue(i, out Vector3 mine);
                        if (beside[i] == null || beside[i].Count == 0) { next[i] = mine; continue; }
                        // Teeth and eyes are pieces of their own; the skin has points of its own lip only.
                        Vector3 sum = Vector3.Zero;
                        float all = 0;
                        foreach (int k in beside[i])
                        {
                            now.TryGetValue(k, out Vector3 v);
                            float w = 1 / (0.01f + (m.Points[k] - m.Points[i]).Length());
                            sum += v * w;
                            all += w;
                        }
                        next[i] = (mine + sum / all) / 2;
                    }
                    now = next;
                }
                var points = new List<int>();
                var moves = new List<Vector3>();
                for (int i = 0; i < one.Length; i++)
                    if (m.Part[i] == HeadMesh.Skin && now.TryGetValue(one[i], out Vector3 v) && v.LengthSquared() > 1e-7f) { points.Add(i); moves.Add(v); }
                m.Shapes[name] = new HeadShape { Points = points.ToArray(), Moves = moves.ToArray() };
            }
        }
    }
}
