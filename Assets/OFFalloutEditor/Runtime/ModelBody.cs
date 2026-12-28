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
        private int[] carrier;

        /// <summary>Turns: quarter turns round the up axis. Lying: the model was made with Z up. Over: it stands on its head.</summary>
        public ModelBody(ModelFile file, int turns, bool lying, bool over = false)
        {
            File = file;
            Matrix4x4 turn = lying ? Matrix4x4.CreateRotationX(-MathF.PI / 2) : Matrix4x4.Identity;
            if (over) turn *= Matrix4x4.CreateRotationZ(MathF.PI);
            turn *= Matrix4x4.CreateRotationY(turns * MathF.PI / 2);
            Vector3[] p = file.Points.Select(v => Vector3.Transform(v, turn)).ToArray();
            Vector3 low = p.Aggregate(Vector3.Min), high = p.Aggregate(Vector3.Max);
            float size = Math.Max(1e-6f, high.Y - low.Y);
            // The middle of the body, not of the box: one arm may hang further out than the other.
            float middleX = Middle(p, low.Y, size, v => v.X), middleZ = Middle(p, low.Y, size, v => v.Z);
            var from = new Vector3(middleX, low.Y, middleZ);
            Vector3 ToBody(Vector3 v) { return (Vector3.Transform(v, turn) - from) / size; }
            Points = p.Select(v => (v - from) / size).ToArray();
            Normals = file.Normals.Select(v => Vector3.TransformNormal(v, turn)).ToArray();
            if (file.PointNodes != null) carrier = ModelBones.Find(file, ToBody, Joints);
            OwnSkeleton = carrier != null;
            if (!OwnSkeleton) ModelGuess.Joints(this);
            ModelBones.Complete(Joints, 1);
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
