using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Plays the moves of the game with one body: for a code and a frame, the body in its stance and what it holds.</summary>
    public sealed class ModelActor
    {
        private readonly ModelMoves moves;
        public readonly ModelPose Pose;
        /// <summary>The beginning of the names of the set of moves; empty for the plain ones.</summary>
        private readonly string style;
        private readonly ModelShape body;

        public ModelActor(ModelBody b, ModelMoves moves, string style = "")
        {
            this.style = style;
            this.moves = moves;
            Pose = new ModelPose(b);
            ModelFile f = b.File;
            body = new ModelShape { Points = Pose.Points, Normals = Pose.Normals, Uvs = f.Uvs, Tints = f.Tints, Triangles = f.Triangles,
                TriangleMaterial = f.TriangleMaterial, Materials = f.Materials };
        }

        /// <summary>The body, and with it a weapon, fire or blood.</summary>
        public ModelShape[] Set(string code, int frame)
        {
            ModelRecipe r = ModelRecipe.Of(code);
            ModelStance s = Stance(r, frame);
            float part = r.Frames < 2 ? 1 : frame / (r.Frames - 1f);
            Matrix4x4? at = null;
            bool gun = r.Weapon >= 'h', held = r.Weapon != ' ' && part >= r.HeldFrom - 0.001f && part <= r.HeldTo + 0.001f;
            bool own = held && s.Grip.LengthSquared() > 0.5f;
            if (own) { }
            else if (gun && held) at = Hold(r, frame).Take(Pose, s);
            else if (gun && !Styled(r)) Toward(s, r, frame);
            Pose.Bones(s);
            Vector3 hips = Pose.Places[ModelBones.Hips];
            Pose.Set(s);
            Vector3 lifted = Pose.Places[ModelBones.Hips] - hips;
            if (own) at = ModelHold.Handle(Pose, s, r.Weapon);
            else if (held && !gun) at = ModelHold.Fist(Pose, s);
            else if (at != null) at = at.Value * Matrix4x4.CreateTranslation(lifted);
            var shapes = new List<ModelShape> { body };
            if (at != null) shapes.Add(ModelWeapon.Placed(ModelWeapon.Arms.Get(r.Weapon), at.Value));
            if (at != null && Fires(r, frame)) shapes.Add(ModelWeapon.Placed(ModelWeapon.Flash(r.Weapon, code == "kl" ? frame
                : -1), Matrix4x4.CreateTranslation(ModelWeapon.Arms.Muzzle(r.Weapon)) * at.Value));
            if (code == "bo" || code == "bp" || code == "ro" || code == "rp") shapes.Add(Pool(part));
            return shapes.ToArray();
        }

        private ModelShape Pool(float part)
        {
            Vector3 chest = Pose.Places[ModelBones.Chest];
            return ModelWeapon.Pool(new Vector3(chest.X, 0.001f, chest.Z), part);
        }

        public static bool Fires(ModelRecipe r, int frame)
        {
            if (r.How == ModelRecipe.Way.Shot) return frame == r.Action;
            return r.How == ModelRecipe.Way.Burst && (r.Weapon == 'l' ? frame % 2 == 0 : r.Code == "kl" || frame >= r.Action
                && (frame - r.Action) % 2 == 0 && frame < r.Frames - 1);
        }

        private const int Rise = 4;

        private bool Styled(ModelRecipe r) { return style.Length > 0 && moves.Has(style + ClipOf(r.Code)); }

        /// <summary>A single shot of a submachine gun is held like that of a pistol: level, as the critters of the game do.</summary>
        private static string ClipOf(string code) { return LiesAfter(code) ?? (code == "ij" ? "hj" : code); }

        /// <summary>The fall that ends as this body lies, or null.</summary>
        private static string LiesAfter(string code)
        {
            return code == "bo" || code == "ra" || code == "ro" ? "ba" : code == "bp" || code == "rb" || code == "rp" ? "bb" : null;
        }

        private ModelStance Stance(ModelRecipe r, int frame)
        {
            if (Styled(r))
            {
                string clip = style + ClipOf(r.Code);
                return moves.At(clip, moves.Length(clip) * (LiesAfter(r.Code) != null || r.Frames < 2 ? 1 : frame / (r.Frames - 1f)));
            }
            if (r.How == ModelRecipe.Way.Draw || r.How == ModelRecipe.Way.PutAway) return Drawing(r, Drawn(r, frame));
            ModelStance s = moves.At(r.Clip, r.Second(frame));
            if (r.Swing != 1) Swing(s, r.Swing);
            if (r.Arms.Length > 0) s = s.With(moves.At(r.Arms, r.ArmsAt));
            if (r.Push > 0) s = Pushed(s, MathF.Sin(Math.Min(1, (frame + 1f) / r.Frames) * MathF.PI) * r.Push);
            if (r.How != ModelRecipe.Way.Once) return s;
            // Two frames to come from the stand and two to go back to it, or the critter would jump.
            if (r.Code == "cj" || r.Code == "ch")
            {
                // It gets up from exactly where it fell.
                if (frame < Rise) s = ModelStance.Mix(Edge(r.Before), s, frame / (float)Rise);
            }
            else if (r.Before.Length > 0 && frame < 2) s = ModelStance.Mix(Edge(r.Before), s, frame == 0 ? 0.35f : 0.75f);
            if (r.After.Length > 0 && r.Frames - 1 - frame < 2) s = ModelStance.Mix(Edge(r.After), s, r.Frames - 1 == frame ? 0.25f : 0.65f);
            return s;
        }

        /// <summary>0 with empty hands, 1 with the weapon ready.</summary>
        private static float Drawn(ModelRecipe r, int frame)
        {
            float part = (frame + 0.5f) / r.Frames;
            part = part * part * (3 - 2 * part);
            return r.How == ModelRecipe.Way.Draw ? part : 1 - part;
        }

        /// <summary>First the hand goes to the belt, bent down a little; then it comes up with the weapon.</summary>
        private ModelStance Drawing(ModelRecipe r, float part)
        {
            ModelStance s = ModelStance.Mix(Edge("aa"), Edge(r.Code[0] + "a"), part);
            if (r.Weapon >= 'h') return s;
            float reach = MathF.Sin(part * MathF.PI);
            ModelStance belt = s.Copy();
            ModelHold.Belt().Take(Pose, belt);
            return ModelStance.Mix(s, belt, reach);
        }

        /// <summary>Makes the legs swing further than in the clip.</summary>
        private static void Swing(ModelStance s, float more)
        {
            foreach (int thigh in new[] { ModelBones.ThighL, ModelBones.ThighR })
            {
                Vector3 way = Vector3.Transform(-Vector3.UnitY, s.Turns[thigh]);
                // Only a leg that is nearly straight: the one that passes with a bent knee would march.
                float straight = Math.Max(0, Vector3.Dot(way, Vector3.Transform(-Vector3.UnitY, s.Turns[thigh + 1])));
                float extra = MathF.Atan2(way.Z, -way.Y) * (more - 1) * MathF.Pow(straight, 6);
                Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -extra);
                s.Turns[thigh] = turn * s.Turns[thigh];
                s.Turns[thigh + 1] = turn * s.Turns[thigh + 1];
                s.Turns[thigh + 2] = Quaternion.Slerp(s.Turns[thigh + 2], turn * s.Turns[thigh + 2], 0.5f);
            }
        }

        /// <summary>The stance another move leaves: the start of a stand, the end of a fall.</summary>
        private ModelStance Edge(string code)
        {
            ModelRecipe r = ModelRecipe.Of(code);
            ModelStance s = moves.At(r.Clip, r.How == ModelRecipe.Way.Loop ? r.From : r.To);
            return r.Arms.Length > 0 ? s.With(moves.At(r.Arms, r.ArmsAt)) : s;
        }

        /// <summary>Hit from behind: the back bends forward, the arms fly up.</summary>
        private static ModelStance Pushed(ModelStance s, float part)
        {
            Quaternion Bend(float degrees) { return Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * part * MathF.PI / 180); }
            for (int b = ModelBones.Spine; b <= ModelBones.HandR; b++)
            {
                float bend = b == ModelBones.Spine ? 18 : b == ModelBones.Head ? -18 : b == ModelBones.Neck ? 5 : b >= ModelBones.ArmL
                    && b != ModelBones.ClavR ? -28 : 32;
                s.Turns[b] = Bend(bend) * s.Turns[b];
            }
            s.Hips += new Vector3(0, 0, 0.12f * part);
            return s;
        }

        /// <summary>The empty hand on its way to the belt, before a gun is seen.</summary>
        private void Toward(ModelStance s, ModelRecipe r, int frame)
        {
            ModelStance belt = s.Copy();
            ModelHold.Belt().Take(Pose, belt);
            float part = Math.Min(1, Drawn(r, frame) * 3);
            for (int b = 0; b < s.Turns.Length; b++) s.Turns[b] = Quaternion.Slerp(s.Turns[b], belt.Turns[b], part);
        }

        private static ModelHold Hold(ModelRecipe r, int frame)
        {
            ModelHold low = ModelHold.Low(r.Weapon), high = ModelHold.High(r.Weapon);
            float part = r.Frames < 2 ? 1 : (frame + 1f) / r.Frames;
            switch (r.How)
            {
                case ModelRecipe.Way.Draw: case ModelRecipe.Way.PutAway: return ModelHold.Mix(ModelHold.Belt(), low, Math.Max(0, Drawn(r, frame) * 2 - 1));
                case ModelRecipe.Way.Aim: return ModelHold.Mix(low, high, part);
                case ModelRecipe.Way.Lower: return ModelHold.Mix(high, low, part);
                case ModelRecipe.Way.Shot: return high.Kicked(frame < r.Action ? 0 : Math.Max(0, 1 - (frame - r.Action) * 0.4f), r.Weapon);
                case ModelRecipe.Way.Burst: return high.Kicked(Fires(r, frame) ? 0.8f : 0.2f, r.Weapon);
                default: return low;
            }
        }

        /// <summary>How far a foot goes back over the ground while a walk plays once, in body heights: that far the critter must move.</summary>
        public float Stride(string code)
        {
            ModelRecipe r = ModelRecipe.Of(code);
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 40; i++)
            {
                ModelStance s = moves.At(r.Clip, r.From + (r.To - r.From) * i / 40);
                Swing(s, r.Swing);
                Pose.Set(s);
                Vector3 toe = Pose.Places[ModelBones.ToeL];
                if (toe.Y > Pose.Body.Joints[ModelBones.ToeL].Y + 0.02f) continue;
                low = Math.Min(low, toe.Z);
                high = Math.Max(high, toe.Z);
            }
            // The foot is on the ground a little more than half of a walk.
            return high <= low ? 0.9f : (high - low) / (code == "at" ? 0.4f : 0.6f);
        }
    }
}
