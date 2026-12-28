using System;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// How a gun is held: where the right hand is, counted from the middle of the shoulders, where the barrel points, and where
    /// the left hand takes it. Lengths are parts of the body height; +X is to the left of the critter, +Z in front of it.
    /// </summary>
    public sealed class ModelHold
    {
        public Vector3 Hand;
        /// <summary>Degrees: to the left, and up.</summary>
        public float Side, Up;
        /// <summary>The place of the left hand on the weapon; 0 when it holds nothing.</summary>
        public Vector3 Left;
        /// <summary>How far the head bends to the sights, in degrees.</summary>
        public float Head;

        private static ModelHold H(float x, float y, float z, float side, float up, float leftY = 0, float leftZ = 0, float head = 0)
        {
            return new ModelHold { Hand = new Vector3(x, y, z), Side = side, Up = up, Left = new Vector3(0, leftY, leftZ), Head = head };
        }

        /// <summary>Carried low, as the critters of the game stand and walk.</summary>
        public static ModelHold Low(char weapon)
        {
            switch (weapon)
            {
                case 'h': return H(-0.1f, -0.2f, 0.13f, 8, -12);
                case 'i': return H(-0.1f, -0.21f, 0.1f, 15, 0, 0, 0.12f);
                case 'j': return H(-0.1f, -0.25f, 0.08f, 48, 18, 0, 0.17f);
                case 'k': return H(-0.11f, -0.25f, 0.02f, 25, -8, 0, 0.2f);
                case 'l': return H(-0.12f, -0.26f, 0.01f, 22, -14, 0.05f, 0.14f);
                default: return H(-0.1f, -0.03f, 0.07f, 6, 10, 0.02f, 0.13f);
            }
        }

        /// <summary>Raised to shoot.</summary>
        public static ModelHold High(char weapon)
        {
            switch (weapon)
            {
                case 'h': return H(-0.05f, -0.01f, 0.27f, 0, 0);
                case 'i': return H(-0.07f, -0.08f, 0.16f, 0, 0, 0, 0.12f);
                case 'j': return H(-0.07f, -0.015f, 0.12f, 0, 0, 0, 0.17f, 10);
                case 'k': return H(-0.11f, -0.2f, 0.05f, 0, 0, 0, 0.2f);
                case 'l': return H(-0.12f, -0.23f, 0.03f, 0, 0, 0.05f, 0.14f);
                default: return H(-0.09f, -0.02f, 0.1f, 0, 0, 0.02f, 0.14f, 8);
            }
        }

        /// <summary>At the belt, where a weapon comes from and goes to.</summary>
        public static ModelHold Belt() { return H(-0.13f, -0.27f, -0.03f, -10, -55); }

        public static ModelHold Mix(ModelHold a, ModelHold b, float part)
        {
            return new ModelHold { Hand = Vector3.Lerp(a.Hand, b.Hand, part), Side = a.Side + (b.Side - a.Side) * part, Up = a.Up + (b.Up - a.Up) * part,
                Left = Vector3.Lerp(a.Left, b.Left, part), Head = a.Head + (b.Head - a.Head) * part };
        }

        /// <summary>The kick of a shot: the weapon goes back and its barrel up.</summary>
        public ModelHold Kicked(float part, char weapon)
        {
            float back = weapon == 'h' ? 0.03f : weapon == 'l' || weapon == 'k' ? 0.015f : 0.025f, up = weapon == 'h' ? 28 : weapon == 'i' ? 10 : 5;
            return new ModelHold { Hand = Hand + new Vector3(0, weapon == 'h' ? 0.03f * part
                : 0, -back * part), Side = Side, Up = Up + up * part, Left = Left, Head = Head };
        }

        private const float Degree = MathF.PI / 180;

        /// <summary>Bends the arms of a stance so the hands are on the weapon, and gives the place of the weapon. Works out from the
        /// joints of this very body, so long and short arms both reach it.</summary>
        public Matrix4x4 Take(ModelPose pose, ModelStance s)
        {
            if (Head != 0) s.Turns[ModelBones.Head] = s.Turns[ModelBones.Head] * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -Head * Degree);
            pose.Bones(s);
            Vector3 shoulders = (pose.Places[ModelBones.ArmL] + pose.Places[ModelBones.ArmR]) / 2;
            // The barrel follows the way the critter looks on the map, not the sway of its hips: that way the shot goes.
            Quaternion body = Quaternion.Identity;
            Quaternion aim = Quaternion.Normalize(body * Quaternion.CreateFromAxisAngle(Vector3.UnitY,
                Side * Degree) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Up * Degree));
            Vector3 right = shoulders + Vector3.Transform(Hand, body);
            Reach(pose, s, 4, ref right, aim, body);
            pose.Bones(s);
            Matrix4x4 at = Matrix4x4.CreateFromQuaternion(aim) * Matrix4x4.CreateTranslation(right);
            if (Left == Vector3.Zero) return at;
            Vector3 left = Vector3.Transform(Left, at);
            Reach(pose, s, 0, ref left, aim, body);
            pose.Bones(s);
            return at;
        }

        /// <summary>Upper arm and forearm as a triangle: the elbow points down and outwards. A hand that is too far away ends where the arm ends.</summary>
        private static void Reach(ModelPose pose, ModelStance s, int side, ref Vector3 grip, Quaternion aim, Quaternion body)
        {
            int arm = ModelBones.ArmL + side, fore = ModelBones.ForeL + side, hand = ModelBones.HandL + side;
            Vector3[] j = pose.Body.Joints;
            float a = Vector3.Distance(j[arm], j[fore]), b = Vector3.Distance(j[fore], j[hand]);
            // The grip is in the palm, a little beyond the wrist.
            float palm = Math.Min(0.045f, b * 0.35f);
            b += palm;
            Vector3 from = pose.Places[arm], way = grip - from;
            float far = Math.Max(0.02f, Math.Min((a + b) * 0.985f, way.Length()));
            way = ModelBones.Way(from, grip);
            grip = from + way * far;
            Vector3 pole = Vector3.Transform(new Vector3(side == 0 ? 0.55f : -0.55f, -1, -0.25f), body);
            pole = pole - way * Vector3.Dot(pole, way);
            pole = pole.LengthSquared() < 1e-6f ? Vector3.UnitY : Vector3.Normalize(pole);
            float along = Math.Max(-a, Math.Min(a, (a * a - b * b + far * far) / (2 * far)));
            Vector3 elbow = from + way * along + pole * MathF.Sqrt(Math.Max(0, a * a - along * along));
            Point(s, arm, side, elbow - from);
            Point(s, fore, side, grip - elbow);
            if (side == 0) s.Turns[hand] = s.Turns[fore];
            else s.Turns[hand] = Quaternion.Normalize(Quaternion.Slerp(s.Turns[fore], aim * Palm, 0.5f));
        }

        /// <summary>The right hand of a level arm, fingers to -X and thumb to +Z, turned to hold a grip: fingers forward, thumb up.</summary>
        private static readonly Quaternion Palm = Quaternion.CreateFromRotationMatrix(new Matrix4x4(0, 0, -1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1));

        private static void Point(ModelStance s, int bone, int side, Vector3 way)
        {
            Vector3 now = Vector3.Transform(side == 0 ? Vector3.UnitX : -Vector3.UnitX, s.Turns[bone]);
            s.Turns[bone] = Quaternion.Normalize(ModelPose.Between(Vector3.Normalize(now), Vector3.Normalize(way)) * s.Turns[bone]);
        }

        /// <summary>The place of a weapon in a move that knows how the hand turns it. "Handle" names the ways of that bone: along the
        /// weapon, and up.</summary>
        public static Matrix4x4 Handle(ModelPose pose, ModelStance s, char weapon)
        {
            Vector3 along = weapon >= 'h' && weapon <= 'k' ? Vector3.UnitX : weapon == 'l' ? Vector3.UnitZ : weapon == 'm'
                ? new Vector3(0.2428f, -0.9241f, 0.2952f) : Vector3.UnitY;
            Vector3 up = weapon == 'm' ? new Vector3(0.643f, 0.3812f, 0.6643f) : weapon >= 'h' ? Vector3.UnitY : Vector3.UnitX, side = Vector3.Cross(up, along);
            var turn = new Matrix4x4(side.X, side.Y, side.Z, 0, up.X, up.Y, up.Z, 0, along.X, along.Y, along.Z, 0, 0, 0, 0, 1);
            Vector3 palm = Vector3.Lerp(pose.Places[ModelBones.HandR], pose.Places[ModelBones.TipR], 0.45f);
            // The tube lies on the shoulder, below the hand that holds its grip.
            var down = new Vector3(0, weapon == 'm' ? -0.045f : 0, 0);
            return Matrix4x4.CreateTranslation(down) * turn * Matrix4x4.CreateFromQuaternion(s.Grip) * Matrix4x4.CreateTranslation(palm);
        }

        /// <summary>The place of a knife, club, hammer or spear: it sticks out of the fist on the side of the thumb.</summary>
        public static Matrix4x4 Fist(ModelPose pose, ModelStance s)
        {
            Quaternion q = s.Turns[ModelBones.HandR];
            Vector3 palm = Vector3.Lerp(pose.Places[ModelBones.HandR], pose.Places[ModelBones.TipR], 0.45f);
            return Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(palm);
        }
    }
}
