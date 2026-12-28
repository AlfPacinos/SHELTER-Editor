using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// Tells the inside of the mouth from the face: teeth, tongue, gums and the back of the lips. The drawing never shows the inside
    /// where there is skin, so whatever a model or a move does, it can only be seen between the lips.
    /// </summary>
    public static class HeadInside
    {
        private const float Deep = 0.02f, Fold = 0.002f, Lining = 0.12f;
        private static readonly string[] Names = { "teeth", "tooth", "tongue", "gum", "mouth" };

        /// <summary>For each triangle, whether it belongs inside. "added" is the first triangle of a mouth the editor put in itself.</summary>
        public static bool[] Find(HeadMesh m, Vector3[] dots, int added)
        {
            Vector3 mouth = dots[HeadDots.Mouth];
            float wide = Math.Max(0.15f, Math.Abs(dots[HeadDots.MouthEnd].X - mouth.X)) * 1.7f;
            bool In(Vector3 p) { return Math.Abs(p.X - mouth.X) < wide && Math.Abs(p.Y - mouth.Y) < 0.45f && p.Z < mouth.Z + 0.12f && p.Z > mouth.Z - 1.1f; }
            var o = new bool[m.Triangles.Length / 3];
            var front = new HeadFront(m, added);
            int[] piece = Pieces(m);
            // A loose piece that lies behind the lips as a whole, or has the name of one, is inside even where an open mouth shows it.
            var loose = new HashSet<int>();
            foreach (IGrouping<int, int> g in Enumerable.Range(0, Math.Min(o.Length, added)).GroupBy(i => piece[m.Triangles[i * 3]]))
            {
                if (!g.All(i => Enumerable.Range(i * 3, 3).All(k => In(m.Points[m.Triangles[k]])))) continue;
                string name = m.Materials[m.TriangleMaterial[g.First()]].Name ?? "";
                int hidden = g.Count(i => front.Depth(Middle(m, i)) > Deep);
                if (hidden * 2 > g.Count() || Names.Any(n => name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)) loose.Add(g.Key);
            }
            for (int i = 0; i < o.Length; i++)
            {
                int a = m.Triangles[i * 3];
                if (m.Part[a] == HeadMesh.EyeLeft || m.Part[a] == HeadMesh.EyeRight) continue;
                Vector3 middle = Middle(m, i);
                o[i] = i >= added || loose.Contains(piece[a]) || In(middle) && front.Depth(middle) > (Back(m, i) ? Fold : Lining);
            }
            return o;
        }

        /// <summary>The back of a lip looks into the head. Skin that is only hidden in a crease still looks to the front.</summary>
        private static bool Back(HeadMesh m, int i)
        {
            return m.Normals[m.Triangles[i * 3]].Z + m.Normals[m.Triangles[i * 3 + 1]].Z + m.Normals[m.Triangles[i * 3 + 2]].Z < 0.15f;
        }

        private static Vector3 Middle(HeadMesh m, int i)
        {
            return (m.Points[m.Triangles[i * 3]] + m.Points[m.Triangles[i * 3 + 1]] + m.Points[m.Triangles[i * 3 + 2]]) / 3;
        }

        /// <summary>For each point a number that all points of its connected piece share.</summary>
        private static int[] Pieces(HeadMesh m)
        {
            int[] one = m.Joined(), root = Enumerable.Range(0, m.Points.Length).ToArray();
            int Root(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            for (int i = 0; i < m.Triangles.Length; i += 3)
                for (int k = 1; k < 3; k++) root[Root(one[m.Triangles[i + k]])] = Root(one[m.Triangles[i]]);
            return one.Select(Root).ToArray();
        }
    }
}
