using System;
using System.Collections.Generic;
using System.Linq;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>What the user set for a 3D model. It is kept with the character, so the moves can be made again later.</summary>
    [Serializable]
    public sealed class ModelSetup
    {
        /// <summary>The model among the files of the character; empty when the character is not made from one.</summary>
        public string Model = "";
        public string Source = "";
        public int Turns;
        /// <summary>Whose moves it gets: 0 a man's, 1 a woman's, 2 plain ones.</summary>
        public int Moves;
        public bool Lying, Over, OwnBones = true;
        /// <summary>The user says that the model stands, though the editor thinks it does not.</summary>
        public bool Upright;
        /// <summary>Three numbers for each joint, once the user moved one; empty while they are found by the editor.</summary>
        public List<float> Joints = new List<float>();
        public int Height = 61, Brightness = 120, Contrast = 110, Colour = 100;
        public bool Shadow = true;
        public ModelForm Form = new ModelForm();
        public string Weapons = ModelWeapon.Letters;
        /// <summary>The moves made from this model. The user may replace each by a picture of his own.</summary>
        public List<string> Made = new List<string>();

        public ModelLook Look()
        {
            return new ModelLook { Height = Height, Brightness = Brightness / 100f * (1 + Form.Skin / 100f), Contrast = Contrast / 100f,
                Colour = Colour / 100f, Shadow = Shadow };
        }

        /// <summary>Changes when the body has to be attached again.</summary>
        public string BodyKey() { return Model + "|" + Turns + Lying + Over + OwnBones + Upright + "|" + string.Join(",", Joints); }
        /// <summary>How the names of these moves begin.</summary>
        public string Style { get { return Moves == 0 ? "m-" : Moves == 1 ? "f-" : ""; } }
        public string LookKey() { return Moves + "|" + Height + "|" + Brightness + "|" + Contrast + "|" + Colour + "|" + Shadow + "|" + Form.Skin; }

        public void Keep(ModelBody b)
        {
            Joints = b.Joints.SelectMany(p => new[] { p.X, p.Y, p.Z }).ToList();
        }

        /// <summary>The body with these settings, ready to move.</summary>
        public ModelBody Body(ModelFile file)
        {
            ModelBody b = Bare(file);
            b.Attach(OwnBones);
            return b;
        }

        /// <summary>The body as it goes into the game, with the build the user gave it.</summary>
        public ModelBody Shaped(ModelFile file) { return Form.Shape(Body(file)); }

        /// <summary>The same without attaching, which is the slow part.</summary>
        public ModelBody Bare(ModelFile file)
        {
            var b = new ModelBody(file, Turns, Lying, Over, Upright || Joints.Count > 0);
            if (Joints.Count == ModelBones.Places * 3 && Joints.All(f => Math.Abs(f) < 4))
                for (int i = 0; i < ModelBones.Places; i++) b.Joints[i] = new V3(Joints[i * 3], Joints[i * 3 + 1], Joints[i * 3 + 2]);
            return b;
        }

        /// <summary>Puts a new model on its feet, and turns it to the front when its skeleton says where that is.</summary>
        public void StandUp(ModelFile file)
        {
            Lying = Over = Upright = false;
            ModelBody b = new ModelBody(file, 0, false);
            if (!b.Stands)
            {
                ModelBody[] ways = { b, new ModelBody(file, 0, true), new ModelBody(file, 0, false, true), new ModelBody(file, 0, true, true) };
                int best = 0;
                if (b.OwnSkeleton) best = Enumerable.Range(0, 4).Where(i => ways[i].Stands).OrderByDescending(i => ways[i].Upright()).FirstOrDefault();
                else if (ways[1].Stands && ways[1].Slim()) best = ways[1].HeadDown() ? 3 : 1;
                Lying = (best & 1) != 0;
                Over = (best & 2) != 0;
                b = ways[best];
            }
            if (!b.OwnSkeleton || !b.Stands) return;
            // Seen from the front, its left arm is at +X.
            V3 across = b.Joints[ModelBones.ArmL] - b.Joints[ModelBones.ArmR];
            Turns = Math.Abs(across.X) >= Math.Abs(across.Z) ? across.X >= 0 ? 0 : 2 : across.Z > 0 ? 1 : 3;
        }

        /// <summary>The moves to make: all without a weapon, and the whole set of each weapon that is ticked.</summary>
        public List<string> Codes() { return ModelRecipe.All.Where(r => r.Weapon == ' ' || Weapons.IndexOf(r.Weapon) >= 0).Select(r => r.Code).ToList(); }
    }
}
