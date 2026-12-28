using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>One thing on the screen that a line of a tutorial step tells the user to click, type in or drag on.</summary>
    public sealed class GuideTarget
    {
        public const string Map = "@map", Pictures = "@pictures", Boxes = "@boxes", List = "@list";
        /// <summary>The sign of a part that is only looked at: a click on its title would close it.</summary>
        public const string Look = "Look here";
        public int Line, Group;
        public string Name;
        /// <summary>The name is only the beginning of the label, such as Place my house.</summary>
        public bool Begins;
        /// <summary>What to do there, for the sign beside it.</summary>
        public string Sign;

        public bool Fits(string label)
        {
            string l = Plain(label), n = Plain(Name);
            if (l.Length == 0 || n.Length == 0) return false;
            return l == n || l.StartsWith(n + " (") || l.StartsWith(n + ": ") || Begins && l.StartsWith(n);
        }

        /// <summary>A label without the fold mark in front of it.</summary>
        public static string Plain(string label)
        {
            string s = (label ?? "").Trim();
            if (s.StartsWith("▶") || s.StartsWith("▼")) s = s.Substring(1);
            else if (s.StartsWith("v  ") || s.StartsWith(">  ") || s.StartsWith("> ")) s = s.Substring(2);
            // The heads of the menus have the mark behind the name.
            return s.Replace(" \u25BE", "").Trim().ToLowerInvariant();
        }
    }

    /// <summary>Reads from the lines of a step where the user has to click, in order. So every lesson points at the real controls.</summary>
    public static class TutorialGuide
    {
        private const RegexOptions Any = RegexOptions.IgnoreCase;

        // What stands right before a name that has to be clicked, and not before one that is only mentioned.
        private static readonly Regex Act = new Regex(@"\b(click|tick|at|or|to|with|beside|choose|pick|press|open|type|sliders|in the field)\s+(the\s+)?"
            + @"((tool|button|field|list|view)\s+)?$|\b(type|field|words)\b[^.]*\b(in|under)\s+$", Any);
        private static readonly Regex Joined = new Regex(@"^\s*(,|\(|,? and|,? or|\(or)\s*(click\s+)?$|\bthen\s+(click\s+)?$", Any);
        // Only for some users, or another way to do it: no light.
        private static readonly Regex Maybe = new Regex(@"\b(if|for a|instead)\b[^.]*$", Any);
        private static readonly Regex Verb = new Regex(@"\b(click|drag|hold|turn|point|put|move|double.click|let go|paint)\b", Any);
        private static readonly Regex Unnamed = new Regex(@"button that begins with ([A-Z][a-z]+ [a-z]+( [a-z]+)?)");
        private static readonly Regex Keys = new Regex(@"(?:^|\. |, and )press ((?:Ctrl\+)(?:Shift\+)?[A-Z]|[A-Z](?= for|\.)|an arrow key|F1)(?! if you)", Any);

        // The places without a name, in the order in which a text is looked through.
        private static readonly (string Area, Regex Words)[] Areas =
        {
            (GuideTarget.List, new Regex(@"\bclick (a|the) (quest|line|row|folder|character|move)\b|\bclick (the item|a map|sslc)\b", Any)),
            (GuideTarget.Pictures, new Regex(@"\bclick (a|the|another) ([a-z]+ )?picture(?![^.]*(panel|below it|under))|\bclick one( of the pictures)?\."
                + @"|\bpictures below the map, click", Any)),
            (GuideTarget.Boxes, new Regex(@"\b(click|drag|pull)\b[^.]*\b(box|boxes|dot|empty space|empty place)\b|\bclick a reply\b"
                + @"|\bclick (a|the new) stage\b", Any)),
            (GuideTarget.Map, new Regex(@"\b(on|over) the (map|grid|picture)\b(?!,| you| gets)|\bclick the map\b|\b(free|open|empty) (ground|floor)\b|\bon the hex\b"
                + @"|\bdouble.click (a|the) (locker|ladder)|\bdrag (a big |a )?(box|line)\b|\bto put it (down|there)\b|\bat the foot of\b|\bfoot of a\b"
                + @"|\bfront wall\b|\b(a|the) circle\b|\ba square\b|\ban? empty hex\b|\bdraw another one\b", Any))
        };

        public static List<GuideTarget> Of(TutorialStep step)
        {
            var all = new List<GuideTarget>();
            for (int i = 0; step != null && i < step.How.Length; i++) AddLine(all, step.How[i], i);
            return all;
        }

        private static void Add(List<GuideTarget> all, int line, string name, string sign, bool begins = false, bool either = false)
        {
            int group = all.Count == 0 ? 1 : all[all.Count - 1].Group + (either ? 0 : 1);
            all.Add(new GuideTarget { Line = line, Group = group, Name = name, Sign = sign, Begins = begins });
        }

        private static void AddLine(List<GuideTarget> all, string line, int number)
        {
            string[] parts = line.Split('*');
            bool before = false, verb = Verb.IsMatch(line);
            var areas = new HashSet<string>();
            for (int p = 0; p < parts.Length; p += 2)
            {
                AddPlaces(all, parts[p], number, verb, areas);
                if (p + 1 >= parts.Length) return;
                string lead = parts[p], name = parts[p + 1];
                bool joined = before && Joined.IsMatch(lead);
                before = name != "<" && name != ">" && (name == "Show me" || !Maybe.IsMatch(lead)) && (joined || Act.IsMatch(lead));
                if (before) Add(all, number, name, NameSign(lead, p + 2 < parts.Length ? parts[p + 2] : ""), lead.Contains("begins with"), joined && Regex.IsMatch(lead, @"\bor\b"));
            }
        }

        /// <summary>The places, unnamed buttons and keys in a piece of text between two names.</summary>
        private static void AddPlaces(List<GuideTarget> all, string text, int number, bool verb, HashSet<string> areas)
        {
            Match unnamed = Unnamed.Match(text), key = Keys.Match(text);
            if (unnamed.Success) Add(all, number, unnamed.Groups[1].Value, "Click here", true);
            foreach (var place in Areas)
            {
                Match m = place.Words.Match(text);
                // A box is drawn on the map and stands among the boxes of a dialogue: only one of the two is on the screen.
                bool either = place.Area == GuideTarget.Map && areas.Contains(GuideTarget.Boxes);
                if (m.Success && verb && areas.Add(place.Area)) Add(all, number, place.Area, PlaceSign(text), false, either);
            }
            if (key.Success) Add(all, number, GuideTarget.Map, "Press " + key.Groups[1].Value);
        }

        private static string NameSign(string lead, string after)
        {
            string s = lead.ToLowerInvariant();
            if (Regex.IsMatch(s, @"\bscroll\b[^.]*\bto\s+$|\b(look|find it) at\s+$|\bit begins with\s+$")) return GuideTarget.Look;
            bool pick = Regex.IsMatch(s, @"\b(click|pick|choose)\b[^.]*$") || Regex.IsMatch(after, @"^,? (click|choose)\b");
            return !pick && Regex.IsMatch(s, @"\b(type|words|sliders)\b[^.]*$|\bat\s+$") ? "Fill this in" : "Click here";
        }

        private static string PlaceSign(string text)
        {
            string s = text.ToLowerInvariant();
            if (s.Contains("mouse wheel")) return "Turn the wheel here";
            if (Regex.IsMatch(s, @"\bdouble.click")) return "Double-click here";
            if (s.Contains("with the right mouse button")) return "Right-click here";
            return s.Contains("drag") ? "Drag here" : "Click here";
        }
    }
}
