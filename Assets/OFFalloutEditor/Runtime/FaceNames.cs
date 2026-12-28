using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    public struct FaceSource
    {
        /// <summary>The place of the shape in the list of names, and how much of it.</summary>
        public int Morph;
        public float Weight;
    }

    /// <summary>
    /// Finds out what the face shapes of a model are for. Every program has its own names; here they become one set: the 52 of ARKit
    /// and 15 spoken mouths. A shape without a side ("Blink") counts half for each side, so left and right together turn it on once.
    /// </summary>
    public sealed partial class FaceNames
    {
        public static readonly string[] Shapes =
        {
            "jawOpen", "jawForward", "jawLeft", "jawRight", "mouthClose", "mouthFunnel", "mouthPucker", "mouthLeft", "mouthRight",
            "mouthSmileLeft", "mouthSmileRight", "mouthFrownLeft", "mouthFrownRight", "mouthDimpleLeft", "mouthDimpleRight",
            "mouthStretchLeft", "mouthStretchRight", "mouthRollLower", "mouthRollUpper", "mouthShrugLower", "mouthShrugUpper",
            "mouthPressLeft", "mouthPressRight", "mouthLowerDownLeft", "mouthLowerDownRight", "mouthUpperUpLeft", "mouthUpperUpRight",
            "browDownLeft", "browDownRight", "browInnerUp", "browOuterUpLeft", "browOuterUpRight", "cheekPuff", "cheekSquintLeft",
            "cheekSquintRight", "noseSneerLeft", "noseSneerRight", "eyeBlinkLeft", "eyeBlinkRight", "eyeSquintLeft", "eyeSquintRight",
            "eyeWideLeft", "eyeWideRight", "eyeLookUpLeft", "eyeLookUpRight", "eyeLookDownLeft", "eyeLookDownRight", "eyeLookInLeft",
            "eyeLookInRight", "eyeLookOutLeft", "eyeLookOutRight", "tongueOut",
        };

        public static readonly string[] Visemes =
        {
            "viseme_sil", "viseme_PP", "viseme_FF", "viseme_TH", "viseme_DD", "viseme_kk", "viseme_CH", "viseme_SS", "viseme_nn",
            "viseme_RR", "viseme_aa", "viseme_E", "viseme_I", "viseme_O", "viseme_U",
        };

        private static readonly string[] Important = { "jawOpen", "eyeBlinkLeft", "eyeBlinkRight", "mouthSmileLeft", "mouthSmileRight" };
        private static readonly FaceSource[] Nothing = new FaceSource[0];
        private static readonly Dictionary<string, string[]> Lines;

        /// <summary>What programs put before and after the real name.</summary>
        private static readonly Regex Before = new Regex(@"^(?i:blend_?shapes?|shape_?keys?|arkit|facs_bs|facs_jnt|facs_ctrl|facs|bs|ctrl_expressions"
            + @"|face|head|expressions?|morphs?|key|\d+)[_\s\-]+|^(e|p)?CTRL(?=[A-Zv])|^e?PHM(?=[A-Z])", RegexOptions.CultureInvariant);
        private static readonly Regex After = new Regex(@"(\.\d+|_div\d+|_HD\d?|_HDLv\d+)$", RegexOptions.CultureInvariant);

        /// <summary>Blender writes the side after a point: "Smile.L".</summary>
        private static readonly Regex Side = new Regex(@"\.(?i:(l|r|left|right))$", RegexOptions.CultureInvariant);

        /// <summary>Some libraries put several sets into one model: "AK_25_JawOpen" beside "SR_21_Jaw_Open". Only the best set may count.</summary>
        private static readonly Regex Set = new Regex(@"^([A-Z]{2})_(VI_)?\d+_", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, List<int>> whole = new Dictionary<string, List<int>>(), sided = new Dictionary<string, List<int>>();
        private readonly HashSet<string> kinds = new HashSet<string>();
        private readonly HashSet<int> known = new HashSet<int>();
        private readonly Dictionary<string, FaceSource[]> found = new Dictionary<string, FaceSource[]>();

        /// <summary>The important shapes this model does not have, by their ARKit names. Without jawOpen it cannot speak.</summary>
        public readonly List<string> Missing = new List<string>();

        // Here and not beside the field: Table is in another file, and may be filled later than a field of this one.
        static FaceNames()
        {
            Lines = Table.ToDictionary(l => l.Substring(0, l.IndexOf(':')), l => l.Substring(l.IndexOf(':') + 1).Split('|').Select(s => s.Trim()).ToArray());
        }

        public FaceNames(IReadOnlyList<string> names)
        {
            names = OneSet(names);
            for (int i = 0; i < names.Count; i++)
            {
                string key = Key(names[i], out string plain, out char side);
                if (key == "") continue;
                Put(whole, key, i);
                if (side != ' ' && plain != "") Put(sided, plain + side, i);
            }
            foreach (string line in Kinds)
            {
                string[] w = line.Split(' ');
                if (w.Skip(2).Count(n => whole.ContainsKey(n.TrimStart('+'))) < int.Parse(w[1], CultureInfo.InvariantCulture)) continue;
                if (w.Skip(2).All(n => n[0] != '+' || whole.ContainsKey(n.Substring(1)))) kinds.Add(w[0]);
            }
            foreach (string target in Shapes.Concat(Visemes)) Find(target);
            Missing.AddRange(Important.Where(t => !Has(t)));
        }

        private static IReadOnlyList<string> OneSet(IReadOnlyList<string> names)
        {
            string Of(string n) { Match m = Set.Match(n ?? ""); return m.Success && !m.Groups[2].Success ? m.Groups[1].Value : null; }
            var own = new HashSet<string>(Shapes.Select(s => s.ToLowerInvariant()));
            string[] bare = names.Select(n => n == null ? "" : n.Substring(n.LastIndexOf('.') + 1)).ToArray();
            string best = bare.Where(n => Of(n) != null).GroupBy(Of)
                .OrderByDescending(g => g.Count(n => own.Contains(Set.Replace(n, "").ToLowerInvariant()))).Select(g => g.Key).FirstOrDefault();
            if (best == null) return names;
            return bare.Select((n, i) =>
            {
                Match m = Set.Match(n);
                if (!m.Success) return names[i];
                if (m.Groups[2].Success) return "viseme_" + Set.Replace(n, "");
                return m.Groups[1].Value == best ? Set.Replace(n, "") : "";
            }).ToArray();
        }

        /// <summary>The shapes that make this target, or an empty list.</summary>
        public IReadOnlyList<FaceSource> this[string target] { get { return found.TryGetValue(target, out FaceSource[] s) ? s : Nothing; } }
        public bool Has(string target) { return this[target].Count > 0; }
        /// <summary>True when the shape has a name of a face, even if a better one is used in its place.</summary>
        public bool Known(int morph) { return known.Contains(morph); }

        /// <summary>From a face (target name and amount) to the amount of each shape of the model, never more than 1.</summary>
        public float[] Mix(IEnumerable<KeyValuePair<string, float>> face, int count)
        {
            var amount = new float[count];
            foreach (KeyValuePair<string, float> want in face)
                foreach (FaceSource s in this[want.Key]) if (s.Morph < count) amount[s.Morph] += s.Weight * want.Value;
            for (int i = 0; i < count; i++) amount[i] = Math.Max(0, Math.Min(1, amount[i]));
            return amount;
        }

        private static void Put(Dictionary<string, List<int>> to, string key, int i)
        {
            if (!to.TryGetValue(key, out List<int> list)) to[key] = list = new List<int>();
            list.Add(i);
        }

        private void Find(string target)
        {
            char side = target.EndsWith("Left") ? 'l' : target.EndsWith("Right") ? 'r' : ' ';
            string plain = side == ' ' ? target : target.Substring(0, target.Length - (side == 'l' ? 4 : 5)), own = plain.Replace("_", "").ToLowerInvariant();
            bool both = Lines.TryGetValue(plain + "*", out string[] names);
            if (!both) Lines.TryGetValue(target, out names);
            FaceSource[] best = Alternative(both ? own + "*" : side == ' ' ? own : own + "<", side);
            foreach (string name in names ?? new string[0])
            {
                FaceSource[] next = Alternative(name, side);
                if (best.Length == 0) best = next;
            }
            if (best.Length > 0) found[target] = best;
        }

        /// <summary>One way to make a target. Its first shape must be there; those after a plus may be missing.</summary>
        private FaceSource[] Alternative(string text, char side)
        {
            var all = new List<FaceSource>();
            foreach (string part in text.Split('+'))
            {
                string name = part;
                float weight = 1;
                int at = name.IndexOf('@'), colon = name.IndexOf(':');
                if (at > 0)
                {
                    weight = float.Parse(name.Substring(at + 1), CultureInfo.InvariantCulture);
                    name = name.Substring(0, at);
                }
                if (colon > 0 && !kinds.Contains(name.Substring(0, colon))) break;
                name = name.Substring(colon + 1);
                int before = all.Count;
                char last = name[name.Length - 1];
                if (last == '*' || last == '<')
                {
                    name = name.Substring(0, name.Length - 1);
                    if (side != 'r') Take(sided, name + "l", weight, all);
                    if (side != 'l') Take(sided, name + "r", weight, all);
                    if (last == '*' && all.Count == before) Take(whole, name, side == ' ' ? weight : weight / 2, all);
                }
                else Take(whole, name, weight, all);
                if (all.Count == 0) break;
            }
            return all.ToArray();
        }

        private void Take(Dictionary<string, List<int>> from, string key, float weight, List<FaceSource> to)
        {
            if (!from.TryGetValue(key, out List<int> list)) return;
            foreach (int i in list)
            {
                known.Add(i);
                to.Add(new FaceSource { Morph = i, Weight = weight });
            }
        }

        /// <summary>The name in small letters without signs. "plain" is the same without its side.</summary>
        private static string Key(string name, out string plain, out char side)
        {
            plain = "";
            side = ' ';
            if (string.IsNullOrEmpty(name) || name.Length > 300) return "";
            name = Side.Replace(After.Replace(name.Trim(), ""), "_$1");
            name = name.Substring(name.LastIndexOfAny(new[] { '.', ':', '/', '|' }) + 1);
            int cut = name.LastIndexOf("__", StringComparison.Ordinal), vroid = name.IndexOf("Fcl_", StringComparison.Ordinal);
            if (cut > 0) name = name.Substring(cut + 2);
            if (vroid > 0) name = name.Substring(vroid);
            for (int i = 0; i < 3; i++) name = Before.Replace(name, "");
            List<string> words = Words(name);
            string key = string.Concat(words);
            int at = words.FindLastIndex(w => w == "l" || w == "r" || w == "left" || w == "right");
            if (at >= 0)
            {
                side = words[at][0];
                words.RemoveAt(at);
                plain = string.Concat(words);
            }
            else if (key.EndsWith("left") || key.EndsWith("right"))
            {
                side = key.EndsWith("left") ? 'l' : 'r';
                plain = key.Substring(0, key.Length - (side == 'l' ? 4 : 5));
            }
            return key;
        }

        /// <summary>Cuts at signs and before a capital letter that follows a small one.</summary>
        private static List<string> Words(string name)
        {
            var words = new List<string>();
            var word = new StringBuilder();
            for (int i = 0; i <= name.Length; i++)
            {
                bool letter = i < name.Length && char.IsLetterOrDigit(name[i]);
                if (word.Length > 0 && (!letter || char.IsUpper(name[i]) && char.IsLower(name[i - 1])))
                {
                    words.Add(word.ToString());
                    word.Clear();
                }
                if (letter) word.Append(char.ToLowerInvariant(name[i]));
            }
            return words;
        }
    }
}
