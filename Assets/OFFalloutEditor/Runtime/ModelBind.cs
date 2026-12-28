using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// Attaches a body to the skeleton: near bones pull hard, far ones hardly, and the pull is evened out along the skin, so a
    /// joint bends softly. A leg never pulls the other leg, nor an arm the belly.
    /// </summary>
    public static class ModelBind
    {
        private const int Rounds = 5;

        public static void Attach(ModelBody b)
        {
            int[] same = Weld(b.Points, out List<Vector3> points);
            List<int>[] near = Neighbours(b.File.Triangles, same, points.Count);
            var pull = new float[points.Count][];
            for (int i = 0; i < pull.Length; i++) pull[i] = Pull(points[i], b.Joints);
            for (int r = 0; r < Rounds; r++) pull = Even(pull, near);
            b.Bones = new int[b.Points.Length * 4];
            b.Weights = new float[b.Points.Length * 4];
            for (int i = 0; i < b.Points.Length; i++)
            {
                float[] w = pull[same[i]];
                float sum = 0;
                for (int k = 0; k < 4; k++)
                {
                    int best = -1;
                    for (int n = 0; n < w.Length; n++)
                        if ((best < 0 || w[n] > w[best]) && Array.IndexOf(b.Bones, n, i * 4, k) < 0) best = n;
                    b.Bones[i * 4 + k] = best;
                    sum += b.Weights[i * 4 + k] = w[best];
                }
                for (int k = 0; k < 4; k++) b.Weights[i * 4 + k] /= sum;
            }
        }

        /// <summary>Points at one place belong together. Models are full of seams, and a body would tear along them.</summary>
        private static int[] Weld(Vector3[] points, out List<Vector3> kept)
        {
            var known = new Dictionary<(int, int, int), int>();
            var same = new int[points.Length];
            kept = new List<Vector3>();
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i] * 4000;
                var key = ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z));
                if (!known.TryGetValue(key, out same[i]))
                {
                    known[key] = same[i] = kept.Count;
                    kept.Add(points[i]);
                }
            }
            return same;
        }

        private static List<int>[] Neighbours(int[] triangles, int[] same, int count)
        {
            var near = new List<int>[count];
            for (int i = 0; i < count; i++) near[i] = new List<int>(8);
            for (int i = 0; i < triangles.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = same[triangles[i + k]], b = same[triangles[i + (k + 1) % 3]];
                    if (a == b) continue;
                    if (!near[a].Contains(b)) near[a].Add(b);
                    if (!near[b].Contains(a)) near[b].Add(a);
                }
            return near;
        }

        private static float[] Pull(Vector3 p, Vector3[] at)
        {
            var w = new float[ModelBones.Count];
            float sum = 0;
            for (int b = 0; b < w.Length; b++)
            {
                if (b == ModelBones.ClavL || b == ModelBones.ClavR || Away(b, p, at)) continue;
                float d = Distance(p, at[b], at[ModelBones.End[b]]);
                sum += w[b] = 1f / MathF.Pow(d + 0.003f, 6);
            }
            for (int b = 0; b < w.Length; b++) w[b] /= sum;
            return w;
        }

        /// <summary>True for bones that cannot carry this point, however near they are.</summary>
        private static bool Away(int bone, Vector3 p, Vector3[] at)
        {
            bool left = bone >= ModelBones.ArmL && bone <= ModelBones.HandL || bone >= ModelBones.ThighL && bone <= ModelBones.ToeL;
            bool right = bone >= ModelBones.ArmR && bone <= ModelBones.HandR || bone >= ModelBones.ThighR;
            if (left && p.X < -0.004f || right && p.X > 0.004f) return true;
            // Inside the shoulders is the chest, unless the arm hangs and the point is outside the line from shoulder to hip.
            bool arm = left && bone <= ModelBones.HandL || right && bone <= ModelBones.HandR;
            if (!arm) return false;
            int o = left ? 0 : 4;
            Vector3 shoulder = at[ModelBones.ArmL + o], hip = at[ModelBones.ThighL + o];
            float t = Math.Min(1, Math.Max(0, (shoulder.Y - p.Y) / Math.Max(0.01f, shoulder.Y - hip.Y)));
            float side = Math.Abs(shoulder.X) + (Math.Abs(hip.X) + 0.03f - Math.Abs(shoulder.X)) * t;
            return Math.Abs(p.X) < side * 0.92f && p.Y > hip.Y;
        }

        private static float Distance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 way = b - a;
            float t = Vector3.Dot(p - a, way) / Math.Max(1e-9f, way.LengthSquared());
            return Vector3.Distance(p, a + way * Math.Min(1, Math.Max(0, t)));
        }

        private static float[][] Even(float[][] pull, List<int>[] near)
        {
            var next = new float[pull.Length][];
            for (int i = 0; i < pull.Length; i++)
            {
                if (near[i].Count == 0) { next[i] = pull[i]; continue; }
                var w = new float[ModelBones.Count];
                float share = 0.5f / near[i].Count;
                foreach (int n in near[i]) for (int b = 0; b < w.Length; b++) w[b] += pull[n][b] * share;
                for (int b = 0; b < w.Length; b++) w[b] += pull[i][b] * 0.5f;
                next[i] = w;
            }
            return next;
        }
    }
}
