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
        /// <summary>Three numbers for each joint, once the user moved one; empty while they are found by the editor.</summary>
        public List<float> Joints = new List<float>();
        public int Height = 61, Brightness = 120, Contrast = 110, Colour = 100;
        public bool Shadow = true;
        public string Weapons = ModelWeapon.Letters;
        /// <summary>The moves made from this model. The user may replace each by a picture of his own.</summary>
        public List<string> Made = new List<string>();

        public ModelLook Look()
        {
            return new ModelLook { Height = Height, Brightness = Brightness / 100f, Contrast = Contrast / 100f, Colour = Colour / 100f, Shadow = Shadow };
        }

        /// <summary>Changes when the body has to be attached again.</summary>
        public string BodyKey() { return Model + "|" + Turns + Lying + Over + OwnBones + "|" + string.Join(",", Joints); }
        /// <summary>How the names of these moves begin.</summary>
        public string Style { get { return Moves == 0 ? "m-" : Moves == 1 ? "f-" : ""; } }
        public string LookKey() { return Moves + "|" + Height + "|" + Brightness + "|" + Contrast + "|" + Colour + "|" + Shadow; }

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

        /// <summary>The same without attaching, which is the slow part.</summary>
        public ModelBody Bare(ModelFile file)
        {
            var b = new ModelBody(file, Turns, Lying, Over);
            if (Joints.Count == ModelBones.Places * 3 && Joints.All(f => Math.Abs(f) < 4))
                for (int i = 0; i < ModelBones.Places; i++) b.Joints[i] = new V3(Joints[i * 3], Joints[i * 3 + 1], Joints[i * 3 + 2]);
            return b;
        }

        /// <summary>The moves to make: all without a weapon, and the whole set of each weapon that is ticked.</summary>
        public List<string> Codes() { return ModelRecipe.All.Where(r => r.Weapon == ' ' || Weapons.IndexOf(r.Weapon) >= 0).Select(r => r.Code).ToList(); }
    }
}
