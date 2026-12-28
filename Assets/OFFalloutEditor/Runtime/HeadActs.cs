using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What a talking head does, picture by picture, in the 15 files the game looks for. Measured on the heads of the game:
    /// three moods, each with a blink, two fidgets and nine mouths, and the changes from one mood to the next.</summary>
    public static partial class HeadActs
    {
        /// <summary>The ends of the file names, in the order of the moods: neutral, good, bad.</summary>
        public static readonly string[] Files =
            { "nf1", "nf2", "nf3", "np", "gf1", "gf2", "gf3", "gp", "bf1", "bf2", "bf3", "bp", "ng", "gn", "nb", "bn" };
        public static readonly string[] MouthNames = { "Closed", "a, i, e", "t, d, s, n, r", "ee", "f, v", "th, l", "m, b, p", "oh, oo", "uh, w" };
        public const string Moods = "ngb";
        /// <summary>Pictures a second, as the game shows them.</summary>
        public const int Fps = 10;

        // Shapes with both a left and a right half are written once. After | stands what a model with sounds of its own uses instead.
        private static readonly string[] Mouths =
        {
            "",
            "jawOpen:0.45 mouthLowerDown:0.35 mouthUpperUp:0.2|viseme_aa:0.95",
            "jawOpen:0.16 mouthLowerDown:0.4 mouthUpperUp:0.25 mouthStretch:0.25|viseme_DD:0.6 viseme_SS:0.35",
            "jawOpen:0.2 mouthStretch:0.7 mouthSmile:0.25 mouthLowerDown:0.35 mouthUpperUp:0.2|viseme_I:0.9",
            "jawOpen:0.08 mouthUpperUp:0.45 mouthRollLower:0.8 mouthShrugLower:0.45|viseme_FF:1",
            "jawOpen:0.32 mouthLowerDown:0.3 mouthUpperUp:0.25 tongueOut:0.25|viseme_TH:1",
            "mouthPress:0.6 mouthRollUpper:0.3 mouthRollLower:0.3 mouthShrugLower:0.2|viseme_PP:1",
            "jawOpen:0.34 mouthFunnel:0.7 mouthPucker:0.35|viseme_O:1",
            "jawOpen:0.2 mouthFunnel:0.35 mouthPucker:0.65|viseme_U:0.9",
        };

        /// <summary>How strong moods and mouths are, in parts of the usual.</summary>
        public static HeadPose[] Poses(string file, HeadMesh head, float mood = 1, float mouth = 1, float turn = 1, HeadManner who = null)
        {
            who = who ?? HeadManner.All[0];
            int m = Moods.IndexOf(file[0]);
            string what = file.Substring(1);
            if (what == "p") return Enumerable.Range(0, 9).Select(i => Speaking(head, who, m, i, mood, mouth, turn)).ToArray();
            if (what == "f1") return new[] { Face(head, who, m, mood, turn), Blink(Face(head, who, m, mood, turn), 1) };
            if (what == "f2") return Wait(head, who, who.Wait(m, 0), m, mood, turn);
            if (what == "f3") return Wait(head, who, who.Wait(m, 1), m, mood, turn);
            return Change(head, who, m, Moods.IndexOf(file[1]), mood, turn);
        }

        private static HeadPose Face(HeadMesh head, HeadManner who, int mood, float much, float turn)
        {
            var p = new HeadPose();
            Add(p, head, who.Face(mood), much, turn);
            foreach (string k in p.Shapes.Keys.ToArray()) p.Shapes[k] = Math.Max(0, p.Shapes[k]);
            return p;
        }

        private static HeadPose Speaking(HeadMesh head, HeadManner who, int mood, int mouth, float much, float wide, float turn)
        {
            HeadPose p = Face(head, who, mood, much, turn);
            // A smile or a scowl gives way to the word that is said.
            if (mouth > 0) foreach (string k in p.Shapes.Keys.Where(k => k.StartsWith("mouth")).ToArray()) p.Shapes[k] *= 0.5f;
            string[] ways = Mouths[mouth].Split('|');
            bool own = ways.Length > 1 && Parts(ways[1]).All(k => head.Shapes.ContainsKey(k.Key));
            Add(p, head, own ? ways[1] : ways[0], wide, turn);
            // Loud sounds take the brows and the head along.
            float loud = mouth == 1 || mouth == 7 ? 1 : mouth == 3 || mouth == 5 ? 0.5f : 0;
            Add(p, head, "browInnerUp:0.25 browOuterUp:0.2", loud * who.Talk / 100f * much, 0);
            p.Down += 1.4f * loud * who.Talk / 100f * turn;
            return p;
        }

        /// <summary>The first picture is the face it leaves, the last the one it reaches.</summary>
        private static HeadPose[] Change(HeadMesh head, HeadManner who, int from, int to, float much, float turn)
        {
            HeadPose a = Face(head, who, from, much, turn), b = Face(head, who, to, much, turn);
            return Enumerable.Range(0, 9).Select(i =>
            {
                float t = i / 8f;
                t = t * t * (3 - 2 * t);
                var p = new HeadPose { Aside = a.Aside + (b.Aside - a.Aside) * t, Down = a.Down + (b.Down - a.Down) * t,
                    Tilt = a.Tilt + (b.Tilt - a.Tilt) * t, EyesAside = a.EyesAside + (b.EyesAside - a.EyesAside) * t,
                    EyesDown = a.EyesDown + (b.EyesDown - a.EyesDown) * t };
                foreach (string k in a.Shapes.Keys.Union(b.Shapes.Keys))
                {
                    a.Shapes.TryGetValue(k, out float x);
                    b.Shapes.TryGetValue(k, out float y);
                    p.Shapes[k] = x + (y - x) * t;
                }
                return i == 4 ? Blink(p, 1) : p;
            }).ToArray();
        }

        private static HeadPose Blink(HeadPose p, float much)
        {
            foreach (string k in new[] { "eyeBlinkLeft", "eyeBlinkRight" }) p.Shapes[k] = much;
            // Pressed and closed at once would push the lids through each other.
            foreach (string k in new[] { "eyeSquintLeft", "eyeSquintRight", "eyeWideLeft", "eyeWideRight" })
                if (p.Shapes.ContainsKey(k)) p.Shapes[k] *= 1 - much;
            return p;
        }

        /// <summary>Balls turn. A model whose eyes are only shapes has shapes for looking, too.</summary>
        private static void Look(HeadPose p, HeadMesh head, float aside, float down)
        {
            if (head.HasEyes) { p.EyesAside += aside; p.EyesDown += down; return; }
            float a = Math.Abs(aside) / 30, d = Math.Abs(down) / 25;
            Add(p, head, aside > 0 ? "eyeLookOutLeft:1 eyeLookInRight:1" : "eyeLookInLeft:1 eyeLookOutRight:1", a, 0);
            Add(p, head, down > 0 ? "eyeLookDownLeft:1 eyeLookDownRight:1" : "eyeLookUpLeft:1 eyeLookUpRight:1", d, 0);
        }

        private static IEnumerable<KeyValuePair<string, float>> Parts(string pose)
        {
            foreach (string s in pose.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] k = s.Split(':');
                yield return new KeyValuePair<string, float>(k[0], float.Parse(k[1], System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        private static void Add(HeadPose p, HeadMesh head, string pose, float much, float turn)
        {
            foreach (KeyValuePair<string, float> k in Parts(pose))
            {
                if (k.Key == "aside") { p.Aside += k.Value * turn; continue; }
                if (k.Key == "down") { p.Down += k.Value * turn; continue; }
                if (k.Key == "tilt") { p.Tilt += k.Value * turn; continue; }
                if (k.Key == "eyesaside") { Look(p, head, k.Value * Math.Min(1, turn), 0); continue; }
                if (k.Key == "eyesdown") { Look(p, head, 0, k.Value * Math.Min(1, turn)); continue; }
                foreach (string name in head.Shapes.ContainsKey(k.Key) ? new[] { k.Key } : new[] { k.Key + "Left", k.Key + "Right" })
                {
                    if (!head.Shapes.ContainsKey(name)) continue;
                    p.Shapes.TryGetValue(name, out float now);
                    p.Shapes[name] = Math.Min(1.2f, now + k.Value * much);
                }
            }
        }
    }
}
