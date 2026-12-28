using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    public sealed partial class ModelFile
    {
        private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Vector4> tints = new List<Vector4>();
        private readonly List<int> triangles = new List<int>(), triangleMaterial = new List<int>(), pointNodes = new List<int>();
        private readonly List<float> pointWeights = new List<float>();

        private void ReadMaterials(Func<byte[], ModelPicture> picture)
        {
            var known = new Dictionary<int, ModelPicture>();
            foreach (ModelJson m in json["materials"].Items)
            {
                ModelJson look = m["pbrMetallicRoughness"], old = m["extensions"]["KHR_materials_pbrSpecularGlossiness"];
                ModelJson colour = look["baseColorFactor"], texture = look["baseColorTexture"];
                // How older programs kept the colours.
                if (!colour.Exists && !texture.Exists && old.Exists) { colour = old["diffuseFactor"]; texture = old["diffuseTexture"]; }
                var material = new ModelMaterial { Name = m["name"].Text() };
                if (colour.Count == 4) material.Colour = new Vector4(colour[0].Float(), colour[1].Float(), colour[2].Float(), colour[3].Float());
                material.Colour = new Vector4(Bright(material.Colour.X), Bright(material.Colour.Y), Bright(material.Colour.Z), material.Colour.W);
                string mode = m["alphaMode"].Text();
                material.CutOff = mode == "MASK" ? m["alphaCutoff"].Float(0.5f) : mode == "BLEND" ? 0.5f : 0;
                int image = json["textures"][texture["index"].Int(-1)]["source"].Int(-1);
                if (image >= 0)
                {
                    if (!known.TryGetValue(image, out material.Picture)) known[image] = material.Picture = ReadPicture(image, picture);
                    if (material.Picture == null && Warnings.Count == 0) Warnings.Add("One of its pictures could not be read, so that part has a plain colour.");
                }
                int bumps = json["textures"][m["normalTexture"]["index"].Int(-1)]["source"].Int(-1);
                if (bumps >= 0 && !known.TryGetValue(bumps, out material.Relief)) known[bumps] = material.Relief = ReadPicture(bumps, picture);
                ModelJson move = texture["extensions"]["KHR_texture_transform"];
                material.UvSet = move["texCoord"].Int(texture["texCoord"].Int());
                if (move["offset"].Count == 2) material.UvShift = new Vector2(move["offset"][0].Float(), move["offset"][1].Float());
                if (move["scale"].Count == 2) material.UvScale = new Vector2(move["scale"][0].Float(), move["scale"][1].Float());
                material.UvTurn = move["rotation"].Float();
                Materials.Add(material);
            }
            if (Materials.Count == 0) Materials.Add(new ModelMaterial());
        }

        /// <summary>The file keeps plain colours as amounts of light; pictures hold them as a screen shows them.</summary>
        private static float Bright(float light)
        {
            return light <= 0.0031308f ? Math.Max(0, light) * 12.92f : 1.055f * MathF.Pow(Math.Min(1, light), 1 / 2.4f) - 0.055f;
        }

        private ModelPicture ReadPicture(int image, Func<byte[], ModelPicture> picture)
        {
            byte[] bytes = View(json["images"][image]["bufferView"].Int(-1));
            return bytes == null || picture == null ? null : Smaller(picture(bytes));
        }

        /// <summary>A critter is 60 pixels high. Large pictures are made smaller by means, or their details would flicker.</summary>
        private static ModelPicture Smaller(ModelPicture p)
        {
            while (p != null && Math.Max(p.Width, p.Height) > 512 && p.Width > 1 && p.Height > 1)
            {
                var half = new ModelPicture { Width = p.Width / 2, Height = p.Height / 2 };
                half.Pixels = new Vector4[half.Width * half.Height];
                for (int y = 0; y < half.Height; y++)
                    for (int x = 0; x < half.Width; x++)
                    {
                        int at = y * 2 * p.Width + x * 2;
                        half.Pixels[y * half.Width + x] = (p.Pixels[at] + p.Pixels[at + 1] + p.Pixels[at + p.Width] + p.Pixels[at + p.Width + 1]) / 4;
                    }
                p = half;
            }
            return p;
        }

        private void ReadMeshes()
        {
            ModelJson nodes = json["nodes"];
            bool anySkin = nodes.Items.Any(n => n["skin"].Exists && n["mesh"].Exists);
            PlanShapes();
            for (int i = 0; i < nodes.Count; i++)
                foreach (ModelJson part in json["meshes"][nodes[i]["mesh"].Int(-1)]["primitives"].Items)
                    if (part["mode"].Int(4) >= 4 && part["mode"].Int(4) <= 6 && part["attributes"]["POSITION"].Exists) ReadPart(i, nodes[i]["skin"].Int(-1), part);
            if (triangles.Count == 0) throw new InvalidDataException("There is no body in this model.");
            Points = points.ToArray();
            Normals = normals.ToArray();
            Uvs = uvs.ToArray();
            Tints = tints.ToArray();
            Triangles = triangles.ToArray();
            TriangleMaterial = triangleMaterial.ToArray();
            JoinShapes();
            if (!anySkin) return;
            PointNodes = pointNodes.ToArray();
            PointWeights = pointWeights.ToArray();
            for (int i = 0; i < PointNodes.Length; i++) if (PointWeights[i] > 0) Bones.Add(PointNodes[i]);
        }

        private void ReadPart(int node, int skin, ModelJson part)
        {
            ModelJson has = part["attributes"];
            int first = points.Count;
            float[] at = Numbers(has["POSITION"].Int());
            int count = at.Length / 3;
            float[] Of(string name, int parts)
            {
                if (!has[name].Exists) return null;
                float[] f = Numbers(has[name].Int());
                return f.Length >= count * parts ? f : null;
            }
            ModelMaterial look = Materials[MaterialOf(part)];
            float[] normal = Of("NORMAL", 3), uv = Of("TEXCOORD_" + look.UvSet, 2), tint = Of("COLOR_0", 3), joint = Of("JOINTS_0", 4), weight = Of("WEIGHTS_0", 4);
            int tintParts = tint == null ? 0 : tint.Length / Math.Max(1, count);
            Skin(node, joint != null && weight != null ? skin : -1, count, joint, weight, out Matrix4x4[] move, out int[] nodeOf);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(at[i * 3], at[i * 3 + 1], at[i * 3 + 2]);
                Vector3 n = normal == null ? Vector3.Zero : new Vector3(normal[i * 3], normal[i * 3 + 1], normal[i * 3 + 2]);
                Vector3 place = Vector3.Zero, turn = Vector3.Zero;
                float sum = 0;
                for (int k = 0; k < 4 && nodeOf != null; k++) sum += Math.Max(0, weight[i * 4 + k]);
                for (int k = 0; k < 4; k++)
                {
                    int j = nodeOf == null ? 0 : (int)joint[i * 4 + k];
                    float w = nodeOf == null || sum <= 0 ? (k == 0 ? 1 : 0) : Math.Max(0, weight[i * 4 + k]) / sum;
                    if (j < 0 || j >= move.Length) j = 0;
                    pointNodes.Add(nodeOf == null ? node : nodeOf[j]);
                    pointWeights.Add(w);
                    if (w <= 0) continue;
                    place += Vector3.Transform(p, move[j]) * w;
                    turn += Vector3.TransformNormal(n, move[j]) * w;
                }
                if (float.IsNaN(place.X + place.Y + place.Z) || float.IsInfinity(place.X + place.Y + place.Z)) throw new InvalidDataException("The model file is damaged.");
                points.Add(place);
                normals.Add(turn.LengthSquared() > 1e-12f ? Vector3.Normalize(turn) : Vector3.Zero);
                uvs.Add(uv == null ? Vector2.Zero : look.Uv(uv[i * 2], uv[i * 2 + 1]));
                tints.Add(tint == null ? Vector4.One : new Vector4(Bright(tint[i * tintParts]), Bright(tint[i * tintParts + 1]),
                    Bright(tint[i * tintParts + 2]), 1));
            }
            ReadShapes(node, part, first, count, move, nodeOf == null ? null : joint);
            ReadTriangles(part, first, count);
            if (normal == null) MakeNormals(first); else TurnMirrored(first);
        }

        /// <summary>One matrix for each joint of the skin, or the place of the node for a part without one.</summary>
        private void Skin(int node, int skin, int count, float[] joint, float[] weight, out Matrix4x4[] move, out int[] nodeOf)
        {
            nodeOf = null;
            move = new[] { world[node] };
            ModelJson s = json["skins"][skin];
            if (skin < 0 || s["joints"].Count == 0) return;
            nodeOf = s["joints"].Items.Select(j => Math.Min(world.Length - 1, Math.Max(0, j.Int()))).ToArray();
            float[] rest = s["inverseBindMatrices"].Exists ? Numbers(s["inverseBindMatrices"].Int()) : null;
            move = new Matrix4x4[nodeOf.Length];
            for (int i = 0; i < move.Length; i++)
                move[i] = rest != null && rest.Length >= i * 16 + 16 ? Matrix(rest, i * 16) * world[nodeOf[i]] : world[nodeOf[i]];
        }

        private int MaterialOf(ModelJson part) { return Math.Min(Materials.Count - 1, Math.Max(0, part["material"].Int())); }

        /// <summary>Three corners each, or a strip or a fan in which neighbours share corners.</summary>
        private void ReadTriangles(ModelJson part, int first, int count)
        {
            float[] order = part["indices"].Exists ? Numbers(part["indices"].Int()) : Enumerable.Range(0, count).Select(i => (float)i).ToArray();
            int material = MaterialOf(part), mode = part["mode"].Int(4);
            for (int i = 0; i + 2 < order.Length; i += mode == 4 ? 3 : 1)
            {
                int odd = mode == 5 ? i & 1 : 0;
                int a = (int)order[mode == 6 ? 0 : i], b = (int)order[i + 1 + odd], c = (int)order[i + 2 - odd];
                if (mode != 4 && (a == b || b == c || a == c)) continue;
                if (Math.Max(a, Math.Max(b, c)) >= count || first + Math.Min(a, Math.Min(b, c)) < 0)
                    throw new InvalidDataException("The model file is damaged.");
                triangles.Add(first + a);
                triangles.Add(first + b);
                triangles.Add(first + c);
                triangleMaterial.Add(material);
            }
            if (triangleMaterial.Count > MaxTriangles)
                throw new InvalidDataException("This model has more than " + MaxTriangles.ToString("N0") + " triangles. Make it simpler in a 3D program first; 20,000 are plenty for a critter.");
        }

        /// <summary>In a mirrored part the corners go round the wrong way: every side would look inwards. Its normals tell.</summary>
        private void TurnMirrored(int first)
        {
            int start = triangles.Count;
            while (start >= 3 && triangles[start - 3] >= first) start -= 3;
            float outwards = 0;
            for (int i = start; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                outwards += Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), normals[a] + normals[b] + normals[c]);
            }
            if (outwards >= 0) return;
            for (int i = start; i < triangles.Count; i += 3) (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
        }

        private void MakeNormals(int first)
        {
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (a < first) continue;
                Vector3 n = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                normals[a] += n;
                normals[b] += n;
                normals[c] += n;
            }
            for (int i = first; i < normals.Count; i++) if (normals[i].LengthSquared() > 1e-20f) normals[i] = Vector3.Normalize(normals[i]);
        }
    }
}
