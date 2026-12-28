using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Turns an .obj model and the .mtl file beside it into a .glb.</summary>
    public static class ObjModel
    {
        private static float F(string[] w, int i)
        {
            return i < w.Length && float.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f)
                && !float.IsInfinity(f) ? f : 0;
        }

        private static IEnumerable<string> Lines(byte[] text) { return Encoding.UTF8.GetString(text ?? new byte[0]).Replace("\\\n", " ").Replace("\\\r\n", " ").Split('\n'); }

        public static byte[] ToGlb(byte[] obj, ModelFiles files)
        {
            var glb = new GlbWriter();
            glb.Nodes.Add(new GlbNode { Name = "model" });
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var looks = new Dictionary<string, int>();
            var parts = new Dictionary<int, GlbPart>();
            var known = new Dictionary<(int, int, int, int), int>();
            int material = -1, triangles = 0;
            foreach (string raw in Lines(obj))
            {
                string line = raw.Trim();
                string[] w = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2) continue;
                if (w[0] == "v") points.Add(new Vector3(F(w, 1), F(w, 2), F(w, 3)));
                else if (w[0] == "vn") normals.Add(new Vector3(F(w, 1), F(w, 2), F(w, 3)));
                else if (w[0] == "vt") uvs.Add(new Vector2(F(w, 1), 1 - F(w, 2)));
                else if (w[0] == "mtllib") Looks(files, line.Substring(6).Trim(), glb, looks);
                else if (w[0] == "usemtl") material = looks.TryGetValue(line.Substring(6).Trim(), out int m) ? m : -1;
                else if (w[0] == "f" && w.Length > 3)
                {
                    if ((triangles += w.Length - 3) > ModelFile.MaxTriangles) throw new InvalidDataException("This model has too many triangles. Make it simpler in a 3D program first.");
                    if (!parts.TryGetValue(material, out GlbPart p)) parts[material] = p = new GlbPart { Material = material };
                    int Corner(string s)
                    {
                        string[] at = s.Split('/');
                        // Numbers count from 1, or backwards from the last one.
                        int Of(int i, int count) { return i < at.Length && int.TryParse(at[i], out int n) ? (n > 0 ? n - 1 : count + n) : -1; }
                        int v = Of(0, points.Count), t = Of(1, uvs.Count), o = Of(2, normals.Count);
                        if (v < 0 || v >= points.Count) throw new InvalidDataException("The model file is damaged.");
                        if (known.TryGetValue((material, v, t, o), out int same)) return same;
                        known[(material, v, t, o)] = same = p.Points.Count;
                        p.Points.Add(points[v]);
                        p.Uvs.Add(t >= 0 && t < uvs.Count ? uvs[t] : Vector2.Zero);
                        p.Normals.Add(o >= 0 && o < normals.Count ? normals[o] : Vector3.Zero);
                        return same;
                    }
                    int first = Corner(w[1]), last = Corner(w[2]);
                    for (int i = 3; i < w.Length; i++)
                    {
                        int next = Corner(w[i]);
                        p.Triangles.AddRange(new[] { first, last, next });
                        last = next;
                    }
                }
            }
            if (parts.Count == 0) throw new InvalidDataException("There is no body in this model.");
            if (parts.ContainsKey(-1))
            {
                glb.Materials.Add(new GlbMaterial { Colour = new Vector4(0.7f, 0.7f, 0.7f, 1) });
                parts[-1].Material = glb.Materials.Count - 1;
            }
            foreach (GlbPart p in parts.Values)
            {
                if (p.Normals.Any(n => n.LengthSquared() < 1e-12f)) Smooth(p);
                glb.Parts.Add(p);
            }
            return glb.Write();
        }

        private static void Smooth(GlbPart p)
        {
            var sum = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < p.Triangles.Count; i += 3)
            {
                Vector3 a = p.Points[p.Triangles[i]], b = p.Points[p.Triangles[i + 1]], c = p.Points[p.Triangles[i + 2]], way = Vector3.Cross(b - a, c - a);
                foreach (Vector3 at in new[] { a, b, c }) sum[at] = (sum.TryGetValue(at, out Vector3 s) ? s : Vector3.Zero) + way;
            }
            for (int i = 0; i < p.Points.Count; i++)
            {
                Vector3 n = sum.TryGetValue(p.Points[i], out Vector3 s) ? s : Vector3.Zero;
                p.Normals[i] = n.LengthSquared() > 1e-20f ? Vector3.Normalize(n) : Vector3.UnitY;
            }
        }

        private static void Looks(ModelFiles files, string name, GlbWriter glb, Dictionary<string, int> looks)
        {
            GlbMaterial m = null;
            foreach (string raw in Lines(files.Find(name)))
            {
                string line = raw.Trim();
                string[] w = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 2) continue;
                if (w[0] == "newmtl")
                {
                    m = new GlbMaterial { Name = line.Substring(6).Trim() };
                    m.Cut = ModelFiles.LooksClear(m.Name);
                    looks[m.Name] = glb.Materials.Count;
                    glb.Materials.Add(m);
                }
                if (m == null) continue;
                if (w[0] == "Kd" && m.Picture == null) m.Colour = new Vector4(F(w, 1), F(w, 2), F(w, 3), 1);
                // Settings such as "-bm 1" can stand before the name of the picture.
                else if (w[0] == "map_Kd" && (m.Picture = PlainPicture.ToPng(files.Find(w[1][0] == '-' ? w[w.Length - 1] : line.Substring(6).Trim()))) != null)
                    m.Colour = Vector4.One;
                else if (w[0] == "norm" || w[0] == "map_Kn") m.Relief = PlainPicture.ToPng(files.Find(w[w.Length - 1]));
                else if (w[0] == "map_d") m.Cut = true;
            }
        }
    }
}
