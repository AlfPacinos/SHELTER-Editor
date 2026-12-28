using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>A picture of a model: red, green, blue and alpha, from 0 to 1, the first row on top.</summary>
    public sealed class ModelPicture
    {
        public int Width, Height;
        public Vector4[] Pixels;

        /// <summary>Repeats outside 0 to 1, as models expect.</summary>
        public Vector4 At(Vector2 uv)
        {
            float u = uv.X - MathF.Floor(uv.X), v = uv.Y - MathF.Floor(uv.Y);
            int x = Math.Min(Width - 1, (int)(u * Width)), y = Math.Min(Height - 1, (int)(v * Height));
            return Pixels[Math.Max(0, y) * Width + Math.Max(0, x)];
        }
    }

    public sealed class ModelMaterial
    {
        public string Name = "";
        public Vector4 Colour = Vector4.One;
        public ModelPicture Picture;
        /// <summary>Pixels with less alpha than this are not drawn.</summary>
        public float CutOff;
        /// <summary>Shines by itself: fire is as bright in the shade as in the sun.</summary>
        public bool Glow;
        /// <summary>Which places on the picture its parts use, and how those are moved before they are looked up.</summary>
        public int UvSet;
        public Vector2 UvShift, UvScale = Vector2.One;
        public float UvTurn;

        public Vector2 Uv(float u, float v)
        {
            float c = MathF.Cos(UvTurn), s = MathF.Sin(UvTurn);
            u *= UvScale.X;
            v *= UvScale.Y;
            return new Vector2(c * u + s * v, c * v - s * u) + UvShift;
        }
    }

    /// <summary>
    /// A 3D model from a .glb file, as it stands when it is opened: points, colours, and the skeleton if it has one. Lengths are
    /// those of the file, up is Y and the model looks along +Z.
    /// </summary>
    public sealed partial class ModelFile
    {
        public const int MaxBytes = 64 * 1024 * 1024, MaxTriangles = 400000;

        public Vector3[] Points, Normals;
        public Vector2[] Uvs;
        public Vector4[] Tints;
        public int[] Triangles, TriangleMaterial;
        public readonly List<ModelMaterial> Materials = new List<ModelMaterial>();
        /// <summary>Four nodes and four weights for each point; null when the model has no skeleton.</summary>
        public int[] PointNodes;
        public float[] PointWeights;
        public string[] NodeNames;
        public int[] NodeParents;
        public Vector3[] NodePlaces;
        /// <summary>The nodes that move the points.</summary>
        public HashSet<int> Bones = new HashSet<int>();
        public readonly List<string> Warnings = new List<string>();

        private ModelJson json;
        private byte[] body;
        private Matrix4x4[] world;
        private readonly Dictionary<int, byte[]> views = new Dictionary<int, byte[]>();
        private readonly Dictionary<int, float[]> numbers = new Dictionary<int, float[]>();

        /// <summary>Reads a .glb file. "picture" turns the bytes of a PNG or JPG into pixels, or gives null.</summary>
        public static ModelFile Read(byte[] glb, Func<byte[], ModelPicture> picture)
        {
            if (glb == null || glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67) throw new InvalidDataException("This is not a .glb model.");
            if (glb.Length > MaxBytes) throw new InvalidDataException("This model is too large: more than 64 MB.");
            var m = new ModelFile();
            m.Split(glb);
            m.CheckNeeds();
            m.ReadNodes();
            m.ReadMaterials(picture);
            m.ReadMeshes();
            m.json = null;
            m.body = null;
            m.numbers.Clear();
            m.views.Clear();
            return m;
        }

        private void Split(byte[] glb)
        {
            for (long at = 12; at + 8 <= glb.Length;)
            {
                long size = BitConverter.ToUInt32(glb, (int)at);
                uint kind = BitConverter.ToUInt32(glb, (int)at + 4);
                if (at + 8 + size > glb.Length) throw new InvalidDataException("The model file is cut off.");
                if (kind == 0x4E4F534A && json == null) json = ModelJson.Parse(Encoding.UTF8.GetString(glb, (int)at + 8, (int)size));
                if (kind == 0x004E4942 && body == null)
                {
                    body = new byte[size];
                    Array.Copy(glb, at + 8, body, 0, size);
                }
                at += 8 + size;
            }
            if (json == null || body == null) throw new InvalidDataException("The model keeps its data in other files. Export it as one .glb file.");
        }

        private void CheckNeeds()
        {
            foreach (string need in json["extensionsRequired"].Items.Select(i => i.Text()))
            {
                if (need == "KHR_draco_mesh_compression")
                    throw new InvalidDataException("This model is compressed (" + need + "). Export it again without compression.");
                if (need == "KHR_texture_basisu" || need == "EXT_texture_webp") Warnings.Add("Its pictures have a kind the editor cannot read, so it has plain colours.");
            }
        }

        private void ReadNodes()
        {
            ModelJson nodes = json["nodes"];
            int n = nodes.Count;
            NodeParents = Enumerable.Repeat(-1, n).ToArray();
            NodeNames = nodes.Items.Select(i => i["name"].Text()).ToArray();
            for (int i = 0; i < n; i++)
                foreach (ModelJson child in nodes[i]["children"].Items)
                    if (child.Int(-1) >= 0 && child.Int() < n) NodeParents[child.Int()] = i;
            world = new Matrix4x4[n];
            var state = new int[n];
            for (int i = 0; i < n; i++) Place(nodes, i, state);
            NodePlaces = world.Select(w => w.Translation).ToArray();
        }

        private void Place(ModelJson nodes, int i, int[] state, int depth = 0)
        {
            if (state[i] == 2) return;
            if (state[i] == 1 || depth > 1000) throw new InvalidDataException("The model file is damaged.");
            state[i] = 1;
            world[i] = Local(nodes[i]);
            int parent = NodeParents[i];
            if (parent >= 0)
            {
                Place(nodes, parent, state, depth + 1);
                world[i] *= world[parent];
            }
            state[i] = 2;
        }

        private static Matrix4x4 Local(ModelJson node)
        {
            ModelJson m = node["matrix"], t = node["translation"], r = node["rotation"], s = node["scale"];
            if (m.Count == 16) return Matrix(m.Items.Select(i => i.Float()).ToArray(), 0);
            Matrix4x4 a = s.Count == 3 ? Matrix4x4.CreateScale(s[0].Float(), s[1].Float(), s[2].Float()) : Matrix4x4.Identity;
            if (r.Count == 4) a *= Matrix4x4.CreateFromQuaternion(new Quaternion(r[0].Float(), r[1].Float(), r[2].Float(), r[3].Float()));
            return t.Count == 3 ? a * Matrix4x4.CreateTranslation(t[0].Float(), t[1].Float(), t[2].Float()) : a;
        }

        /// <summary>The file keeps matrices by columns; System.Numerics multiplies rows, so the order of the numbers stays.</summary>
        private static Matrix4x4 Matrix(float[] f, int o)
        {
            return new Matrix4x4(f[o], f[o + 1], f[o + 2], f[o + 3], f[o + 4], f[o + 5], f[o + 6], f[o + 7],
                f[o + 8], f[o + 9], f[o + 10], f[o + 11], f[o + 12], f[o + 13], f[o + 14], f[o + 15]);
        }

        private static int Parts(string type)
        {
            switch (type)
            {
                case "SCALAR": return 1;
                case "VEC2": return 2;
                case "VEC3": return 3;
                case "VEC4": return 4;
                case "MAT4": return 16;
                default: throw new InvalidDataException("The model file is damaged.");
            }
        }

        private byte[] View(int index)
        {
            if (!views.TryGetValue(index, out byte[] v)) views[index] = v = ModelUnpack.View(json["bufferViews"][index], body);
            return v;
        }

        private float[] Numbers(int index)
        {
            if (numbers.TryGetValue(index, out float[] known)) return known;
            ModelJson a = json["accessors"][index], view = json["bufferViews"][a["bufferView"].Int(-1)];
            if (a["sparse"].Exists) throw new InvalidDataException("This model stores its points in a rare way. Open it in another 3D program and export it again.");
            int parts = Parts(a["type"].Text()), kind = a["componentType"].Int(), count = a["count"].Int();
            int size = kind == 5126 || kind == 5125 ? 4 : kind == 5123 || kind == 5122 ? 2 : 1;
            int step = view["byteStride"].Int(size * parts);
            byte[] data = View(a["bufferView"].Int(-1));
            long start = a["byteOffset"].Int();
            if (data == null || count < 0 || step < 1 || start < 0 || count > 0 && start + (long)step * (count - 1) + size * parts > data.Length)
                throw new InvalidDataException("The model file is damaged.");
            bool scaled = a["normalized"].Bool();
            var f = new float[count * parts];
            for (int i = 0; i < count; i++)
                for (int c = 0; c < parts; c++) f[i * parts + c] = One(data, (int)(start + (long)i * step + c * size), kind, scaled);
            return numbers[index] = f;
        }

        private static float One(byte[] data, int at, int kind, bool scaled)
        {
            switch (kind)
            {
                case 5126: return BitConverter.ToSingle(data, at);
                case 5125: return BitConverter.ToUInt32(data, at);
                case 5123: return BitConverter.ToUInt16(data, at) / (scaled ? 65535f : 1f);
                case 5122: return scaled ? Math.Max(-1f, BitConverter.ToInt16(data, at) / 32767f) : BitConverter.ToInt16(data, at);
                case 5120: return scaled ? Math.Max(-1f, (sbyte)data[at] / 127f) : (sbyte)data[at];
                default: return data[at] / (scaled ? 255f : 1f);
            }
        }
    }
}
