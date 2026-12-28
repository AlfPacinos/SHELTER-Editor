using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What a talking head does, picture by picture, in the 15 files the game looks for. Measured on the heads of the game:
    /// three moods, each with a blink, two fidgets and nine mouths, and the changes from one mood to the next.</summary>
    public static class HeadActs
    {
        /// <summary>The ends of the file names, in the order of the moods: neutral, good, bad.</summary>
        public static readonly string[] Files =
            { "nf1", "nf2", "nf3", "np", "gf1", "gf2", "gf3", "gp", "bf1", "bf2", "bf3", "bp", "ng", "gn", "nb", "bn" };
        public static readonly string[] MouthNames = { "Closed", "a, i, e", "t, d, s, n, r", "ee", "f, v", "th, l", "m, b, p", "oh, oo", "uh, w" };
        public const string Moods = "ngb";
        /// <summary>Pictures a second, as the game shows them.</summary>
        public const int Fps = 10;

        private static readonly string[] Faces =
        {
            "",
            "mouthSmile:0.75 mouthDimple:0.3 cheekSquint:0.5 browInnerUp:0.25 browOuterUp:0.35 eyeSquint:0.15 aside:2 down:-1.5",
            "mouthFrown:0.8 browDown:1 noseSneer:0.55 eyeSquint:0.4 mouthPress:0.35 aside:-4 down:3",
        };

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
        public static HeadPose[] Poses(string file, HeadMesh head, float mood = 1, float mouth = 1, float turn = 1)
        {
            int m = Moods.IndexOf(file[0]);
            string what = file.Substring(1);
            if (what == "p") return Enumerable.Range(0, 9).Select(i => Speaking(head, m, i, mood, mouth, turn)).ToArray();
            if (what == "f1") return new[] { Face(head, m, mood, turn), Blink(Face(head, m, mood, turn), 1) };
            if (what == "f2") return Glance(head, m, mood, turn);
            if (what == "f3") return Nod(head, m, mood, turn);
            return Change(head, m, Moods.IndexOf(file[1]), mood, turn);
        }

        private static HeadPose Face(HeadMesh head, int mood, float much, float turn)
        {
            var p = new HeadPose();
            Add(p, head, Faces[mood], much, turn);
            return p;
        }

        private static HeadPose Speaking(HeadMesh head, int mood, int mouth, float much, float wide, float turn)
        {
            HeadPose p = Face(head, mood, much, turn);
            // A smile or a scowl gives way to the word that is said.
            if (mouth > 0) foreach (string k in p.Shapes.Keys.Where(k => k.StartsWith("mouth")).ToArray()) p.Shapes[k] *= 0.5f;
            string[] ways = Mouths[mouth].Split('|');
            bool own = ways.Length > 1 && Parts(ways[1]).All(k => head.Shapes.ContainsKey(k.Key));
            Add(p, head, own ? ways[1] : ways[0], wide, turn);
            return p;
        }

        /// <summary>The eyes lead, the head follows a little, and there is a blink while it looks away.</summary>
        private static HeadPose[] Glance(HeadMesh head, int mood, float much, float turn)
        {
            float[] eyes = { 0, 0.45f, 0.85f, 1, 1, 0.8f, 0.45f, 0.15f }, neck = { 0, 0.25f, 0.6f, 0.9f, 1, 0.85f, 0.5f, 0.2f };
            return Enumerable.Range(0, 8).Select(i =>
            {
                HeadPose p = Face(head, mood, much, turn);
                Look(p, head, 16 * eyes[i] * Math.Min(1, turn), 0);
                p.Aside += 7 * neck[i] * turn;
                return i == 4 ? Blink(p, 1) : i == 5 ? Blink(p, 0.4f) : p;
            }).ToArray();
        }

        private static HeadPose[] Nod(HeadMesh head, int mood, float much, float turn)
        {
            float[] way = { 0, 0.3f, 0.75f, 1, 0.8f, 0.45f, 0.2f, 0.05f };
            return Enumerable.Range(0, 8).Select(i =>
            {
                HeadPose p = Face(head, mood, much, turn);
                Add(p, head, "browInnerUp:0.5 browOuterUp:0.6", way[i] * much, 0);
                p.Down += 5 * way[i] * turn;
                p.Tilt += 1.5f * way[i] * turn;
                // The eyes stay on the player.
                Look(p, head, 0, -4 * way[i] * Math.Min(1, turn));
                return i == 3 ? Blink(p, 1) : p;
            }).ToArray();
        }

        /// <summary>The first picture is the face it leaves, the last the one it reaches.</summary>
        private static HeadPose[] Change(HeadMesh head, int from, int to, float much, float turn)
        {
            HeadPose a = Face(head, from, much, turn), b = Face(head, to, much, turn);
            return Enumerable.Range(0, 9).Select(i =>
            {
                float t = i / 8f;
                t = t * t * (3 - 2 * t);
                var p = new HeadPose { Aside = a.Aside + (b.Aside - a.Aside) * t, Down = a.Down + (b.Down - a.Down) * t,
                    Tilt = a.Tilt + (b.Tilt - a.Tilt) * t };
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
