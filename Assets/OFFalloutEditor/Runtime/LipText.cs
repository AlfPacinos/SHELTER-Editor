using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>One spoken word as sounds, and the rest that may follow it.</summary>
    public sealed class LipWord
    {
        public string Text = "";
        public byte[] Phonemes = new byte[0];
        /// <summary>After the word: 0 no sign, 1 a comma or the like, 2 the end of a sentence or "...".</summary>
        public int Pause;
    }

    /// <summary>Turns the words of a line into the 41 speech sounds of the game. Made for English; other languages get a likely guess.</summary>
    public static partial class LipText
    {
        private const string names = "- IY IH EY EH AE AA AO OW UH UW ER A2 AH AY AW OY P B T D K G F V TH DH S Z SH ZH HH M N NG L W Y R CH JH AX";
        private const int MaxText = 100000, MaxWord = 40;
        private sealed class Rule { public string Left, Match, Right; public byte[] Sounds; }

        private static readonly Dictionary<string, byte> codes;
        private static readonly Dictionary<char, List<Rule>> byLetter;
        private static readonly Dictionary<string, byte[]> known;
        private static readonly string[] ones = ("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen " +
            "sixteen seventeen eighteen nineteen").Split(' ');
        private static readonly string[] tens = "- - twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
        private static readonly string[] letters = ("EY,B IY,S IY,D IY,IY,EH F,JH IY,EY CH,AY,JH EY,K EY,EH L,EH M,EH N,OW,P IY,K Y UW,AA R,EH S,T IY," +
            "Y UW,V IY,D AH B AX L Y UW,EH K S,W AY,Z IY").Split(',');
        private const string cyrillic = "a,b,v,g,d,ye,zh,z,i,y,k,l,m,n,o,p,r,s,t,u,f,kh,ts,ch,sh,sch,,y,,e,yu,ya";

        // Not at the fields: the rules are in another file, and the order of fields across files is not fixed.
        static LipText()
        {
            codes = MakeCodes();
            byLetter = MakeRules();
            known = MakeKnown();
        }

        /// <summary>The words that are said: without [stage directions] and *sounds made*, with numbers written out.</summary>
        public static List<LipWord> Words(string text)
        {
            var o = new List<LipWord>();
            if (string.IsNullOrWhiteSpace(text)) return o;
            if (text.Length > MaxText) text = text.Substring(0, MaxText);
            string t = Clean(text);
            for (int i = 0; i < t.Length;)
            {
                char c = t[i];
                if (char.IsDigit(c)) { i = Number(t, i, o); continue; }
                if (char.IsLetter(c))
                {
                    int s = i;
                    while (i < t.Length && (char.IsLetter(t[i]) || t[i] == '\'' && i + 1 < t.Length && char.IsLetter(t[i + 1]))) i++;
                    // Initials with dots, like B.O.
                    int e = i;
                    while (i - s == 1 && e + 1 < t.Length && t[e] == '.' && char.IsLetter(t[e + 1]) && (e + 2 == t.Length || !char.IsLetter(t[e + 2]))) e += 2;
                    if (e > i) { Spell(t.Substring(s, e - s), o); i = e; continue; }
                    AddWord(t.Substring(s, i - s), o);
                    continue;
                }
                int pause = c == '.' || c == '!' || c == '?' || c == '\n' ? 2 : c == ',' || c == ';' || c == ':' || c == '-' && Dash(t, i) ? 1 : 0;
                if (o.Count > 0) o[o.Count - 1].Pause = Math.Max(o[o.Count - 1].Pause, pause);
                if (c == '%') AddWord("percent", o);
                if (c == '&' || c == '+') AddWord("and", o);
                i++;
            }
            return o;
        }

        private static bool Dash(string t, int i)
        {
            return i == 0 || i + 1 >= t.Length || !char.IsLetterOrDigit(t[i - 1]) || !char.IsLetterOrDigit(t[i + 1]);
        }

        // Drops directions, makes apostrophes and accents plain, and writes Cyrillic with Latin letters.
        private static string Clean(string text)
        {
            var b = new StringBuilder();
            // Half characters would stop Normalize, and whole pairs (emoji) are not said.
            foreach (char c in text) b.Append(char.IsSurrogate(c) || c >= '\uFFFE' ? ' ' : c);
            string latin = b.ToString().Normalize(NormalizationForm.FormD);
            b.Clear();
            string[] cyr = cyrillic.Split(',');
            for (int i = 0; i < latin.Length; i++)
            {
                char c = latin[i];
                char end = c == '[' ? ']' : c == '*' ? '*' : c == '{' ? '}' : c == '<' ? '>' : '\0';
                if (end != '\0')
                {
                    int close = latin.IndexOf(end, i + 1);
                    if (close > i && close - i < 400) { b.Append(", "); i = close; }
                    continue;
                }
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                char low = char.ToLowerInvariant(c);
                if (low >= '\u0430' && low <= '\u044F') b.Append(cyr[low - '\u0430']);
                else if (c == '\u2019' || c == '\u2018' || c == '`' || c == '\u00B4' || c == '\u0091' || c == '\u0092') b.Append('\'');
                else if (c == '\u2026' || c == '\u0085') b.Append("...");
                else if (c == '\u2013' || c == '\u2014' || c == '\u0096' || c == '\u0097') b.Append(" - ");
                else if (c == '\u00DF') b.Append("ss");
                else if (low == '\u00E6') b.Append('e');
                else if (low == '\u0153' || low == '\u00F8') b.Append('o');
                else if (low == '\u0142') b.Append('w');
                else b.Append(c);
            }
            return b.ToString();
        }

        private static void AddWord(string w, List<LipWord> o)
        {
            string low = w.ToLowerInvariant();
            bool caps = w.Length > 1 && w == w.ToUpperInvariant();
            // Capitals without a vowel are read letter by letter, but not SHHH or HMMM.
            if (caps && !known.ContainsKey(low) && Initials(low)) { Spell(w, o); return; }
            // NCR's
            int stem = w.Length - 2;
            if (stem > 1 && low.EndsWith("'s", StringComparison.Ordinal) && w[0] != low[0] && w.Substring(0, stem) == w.Substring(0, stem).ToUpperInvariant()
                && !known.ContainsKey(low.Substring(0, stem)) && Initials(low.Substring(0, stem)))
            {
                Spell(w.Substring(0, stem), o);
                o[o.Count - 1].Phonemes = Plural(o[o.Count - 1].Phonemes);
                return;
            }
            var s = Sounds(low);
            if (s.Length > 0) o.Add(new LipWord { Text = w, Phonemes = s });
        }

        private static bool Initials(string w)
        {
            for (int i = 0; i < w.Length; i++)
                if (w[i] > 'z' || "aeiouy".IndexOf(w[i]) >= 0 || i > 1 && w[i] == w[i - 1] && w[i] == w[i - 2]) return false;
            return true;
        }

        private static void Spell(string w, List<LipWord> o)
        {
            foreach (char c in w.ToLowerInvariant())
                if (c >= 'a' && c <= 'z') o.Add(new LipWord { Text = c.ToString(), Phonemes = Codes(letters[c - 'a']) });
        }

        private static int Number(string t, int i, List<LipWord> o)
        {
            var d = new StringBuilder();
            int s = i;
            bool commas = false;
            for (; i < t.Length && (char.IsDigit(t[i]) || t[i] == ',' && i + 3 < t.Length && char.IsDigit(t[i + 1]) && char.IsDigit(t[i + 2])
                && char.IsDigit(t[i + 3])); i++)
                if (t[i] == ',') commas = true; else d.Append((char)('0' + (int)char.GetNumericValue(t[i])));
            string n = d.ToString();
            string end = i + 1 < t.Length ? t.Substring(i, 2).ToLowerInvariant() : "";
            bool order = (end == "st" || end == "nd" || end == "rd" || end == "th") && (i + 2 == t.Length || !char.IsLetter(t[i + 2]));
            var words = new List<string>();
            if (n.Length > 12 || n.Length > 1 && n[0] == '0' || s > 1 && t[s - 1] == '.' && char.IsDigit(t[s - 2]))
                foreach (char c in n) words.Add(ones[c - '0']);
            else
            {
                long v = long.Parse(n, CultureInfo.InvariantCulture);
                if (v >= 1100 && v < 2300 && !commas && v % 1000 >= 100 && !order)
                {
                    Say(v / 100, words);
                    if (v % 100 == 0) words.Add("hundred");
                    else { if (v % 100 < 10) words.Add("oh"); Say(v % 100, words); }
                }
                else Say(v, words);
            }
            if (order) { words[words.Count - 1] = Order(words[words.Count - 1]); i += 2; }
            if (s > 0 && t[s - 1] == '$') words.Add("dollars");
            foreach (string w in words) AddWord(w, o);
            if (i + 1 < t.Length && t[i] == '.' && char.IsDigit(t[i + 1])) { AddWord("point", o); i++; }
            return i;
        }

        private static string Order(string w)
        {
            int i = Array.IndexOf(new[] { "one", "two", "three", "five", "eight", "nine", "twelve" }, w);
            if (i >= 0) return new[] { "first", "second", "third", "fifth", "eighth", "ninth", "twelfth" }[i];
            return w.EndsWith("y", StringComparison.Ordinal) ? w.Substring(0, w.Length - 1) + "ieth" : w + "th";
        }

        private static void Say(long v, List<string> o)
        {
            string[] big = { "billion", "million", "thousand", "hundred" };
            long[] size = { 1000000000, 1000000, 1000, 100 };
            if (v == 0) { o.Add(ones[0]); return; }
            for (int i = 0; i < 4; i++)
                if (v >= size[i]) { Say(v / size[i], o); o.Add(big[i]); v %= size[i]; }
            if (v >= 20) { o.Add(tens[v / 10]); v %= 10; }
            if (v > 0) o.Add(ones[v]);
        }
    }
}
