using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>How far in front the skin of a head lies, seen from the front. What belongs inside the mouth is kept behind it.</summary>
    public sealed class HeadFront
    {
        private const float Cell = 0.02f, Wide = 0.7f, Low = -1.4f, High = 0.3f, Skin = 0.025f;
        private static readonly int Columns = (int)(2 * Wide / Cell), Rows = (int)((High - Low) / Cell);
        private readonly float[] front = new float[Columns * Rows];

        /// <summary>"count" triangles from the first one; those after are left out.</summary>
        public HeadFront(HeadMesh m, int count = int.MaxValue)
        {
            for (int i = 0; i < front.Length; i++) front[i] = float.NaN;
            for (int i = 0; i < m.Triangles.Length && i / 3 < count; i += 3) Draw(m.Points[m.Triangles[i]], m.Points[m.Triangles[i + 1]],
                m.Points[m.Triangles[i + 2]]);
        }

        private static Vector3 In(Vector3 p) { return new Vector3((p.X + Wide) / Cell, (p.Y - Low) / Cell, p.Z); }

        private void Draw(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Math.Max(a.Z, Math.Max(b.Z, c.Z)) < -0.8f) return;
            a = In(a); b = In(b); c = In(c);
            float all = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(all) < 1e-6f) return;
            int left = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), right = Math.Min(Columns - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)));
            int low = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), high = Math.Min(Rows - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            for (int y = low; y <= high; y++)
                for (int x = left; x <= right; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float v = ((px - a.X) * (c.Y - a.Y) - (py - a.Y) * (c.X - a.X)) / all, w = ((b.X - a.X) * (py - a.Y) - (b.Y - a.Y) * (px - a.X)) / all;
                    if (v < -0.01f || w < -0.01f || v + w > 1.01f) continue;
                    float z = a.Z + v * (b.Z - a.Z) + w * (c.Z - a.Z);
                    int i = y * Columns + x;
                    if (!(front[i] >= z)) front[i] = z;
                }
        }

        /// <summary>How far a place lies behind what is seen from the front there.</summary>
        public float Depth(Vector3 p)
        {
            Vector3 q = In(p);
            if (q.X < 0 || q.Y < 0 || q.X >= Columns || q.Y >= Rows) return 0;
            float z = front[(int)q.Y * Columns + (int)q.X];
            return float.IsNaN(z) ? 0 : z - p.Z;
        }

        /// <summary>How far a place has to go back to be behind the skin.</summary>
        private float Out(Vector3 p)
        {
            Vector3 q = In(p);
            float most = 0;
            for (int y = (int)q.Y - 1; y <= (int)q.Y + 1; y++)
                for (int x = (int)q.X - 1; x <= (int)q.X + 1; x++)
                {
                    if (x < 0 || y < 0 || x >= Columns || y >= Rows) continue;
                    float z = front[y * Columns + x];
                    if (!float.IsNaN(z)) most = Math.Max(most, p.Z + Skin - z);
                }
            return most;
        }

        /// <summary>The mouth goes back as a whole as far as most of it needs, and what still shows goes back alone.</summary>
        public void Behind(Vector3[] inside)
        {
            if (inside.Length == 0) return;
            var need = new List<float>();
            foreach (Vector3 p in inside) need.Add(Out(p));
            need.Sort();
            float all = Math.Min(0.15f, need[need.Count * 9 / 10]);
            for (int i = 0; i < inside.Length; i++)
            {
                inside[i].Z -= all;
                inside[i].Z -= Out(inside[i]);
            }
        }
    }
}
