using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using V2 = System.Numerics.Vector2;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>Small models made here, for the odd things that models of other programs have.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A .glb with these points and one part.</summary>
        private static byte[] Glb(IEnumerable<V3> points, string part, string more = "", IEnumerable<V2> uvs = null, string nodes = "{\"mesh\":0}")
        {
            V3[] p = points.ToArray();
            V2[] t = (uvs ?? p.Select(x => V2.Zero)).ToArray();
            byte[] body = p.SelectMany(v => new[] { v.X, v.Y, v.Z }).Concat(t.SelectMany(v => new[] { v.X, v.Y })).SelectMany(BitConverter.GetBytes).ToArray();
            string json = "{\"asset\":{\"version\":\"2.0\"},\"nodes\":[" + nodes + "],\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0,\"TEXCOORD_1\":1}" + part + "}]}],"
                + "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":" + p.Length + ",\"type\":\"VEC3\"},"
                + "{\"bufferView\":1,\"componentType\":5126,\"count\":" + p.Length + ",\"type\":\"VEC2\"}],"
                + "\"bufferViews\":[{\"buffer\":0,\"byteLength\":" + p.Length * 12 + "},{\"buffer\":0,\"byteOffset\":" + p.Length * 12 + ",\"byteLength\":" + p.Length * 8 + "}],"
                + "\"buffers\":[{\"byteLength\":" + body.Length + "}]" + more + "}";
            while (json.Length % 4 != 0) json += " ";
            byte[] text = Encoding.ASCII.GetBytes(json);
            var all = new List<byte>();
            foreach (uint u in new[] { 0x46546C67u, 2u, (uint)(28 + text.Length + body.Length), (uint)text.Length,
                0x4E4F534Au }) all.AddRange(BitConverter.GetBytes(u));
            all.AddRange(text);
            all.AddRange(BitConverter.GetBytes((uint)body.Length));
            all.AddRange(BitConverter.GetBytes(0x004E4942u));
            all.AddRange(body);
            return all.ToArray();
        }

        private static void TestOddModels()
        {
            V3[] square = { new V3(0, 0, 0), new V3(1, 0, 0), new V3(0, 1, 0), new V3(1, 1, 0) };
            ModelFile strip = ModelFile.Read(Glb(square, ",\"mode\":5"), null), fan = ModelFile.Read(Glb(square, ",\"mode\":6"), null);
            V3 Way(ModelFile f, int t) { V3 a = f.Points[f.Triangles[t * 3]]; return V3.Cross(f.Points[f.Triangles[t * 3 + 1]] - a,
                f.Points[f.Triangles[t * 3 + 2]] - a); }
            Check(strip.Triangles.Length == 6 && Way(strip, 0).Z > 0 && Way(strip, 1).Z > 0 && fan.Triangles.SequenceEqual(new[] { 0, 1, 2, 0, 2, 3 }),
                "3D models: strips and fans of triangles are read, and face the right way");

            string moved = ",\"materials\":[{\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0,\"texCoord\":1,\"extensions\":"
                + "{\"KHR_texture_transform\":{\"offset\":[0.5,0.25],\"scale\":[2,0.5],\"rotation\":1.5707963}}}}}]";
            V2 uv = ModelFile.Read(Glb(square, ",\"material\":0", moved, square.Select(p => new V2(0.1f, 0.4f))), null).Uvs[0];
            string old = ",\"materials\":[{\"extensions\":{\"KHR_materials_pbrSpecularGlossiness\":{\"diffuseFactor\":[1,0,0,1]}}}]";
            ModelMaterial red = ModelFile.Read(Glb(square, ",\"material\":0", old), null).Materials[0];
            Check((uv - new V2(0.7f, 0.05f)).Length() < 0.001f && red.Colour.X > 0.99f && red.Colour.Y < 0.01f, "3D models: moved pictures and the colours of older files are read (" + uv + ")");

            var box = from x in new[] { -0.2f, 0.2f } from y in new[] { 0f, 1f } from z in new[] { -0.1f, 0.1f } select new V3(x, y, z);
            string error = "";
            try { new ModelBody(ModelFile.Read(Glb(box, ",\"mode\":5"), null), 0, false).Attach(true); } catch (Exception ex) { error = ex.GetType().Name; }
            Check(error == "", "3D models: a plain box opens too " + error);

            ModelFile person = ModelMaker.Read(UnityEngine.Resources.Load<UnityEngine.TextAsset>("ExampleBody").bytes);
            ModelBody lies = new ModelBody(person, 0, true), stands = new ModelBody(person, 0, false);
            float far = lies.Points.Max(p => Math.Max(Math.Abs(p.X), Math.Max(Math.Abs(p.Y), Math.Abs(p.Z))));
            Check(stands.Stands && !lies.Stands && far < 1.3f, "3D models: a person who is laid down stays as large, and the editor knows that it lies (" + far + ")");
            string wrong = "";
            for (int way = 0; way < 8; way++)
            {
                ModelFile other = ModelMaker.Read(UnityEngine.Resources.Load<UnityEngine.TextAsset>("ExampleBody").bytes);
                System.Numerics.Matrix4x4 t = System.Numerics.Matrix4x4.CreateRotationY((way & 3) * MathF.PI / 2)
                    * System.Numerics.Matrix4x4.CreateRotationX((way & 4) != 0 ? MathF.PI / 2 : 0);
                other.Points = other.Points.Select(p => V3.Transform(p, t)).ToArray();
                other.NodePlaces = other.NodePlaces.Select(p => V3.Transform(p, t)).ToArray();
                var set = new ModelSetup();
                set.StandUp(other);
                ModelBody put = set.Bare(other);
                if (!put.Stands || (put.Joints[ModelBones.ArmL] - stands.Joints[ModelBones.ArmL]).Length() > 0.02f) wrong += " " + way;
            }
            Check(wrong == "", "3D models: a model with a skeleton is put on its feet and turned to the front" + wrong);

            // Without its skeleton: lying with the head to either side, it has to end up with the feet down.
            wrong = "";
            foreach (float way in new[] { -1f, 1f })
            {
                ModelFile bare = ModelMaker.Read(UnityEngine.Resources.Load<UnityEngine.TextAsset>("ExampleBody").bytes);
                bare.PointNodes = null;
                bare.Points = bare.Points.Select(p => V3.Transform(p, System.Numerics.Matrix4x4.CreateRotationX(way * MathF.PI / 2))).ToArray();
                var set = new ModelSetup();
                set.StandUp(bare);
                ModelBody put = set.Bare(bare);
                if (!put.Stands || put.HeadDown()) wrong += " " + way;
            }
            Check(wrong == "" && !stands.HeadDown(), "3D models: a model without a skeleton that lies is put on its feet" + wrong);
            var wings = from x in new[] { -1f, 1f } from y in new[] { 0f, 1f } from z in new[] { -0.2f, 0.2f } select new V3(x, y, z);
            var slab = from x in new[] { -1f, 1f } from y in new[] { 0f, 1f } from z in new[] { -0.95f, 0.95f } select new V3(x, y, z);
            ModelFile flat = ModelFile.Read(Glb(slab, ",\"mode\":5"), null);
            var kept = new ModelSetup();
            kept.StandUp(flat);
            bool asked = !kept.Bare(flat).Stands && !kept.Lying;
            kept.Upright = true;
            Check(new ModelBody(ModelFile.Read(Glb(wings, ",\"mode\":5"), null), 0, false).Stands && asked && kept.Bare(flat).Stands
                && kept.Bare(flat).Points.Max(p => p.Y) > 0.99f,
                "3D models: wide wings do not count as lying, and the user has the last word");

            var head = new[] { new V3(0, 0, 0), new V3(0.4f, 0, 0), new V3(0.1f, 2, 0) };
            ModelBody up = new ModelBody(ModelFile.Read(Glb(head, ""), null), 0, false), down = new ModelBody(ModelFile.Read(Glb(head, ""), null), 0,
                false, true);
            Check(up.Points[2].Y > 0.99f && down.Points[2].Y < 0.01f && down.Points[0].Y > 0.99f, "3D models: a model on its head can be turned over");

            int[] meant = { Meant("DEF-forehead.L"), Meant("DEF-pelvis.L"), Meant("mixamorig:LeftForeArm"), Meant("DEF-upper_arm.R"), Meant("Bip01 R Calf"), Meant("J_Bip_L_UpperLeg") };
            Check(meant.SequenceEqual(new[] { -1, -1, ModelBones.ForeL, ModelBones.ArmR, ModelBones.ShinR, ModelBones.ThighL }),
                "3D models: names of bones are understood (" + string.Join(" ", meant) + ")");
            string[] limbs = { "upper_arm", "forearm", "hand", "thigh", "shin", "foot" }, plain = { "Shoulder", "Elbow", "Wrist", "Hip", "Knee", "Ankle" };
            string[] rigify = { "DEF-spine", "DEF-spine.001", "DEF-spine.002", "DEF-spine.003", "DEF-spine.004", "DEF-spine.005", "DEF-spine.006" };
            int[] a = BonesOf(rigify, 3, (l, s) => "DEF-" + limbs[l] + "." + s), b = BonesOf(new[] { "Pelvis", "Spine1", "Spine2", "Neck", "Head" }, 2, (l, s) => s + "_" + plain[l]);
            Check(a != null && a[0] == ModelBones.Hips && a[3] == ModelBones.Chest && a[4] == ModelBones.Neck && a[6] == ModelBones.Head
                && b != null && b[2] == ModelBones.Chest && b[4] == ModelBones.Head,
                "3D models: the skeletons of Rigify and of Maya are known");
        }

        private static int Meant(string name) { return ModelBones.Meaning(name); }

        /// <summary>Which bone carries each node of a skeleton with these names. The limbs hang on the spine at "arms".</summary>
        private static int[] BonesOf(string[] spine, int arms, Func<int, string, string> limb)
        {
            var names = spine.ToList();
            var parents = spine.Select((s, i) => i - 1).ToList();
            foreach (string side in new[] { "L", "R" })
                for (int l = 0; l < 6; l++)
                {
                    parents.Add(l == 0 ? arms : l == 3 ? 0 : names.Count - 1);
                    names.Add(limb(l, side));
                }
            V3[] places = names.Select((s, i) => new V3(i * 0.01f, 0.5f, 0)).ToArray();
            var file = new ModelFile { NodeNames = names.ToArray(), NodeParents = parents.ToArray(), NodePlaces = places };
            file.Bones.UnionWith(Enumerable.Range(0, names.Count));
            return ModelBones.Find(file, v => v, new V3[ModelBones.Places]);
        }
    }
}
