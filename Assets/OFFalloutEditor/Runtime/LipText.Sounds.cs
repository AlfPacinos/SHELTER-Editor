using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    public static partial class LipText
    {
        /// <summary>The sounds of one word in small letters.</summary>
        public static byte[] Sounds(string word)
        {
            if (string.IsNullOrEmpty(word)) return new byte[0];
            if (word.Length > MaxWord) word = word.Substring(0, MaxWord);
            byte[] s;
            if (known.TryGetValue(word, out s)) return s;
            int cut = word.LastIndexOf('\'');
            if (cut > 0)
            {
                string end = word.Substring(cut + 1), stem = word.Substring(0, cut);
                if (end == "s") return Plural(Sounds(stem));
                if (end == "t" && stem.EndsWith("n", StringComparison.Ordinal))
                {
                    var b = Sounds(stem.Substring(0, stem.Length - 1));
                    return Join(b, stem.Length > 2 && b.Length > 0 && !IsVowel(b[b.Length - 1]) ? "AX N T" : "N T");
                }
                if (end == "ll") return Join(Sounds(stem), "L");
                if (end == "re") return stem == "you" ? Codes("Y AO R") : stem == "they" ? Codes("DH EH R") : Join(Sounds(stem), "ER");
                if (end == "ve") return Join(Sounds(stem), "V");
                if (end == "d") return Join(Sounds(stem), "D");
                if (end == "m") return Join(Sounds(stem), "M");
                if (end == "em") return Join(Sounds(stem), "AX M");
                return Sounds(word.Remove(cut, 1));
            }
            if (cut == 0) return Sounds(word.Substring(1));
            return Ending(word) ?? ByRules(word);
        }

        // A listed word with an ending.
        private static byte[] Ending(string w)
        {
            byte[] s;
            if (Stem(w, "s", out s) || Stem(w, "es", out s)) return Plural(s);
            if (Stem(w, "ed", out s) || Stem(w, "d", out s))
            {
                byte e = s[s.Length - 1];
                return Join(s, e == 19 || e == 20 ? "IH D" : Hard(e) || e == 29 || e == 39 ? "T" : "D");
            }
            if (Stem(w, "ing", out s)) return Join(s, "IH NG");
            if (Stem(w, "in", out s)) return Join(s, "IH N");
            if (Stem(w, "er", out s)) return Join(s, "ER");
            if (Stem(w, "ally", out s) || Stem(w, "ly", out s)) return Join(s, "L IY");
            if (Stem(w, "self", out s)) return Join(s, "S EH L F");
            if (Stem(w, "body", out s)) return Join(s, "B AA D IY");
            if (Stem(w, "thing", out s)) return Join(s, "TH IH NG");
            if (Stem(w, "where", out s)) return Join(s, "W EH R");
            return null;
        }

        private static bool Stem(string w, string end, out byte[] s)
        {
            s = null;
            int n = w.Length - end.Length;
            if (n < 2 || !w.EndsWith(end, StringComparison.Ordinal)) return false;
            string stem = w.Substring(0, n);
            if (known.TryGetValue(stem, out s)) return true;
            if (end[0] != 'e' && end[0] != 'i') return false;
            if (n > 2 && known.TryGetValue(stem + "e", out s)) return true;
            return n > 3 && stem[n - 1] == stem[n - 2] && known.TryGetValue(stem.Substring(0, n - 1), out s);
        }

        private static byte[] Plural(byte[] s)
        {
            if (s.Length == 0) return s;
            byte e = s[s.Length - 1];
            return Join(s, e >= 27 && e <= 30 || e >= 39 && e <= 40 ? "IH Z" : Hard(e) ? "S" : "Z");
        }

        private static bool Hard(byte e) { return e == 17 || e == 19 || e == 21 || e == 23 || e == 25 || e == 27; }

        public static bool IsVowel(int phoneme) { return phoneme >= 1 && phoneme <= 16 || phoneme == 41; }

        private static byte[] ByRules(string word)
        {
            string w = "_" + word.ToUpperInvariant() + "_";
            var o = new List<byte>();
            for (int i = 1; i < w.Length - 1;)
            {
                Rule hit = null;
                List<Rule> list;
                if (byLetter.TryGetValue(w[i], out list))
                    foreach (Rule r in list)
                        if (string.CompareOrdinal(w, i, r.Match, 0, r.Match.Length) == 0 && Left(w, i - 1, r.Left)
                            && Right(w, i + r.Match.Length, r.Right)) { hit = r; break; }
                if (hit == null)
                {
                    // Letters of another writing: open and close the mouth once for each.
                    if (w[i] > 'Z') { o.Add(20); o.Add(6); }
                    i++;
                    continue;
                }
                o.AddRange(hit.Sounds);
                i += hit.Match.Length;
            }
            return o.ToArray();
        }

        private static bool Vowel(char c) { return "AEIOUY".IndexOf(c) >= 0; }
        private static bool Consonant(char c) { return c >= 'A' && c <= 'Z' && !Vowel(c); }

        private static bool Left(string w, int i, string rule)
        {
            for (int k = rule.Length - 1; k >= 0; k--)
            {
                char r = rule[k], c = i >= 0 ? w[i] : '\0';
                if (r == '#') { if (!Vowel(c)) return false; while (i >= 0 && Vowel(w[i])) i--; }
                else if (r == ':') { while (i >= 0 && Consonant(w[i])) i--; }
                else if (r == '&')
                {
                    if (c == 'H' && i > 0 && (w[i - 1] == 'C' || w[i - 1] == 'S')) i -= 2;
                    else if (c != '\0' && "SCGZXJ".IndexOf(c) >= 0) i--;
                    else return false;
                }
                else if (r == '@')
                {
                    if (c == 'H' && i > 0 && (w[i - 1] == 'C' || w[i - 1] == 'S' || w[i - 1] == 'T')) i -= 2;
                    else if (c != '\0' && "TSRDLZNJ".IndexOf(c) >= 0) i--;
                    else return false;
                }
                else { if (!One(r, c)) return false; i--; }
            }
            return true;
        }

        private static bool Right(string w, int i, string rule)
        {
            foreach (char r in rule)
            {
                char c = i < w.Length ? w[i] : '\0';
                if (r == '#') { if (!Vowel(c)) return false; while (i < w.Length && Vowel(w[i])) i++; }
                else if (r == ':') { while (i < w.Length && Consonant(w[i])) i++; }
                else if (r == '%')
                {
                    string rest = i < w.Length ? w.Substring(i) : "";
                    foreach (string e in new[] { "ING_", "INGS_", "ELY_", "ER_", "ERS_", "ES_", "ED_", "E_" })
                        if (rest == e) return true;
                    return false;
                }
                else { if (!One(r, c)) return false; i++; }
            }
            return true;
        }

        private static bool One(char r, char c)
        {
            if (r == '^') return Consonant(c);
            if (r == '.') return c != '\0' && "BDVGJLMNRWZ".IndexOf(c) >= 0;
            if (r == '+') return c == 'E' || c == 'I' || c == 'Y';
            return r == c;
        }

        private static byte[] Join(byte[] a, string more)
        {
            var b = Codes(more);
            var o = new byte[a.Length + b.Length];
            a.CopyTo(o, 0);
            b.CopyTo(o, a.Length);
            return o;
        }

        private static byte[] Codes(string s)
        {
            var o = new List<byte>();
            foreach (string n in s.Split(' ')) if (n.Length > 0) o.Add(codes[n]);
            return o.ToArray();
        }

        private static Dictionary<string, byte> MakeCodes()
        {
            var o = new Dictionary<string, byte>();
            string[] n = names.Split(' ');
            for (int i = 0; i < n.Length; i++) o[n[i]] = (byte)i;
            // The weak vowel has no number of its own.
            o["AX"] = 13;
            return o;
        }

        private static Dictionary<char, List<Rule>> MakeRules()
        {
            var o = new Dictionary<char, List<Rule>>();
            foreach (string line in rules)
                foreach (string r in line.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int a = r.IndexOf('['), b = r.IndexOf(']'), e = r.IndexOf('=');
                    var rule = new Rule { Left = r.Substring(0, a), Match = r.Substring(a + 1, b - a - 1), Right = r.Substring(b + 1, e - b - 1) };
                    rule.Sounds = Codes(r.Substring(e + 1));
                    if (!o.ContainsKey(rule.Match[0])) o[rule.Match[0]] = new List<Rule>();
                    o[rule.Match[0]].Add(rule);
                }
            return o;
        }

        private static Dictionary<string, byte[]> MakeKnown()
        {
            var o = new Dictionary<string, byte[]>();
            foreach (string p in exceptions.Split(';'))
            {
                int e = p.IndexOf('=');
                o[p.Substring(0, e)] = Codes(p.Substring(e + 1));
            }
            return o;
        }
    }
}
