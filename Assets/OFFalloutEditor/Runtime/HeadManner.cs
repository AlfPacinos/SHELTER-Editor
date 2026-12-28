using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The personality of a talking head: how it holds itself, its three moods and what it does while it waits. Every head of the game
    /// has its own: Marcus lifts his chin, Myron stares, the Elder hardly moves. All of it is numbers the user can change.
    /// </summary>
    [Serializable]
    public sealed class HeadManner
    {
        public enum Gesture { Glance, Nod, Stare, Chin, Smirk, Dart, Sigh, Tilt, Snarl, Shake }
        public enum Part { Brows, Worry, Eyes, Sleepy, Smile, Crooked, Lips, Nose, Chin, Turn, Tilt }

        public const int Parts = 11, Waiting = 6;
        public static readonly string[] GestureNames = { "Look aside", "Nod", "Stare", "Lift the chin", "Smirk", "Look around", "Sigh", "Tilt the head",
            "Snarl", "Shake the head" };
        public static readonly string[] PartNames = { "Brows down, up", "Worried", "Eyes narrow, wide", "Sleepy", "Frown, smile", "Crooked smile", "Lips pressed",
            "Nose wrinkled", "Chin down, up", "Turned aside", "Tilted" };
        /// <summary>These parts go from 0, the others from -100.</summary>
        public static bool OneWay(int part) { return part == (int)Part.Worry || part == (int)Part.Sleepy || part == (int)Part.Lips || part == (int)Part.Nose; }

        public string Name = "Plain";
        /// <summary>The face it always has, and what the good and the bad mood add to it. One number for each part.</summary>
        public int[] Usual = new int[Parts], Good = new int[Parts], Bad = new int[Parts];
        /// <summary>Two gestures for each mood: neutral, good, bad.</summary>
        public int[] Waits = new int[Waiting];
        /// <summary>How much brows and head go along with the words.</summary>
        public int Talk;
        /// <summary>How far head and mouth go when this personality is chosen.</summary>
        public int Moves = 100, Mouth = 100;

        private static HeadManner Make(string name, int moves, int mouth, int talk, int[] usual, int[] good, int[] bad, params Gesture[] waits)
        {
            return new HeadManner { Name = name, Moves = moves, Mouth = mouth, Talk = talk, Usual = usual, Good = good, Bad = bad,
                Waits = waits.Select(w => (int)w).ToArray() };
        }

        private static int[] P(int brows, int worry, int eyes, int sleepy, int smile, int crooked, int lips, int nose, int chin, int turn, int tilt)
        {
            return new[] { brows, worry, eyes, sleepy, smile, crooked, lips, nose, chin, turn, tilt };
        }

        /// <summary>The ones that come with the editor.</summary>
        public static readonly HeadManner[] All =
        {
            Make("Plain", 100, 100, 0, P(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), P(35, 10, -15, 0, 75, 0, 0, 0, 12, 13, 0), P(-100, 0, -40, 0, -80, 0, 35, 55,
                -25, -27, 0),
                Gesture.Glance, Gesture.Nod, Gesture.Glance, Gesture.Nod, Gesture.Glance, Gesture.Nod),
            Make("Commanding", 80, 85, 0, P(-30, 0, -30, 0, 0, 0, 25, 0, 42, -27, 0), P(10, 0, -15, 0, 15, -75, 0, 0, 12, 0, 20), P(-80, 0, -40, 0, -40, 0, 50,
                50, -92, 27, 0),
                Gesture.Chin, Gesture.Stare, Gesture.Smirk, Gesture.Chin, Gesture.Stare, Gesture.Snarl),
            Make("Friendly", 100, 100, 70, P(15, 10, 0, 0, 35, 0, 0, 0, 0, 0, 20), P(30, 0, -10, 0, 50, 0, 0, 0, 16, 0, 20), P(0, 60, -20, 0, -90, 0, 20, 0, -25, 0, 0),
                Gesture.Nod, Gesture.Tilt, Gesture.Nod, Gesture.Tilt, Gesture.Shake, Gesture.Sigh),
            Make("Nervous", 120, 100, 100, P(0, 65, 35, 0, -10, 0, 20, 0, -16, 0, 0), P(25, 0, 0, 0, 55, 0, 0, 0, 0, 0, 0), P(0, 35, 45, 0, -60, 0, 10, 0, 25, 33, 0),
                Gesture.Dart, Gesture.Glance, Gesture.Dart, Gesture.Nod, Gesture.Dart, Gesture.Shake),
            Make("Tired", 60, 80, 0, P(0, 40, 0, 60, -25, 0, 0, 0, -33, 0, 30), P(10, 0, 0, -10, 70, 0, 0, 0, 16, 0, 0), P(-60, 0, 0, 0, -30, 0, 30, 20, 0, -33, 0),
                Gesture.Sigh, Gesture.Glance, Gesture.Nod, Gesture.Sigh, Gesture.Sigh, Gesture.Shake),
            Make("Rough", 110, 115, 50, P(-55, 0, 0, 0, -20, 0, 0, 25, -16, 0, -30), P(35, 0, 0, 0, 40, 60, 0, 0, 33, 0, 0), P(-60, 0, -40, 0, -50, 0, 0,
                75, -25, 0, 0),
                Gesture.Chin, Gesture.Snarl, Gesture.Smirk, Gesture.Nod, Gesture.Snarl, Gesture.Stare),
            Make("Sly", 90, 100, 40, P(0, 0, -35, 0, 5, 45, 0, 0, 0, 40, 40), P(25, 0, 0, 0, 45, 0, 0, 0, -25, 0, 0), P(-70, 0, -35, 0, -35, -45, 50, 0, 0, 20, 0),
                Gesture.Glance, Gesture.Smirk, Gesture.Smirk, Gesture.Tilt, Gesture.Glance, Gesture.Stare),
            Make("Cold", 45, 70, 0, P(0, 0, 0, 0, 0, 0, 10, 0, 0, 0, 0), P(10, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0), P(-45, 0, -30, 0, 0, 0, 30, 0, -16, 0, 0),
                Gesture.Tilt, Gesture.Stare, Gesture.Tilt, Gesture.Nod, Gesture.Stare, Gesture.Tilt)
        };

        public HeadManner Copy()
        {
            return new HeadManner { Name = Name, Usual = (int[])Usual.Clone(), Good = (int[])Good.Clone(), Bad = (int[])Bad.Clone(),
                Waits = (int[])Waits.Clone(),
                Talk = Talk, Moves = Moves, Mouth = Mouth };
        }

        /// <summary>The numbers of a mood, as the user sets them: 0 the usual face, 1 what good adds, 2 what bad adds.</summary>
        public int[] Of(int mood) { return mood == 0 ? Usual : mood == 1 ? Good : Bad; }
        public Gesture Wait(int mood, int which) { return (Gesture)Waits[mood * 2 + which]; }
        /// <summary>Without the name: equal keys act the same.</summary>
        public string Key() { return string.Join(",", Usual.Concat(Good).Concat(Bad).Concat(Waits)) + "," + Talk; }

        /// <summary>After reading a file that somebody else wrote.</summary>
        public HeadManner Fix()
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "Plain" : Name.Trim();
            Usual = Fit(Usual, Parts, -100, 100);
            Good = Fit(Good, Parts, -100, 100);
            Bad = Fit(Bad, Parts, -100, 100);
            Waits = Fit(Waits, Waiting, 0, GestureNames.Length - 1);
            Talk = Math.Clamp(Talk, 0, 100);
            Moves = Math.Clamp(Moves, 0, 200);
            Mouth = Math.Clamp(Mouth, 20, 150);
            return this;
        }

        private static int[] Fit(int[] from, int count, int low, int high)
        {
            return Enumerable.Range(0, count).Select(i => from != null && i < from.Length ? Math.Clamp(from[i], low, high) : 0).ToArray();
        }

        /// <summary>The face of a mood in the words of HeadActs. The eyes stay on the player whatever the head does.</summary>
        public string Face(int mood)
        {
            var s = new StringBuilder();
            float At(Part part)
            {
                int i = (int)part, sum = Usual[i] + (mood == 0 ? 0 : Of(mood)[i]);
                return Math.Clamp(sum, OneWay(i) ? 0 : -100, 100) / 100f;
            }
            void Add(float much, string shapes)
            {
                if (much <= 0.004f) return;
                foreach (string k in shapes.Split(' '))
                {
                    string[] one = k.Split(':');
                    s.Append(one[0]).Append(':').Append((float.Parse(one[1], CultureInfo.InvariantCulture) * much).ToString("0.###",
                        CultureInfo.InvariantCulture)).Append(' ');
                }
            }
            Add(At(Part.Brows), "browOuterUp:1 browInnerUp:0.5");
            Add(-At(Part.Brows), "browDown:1");
            Add(At(Part.Worry), "browInnerUp:1");
            Add(At(Part.Eyes), "eyeWide:1");
            Add(-At(Part.Eyes), "eyeSquint:1");
            Add(At(Part.Sleepy), "eyeBlink:0.5");
            Add(At(Part.Smile), "mouthSmile:1 mouthDimple:0.4 cheekSquint:0.65");
            Add(-At(Part.Smile), "mouthFrown:1");
            Add(At(Part.Crooked), "mouthSmileRight:0.7 cheekSquintRight:0.4 browOuterUpLeft:0.7");
            Add(-At(Part.Crooked), "mouthSmileLeft:0.7 mouthDimpleLeft:0.4 browOuterUpRight:0.7");
            Add(At(Part.Lips), "mouthPress:1");
            Add(At(Part.Nose), "noseSneer:1 mouthUpperUp:0.35");
            float down = -12 * At(Part.Chin), aside = 15 * At(Part.Turn), tilt = 10 * At(Part.Tilt);
            s.Append(FormattableString.Invariant($"down:{down:0.##} eyesdown:{-down:0.##} aside:{aside:0.##} eyesaside:{-aside:0.##} tilt:{tilt:0.##}"));
            return s.ToString();
        }
    }
}
