using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// A model made ready for the moves: one unit high, the feet on the ground, looking along +Z, with the joints of the
    /// standard skeleton and what each bone carries.
    /// </summary>
    public sealed class ModelBody
    {
        public readonly ModelFile File;
        public Vector3[] Points, Normals;
        /// <summary>Places of the joints; see ModelBones.</summary>
        public Vector3[] Joints = new Vector3[ModelBones.Places];
        public int[] Bones;
        public float[] Weights;
        /// <summary>True when the joints and weights come from the model's own skeleton.</summary>
        public bool OwnSkeleton;
        /// <summary>False when it plainly lies or hangs upside down, so that no move can be made of it.</summary>
        public readonly bool Stands;
        private int[] carrier;

        /// <summary>Turns: quarter turns round the up axis. Lying: the model was made with Z up. Over: it stands on its head.
        /// "upright": the user says that it does stand, whatever it looks like.</summary>
        public ModelBody(ModelFile file, int turns, bool lying, bool over = false, bool upright = false)
        {
            File = file;
            Matrix4x4 turn = lying ? Matrix4x4.CreateRotationX(-MathF.PI / 2) : Matrix4x4.Identity;
            if (over) turn *= Matrix4x4.CreateRotationZ(MathF.PI);
            turn *= Matrix4x4.CreateRotationY(turns * MathF.PI / 2);
            Vector3[] p = file.Points.Select(v => Vector3.Transform(v, turn)).ToArray();
            Vector3 low = p.Aggregate(Vector3.Min), high = p.Aggregate(Vector3.Max);
            float tall = Math.Max(1e-6f, high.Y - low.Y), wide = Math.Max(high.X - low.X, high.Z - low.Z);
            // Which way the body goes does not depend on its size, so the skeleton is asked first.
            if (file.PointNodes != null) carrier = ModelBones.Find(file, v => Vector3.Transform(v, turn) / tall, Joints);
            OwnSkeleton = carrier != null;
            // A body without a skeleton lies when its thickness is the least of its three sides. Wings or a long spear do not count.
            bool flat = tall < wide * 0.55f && tall < Math.Min(high.X - low.X, high.Z - low.Z);
            Stands = upright || (OwnSkeleton ? OnFeet(Joints) : !flat);
            // A body that lies is as large as one that stands: its thickness is not its height.
            float size = Stands ? tall : Math.Max(tall, wide);
            // The middle of the body, not of the box: one arm may hang further out than the other.
            float middleX = Middle(p, low.Y, size, v => v.X), middleZ = Middle(p, low.Y, size, v => v.Z);
            var from = new Vector3(middleX, low.Y, middleZ);
            Vector3 ToBody(Vector3 v) { return (Vector3.Transform(v, turn) - from) / size; }
            Points = p.Select(v => (v - from) / size).ToArray();
            Normals = file.Normals.Select(v => Vector3.TransformNormal(v, turn)).ToArray();
            if (OwnSkeleton) ModelBones.Find(file, ToBody, Joints);
            else ModelGuess.Joints(this);
            ModelBones.Complete(Joints, 1);
        }

        private ModelBody(ModelBody b)
        {
            File = b.File;
            Points = (Vector3[])b.Points.Clone();
            Normals = b.Normals;
            Joints = (Vector3[])b.Joints.Clone();
            Bones = b.Bones;
            Weights = b.Weights;
            OwnSkeleton = b.OwnSkeleton;
            Stands = b.Stands;
            carrier = b.carrier;
        }

        public ModelBody Copy() { return new ModelBody(this); }

        /// <summary>The hips are above the feet, and the head is not below the hips. A bent back is fine.</summary>
        private static bool OnFeet(Vector3[] j)
        {
            Vector3 leg = j[ModelBones.Hips] - (j[ModelBones.FootL] + j[ModelBones.FootR]) / 2, back = j[ModelBones.Head] - j[ModelBones.Hips];
            return leg.Y > leg.Length() * 0.6f && back.Y > back.Length() * 0.1f;
        }

        /// <summary>How upright it is, from -1 to 1, by its skeleton.</summary>
        public float Upright()
        {
            Vector3 all = Joints[ModelBones.Head] - (Joints[ModelBones.FootL] + Joints[ModelBones.FootR]) / 2;
            return all.Y / Math.Max(1e-6f, all.Length());
        }

        /// <summary>As tall and thin as a person, seen from the side.</summary>
        public bool Slim()
        {
            Vector3 low = Points.Aggregate(Vector3.Min), high = Points.Aggregate(Vector3.Max);
            return Math.Min(high.X - low.X, high.Z - low.Z) < (high.Y - low.Y) * 0.45f;
        }

        /// <summary>For a body without a skeleton: near the ground there are two legs with a gap between them, on top one head.</summary>
        public bool HeadDown()
        {
            float Between(float from, float to)
            {
                float[] x = Points.Where(p => p.Y > from && p.Y < to && Math.Abs(p.X) < 0.12f).Select(p => p.X).ToArray();
                return x.Length == 0 ? 0 : x.Count(v => Math.Abs(v) < 0.025f) / (float)x.Length;
            }
            return Between(0.05f, 0.25f) > Between(0.88f, 0.98f);
        }

        private static float Middle(Vector3[] p, float low, float size, Func<Vector3, float> of)
        {
            float[] v = p.Where(q => q.Y > low + size * 0.5f && q.Y < low + size * 0.75f).Select(of).OrderBy(x => x).ToArray();
            if (v.Length == 0) return 0;
            // Without the arms: they reach far to both sides, so the outer points are left out.
            return (v[v.Length / 5] + v[v.Length * 4 / 5]) / 2;
        }

        /// <summary>Puts a joint somewhere else, and its twin with it.</summary>
        public void Move(int joint, Vector3 to, bool twin)
        {
            Joints[joint] = to;
            int other = ModelBones.Twin(joint);
            if (twin && other != joint) Joints[other] = new Vector3(-to.X, to.Y, to.Z);
            ModelBones.Complete(Joints, 1);
        }

        /// <summary>After the points moved: each normal turns as far as the surface around its point did.</summary>
        public void NewNormals(ModelBody before)
        {
            Vector3[] was = Faces(before.Points), now = Faces(Points), old = before.Normals;
            Normals = new Vector3[old.Length];
            for (int i = 0; i < old.Length; i++)
            {
                Vector3 n = old[i] + (now[i] - was[i]);
                Normals[i] = n.LengthSquared() < 1e-8f ? old[i] : Vector3.Normalize(n);
            }
        }

        private Vector3[] Faces(Vector3[] p)
        {
            var sum = new Vector3[p.Length];
            int[] t = File.Triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]);
                for (int k = 0; k < 3; k++) sum[t[i + k]] += n;
            }
            return sum.Select(n => n.LengthSquared() < 1e-20f ? Vector3.Zero : Vector3.Normalize(n)).ToArray();
        }

        /// <summary>Attaches the points to the bones. A model's own weights are better than any found by distance.</summary>
        public void Attach(bool own)
        {
            if (own && OwnSkeleton)
            {
                Bones = File.PointNodes.Select(n => carrier[n]).ToArray();
                Weights = File.PointWeights;
                return;
            }
            ModelBind.Attach(this);
        }
    }
}
