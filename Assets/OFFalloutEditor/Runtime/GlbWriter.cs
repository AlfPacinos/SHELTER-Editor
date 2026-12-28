using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>One body of a model on its way into a .glb file. Points are corners: one for every place on the picture.</summary>
    public sealed class GlbPart
    {
        public int Node, Material;
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();
        /// <summary>Four joints and weights for each point; null without a skeleton.</summary>
        public List<int> Joints;
        public List<float> Weights;
        /// <summary>The nodes that are joints, and what moves a point into each.</summary>
        public int[] JointNodes;
        public Matrix4x4[] Rest;
        public readonly List<string> ShapeNames = new List<string>();
        public readonly List<Vector3[]> Shapes = new List<Vector3[]>();
    }

    public sealed class GlbNode
    {
        public string Name = "";
        public int Parent = -1;
        public Matrix4x4 Local = Matrix4x4.Identity;
    }

    public sealed class GlbMaterial
    {
        public string Name = "";
        public Vector4 Colour = Vector4.One;
        /// <summary>PNG or JPG bytes, or null.</summary>
        public byte[] Picture, Relief;
        public bool Cut;
    }

    /// <summary>Writes a .glb file, so that a model of another kind can be kept and read like every other one.</summary>
    public sealed class GlbWriter
    {
        public readonly List<GlbNode> Nodes = new List<GlbNode>();
        public readonly List<GlbMaterial> Materials = new List<GlbMaterial>();
        public readonly List<GlbPart> Parts = new List<GlbPart>();
        private readonly MemoryStream body = new MemoryStream();
        private readonly List<string> views = new List<string>(), numbers = new List<string>(), images = new List<string>();
        private readonly Dictionary<byte[], int> known = new Dictionary<byte[], int>();

        private static string N(float f) { return float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("R", CultureInfo.InvariantCulture); }

        private static string Quoted(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "") b.Append(c == '"' || c == '\\' ? "\\" + c : c < 32 ? " " : c.ToString());
            return b.Append('"').ToString();
        }

        private int View(byte[] data)
        {
            while (body.Length % 4 != 0) body.WriteByte(0);
            views.Add("{\"buffer\":0,\"byteOffset\":" + body.Length + ",\"byteLength\":" + data.Length + "}");
            body.Write(data, 0, data.Length);
            return views.Count - 1;
        }

        private int Floats(IEnumerable<float> values, string type, int parts)
        {
            byte[] raw = values.SelectMany(BitConverter.GetBytes).ToArray();
            numbers.Add("{\"bufferView\":" + View(raw) + ",\"componentType\":5126,\"count\":" + raw.Length / 4 / parts + ",\"type\":\"" + type + "\"}");
            return numbers.Count - 1;
        }

        private int Whole(IEnumerable<int> values, string type, int parts, bool small)
        {
            byte[] raw = values.SelectMany(v => small ? BitConverter.GetBytes((ushort)v) : BitConverter.GetBytes((uint)v)).ToArray();
            numbers.Add("{\"bufferView\":" + View(raw) + ",\"componentType\":" + (small ? 5123 : 5125) + ",\"count\":" + raw.Length / (small ? 2 : 4) / parts
                + ",\"type\":\"" + type + "\"}");
            return numbers.Count - 1;
        }

        /// <summary>A face shape moves few points, so only those are written.</summary>
        private int Moves(Vector3[] all)
        {
            int[] who = Enumerable.Range(0, all.Length).Where(i => all[i] != Vector3.Zero).DefaultIfEmpty(0).ToArray();
            int places = View(who.SelectMany(BitConverter.GetBytes).ToArray()), far = View(Flat(who
                .Select(i => all[i])).SelectMany(BitConverter.GetBytes).ToArray());
            numbers.Add("{\"componentType\":5126,\"count\":" + all.Length + ",\"type\":\"VEC3\",\"sparse\":{\"count\":" + who.Length
                + ",\"indices\":{\"bufferView\":" + places + ",\"componentType\":5125},\"values\":{\"bufferView\":" + far + "}}}");
            return numbers.Count - 1;
        }

        private static IEnumerable<float> Flat(IEnumerable<Vector3> v) { return v.SelectMany(p => new[] { p.X, p.Y, p.Z }); }

        private static float[] Row(Matrix4x4 m)
        {
            return new[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44 };
        }

        private int Image(byte[] picture)
        {
            if (known.TryGetValue(picture, out int at)) return at;
            images.Add("{\"bufferView\":" + View(picture) + ",\"mimeType\":\"" + (picture[0] == 0xFF ? "image/jpeg" : "image/png") + "\"}");
            return known[picture] = images.Count - 1;
        }

        private string Look(GlbMaterial m)
        {
            // Plain colours are kept as amounts of light.
            string Light(float v) { return N(v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f)); }
            string s = "{\"name\":" + Quoted(m.Name) + ",\"pbrMetallicRoughness\":{\"baseColorFactor\":[" + Light(m.Colour.X) + "," + Light(m.Colour.Y) + ","
                + Light(m.Colour.Z) + "," + N(m.Colour.W) + "]" + (m.Picture == null ? "" : ",\"baseColorTexture\":{\"index\":" + Image(m.Picture) + "}") + "}";
            if (m.Relief != null) s += ",\"normalTexture\":{\"index\":" + Image(m.Relief) + "}";
            return s + (m.Cut ? ",\"alphaMode\":\"MASK\"" : "") + "}";
        }

        private string Body(GlbPart p)
        {
            string has = "\"POSITION\":" + Floats(Flat(p.Points), "VEC3", 3) + ",\"NORMAL\":" + Floats(Flat(p.Normals), "VEC3", 3)
                + ",\"TEXCOORD_0\":" + Floats(p.Uvs.SelectMany(u => new[] { u.X, u.Y }), "VEC2", 2);
            if (p.JointNodes != null)
                has += ",\"JOINTS_0\":" + Whole(p.Joints, "VEC4", 4, true) + ",\"WEIGHTS_0\":" + Floats(p.Weights, "VEC4", 4);
            string s = "{\"primitives\":[{\"attributes\":{" + has + "},\"indices\":" + Whole(p.Triangles, "SCALAR", 1, false) + ",\"material\":" + p.Material;
            if (p.Shapes.Count > 0) s += ",\"targets\":[" + string.Join(",", p.Shapes.Select(t => "{\"POSITION\":" + Moves(t) + "}")) + "]";
            return s + "}]" + (p.Shapes.Count > 0 ? ",\"extras\":{\"targetNames\":[" + string.Join(",", p.ShapeNames.Select(Quoted)) + "]}" : "") + "}";
        }

        public byte[] Write()
        {
            string[] looks = Materials.Select(Look).ToArray(), bodies = Parts.Select(Body).ToArray();
            string[] skins = Parts.Where(p => p.JointNodes != null).Select(p => "{\"joints\":[" + string.Join(",", p.JointNodes) + "],\"inverseBindMatrices\":"
                + Floats(p.Rest.SelectMany(Row), "MAT4", 16) + "}").ToArray();
            var nodes = new List<string>();
            for (int i = 0; i < Nodes.Count; i++)
            {
                int[] below = Enumerable.Range(0, Nodes.Count).Where(k => Nodes[k].Parent == i).ToArray();
                nodes.Add("{\"name\":" + Quoted(Nodes[i].Name) + ",\"matrix\":[" + string.Join(",", Row(Nodes[i].Local).Select(N)) + "]"
                    + (below.Length > 0 ? ",\"children\":[" + string.Join(",", below) + "]" : "") + "}");
            }
            // Each body hangs on a node of its own, below the node it had.
            var roots = Enumerable.Range(0, Nodes.Count).Where(i => Nodes[i].Parent < 0).ToList();
            int skin = 0;
            for (int i = 0; i < Parts.Count; i++)
            {
                GlbNode at = Nodes[Parts[i].Node];
                Matrix4x4 world = at.Local;
                for (int up = at.Parent; up >= 0; up = Nodes[up].Parent) world *= Nodes[up].Local;
                roots.Add(nodes.Count);
                nodes.Add("{\"name\":" + Quoted(at.Name) + ",\"mesh\":" + i + ",\"matrix\":[" + string.Join(",", Row(world).Select(N)) + "]"
                    + (Parts[i].JointNodes != null ? ",\"skin\":" + skin++ : "") + "}");
            }
            string All(string name, IList<string> list) { return list.Count == 0 ? "" : ",\"" + name + "\":[" + string.Join(",", list) + "]"; }
            while (body.Length % 4 != 0) body.WriteByte(0);
            string json = "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[" + string.Join(",", roots) + "]}]" + All("nodes", nodes)
                + All("meshes", bodies) + All("skins", skins) + All("materials", looks)
                + All("textures", images.Select((s, i) => "{\"source\":" + i + "}").ToArray()) + All("images", images) + All("accessors", numbers)
                + All("bufferViews", views) + ",\"buffers\":[{\"byteLength\":" + body.Length + "}]}";
            byte[] head = Encoding.UTF8.GetBytes(json);
            head = head.Concat(Enumerable.Repeat((byte)32, (4 - head.Length % 4) % 4)).ToArray();
            var file = new MemoryStream();
            using (var w = new BinaryWriter(file))
            {
                w.Write(0x46546C67);
                w.Write(2);
                w.Write((int)(28 + head.Length + body.Length));
                w.Write(head.Length);
                w.Write(0x4E4F534A);
                w.Write(head);
                w.Write((int)body.Length);
                w.Write(0x004E4942);
                w.Write(body.ToArray());
            }
            return file.ToArray();
        }
    }
}
