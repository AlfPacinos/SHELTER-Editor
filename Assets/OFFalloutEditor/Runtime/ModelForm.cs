using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>The build of a person, in parts of what the model brings: 100 leaves it as it is.</summary>
    [Serializable]
    public sealed class ModelForm
    {
        public int Head = 100, Shoulders = 100, Chest = 100, Waist = 100, Belly = 100, Arms = 100, Legs = 100, Width = 100;
        /// <summary>Lighter or darker, in hundredths.</summary>
        public int Skin;

        public string Key() { return string.Join(",", Head, Shoulders, Chest, Waist, Belly, Arms, Legs, Width); }
        public bool IsPlain { get { return Key() == new ModelForm().Key(); } }

        /// <summary>A fighter of the game: broad on top, thick arms, a small waist.</summary>
        public static ModelForm Strong(int skin) { return new ModelForm { Shoulders = 118, Chest = 118, Waist = 104, Arms = 132, Legs = 112,
            Width = 104, Skin = skin }; }
        public static ModelForm Heavy(int skin) { return new ModelForm { Shoulders = 104, Chest = 114, Waist = 128, Belly = 145, Arms = 116,
            Legs = 114, Width = 106, Skin = skin }; }
        public static ModelForm Thin(int skin) { return new ModelForm { Shoulders = 94, Chest = 88, Waist = 86, Belly = 84, Arms = 82, Legs = 86,
            Width = 97, Skin = skin }; }

        /// <summary>
        /// Gives an attached body this build. Every bone moves its points away from its line, or the arms with the shoulders, and a
        /// point follows its bones by their weights, so there are no edges. The body itself stays as it is; a new one comes back.
        /// </summary>
        public ModelBody Shape(ModelBody b)
        {
            ModelBody o = b.Copy();
            if (IsPlain) return o;
            Vector3[] j = b.Joints, shift = Shifts(j);
            float wide = Width / 100f;
            for (int i = 0; i < o.Points.Length; i++)
            {
                Vector3 p = b.Points[i], sum = Vector3.Zero;
                float all = 0;
                for (int k = 0; k < 4; k++)
                {
                    float w = b.Weights[i * 4 + k];
                    if (w <= 0) continue;
                    sum += One(b.Bones[i * 4 + k], p, j, shift) * w;
                    all += w;
                }
                if (all > 0) p = sum / all;
                o.Points[i] = new Vector3(p.X * wide, p.Y, p.Z * wide);
            }
            o.Joints = Places(j);
            o.NewNormals(b);
            return o;
        }

        /// <summary>Where the joints are once the body has this build.</summary>
        public Vector3[] Places(Vector3[] j)
        {
            Vector3[] shift = Shifts(j);
            float wide = Width / 100f;
            Vector3[] o = j.Select((p, i) => new Vector3((p.X + shift[i].X) * wide, p.Y, p.Z * wide)).ToArray();
            ModelBones.Complete(o, 1);
            return o;
        }

        /// <summary>The other way round: the joint of the bare body that comes to stand at this place.</summary>
        public Vector3 Bare(Vector3 shown, int joint, Vector3[] j)
        {
            Vector3 p = shown;
            p.X /= Width / 100f;
            p.Z /= Width / 100f;
            // An upper arm moves the whole arm along, so its own place tells how far it was pushed out.
            if (joint == ModelBones.ArmL || joint == ModelBones.ArmR) p.X = j[ModelBones.Chest].X + (p.X - j[ModelBones.Chest].X) / (Shoulders / 100f);
            else p.X -= Shifts(j)[joint].X;
            return p;
        }

        private Vector3[] Shifts(Vector3[] j)
        {
            var shift = new Vector3[ModelBones.Places];
            foreach (int first in new[] { ModelBones.ArmL, ModelBones.ArmR })
            {
                var aside = new Vector3((j[first].X - j[ModelBones.Chest].X) * (Shoulders / 100f - 1), 0, 0);
                for (int i = 0; i < 3; i++) shift[first + i] = aside;
                shift[first == ModelBones.ArmL ? ModelBones.TipL : ModelBones.TipR] = aside;
            }
            return shift;
        }

        private Vector3 One(int bone, Vector3 p, Vector3[] j, Vector3[] shift)
        {
            switch (bone)
            {
                case ModelBones.Head:
                    return j[ModelBones.Head] + (p - j[ModelBones.Head]) * (Head / 100f);
                case ModelBones.ArmL: case ModelBones.ForeL: case ModelBones.ArmR: case ModelBones.ForeR:
                    return Thick(p, j[bone], j[ModelBones.End[bone]], Arms / 100f) + shift[bone];
                case ModelBones.HandL: case ModelBones.HandR:
                    return j[bone] + (p - j[bone]) * (1 + (Arms / 100f - 1) * 0.35f) + shift[bone];
                case ModelBones.ThighL: case ModelBones.ShinL: case ModelBones.ThighR: case ModelBones.ShinR:
                    return Thick(p, j[bone], j[ModelBones.End[bone]], Legs / 100f);
                case ModelBones.FootL: case ModelBones.ToeL: case ModelBones.FootR: case ModelBones.ToeR: case ModelBones.Neck:
                    return p;
                default:
                    return Trunk(p, j);
            }
        }

        private static Vector3 Thick(Vector3 p, Vector3 from, Vector3 to, float much)
        {
            Vector3 way = ModelBones.Way(from, to), on = from + way * Vector3.Dot(p - from, way);
            return on + (p - on) * much;
        }

        /// <summary>Chest, belly and waist grow by height, so one goes softly over into the next. The belly grows only to the front.</summary>
        private Vector3 Trunk(Vector3 p, Vector3[] j)
        {
            float hips = j[ModelBones.Hips].Y, neck = Math.Max(hips + 0.05f, j[ModelBones.Neck].Y), t = (p.Y - hips) / (neck - hips);
            float Bell(float middle, float reach) { float d = (t - middle) / reach; return MathF.Exp(-d * d); }
            float chest = Bell(0.74f, 0.26f) * (Chest / 100f - 1), waist = Bell(0.22f, 0.3f) * (Waist / 100f - 1);
            float back = j[ModelBones.Spine].Z, z = p.Z - back;
            float broad = Bell(0.95f, 0.22f) * (Shoulders / 100f - 1);
            float x = p.X * (1 + chest * 0.7f + waist + broad);
            z *= 1 + chest + waist * 0.8f + (z > 0 ? Bell(0.2f, 0.27f) * (Belly / 100f - 1) : 0);
            return new Vector3(x, p.Y, back + z);
        }
    }
}
