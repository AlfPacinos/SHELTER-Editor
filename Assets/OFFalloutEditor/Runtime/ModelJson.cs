using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Reads the JSON part of a 3D model. A missing entry gives an empty node, so a damaged file never stops the editor.</summary>
    public sealed class ModelJson
    {
        private static readonly ModelJson None = new ModelJson();
        private Dictionary<string, ModelJson> members;
        private List<ModelJson> items;
        private string text;
        private double number;
        private bool isNumber;

        public bool Exists { get { return this != None; } }
        public int Count { get { return items == null ? 0 : items.Count; } }
        public ModelJson this[string key] { get { return members != null && members.TryGetValue(key, out ModelJson v) ? v : None; } }
        public ModelJson this[int i] { get { return items != null && i >= 0 && i < items.Count ? items[i] : None; } }
        public IEnumerable<string> Keys { get { return members == null ? (IEnumerable<string>)new string[0] : members.Keys; } }
        public IEnumerable<ModelJson> Items { get { return items ?? (IEnumerable<ModelJson>)new ModelJson[0]; } }

        public string Text(string or = "") { return text ?? or; }
        public int Int(int or = 0) { return isNumber && Math.Abs(number) < int.MaxValue ? (int)number : or; }
        public float Float(float or = 0) { return isNumber ? (float)number : or; }
        public bool Bool() { return text == "true" && !isNumber; }

        public static ModelJson Parse(string json)
        {
            int at = 0;
            return Value(json, ref at, 0);
        }

        private static char Next(string s, ref int at)
        {
            while (at < s.Length && char.IsWhiteSpace(s[at])) at++;
            if (at >= s.Length) throw new InvalidDataException("The model file is cut off.");
            return s[at];
        }

        private static ModelJson Value(string s, ref int at, int depth)
        {
            if (depth > 200) throw new InvalidDataException("The model file is damaged.");
            char c = Next(s, ref at);
            if (c == '"') return new ModelJson { text = Quoted(s, ref at) };
            if (c == '{' || c == '[') return Group(s, ref at, c == '{', depth);
            int from = at;
            while (at < s.Length && ",]}".IndexOf(s[at]) < 0 && !char.IsWhiteSpace(s[at])) at++;
            string word = s.Substring(from, at - from);
            if (word.Length == 0) throw new InvalidDataException("The model file is damaged.");
            bool isNumber = double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out double n);
            return new ModelJson { text = word, number = n, isNumber = isNumber };
        }

        private static ModelJson Group(string s, ref int at, bool named, int depth)
        {
            var node = new ModelJson();
            if (named) node.members = new Dictionary<string, ModelJson>(); else node.items = new List<ModelJson>();
            char end = named ? '}' : ']';
            at++;
            if (Next(s, ref at) == end) { at++; return node; }
            while (true)
            {
                if (named)
                {
                    if (Next(s, ref at) != '"') throw new InvalidDataException("The model file is damaged.");
                    string key = Quoted(s, ref at);
                    if (Next(s, ref at) != ':') throw new InvalidDataException("The model file is damaged.");
                    at++;
                    node.members[key] = Value(s, ref at, depth + 1);
                }
                else node.items.Add(Value(s, ref at, depth + 1));
                char c = Next(s, ref at);
                at++;
                if (c == end) return node;
                if (c != ',') throw new InvalidDataException("The model file is damaged.");
            }
        }

        private static string Quoted(string s, ref int at)
        {
            var b = new StringBuilder();
            for (at++; at < s.Length; at++)
            {
                char c = s[at];
                if (c == '"') { at++; return b.ToString(); }
                if (c != '\\') { b.Append(c); continue; }
                if (++at >= s.Length) break;
                c = s[at];
                if (c == 'u' && at + 4 < s.Length && int.TryParse(s.Substring(at + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                {
                    b.Append((char)code);
                    at += 4;
                }
                else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c);
            }
            throw new InvalidDataException("The model file is cut off.");
        }
    }
}
