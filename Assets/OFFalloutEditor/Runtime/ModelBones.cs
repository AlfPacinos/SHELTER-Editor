using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// The one skeleton every person gets, whatever the model brings: 21 bones, each turning round the joint it is named after.
    /// Left is the left of the model, which looks along +Z, so left is +X.
    /// </summary>
    public static class ModelBones
    {
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, ClavL = 5, ArmL = 6, ForeL = 7, HandL = 8, ClavR = 9, ArmR = 10,
            ForeR = 11, HandR = 12,
            ThighL = 13, ShinL = 14, FootL = 15, ToeL = 16, ThighR = 17, ShinR = 18, FootR = 19, ToeR = 20, Count = 21;
        /// <summary>After the bones: where the last ones end.</summary>
        public const int HeadTop = 21, TipL = 22, TipR = 23, ToeEndL = 24, ToeEndR = 25, Places = 26;

        public static readonly int[] Parent = { -1, Hips, Spine, Chest, Neck, Chest, ClavL, ArmL, ForeL, Chest, ClavR, ArmR, ForeR, Hips, ThighL,
            ShinL, FootL, Hips, ThighR, ShinR, FootR };
        /// <summary>The place each bone points to.</summary>
        public static readonly int[] End = { Spine, Chest, Neck, Head, HeadTop, ArmL, ForeL, HandL, TipL, ArmR, ForeR, HandR, TipR, ShinL, FootL,
            ToeL, ToeEndL, ShinR, FootR, ToeR, ToeEndR };

        /// <summary>The joints a person sets by hand, with their names. The others follow from them.</summary>
        public static readonly int[] Dots = { Hips, Chest, Neck, Head, ArmL, ForeL, HandL, ThighL, ShinL, FootL, ToeL, ArmR, ForeR, HandR, ThighR,
            ShinR, FootR, ToeR };

        public static string Name(int joint)
        {
            switch (joint)
            {
                case Hips: return "Hips";
                case Chest: return "Chest";
                case Neck: return "Neck";
                case Head: return "Head";
                case ArmL: case ArmR: return "Shoulder";
                case ForeL: case ForeR: return "Elbow";
                case HandL: case HandR: return "Wrist";
                case ThighL: case ThighR: return "Hip";
                case ShinL: case ShinR: return "Knee";
                case FootL: case FootR: return "Ankle";
                default: return "Toes";
            }
        }

        /// <summary>The same joint of the other side; the joint itself in the middle of the body.</summary>
        public static int Twin(int joint)
        {
            if (joint >= ClavL && joint <= HandL || joint >= ThighL && joint <= ToeL) return joint + 4;
            if (joint >= ClavR && joint <= HandR || joint >= ThighR && joint <= ToeR) return joint - 4;
            if (joint >= TipL && joint < Places) return (joint - TipL ^ 1) + TipL;
            return joint;
        }

        /// <summary>Fills in the joints nobody sets: spine, collar bones, and the ends. Lengths are parts of the body height, which is 1.</summary>
        public static void Complete(Vector3[] at, float headTop)
        {
            at[Spine] = Vector3.Lerp(at[Hips], at[Chest], 0.4f);
            at[HeadTop] = new Vector3(at[Head].X, Math.Max(headTop, at[Head].Y + 0.05f), at[Head].Z);
            foreach (int side in new[] { 0, 1 })
            {
                int o = side * 4;
                at[ClavL + o] = Vector3.Lerp(Vector3.Lerp(at[Chest], at[Neck], 0.8f), at[ArmL + o], 0.15f);
                at[TipL + side] = at[HandL + o] + Way(at[ForeL + o], at[HandL + o]) * 0.1f;
                at[ToeEndL + side] = at[ToeL + o] + new Vector3(0, 0, 0.04f);
            }
        }

        public static Vector3 Way(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return d.LengthSquared() < 1e-12f ? Vector3.UnitY : Vector3.Normalize(d);
        }

        // Words of the usual programs (Mixamo, Unreal, Unity, VRM, Blender, 3ds Max, Character Creator) for the bones of one side.
        private static readonly (string word, int bone)[] Side =
        {
            ("clavicle", ClavL), ("collar", ClavL), ("forearm", ForeL), ("lowerarm", ForeL), ("lowarm", ForeL), ("elbow", ForeL), ("upperarm", ArmL), ("uparm", ArmL),
            ("wrist", HandL), ("hand", HandL), ("upleg", ThighL), ("upperleg", ThighL), ("thigh", ThighL), ("lowerleg", ShinL), ("lowleg", ShinL), ("calf", ShinL),
            ("shin", ShinL), ("knee", ShinL), ("toe", ToeL), ("ball", ToeL), ("ankle", FootL), ("foot", FootL), ("shoulder", ClavL), ("arm", ArmL), ("leg", ShinL), ("hip", ThighL)
        };

        // Bones that carry a word above without being that bone.
        private static readonly string[] Not = { "twist", "roll", "ik", "pole", "ctrl", "target", "end", "nub", "leaf", "helper", "finger", "thumb", "index", "middle", "ring", "pinky", "metacarpal", "attach", "weapon", "slide", "share", "forehead" };

        /// <summary>The bone a name means, or -1. Side is 0 for left, 1 for right, -1 for none.</summary>
        public static int Meaning(string name)
        {
            string s = (name ?? "").ToLowerInvariant();
            int colon = s.LastIndexOf(':');
            if (colon >= 0) s = s.Substring(colon + 1);
            string[] words = s.Split(new[] { '_', '.', ' ', '-', '|' }, StringSplitOptions.RemoveEmptyEntries);
            string joined = string.Concat(words);
            if (Not.Any(n => words.Contains(n) || n.Length > 3 && joined.Contains(n))) return -1;
            int side = words.Contains("l") || joined.Contains("left") ? 0 : words.Contains("r") || joined.Contains("right") ? 1 : -1;
            if (side >= 0)
                foreach ((string word, int bone) in Side)
                    if (joined.Contains(word)) return bone + side * 4;
            if (joined.Contains("headtop")) return -1;
            if (side < 0 && joined.Contains("pelvis") || joined.Contains("hips") || joined == "hip") return Hips;
            if (joined.Contains("head")) return Head;
            if (joined.Contains("neck")) return Neck;
            return joined.Contains("spine") || joined.Contains("chest") || joined.Contains("torso") || joined.Contains("waist") ? Spine : -1;
        }

        /// <summary>
        /// Finds the bones in the names of a model's own skeleton. Gives the joints and, for each node, the bone that carries it;
        /// null when a limb is missing, because then the names mean something else.
        /// </summary>
        public static int[] Find(ModelFile m, Func<Vector3, Vector3> toBody, Vector3[] at)
        {
            int n = m.NodeNames.Length;
            var node = Enumerable.Repeat(-1, Count).ToArray();
            var spines = new List<int>();
            foreach (int i in Enumerable.Range(0, n).OrderBy(i => Depth(m, i)))
            {
                if (!Useful(m, i)) continue;
                int bone = Meaning(m.NodeNames[i]);
                if (bone == Spine) spines.Add(i);
                else if (bone >= 0 && node[bone] < 0) node[bone] = i;
            }
            spines = Fill(m, node, spines);
            int[] needed = { ArmL, ForeL, HandL, ArmR, ForeR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR, Head };
            if (needed.Any(b => node[b] < 0)) return null;
            // Of a long spine, the last one carries the arms.
            spines = spines.Where(i => Under(m, node[Head], i) || Under(m, node[ArmL], i)).ToList();
            if (spines.Any(i => Under(m, node[ArmL], i))) spines = spines.Where(i => Under(m, node[ArmL], i)).ToList();
            if (spines.Count == 0) return null;
            node[Chest] = spines.Last();
            if (spines.Count > 1) node[Spine] = spines[0];
            for (int b = 0; b < Count; b++) if (node[b] >= 0) at[b] = toBody(m.NodePlaces[node[b]]);
            Vector3 hips = (at[ThighL] + at[ThighR]) / 2;
            if (node[Hips] < 0 || Vector3.Distance(at[Hips], hips) > 0.12f) at[Hips] = hips + new Vector3(0, 0.02f, 0);
            if (node[Neck] < 0) at[Neck] = Vector3.Lerp((at[ArmL] + at[ArmR]) / 2, at[Head], 0.4f);
            foreach (int o in new[] { 0, 4 }) if (node[ToeL + o] < 0) at[ToeL + o] = new Vector3(at[FootL + o].X, 0.012f, at[FootL + o].Z + 0.075f);
            // A chest bone low in the back would bend the body at the belt.
            at[Chest] = Vector3.Lerp(at[Hips], at[Neck], Math.Max(0.45f, Math.Min(0.75f, Along(at[Hips], at[Neck], at[Chest]))));
            return Enumerable.Range(0, n).Select(i => Carrier(m, node, i)).ToArray();
        }

        /// <summary>Skeletons that call the upper arm a shoulder, and those whose spine goes on up to the head.</summary>
        private static List<int> Fill(ModelFile m, int[] node, List<int> spines)
        {
            foreach (int o in new[] { 0, 4 })
                if (node[ArmL + o] < 0 && node[ClavL + o] >= 0 && node[ForeL + o] >= 0)
                {
                    node[ArmL + o] = node[ClavL + o];
                    node[ClavL + o] = -1;
                }
            if (node[ArmL] < 0) return spines;
            List<int> low = spines.Where(i => Under(m, node[ArmL], i)).ToList(), high = spines.Where(i => low.Count > 0 && i != low.Last()
                && Under(m, i, low.Last())).ToList();
            if (node[Head] < 0 && high.Count > 0)
            {
                node[Head] = high.Last();
                if (node[Neck] < 0 && high.Count > 1) node[Neck] = high[0];
            }
            if (node[Hips] >= 0 || low.Count < 3) return spines;
            node[Hips] = low[0];
            return spines.Where(i => i != low[0]).ToList();
        }

        private static float Along(Vector3 a, Vector3 b, Vector3 p) { return Vector3.Dot(p - a, b - a) / Math.Max(1e-9f, (b - a).LengthSquared()); }

        private static bool Useful(ModelFile m, int i) { return m.Bones.Any(b => Under(m, b, i)); }

        private static bool Under(ModelFile m, int i, int top)
        {
            for (int k = 0; i >= 0 && k < 1000; i = m.NodeParents[i], k++) if (i == top) return true;
            return false;
        }

        private static int Depth(ModelFile m, int i)
        {
            int d = 0;
            for (; i >= 0 && d < 1000; i = m.NodeParents[i]) d++;
            return d;
        }

        private static int Carrier(ModelFile m, int[] node, int i)
        {
            for (int k = 0; i >= 0 && k < 1000; i = m.NodeParents[i], k++)
            {
                int bone = Array.IndexOf(node, i);
                if (bone >= 0) return bone;
            }
            return Hips;
        }
    }
}
