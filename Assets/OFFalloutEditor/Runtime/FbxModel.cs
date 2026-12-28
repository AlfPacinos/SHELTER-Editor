using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Turns an .fbx model into a .glb: bodies, skeleton, face shapes and pictures, as they stand when the file is opened.</summary>
    public sealed partial class FbxModel
    {
        private readonly Dictionary<long, FbxNode> things = new Dictionary<long, FbxNode>();
        /// <summary>What hangs on a thing, and which setting it is for.</summary>
        private readonly Dictionary<long, List<(long id, string use)>> below = new Dictionary<long, List<(long, string)>>();
        private readonly Dictionary<long, int> nodeOf = new Dictionary<long, int>();
        private readonly Dictionary<long, int> materialOf = new Dictionary<long, int>();
        private readonly Dictionary<long, Matrix4x4> world = new Dictionary<long, Matrix4x4>();
        private readonly Dictionary<string, byte[]> pictures = new Dictionary<string, byte[]>();
        private readonly GlbWriter glb = new GlbWriter();
        private readonly ModelFiles files;
        private int corners;

        private FbxModel(ModelFiles files) { this.files = files; }

        public static byte[] ToGlb(byte[] fbx, ModelFiles files)
        {
            var m = new FbxModel(files);
            FbxNode all = FbxFile.Read(fbx);
            foreach (FbxNode n in all["Objects"].Inside) m.things[n.Long()] = n;
            var parent = new Dictionary<long, long>();
            foreach (FbxNode c in all["Connections"].Inside)
            {
                long child = c.Long(1), over = c.Long(2);
                if (!m.below.TryGetValue(over, out List<(long, string)> list)) m.below[over] = list = new List<(long, string)>();
                list.Add((child, c.Text(3)));
                if (m.Is(child, "Model") && (over == 0 || m.Is(over, "Model"))) parent[child] = over;
            }
            m.Nodes(parent, all["GlobalSettings"]);
            foreach (KeyValuePair<long, FbxNode> t in m.things.Where(t => t.Value.Name == "Model").ToList())
                foreach (FbxNode mesh in m.Below(t.Key, "Geometry").ToList()) m.Body(t.Key, mesh);
            if (m.glb.Parts.Count == 0) throw new InvalidDataException("There is no body in this model.");
            if (m.glb.Materials.Count == 0) m.glb.Materials.Add(new GlbMaterial());
            return m.glb.Write();
        }

        private bool Is(long id, string kind) { return things.TryGetValue(id, out FbxNode n) && n.Name == kind; }

        private IEnumerable<FbxNode> Below(long id, string kind)
        {
            return below.TryGetValue(id, out List<(long id, string use)> l) ? l.Where(c => Is(c.id, kind)).Select(c => things[c.id]) : new FbxNode[0];
        }

        private static string NameOf(FbxNode n)
        {
            string s = n.Text(1);
            int end = s.IndexOf('\0');
            return end < 0 ? s : s.Substring(0, end);
        }

        private void Nodes(Dictionary<long, long> parent, FbxNode settings)
        {
            // Some programs have Z up.
            Matrix4x4 stand = settings.Setting("UpAxis").Long(4) == 2 ? Matrix4x4.CreateRotationX(-MathF.PI / 2) : Matrix4x4.Identity;
            foreach (KeyValuePair<long, FbxNode> t in things.Where(t => t.Value.Name == "Model"))
            {
                nodeOf[t.Key] = glb.Nodes.Count;
                glb.Nodes.Add(new GlbNode { Name = NameOf(t.Value), Local = Local(t.Value) });
            }
            foreach (KeyValuePair<long, int> n in nodeOf)
            {
                if (parent.TryGetValue(n.Key, out long over) && nodeOf.TryGetValue(over, out int at)) glb.Nodes[n.Value].Parent = at;
                else glb.Nodes[n.Value].Local *= stand;
            }
            foreach (long id in nodeOf.Keys)
            {
                Matrix4x4 w = glb.Nodes[nodeOf[id]].Local;
                int steps = 0;
                for (int up = glb.Nodes[nodeOf[id]].Parent; up >= 0; up = glb.Nodes[up].Parent)
                {
                    if (++steps > 1000) throw new InvalidDataException("The model file is damaged.");
                    w *= glb.Nodes[up].Local;
                }
                world[id] = w;
            }
        }

        private static Matrix4x4 Turned(Vector3 degrees, long order = 0)
        {
            Vector3 r = degrees * (MathF.PI / 180);
            Matrix4x4 x = Matrix4x4.CreateRotationX(r.X), y = Matrix4x4.CreateRotationY(r.Y), z = Matrix4x4.CreateRotationZ(r.Z);
            switch (order)
            {
                case 1: return x * z * y;
                case 2: return y * z * x;
                case 3: return y * x * z;
                case 4: return z * x * y;
                case 5: return z * y * x;
                default: return x * y * z;
            }
        }

        private static Matrix4x4 Local(FbxNode n)
        {
            Matrix4x4 Move(Vector3 v) { return Matrix4x4.CreateTranslation(v); }
            Matrix4x4 Back(Matrix4x4 m) { return Matrix4x4.Invert(m, out Matrix4x4 b) ? b : Matrix4x4.Identity; }
            Vector3 turnPivot = n.Vector("RotationPivot"), sizePivot = n.Vector("ScalingPivot");
            long order = n.Setting("RotationOrder").Long(4);
            return Move(-sizePivot) * Matrix4x4.CreateScale(n.Vector("Lcl Scaling", 1)) * Move(sizePivot) * Move(n.Vector("ScalingOffset"))
                * Move(-turnPivot) * Back(Turned(n.Vector("PostRotation"))) * Turned(n.Vector("Lcl Rotation"), order) * Turned(n.Vector("PreRotation"))
                * Move(turnPivot) * Move(n.Vector("RotationOffset")) * Move(n.Vector("Lcl Translation"));
        }

        /// <summary>What moves the points of a body before its node does.</summary>
        private static Matrix4x4 Inner(FbxNode n)
        {
            return Matrix4x4.CreateScale(n.Vector("GeometricScaling", 1)) * Turned(n.Vector("GeometricRotation"))
                * Matrix4x4.CreateTranslation(n.Vector("GeometricTranslation"));
        }

        private int Material(long model, int place)
        {
            FbxNode m = Below(model, "Material").ElementAtOrDefault(Math.Max(0, place));
            if (m == null)
            {
                if (glb.Materials.Count == 0) glb.Materials.Add(new GlbMaterial());
                return 0;
            }
            if (materialOf.TryGetValue(m.Long(), out int at)) return at;
            var look = new GlbMaterial { Name = NameOf(m) };
            FbxNode plain = m.Setting("DiffuseColor").Exists ? m.Setting("DiffuseColor") : m.Setting("Diffuse");
            if (plain.Values.Count >= 7) look.Colour = new Vector4((float)plain.Double(4), (float)plain.Double(5), (float)plain.Double(6), 1);
            bool clear = false, lost = false;
            foreach ((long id, string use) in below.TryGetValue(m.Long(), out List<(long, string)> l) ? l : new List<(long, string)>())
            {
                if (!Is(id, "Texture")) continue;
                if (use == "DiffuseColor" || use == "Maya|baseColor" || use.EndsWith("|base_color_map")) 
                {
                    look.Picture = look.Picture ?? Picture(id);
                    lost = look.Picture == null;
                }
                else if (use == "NormalMap" || use == "Bump" || use == "Maya|normalCamera") look.Relief = look.Relief ?? Picture(id);
                else if (use.StartsWith("Transparen")) clear = true;
            }
            // The picture has the whole colour; many programs leave another plain one beside it.
            if (look.Picture != null) look.Colour = Vector4.One;
            else if (lost) look.Colour = new Vector4(0.45f, 0.42f, 0.38f, 1);
            look.Cut = clear || ModelFiles.LooksClear(look.Name);
            materialOf[m.Long()] = glb.Materials.Count;
            glb.Materials.Add(look);
            return glb.Materials.Count - 1;
        }

        private byte[] Picture(long texture)
        {
            FbxNode t = things[texture], video = Below(texture, "Video").FirstOrDefault();
            if (video != null && video["Content"].Values.Count > 0 && video["Content"].Values[0] is byte[] inside && inside.Length > 8) return PlainPicture.ToPng(inside);
            string name = t["RelativeFilename"].Text();
            if (name.Length == 0) name = t["FileName"].Text();
            if (!pictures.TryGetValue(name, out byte[] p)) pictures[name] = p = PlainPicture.ToPng(files.Find(name));
            return p;
        }
    }
}
