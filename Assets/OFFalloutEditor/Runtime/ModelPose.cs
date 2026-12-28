using System;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// Puts a body in a stance. Each bone gets the turn of the move, after its limb was brought to where the arms and legs of the
    /// moves start; so a model made with hanging arms moves like one made with level arms.
    /// </summary>
    public sealed class ModelPose
    {
        public readonly ModelBody Body;
        public readonly Vector3[] Points, Normals;
        public readonly Quaternion[] Turns = new Quaternion[ModelBones.Count];
        public readonly Vector3[] Places = new Vector3[ModelBones.Places];
        private readonly Quaternion[] align = new Quaternion[ModelBones.Count];
        private readonly float leg;

        /// <summary>The way each limb points in the body the moves were made for.</summary>
        private static Vector3 Level(int bone)
        {
            switch (bone)
            {
                case ModelBones.ArmL: case ModelBones.ForeL: case ModelBones.HandL: return Vector3.UnitX;
                case ModelBones.ArmR: case ModelBones.ForeR: case ModelBones.HandR: return -Vector3.UnitX;
                case ModelBones.ThighL: case ModelBones.ShinL: case ModelBones.ThighR: case ModelBones.ShinR: return -Vector3.UnitY;
                default: return Vector3.Zero;
            }
        }

        public ModelPose(ModelBody body)
        {
            Body = body;
            Points = new Vector3[body.Points.Length];
            Normals = new Vector3[body.Points.Length];
            Vector3[] j = body.Joints;
            for (int b = 0; b < align.Length; b++)
            {
                Vector3 to = Level(b);
                align[b] = to == Vector3.Zero ? Quaternion.Identity : Between(ModelBones.Way(j[b], j[ModelBones.End[b]]), to);
            }
            // Hands go on where the forearm goes: their own way is a guess in most models.
            align[ModelBones.HandL] = align[ModelBones.ForeL];
            align[ModelBones.HandR] = align[ModelBones.ForeR];
            leg = Leg(j);
        }

        public static float Leg(Vector3[] j) { return (j[ModelBones.Hips].Y - j[ModelBones.FootL].Y + j[ModelBones.Hips].Y - j[ModelBones.FootR].Y) / 2; }

        public static Quaternion Between(Vector3 a, Vector3 b)
        {
            float d = Vector3.Dot(a, b);
            if (d < -0.9999f) return Quaternion.CreateFromAxisAngle(Math.Abs(a.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, MathF.PI);
            Vector3 c = Vector3.Cross(a, b);
            return Quaternion.Normalize(new Quaternion(c, 1 + d));
        }

        /// <summary>Only the skeleton: turns and places of the bones, before the body is set on the ground.</summary>
        public void Bones(ModelStance s)
        {
            Vector3[] j = Body.Joints;
            for (int b = 0; b < ModelBones.Count; b++)
            {
                int p = ModelBones.Parent[b];
                Turns[b] = Quaternion.Normalize(s.Turns[b] * align[b]);
                Places[b] = p < 0 ? j[b] + s.Hips * leg : Places[p] + Vector3.Transform(j[b] - j[p], Turns[p]);
            }
            for (int b = 0; b < ModelBones.Count; b++)
                if (ModelBones.End[b] >= ModelBones.Count) Places[ModelBones.End[b]] = Places[b] + Vector3.Transform(j[ModelBones.End[b]] - j[b], Turns[b]);
        }

        /// <summary>The whole body. Its lowest point ends at the height the move asks for, so nobody sinks into the ground or floats.</summary>
        public void Set(ModelStance s, bool ground = true)
        {
            Bones(s);
            Skin();
            if (!ground) return;
            float low = Points.Min(p => p.Y) - s.Low;
            for (int i = 0; i < Points.Length; i++) Points[i].Y -= low;
            for (int i = 0; i < Places.Length; i++) Places[i].Y -= low;
        }

        private void Skin()
        {
            Vector3[] j = Body.Joints;
            var move = new Matrix4x4[ModelBones.Count];
            for (int b = 0; b < move.Length; b++) move[b] = Matrix4x4.CreateTranslation(-j[b]) * Matrix4x4.CreateFromQuaternion(Turns[b]) *
                Matrix4x4.CreateTranslation(Places[b]);
            for (int i = 0; i < Points.Length; i++)
            {
                Vector3 p = Vector3.Zero, n = Vector3.Zero;
                for (int k = i * 4; k < i * 4 + 4; k++)
                {
                    float w = Body.Weights[k];
                    if (w <= 0) continue;
                    p += Vector3.Transform(Body.Points[i], move[Body.Bones[k]]) * w;
                    n += Vector3.TransformNormal(Body.Normals[i], move[Body.Bones[k]]) * w;
                }
                Points[i] = p;
                Normals[i] = n;
            }
        }
    }
}
