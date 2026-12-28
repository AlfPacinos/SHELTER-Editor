using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>A model on its way to a head that can speak: finds the face, its dots, and gives it moves. All of it in the background.</summary>
    public sealed class HeadBuild
    {
        private static HeadTemplate face;
        public string Key = "";
        public HeadPlace Place;
        /// <summary>How far the free face is from the model: over 0.09 the face was probably not found.</summary>
        public float Off;
        /// <summary>The model as it is, for the dots, and the head that moves.</summary>
        public HeadMesh Still, Head;
        public V3[] Dots;
        public bool OwnShapes, HasShapes;

        /// <summary>The free face the editor brings along. The first call has to come from Unity's own thread.</summary>
        public static HeadTemplate Face { get { return face ?? (face = HeadTemplate.Read(Resources.Load<TextAsset>("FreeFace").bytes)); } }

        public static Task<HeadBuild> Start(HeadProject p, ModelFile file)
        {
            HeadTemplate t = Face;
            string key = p.FaceKey();
            HeadPlace? at = p.At;
            V3[] dots = p.ByHand;
            bool own = p.OwnShapes;
            V3 shirt = p.ShirtColour;
            V3? shoulders = p.Shoulders ? shirt : (V3?)null;
            return Task.Run(() => file == null ? Example(t, shirt, key) : Make(t, file, at, dots, own, shoulders, key));
        }

        public static HeadBuild Example(HeadTemplate t, V3 shirt, string key)
        {
            HeadMesh m = HeadRig.Example(t, shirt);
            m.Ready();
            return new HeadBuild { Key = key, Place = new HeadPlace { Size = 1, Turn = System.Numerics.Quaternion.Identity }, Still = m, Head = m,
                Dots = t.Dots.Select(d => t.Mesh.Points[d]).ToArray() };
        }

        public static HeadBuild Make(HeadTemplate t, ModelFile file, HeadPlace? at, V3[] dots, bool own, V3? shoulders, string key)
        {
            var b = new HeadBuild { Key = key };
            if (at.HasValue) b.Place = at.Value;
            else
            {
                var guess = new HeadGuess(t, file.Points, file.Triangles);
                Hint(file, guess);
                b.Place = guess.Find();
                b.Off = guess.Off;
            }
            b.Still = HeadRig.Still(file, b.Place);
            b.Head = HeadRig.Make(t, file, b.Place, EyeOpening.With(dots, EyeOpening.Dots(file, b.Place)), own, out HeadRig rig, shoulders);
            b.Dots = rig.Dots;
            b.OwnShapes = rig.OwnShapes;
            b.HasShapes = new FaceNames(file.Morphs.Select(s => s.Name).ToArray()).Has("jawOpen");
            b.Head.Ready();
            return b;
        }

        /// <summary>The bone of an eye, by its name: "LeftEye", "Bip01 REye", "eye.L".</summary>
        private static int Eye(ModelFile file, string side)
        {
            var name = new System.Text.RegularExpressions.Regex("(^|[ _:.-])" + side + "[ _.-]?eye(ball)?$|(^|[ _:.-])eye(ball)?[ _.-]?" + side + "$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return System.Array.FindIndex(file.NodeNames ?? new string[0], n => name.IsMatch(n ?? ""));
        }

        /// <summary>A skeleton says where the head is and where the front.</summary>
        private static void Hint(ModelFile file, HeadGuess guess)
        {
            HintBody(file, guess);
            HintEyes(file, guess);
        }

        private static void HintEyes(ModelFile file, HeadGuess guess)
        {
            int left = Eye(file, "l(eft)?"), right = Eye(file, "r(ight)?");
            if (left >= 0 && right >= 0) guess.HintEyes(file.NodePlaces[left], file.NodePlaces[right]);
            if (!guess.LeftEye.HasValue && EyeBalls.Find(file.Points, file.Triangles, out EyeBalls.Ball one,
                out EyeBalls.Ball other)) guess.HintEyes(one.At, other.At);
        }

        private static void HintBody(ModelFile file, HeadGuess guess)
        {
            if (file.PointNodes == null) return;
            var j = new V3[ModelBones.Places];
            if (ModelBones.Find(file, v => v, j) == null) return;
            guess.Joint = j[ModelBones.Head];
            V3 across = j[ModelBones.ArmL] - j[ModelBones.ArmR];
            guess.Front = System.Math.Abs(across.X) >= System.Math.Abs(across.Z) ? across.X >= 0 ? 0 : 2 : across.Z > 0 ? 1 : 3;
        }

        /// <summary>The whole model in a box from -1 to 1, for showing the editor the face by hand.</summary>
        public static HeadPlace Whole(ModelFile file, int turns, int tips)
        {
            V3 low = new V3(float.MaxValue), high = -low;
            foreach (int i in file.Triangles) { low = V3.Min(low, file.Points[i]); high = V3.Max(high, file.Points[i]); }
            V3 box = high - low;
            float quarter = Mathf.PI / 2;
            return new HeadPlace
            {
                Eyes = (low + high) / 2, Size = System.Math.Max(1e-6f, System.Math.Max(box.X, System.Math.Max(box.Y, box.Z)) / 2),
                Turn = System.Numerics.Quaternion.CreateFromAxisAngle(V3.UnitX,
                    tips * quarter) * System.Numerics.Quaternion.CreateFromAxisAngle(V3.UnitY, turns * quarter)
            };
        }

        /// <summary>The place of the face from three clicks: the middles of its left and right eye, and its chin.</summary>
        public static HeadPlace FromClicks(HeadPlace whole, V3 left, V3 right, V3 chin)
        {
            V3[] d = Enumerable.Repeat(new V3(float.NaN), HeadDots.Count).ToArray();
            d[HeadDots.EyeIn] = d[HeadDots.EyeOut] = left;
            d[HeadDots.Twin(HeadDots.EyeIn)] = d[HeadDots.Twin(HeadDots.EyeOut)] = right;
            d[HeadDots.Chin] = chin;
            return whole.By(d, Face);
        }

        /// <summary>Takes dots set by hand, and lets the place of the face follow the eyes and the chin.</summary>
        public void SetDots(HeadProject p, params (int Dot, V3 To)[] set)
        {
            V3[] d = p.ByHand ?? Enumerable.Repeat(new V3(float.NaN), HeadDots.Count).ToArray();
            foreach (var (dot, to) in set) d[dot] = to;
            // Four corners of the eyes belong together: with one of them set, the others stay where they are shown.
            int[] eyes = { HeadDots.EyeIn, HeadDots.EyeOut, HeadDots.Twin(HeadDots.EyeIn), HeadDots.Twin(HeadDots.EyeOut) };
            if (set.Any(s => eyes.Contains(s.Dot) || s.Dot == HeadDots.Chin))
            {
                foreach (int e in eyes) if (float.IsNaN(d[e].X)) d[e] = Dots[e];
                if (float.IsNaN(d[HeadDots.Chin].X)) d[HeadDots.Chin] = Dots[HeadDots.Chin];
            }
            int[] lips = { HeadDots.MouthEnd, HeadDots.Twin(HeadDots.MouthEnd), HeadDots.LipTop, HeadDots.Mouth, HeadDots.LipLow };
            if (set.Any(s => lips.Contains(s.Dot))) foreach (int l in lips) if (float.IsNaN(d[l].X)) d[l] = Dots[l];
            HeadPlace now = Place.By(d, Face);
            for (int i = 0; i < d.Length; i++) if (!float.IsNaN(d[i].X)) d[i] = now.In(Place.Out(d[i]));
            p.At = now;
            p.ByHand = d;
        }
    }
}
