using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    public sealed partial class FbxModel
    {
        /// <summary>A list of the file with a value for each corner, point or side.</summary>
        private sealed class Layer
        {
            private readonly double[] values;
            private readonly int[] index;
            private readonly string by;
            private readonly int parts;

            public Layer(FbxNode n, string name, string indexName, int parts)
            {
                this.parts = parts;
                values = n[name].Doubles();
                index = n["ReferenceInformationType"].Text().StartsWith("Index") ? n[indexName].Ints() : null;
                by = n["MappingInformationType"].Text();
            }

            /// <summary>-1 when there is nothing for this corner.</summary>
            public int Place(int corner, int point, int side)
            {
                int i = by == "ByPolygonVertex" ? corner : by.StartsWith("ByVert") ? point : by == "ByPolygon" ? side : 0;
                if (index != null) i = i < index.Length ? index[i] : -1;
                return i >= 0 && (i + 1) * parts <= values.Length ? i : -1;
            }

            public float this[int place, int part] { get { return (float)values[place * parts + part]; } }
        }

        private void Body(long model, FbxNode mesh)
        {
            double[] v = mesh["Vertices"].Doubles();
            int[] order = mesh["PolygonVertexIndex"].Ints();
            if (v.Length < 9 || order.Length < 3) return;
            if ((corners += order.Length) > ModelFile.MaxTriangles * 4) throw new InvalidDataException("This model has too many triangles. Make it simpler in a 3D program first.");
            Matrix4x4 inner = Inner(things[model]);
            Vector3[] points = Enumerable.Range(0, v.Length / 3)
                .Select(i => Vector3.Transform(new Vector3((float)v[i * 3], (float)v[i * 3 + 1], (float)v[i * 3 + 2]), inner)).ToArray();
            var normal = new Layer(mesh["LayerElementNormal"], "Normals", "NormalsIndex", 3);
            var uv = new Layer(mesh["LayerElementUV"], "UV", "UVIndex", 2);
            FbxNode of = mesh["LayerElementMaterial"];
            int[] looks = of["Materials"].Ints();
            bool bySide = of["MappingInformationType"].Text() == "ByPolygon";
            var parts = new Dictionary<int, GlbPart>();
            var known = new Dictionary<(int, int, int, int, int, int), int>();
            // Which point of the file each corner is.
            var from = new Dictionary<GlbPart, List<int>>();
            int side = 0;
            for (int start = 0, end; start < order.Length; start = end + 1, side++)
            {
                for (end = start; end < order.Length - 1 && order[end] >= 0; end++) { }
                int place = looks.Length == 0 ? 0 : looks[bySide ? Math.Min(side, looks.Length - 1) : 0];
                if (!parts.TryGetValue(place, out GlbPart p))
                {
                    parts[place] = p = new GlbPart { Node = nodeOf[model], Material = Material(model, place) };
                    from[p] = new List<int>();
                }
                int Corner(int c)
                {
                    int at = order[c] < 0 ? ~order[c] : order[c];
                    if (at >= points.Length) throw new InvalidDataException("The model file is damaged.");
                    int n = normal.Place(c, at, side), u = uv.Place(c, at, side);
                    Vector3 way = n < 0 ? Vector3.Zero : Vector3.TransformNormal(new Vector3(normal[n, 0], normal[n, 1], normal[n, 2]), inner);
                    way = way.LengthSquared() > 1e-12f ? Vector3.Normalize(way) : Vector3.Zero;
                    var key = (place, at, u, (int)MathF.Round(way.X * 200), (int)MathF.Round(way.Y * 200), (int)MathF.Round(way.Z * 200));
                    if (known.TryGetValue(key, out int same)) return same;
                    known[key] = same = p.Points.Count;
                    p.Points.Add(points[at]);
                    p.Normals.Add(way);
                    p.Uvs.Add(u < 0 ? Vector2.Zero : new Vector2(uv[u, 0], 1 - uv[u, 1]));
                    from[p].Add(at);
                    return same;
                }
                for (int c = start + 1; c < end; c++)
                {
                    p.Triangles.Add(Corner(start));
                    p.Triangles.Add(Corner(c));
                    p.Triangles.Add(Corner(c + 1));
                }
            }
            foreach (GlbPart p in parts.Values.Where(p => p.Triangles.Count > 0))
            {
                if (p.Normals.All(n => n == Vector3.Zero)) Flat(p);
                Skin(mesh, inner, p, from[p], points.Length);
                Shapes(mesh, inner, p, from[p]);
                glb.Parts.Add(p);
            }
        }

        private static void Flat(GlbPart p)
        {
            var n = new Vector3[p.Points.Count];
            for (int i = 0; i < p.Triangles.Count; i += 3)
            {
                int a = p.Triangles[i], b = p.Triangles[i + 1], c = p.Triangles[i + 2];
                Vector3 way = Vector3.Cross(p.Points[b] - p.Points[a], p.Points[c] - p.Points[a]);
                n[a] += way;
                n[b] += way;
                n[c] += way;
            }
            for (int i = 0; i < n.Length; i++) p.Normals[i] = n[i].LengthSquared() > 1e-20f ? Vector3.Normalize(n[i]) : Vector3.UnitY;
        }

        /// <summary>The bones that pull at each point: the four strongest.</summary>
        private void Skin(FbxNode mesh, Matrix4x4 inner, GlbPart p, List<int> from, int count)
        {
            var joints = new List<int>();
            var rest = new List<Matrix4x4>();
            var pulls = new List<(int joint, float weight)>[count];
            Matrix4x4 back = Matrix4x4.Invert(inner, out Matrix4x4 b) ? b : Matrix4x4.Identity;
            foreach (FbxNode skin in Below(mesh.Long(), "Deformer").Where(d => d.Text(2) == "Skin"))
                foreach (FbxNode bone in Below(skin.Long(), "Deformer"))
                {
                    FbxNode on = Below(bone.Long(), "Model").FirstOrDefault();
                    double[] m = bone["Transform"].Doubles(), w = bone["Weights"].Doubles();
                    int[] who = bone["Indexes"].Ints();
                    if (on == null || m.Length < 16) continue;
                    float M(int i) { return (float)m[i]; }
                    joints.Add(nodeOf[on.Long()]);
                    // The points were moved by "inner" already; the matrix of the file expects them before that.
                    rest.Add(back * new Matrix4x4(M(0), M(1), M(2), M(3), M(4), M(5), M(6), M(7), M(8), M(9), M(10), M(11), M(12), M(13), M(14), M(15)));
                    for (int i = 0; i < Math.Min(who.Length, w.Length); i++)
                        if (who[i] >= 0 && who[i] < count && w[i] > 0) (pulls[who[i]] = pulls[who[i]] ?? new List<(int,
                            float)>()).Add((joints.Count - 1, (float)w[i]));
                }
            if (joints.Count == 0 || joints.Count > 65000) return;
            // Points that no bone holds stay with the first one.
            p.JointNodes = joints.ToArray();
            p.Rest = rest.ToArray();
            p.Joints = new List<int>();
            p.Weights = new List<float>();
            foreach (int at in from)
            {
                List<(int joint, float weight)> l = pulls[at] == null ? new List<(int, float)> { (0, 1) }
                    : pulls[at].OrderByDescending(x => x.weight).Take(4).ToList();
                float sum = l.Sum(x => x.weight);
                for (int k = 0; k < 4; k++)
                {
                    p.Joints.Add(k < l.Count ? l[k].joint : 0);
                    p.Weights.Add(k < l.Count ? l[k].weight / sum : 0);
                }
            }
        }

        private void Shapes(FbxNode mesh, Matrix4x4 inner, GlbPart p, List<int> from)
        {
            foreach (FbxNode group in Below(mesh.Long(), "Deformer").Where(d => d.Text(2) == "BlendShape"))
                foreach (FbxNode channel in Below(group.Long(), "Deformer"))
                {
                    // Steps on the way come first, the whole shape last.
                    FbxNode shape = Below(channel.Long(), "Geometry").LastOrDefault();
                    if (shape == null || p.Shapes.Count >= ModelFile.MaxMorphs) continue;
                    int[] who = shape["Indexes"].Ints();
                    double[] far = shape["Vertices"].Doubles();
                    var move = new Dictionary<int, Vector3>();
                    for (int i = 0; i < who.Length && i * 3 + 2 < far.Length; i++)
                        move[who[i]] = Vector3.TransformNormal(new Vector3((float)far[i * 3], (float)far[i * 3 + 1], (float)far[i * 3 + 2]), inner);
                    Vector3[] all = from.Select(at => move.TryGetValue(at, out Vector3 m) ? m : Vector3.Zero).ToArray();
                    if (all.All(m => m == Vector3.Zero)) continue;
                    string name = NameOf(channel);
                    p.ShapeNames.Add(name.Substring(name.LastIndexOf('.') + 1));
                    p.Shapes.Add(all);
                }
        }
    }
}
