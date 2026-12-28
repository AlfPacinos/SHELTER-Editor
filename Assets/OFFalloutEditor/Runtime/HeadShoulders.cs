using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Neck and shoulders of the free face in a shirt, for models that end at the chin. The heads of the game reach down to
    /// the lower edge of the window.</summary>
    public static class HeadShoulders
    {
        /// <summary>True when nothing of the model reaches down to where shoulders are.</summary>
        public static bool Missing(HeadMesh m)
        {
            return !m.Triangles.Any(i => m.Points[i].Y < -1.5f);
        }

        /// <summary>How far a place is below the collar: over 0 there is cloth.</summary>
        private static float Cloth(Vector3 p) { return -1.40f - 0.42f * p.Z + 0.10f * Math.Min(1, Math.Abs(p.X) / 0.6f) - p.Y; }

        /// <summary>"places" are the points of the free face as they lie on the model, or its own points.</summary>
        public static void Add(HeadMesh m, HeadTemplate face, Vector3[] places, Vector3 skin, Vector3 shirt)
        {
            HeadMesh t = face.Mesh;
            var at = new Dictionary<int, int>();
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var tints = new List<Vector4>();
            var triangles = new List<int>();
            for (int i = 0; i < t.Triangles.Length; i += 3)
            {
                if (t.TriangleMaterial[i / 3] != HeadTemplate.SkinMaterial) continue;
                // Under the jaw it reaches up into the head of the model, a little smaller, so that no gap shows.
                if (Enumerable.Range(i, 3).Any(k => t.Points[t.Triangles[k]].Y > -0.72f || t.Points[t.Triangles[k]].Y > -1.02f
                    && t.Points[t.Triangles[k]].Z > -0.25f)) continue;
                for (int k = i; k < i + 3; k++)
                {
                    int p = t.Triangles[k];
                    if (!at.TryGetValue(p, out int n))
                    {
                        at[p] = n = m.Points.Length + points.Count;
                        float cloth = Cloth(t.Points[p]), deep = Math.Clamp((t.Points[p].Y + 1.25f) / 0.4f, 0, 1);
                        points.Add(places[p] + t.Normals[p] * (cloth > 0 ? 0.045f : -0.05f * deep));
                        normals.Add(t.Normals[p]);
                        Vector3 c = cloth > 0 ? shirt * (cloth < 0.07f ? 0.7f : 1) : skin;
                        tints.Add(new Vector4(c, 1));
                    }
                    triangles.Add(n);
                }
            }
            int material = m.Materials.Count;
            m.Materials.Add(new ModelMaterial { Name = "Shoulders" });
            m.Points = m.Points.Concat(points).ToArray();
            m.Normals = m.Normals.Concat(normals).ToArray();
            m.Tints = m.Tints.Concat(tints).ToArray();
            m.Uvs = m.Uvs.Concat(points.Select(p => Vector2.Zero)).ToArray();
            m.Part = m.Part.Concat(points.Select(p => HeadMesh.Skin)).ToArray();
            m.Side = (m.Side ?? new byte[m.Part.Length - points.Count]).Concat(points.Select(p => (byte)4)).ToArray();
            m.Triangles = m.Triangles.Concat(triangles).ToArray();
            m.TriangleMaterial = m.TriangleMaterial.Concat(Enumerable.Repeat(material, triangles.Count / 3)).ToArray();
            m.Changed();
        }

        /// <summary>The usual colour of the skin between the eyes and the mouth.</summary>
        public static Vector3 SkinOf(HeadMesh m)
        {
            var seen = new List<Vector3>();
            for (int i = 0; i < m.Triangles.Length; i += 3)
            {
                int a = m.Triangles[i];
                Vector3 p = m.Points[a];
                if (p.Z < -0.2f || p.Y > -0.15f || p.Y < -0.5f || Math.Abs(p.X) < 0.15f || Math.Abs(p.X) > 0.5f || m.Part[a] != HeadMesh.Skin) continue;
                ModelMaterial k = m.Materials[m.TriangleMaterial[i / 3]];
                Vector4 c = k.Colour * m.Tints[a] * (k.Picture == null ? Vector4.One : k.Picture.At(m.Uvs[a]));
                seen.Add(new Vector3(c.X, c.Y, c.Z));
            }
            if (seen.Count == 0) return new Vector3(0.62f, 0.45f, 0.34f);
            return seen.OrderBy(c => c.X + c.Y + c.Z).ElementAt(seen.Count / 2);
        }
    }
}
