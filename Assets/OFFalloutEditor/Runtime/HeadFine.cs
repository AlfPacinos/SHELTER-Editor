using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Splits triangles of a head, so that a face of few points can bend too, and so that the lips can be cut apart.</summary>
    public sealed class HeadFine
    {
        public readonly List<Vector3> Points, Normals;
        private readonly List<Vector2> uvs;
        private readonly List<Vector4> tints;
        private readonly List<byte> part;
        public readonly List<byte> Side;
        public List<int> Triangles, Materials;

        public HeadFine(HeadMesh m)
        {
            Points = new List<Vector3>(m.Points);
            Normals = new List<Vector3>(m.Normals);
            uvs = new List<Vector2>(m.Uvs);
            tints = new List<Vector4>(m.Tints);
            part = new List<byte>(m.Part);
            Side = new List<byte>(m.Side ?? new byte[m.Points.Length]);
            Triangles = new List<int>(m.Triangles);
            Materials = new List<int>(m.TriangleMaterial);
        }

        public void Put(HeadMesh m)
        {
            m.Points = Points.ToArray();
            m.Normals = Normals.ToArray();
            m.Uvs = uvs.ToArray();
            m.Tints = tints.ToArray();
            m.Part = part.ToArray();
            m.Side = Side.ToArray();
            m.Triangles = Triangles.ToArray();
            m.TriangleMaterial = Materials.ToArray();
            m.Changed();
        }

        public int Copy(int i)
        {
            Points.Add(Points[i]);
            Normals.Add(Normals[i]);
            uvs.Add(uvs[i]);
            tints.Add(tints[i]);
            part.Add(part[i]);
            Side.Add(Side[i]);
            return Points.Count - 1;
        }

        private int Between(int a, int b, float t)
        {
            int i = Copy(a);
            Points[i] = Vector3.Lerp(Points[a], Points[b], t);
            Vector3 n = Vector3.Lerp(Normals[a], Normals[b], t);
            Normals[i] = n.LengthSquared() > 1e-8f ? Vector3.Normalize(n) : Normals[a];
            uvs[i] = Vector2.Lerp(uvs[a], uvs[b], t);
            tints[i] = Vector4.Lerp(tints[a], tints[b], t);
            return i;
        }

        /// <summary>"where" says for an edge at which part of it, from the first point to the second, it is split; 0 for not at all. It
        /// must give the same place from both ends, or gaps open. Returns the new points.</summary>
        public List<int> Split(Func<Vector3, Vector3, float> where)
        {
            var made = new Dictionary<(int, int), int>();
            var fresh = new List<int>();
            int At(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (made.TryGetValue(key, out int i)) return i;
                float t = where(Points[key.Item1], Points[key.Item2]);
                i = t <= 0 ? -1 : Between(key.Item1, key.Item2, t);
                if (i >= 0) fresh.Add(i);
                return made[key] = i;
            }
            var t2 = new List<int>();
            var m2 = new List<int>();
            for (int i = 0; i < Triangles.Count; i += 3)
            {
                int a = Triangles[i], b = Triangles[i + 1], c = Triangles[i + 2], from = t2.Count;
                int ab = At(a, b), bc = At(b, c), ca = At(c, a), n = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                // Turned until the split edges stand first.
                for (int k = 0; k < 2 && n > 0 && n < 3 && (ab < 0 || n == 2 && bc < 0); k++)
                {
                    (a, b, c) = (b, c, a);
                    (ab, bc, ca) = (bc, ca, ab);
                }
                if (n == 0) t2.AddRange(new[] { a, b, c });
                else if (n == 1) t2.AddRange(new[] { a, ab, c, ab, b, c });
                else if (n == 2) t2.AddRange(new[] { a, ab, c, ab, bc, c, ab, b, bc });
                else t2.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                for (int k = from; k < t2.Count; k += 3) m2.Add(Materials[i / 3]);
            }
            Triangles = t2;
            Materials = m2;
            return fresh;
        }

        /// <summary>Until no edge is longer than "longest" says for its middle. A limit keeps strange models from growing without end.</summary>
        public void Refine(Func<Vector3, float> longest, int most)
        {
            for (int round = 0; round < 6; round++)
            {
                int before = Triangles.Count;
                if (before / 3 > most) return;
                Split((a, b) => (a - b).Length() > longest((a + b) / 2) ? 0.5f : 0);
                if (Triangles.Count == before) return;
            }
        }
    }
}
