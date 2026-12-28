using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>
    /// Lays the free face over another head, like a cloth that gets softer: first it is only moved and made larger, then it follows
    /// the surface more and more closely. After that every place of the one face is known on the other.
    /// </summary>
    public sealed class HeadFit
    {
        private readonly HeadTemplate face;
        private readonly HeadSurface surface;
        private readonly int[] one;
        private readonly List<int>[] beside;
        private int[][] near;
        private readonly bool[] front;
        /// <summary>The points of the free face, laid over the head.</summary>
        public readonly Vector3[] Places;

        public HeadFit(HeadTemplate face, HeadSurface surface)
        {
            this.face = face;
            this.surface = surface;
            HeadMesh m = face.Mesh;
            Places = (Vector3[])m.Points.Clone();
            one = m.Joined();
            beside = new List<int>[Places.Length];
            front = new bool[Places.Length];
            var seen = new HashSet<(int, int)>();
            for (int i = 0; i < m.Triangles.Length; i++)
            {
                int a = one[m.Triangles[i]], b = one[m.Triangles[i % 3 == 2 ? i - 2 : i + 1]];
                if (m.TriangleMaterial[i / 3] == HeadTemplate.SkinMaterial) front[a] = true;
                Join(seen, a, b);
                Join(seen, b, a);
            }
            // The back of the head and the shoulders are hair and clothes on other models: they only follow.
            for (int i = 0; i < front.Length; i++) front[i] = front[i] && face.IsFace(i);
            // Teeth and tongue are not joined with the skin: they hang on its nearest points.
            foreach (int i in Enumerable.Range(0, Places.Length).Where(i => one[i] == i && m.Part[i] == HeadMesh.Skin && Loose(i)))
                foreach (int k in Enumerable.Range(0, Places.Length).Where(k => front[k]
                    && one[k] == k).OrderBy(k => (m.Points[k] - m.Points[i]).LengthSquared()).Take(3)) beside[i].Add(k);
        }

        private bool Loose(int i)
        {
            int m = face.MaterialOf(i);
            return m == HeadTemplate.TeethMaterial || m == HeadTemplate.TongueMaterial;
        }

        private void Join(HashSet<(int, int)> seen, int a, int b)
        {
            if (beside[a] == null) beside[a] = new List<int>();
            if (a != b && seen.Add((a, b))) beside[a].Add(b);
        }

        /// <summary>"dots" are the places set by hand or null; NaN in one of them means: find it yourself. Returns how far off it is.</summary>
        public float Run(Vector3[] dots)
        {
            for (int i = 0; i < 12; i++) Whole(i < 6 ? 0.5f : 0.25f, dots);
            float[] soft = { 60, 30, 16, 8, 4, 2, 1.2f, 1, 1, 1 };
            float off = 1;
            foreach (float s in soft) off = Closer(s, s > 10 ? 0.35f : s > 2 ? 0.2f : 0.12f, dots);
            if (Like() < 0.72f)
            {
                // On a face of a few flat sides there is nothing to hold on to, and the cloth crumples. Then it keeps its shape, and only the
                // depth and the dots of the user change it.
                Array.Copy(face.Mesh.Points, Places, Places.Length);
                if (dots != null && dots.Count(d => !float.IsNaN(d.X)) > 2) for (int i = 0; i < 6; i++) Whole(0, dots);
                foreach (float s in new[] { 90f, 60, 60 }) off = Closer(s, 0.35f, dots, true);
            }
            return off;
        }

        /// <summary>How well the eyes, the nose and the mouth kept their distances: 1 is just like the free face.</summary>
        private float Like()
        {
            int[] d = { HeadDots.EyeIn, HeadDots.EyeOut, HeadDots.Twin(HeadDots.EyeOut), HeadDots.Nose, HeadDots.MouthEnd,
                HeadDots.Twin(HeadDots.MouthEnd), HeadDots.Chin };
            float worst = 1;
            for (int i = 0; i < d.Length; i++)
                for (int k = 0; k < i; k++)
                {
                    float was = (face.Mesh.Points[face.Dots[d[i]]] - face.Mesh.Points[face.Dots[d[k]]]).Length(),
                        now = (Places[face.Dots[d[i]]] - Places[face.Dots[d[k]]]).Length();
                    if (was > 0.15f) worst = Math.Min(worst, Math.Min(now / was, was / Math.Max(1e-6f, now)));
                }
            return worst;
        }

        /// <summary>Moves and stretches the whole face so that it lies better.</summary>
        private void Whole(float reach, Vector3[] dots)
        {
            Vector3[] normals = Normals();
            Vector3 from = Vector3.Zero, to = Vector3.Zero;
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            for (int i = 0; i < Places.Length; i++)
            {
                if (one[i] != i || !front[i]) continue;
                HeadSurface.Hit h = surface.Near(Places[i], normals[i], reach, 0.5f);
                if (h.Triangle < 0) continue;
                a.Add(Places[i]);
                b.Add(h.Place);
            }
            if (dots != null)
                for (int d = 0; d < dots.Length; d++)
                    if (!float.IsNaN(dots[d].X))
                        for (int k = 0; k < Math.Max(4, a.Count / 60); k++) { a.Add(Places[face.Dots[d]]); b.Add(dots[d]); }
            if (a.Count < 12) return;
            foreach (Vector3 v in a) from += v / a.Count;
            foreach (Vector3 v in b) to += v / b.Count;
            float size = 0, up = 0;
            for (int i = 0; i < a.Count; i++)
            {
                size += Vector3.Dot(a[i] - from, b[i] - to);
                up += (a[i] - from).LengthSquared();
            }
            float grow = Math.Clamp(size / Math.Max(1e-9f, up), 0.8f, 1.25f);
            for (int i = 0; i < Places.Length; i++) Places[i] = to + (Places[i] - from) * grow;
        }

        private Vector3[] Normals()
        {
            var n = new Vector3[Places.Length];
            int[] t = face.Mesh.Triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 f = Vector3.Cross(Places[t[i + 1]] - Places[t[i]], Places[t[i + 2]] - Places[t[i]]);
                for (int k = 0; k < 3; k++) n[one[t[i + k]]] += f;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[one[i]].LengthSquared() > 1e-20f ? Vector3.Normalize(n[one[i]]) : Vector3.UnitZ;
            return n;
        }

        /// <summary>Each point wants to go to the surface, and also to go the same way as the points beside it.</summary>
        private float Closer(float soft, float reach, Vector3[] dots, bool deep = false)
        {
            Vector3[] normals = Normals();
            var want = new Vector3[Places.Length];
            var pull = new float[Places.Length];
            var far = new float[Places.Length];
            Parallel.For(0, Places.Length, i =>
            {
                if (one[i] != i || !front[i]) return;
                HeadSurface.Hit h = surface.Near(Places[i], normals[i], reach, 0.45f);
                if (h.Triangle < 0) return;
                want[i] = h.Place - Places[i];
                if (deep) want[i] = new Vector3(0, 0, want[i].Z);
                pull[i] = 1;
                far[i] = h.Distance;
            });
            float sum = far.Sum();
            int found = pull.Count(p => p > 0);
            if (dots != null)
                for (int d = 0; d < dots.Length; d++)
                    if (!float.IsNaN(dots[d].X))
                    {
                        int i = one[face.Dots[d]];
                        want[i] = dots[d] - Places[i];
                        pull[i] = 40;
                    }
            var go = new Vector3[Places.Length];
            if (near == null) near = beside.Select((l, i) => one[i] != i || l == null || l.Count == 0 ? null : l.ToArray()).ToArray();
            for (int round = 0; round < 80; round++)
                for (int i = 0; i < go.Length; i++)
                {
                    if (near[i] == null) continue;
                    int[] by = near[i];
                    float x = 0, y = 0, z = 0, much = soft / by.Length, all = pull[i] + soft;
                    for (int k = 0; k < by.Length; k++) { Vector3 g = go[by[k]]; x += g.X; y += g.Y; z += g.Z; }
                    Vector3 w = want[i];
                    go[i] = new Vector3((w.X * pull[i] + x * much) / all, (w.Y * pull[i] + y * much) / all, (w.Z * pull[i] + z * much) / all);
                }
            for (int i = 0; i < Places.Length; i++) Places[i] += go[one[i]];
            return found == 0 ? 1 : sum / found;
        }
    }
}
