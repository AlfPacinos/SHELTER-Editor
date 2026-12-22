using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Puts single procedures of a newly compiled script into an existing one. All other procedures keep their code: only the
    /// addresses in it move along. New procedures, variables and texts are added at the end of their lists.
    /// </summary>
    public sealed partial class ScriptLink
    {
        private const string OldMark = "_game";
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);
        private readonly ScriptCode old, made;
        /// <summary>Procedures that get new code: the name in the old script, and in the new one.</summary>
        private readonly Dictionary<string, string> replaced = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ScriptProcedure> added = new List<ScriptProcedure>();
        /// <summary>A second name for old code, by name. Its procedure entry gets the code that was there before.</summary>
        private readonly Dictionary<string, string> kept = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ScriptVariable> variables = new List<ScriptVariable>();
        private readonly List<byte> newNames = new List<byte>(), newTexts = new List<byte>();
        private readonly Dictionary<string, int> nameAt = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), textAt = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly int nameSize, textSize;

        public ScriptLink(ScriptCode old, ScriptCode made)
        {
            this.old = old;
            this.made = made;
            old.CheckMarks();
            made?.CheckMarks();
            nameSize = old.IntAt(old.Names);
            textSize = Math.Max(0, old.IntAt(old.Texts));
        }

        /// <summary>Procedures the old script did not have.</summary>
        public IEnumerable<string> Added { get { return added.Select(p => p.Name); } }

        public void Replace(string name, string madeName)
        {
            if (old.Find(name) == null || !old.Find(name).HasBody) throw new InvalidDataException("The script has no part named " + name + ".");
            if (made.Find(madeName) == null || !made.Find(madeName).HasBody) throw new InvalidDataException("The compiler left out " + madeName + ".");
            replaced[name] = madeName;
        }

        /// <summary>The code a replaced procedure had stays in the script under another name.</summary>
        public void KeepAs(string name, string newName) { kept[newName] = name; }

        public void Add(string name) { ProcedureOf(name); }

        /// <summary>The number of a procedure in the result. One that the old script does not have comes along.</summary>
        private int ProcedureOf(string name)
        {
            for (int i = 0; i < old.Procedures.Count; i++) if (Same(old.Procedures[i].Name, name)) return i;
            int at = added.FindIndex(p => Same(p.Name, name));
            if (at >= 0) return old.Procedures.Count + at;
            ScriptProcedure from = kept.TryGetValue(name, out string was) ? old.Find(was) : made.Find(name);
            if (from == null) throw new InvalidDataException("The compiler left out " + name + ".");
            if (!from.HasBody) throw new InvalidDataException(name + " belongs to another script, and this script does not know it yet.");
            added.Add(from.Name == name ? from : new ScriptProcedure { Name = name, Flags = from.Flags, Time = from.Time, ArgCount = from.ArgCount, Body = from.Body, End = from.End });
            return old.Procedures.Count + added.Count - 1;
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        private static bool IsOwn(string name) { return Regex.IsMatch(name, "^" + DialogueExport.OwnNames + "$", RegexOptions.IgnoreCase); }

        /// <summary>The export gives a variable of the game another name when it needs that name itself.</summary>
        private int GlobalOf(int number)
        {
            ScriptVariable v = made.Globals[number];
            string name = v.Name;
            bool own = IsOwn(name);
            if (!own && name.EndsWith(OldMark, StringComparison.OrdinalIgnoreCase) && IsOwn(name.Substring(0, name.Length - OldMark.Length))) name = name.Substring(0, name.Length - OldMark.Length);
            if (!own) for (int i = 0; i < old.Globals.Count; i++) if (Same(old.Globals[i].Name, name)) return i;
            int at = variables.IndexOf(v);
            if (at < 0) { at = variables.Count; variables.Add(v); }
            return old.Globals.Count + at;
        }

        private static int Put(List<byte> to, int size, string s)
        {
            byte[] text = Latin.GetBytes(s);
            int length = text.Length / 2 * 2 + 2, at = size + to.Count + 2;
            to.Add((byte)(length >> 8));
            to.Add((byte)length);
            to.AddRange(text);
            for (int i = text.Length; i < length; i++) to.Add(0);
            return at;
        }

        /// <summary>Names count from the length in front of their list, texts from the first entry.</summary>
        private int NameOf(string s)
        {
            if (nameAt.TryGetValue(s, out int at)) return at;
            for (int i = 4; i < 4 + nameSize; i += 2 + (old.IntAt(old.Names + i) >> 16 & 0xFFFF)) if (Same(old.NameAt(i + 2), s)) return nameAt[s] = i + 2;
            return nameAt[s] = Put(newNames, nameSize + 4, s);
        }

        private int TextOf(string s)
        {
            if (!textAt.TryGetValue(s, out int at)) textAt[s] = at = Put(newTexts, textSize + 4, s);
            return at;
        }

        /// <summary>The code of one new procedure. Its addresses still count from its own start; they are listed in jumps.</summary>
        private byte[] Code(ScriptProcedure p, List<int> jumps)
        {
            var code = new List<byte>();
            for (int at = p.Body; at < p.End; at += made.SizeAt(at))
            {
                int op = made.OpAt(at);
                Short(code, op);
                if (!ScriptCode.Pushes(op)) continue;
                int value = made.IntAt(at + 2);
                if (made.Marks.TryGetValue(at, out ScriptCode.Mark mark))
                {
                    if (mark == ScriptCode.Mark.Address)
                    {
                        if (value < p.Body || value >= p.End) throw new InvalidDataException(p.Name + " jumps out of its own code.");
                        jumps.Add(code.Count);
                        value -= p.Body;
                    }
                    else if (mark == ScriptCode.Mark.Procedure) value = value == 0 ? 0 : ProcedureOf(made.Procedures[value].Name);
                    else if (mark == ScriptCode.Mark.Global) value = GlobalOf(value);
                    else value = NameOf(made.NameAt(value));
                }
                else if (op == 0x9001 || op == 0x9801) value = TextOf(made.TextAt(value));
                Long(code, value);
            }
            return code.ToArray();
        }

        private static void Short(List<byte> to, int v) { to.Add((byte)(v >> 8)); to.Add((byte)v); }
        private static void Long(List<byte> to, int v) { Short(to, v >> 16 & 0xFFFF); Short(to, v & 0xFFFF); }

        private sealed class Part { public int From = -1, End, To; public byte[] New; public List<int> Jumps = new List<int>(); public ScriptProcedure Was, Of; }

        public byte[] Write()
        {
            byte[] d = old.Data;
            List<ScriptProcedure> bodies = old.Procedures.Where(p => p.HasBody).OrderBy(p => p.Body).ToList();
            int first = bodies.Count == 0 ? d.Length : bodies[0].Body;
            var parts = new List<Part> { new Part { From = old.CodeStart, End = old.VariablesEnd }, new Part { New = new byte[0] }, new Part { From = old.VariablesEnd, End = first } };
            var given = new HashSet<string>(kept.Values, StringComparer.OrdinalIgnoreCase);
            foreach (ScriptProcedure p in bodies)
            {
                bool change = replaced.TryGetValue(p.Name, out string by);
                if (change && bodies.Any(o => o != p && o.Body == p.Body)) throw new InvalidDataException(p.Name + " shares its code with another part of the script.");
                if (!change || given.Contains(p.Name))
                {
                    if (parts[parts.Count - 1].From != p.Body) parts.Add(new Part { From = p.Body, End = p.End, Of = change ? null : p });
                }
                if (!change) continue;
                var part = new Part { Was = p };
                part.New = Code(made.Find(by), part.Jumps);
                parts.Add(part);
            }
            // New code can call more new code.
            for (int i = 0; i < added.Count; i++)
            {
                if (kept.ContainsKey(added[i].Name)) continue;
                var part = new Part { Of = added[i] };
                part.New = Code(added[i], part.Jumps);
                parts.Add(part);
            }
            parts[1].New = FirstValues();
            foreach (ScriptProcedure p in added) NameOf(p.Name);
            foreach (ScriptVariable v in variables) NameOf(FreeName(v.Name));
            return Assemble(parts);
        }

        private string FreeName(string name)
        {
            while (old.Globals.Any(g => Same(g.Name, name))) name += "_new";
            return name;
        }

        private byte[] FirstValues()
        {
            var b = new List<byte>();
            if (variables.Count == 0) return new byte[0];
            if (old.OpAt(old.CodeStart) != 0x802C) throw new InvalidDataException("This script starts in a way that has no room for new variables.");
            foreach (ScriptVariable v in variables)
            {
                if (v.First.IsNumber(out int n)) { Short(b, 0xC001); Long(b, n); }
                else if (v.First.Kind == ExprKind.Text) { Short(b, 0x9001); Long(b, TextOf(v.First.Name)); }
                else if (v.First.Kind == ExprKind.Decimal) { Short(b, 0xA001); Long(b, BitConverter.ToInt32(BitConverter.GetBytes(v.First.Decimal), 0)); }
                else throw new InvalidDataException("The first value of " + v.Name + " cannot be moved.");
            }
            return b.ToArray();
        }

        /// <summary>Some files have an empty list of texts, others none at all.</summary>
        private bool HasTexts { get { return old.IntAt(old.Texts) != -1 || newTexts.Count > 0; } }

        private byte[] Assemble(List<Part> parts)
        {
            byte[] d = old.Data;
            int count = old.Procedures.Count + added.Count;
            var head = new List<byte>(d.Take(42));
            int code = 46 + count * 24 + 4 + nameSize + newNames.Count + 4 + 4 + (HasTexts ? textSize + newTexts.Count + 4 : 0);
            foreach (Part p in parts) { p.To = code; code += p.New?.Length ?? p.End - p.From; }
            int Moved(int at)
            {
                if (at < old.CodeStart) return at;
                foreach (Part p in parts) if (p.From >= 0 && at >= p.From && at < p.End) return p.To + at - p.From;
                foreach (Part p in parts) if (p.Was != null && p.Was.Body == at) return p.To;
                throw new InvalidDataException("A jump goes to code that was taken out.");
            }
            int BodyOf(ScriptProcedure p)
            {
                Part own = parts.FirstOrDefault(x => x.Was == p || x.Of == p);
                return own != null ? own.To : p.Body == 0 ? 0 : Moved(p.Body);
            }
            byte[] start = BitConverter.GetBytes(Moved(old.IntAt(12)));
            for (int i = 0; i < 4; i++) head[12 + i] = start[3 - i];
            Long(head, count);
            for (int i = 0; i < count; i++)
            {
                bool isNew = i >= old.Procedures.Count;
                ScriptProcedure p = isNew ? added[i - old.Procedures.Count] : old.Procedures[i];
                Long(head, isNew ? NameOf(p.Name) : old.IntAt(46 + i * 24));
                Long(head, p.Flags);
                Long(head, p.Time);
                Long(head, p.When == 0 ? 0 : Moved(p.When));
                Long(head, BodyOf(p));
                Long(head, p.ArgCount);
            }
            Long(head, nameSize + newNames.Count);
            head.AddRange(d.Skip(old.Names + 4).Take(nameSize));
            head.AddRange(newNames);
            Long(head, -1);
            if (!HasTexts) Long(head, -1);
            else
            {
                Long(head, textSize + newTexts.Count);
                head.AddRange(d.Skip(old.Texts + 4).Take(textSize));
                head.AddRange(newTexts);
                Long(head, -1);
            }
            foreach (Part p in parts)
            {
                byte[] bytes = p.New ?? d.Skip(p.From).Take(p.End - p.From).ToArray();
                void Set(int at, int v) { for (int i = 0; i < 4; i++) bytes[at + i] = (byte)(v >> 24 - 8 * i); }
                foreach (int j in p.Jumps) Set(j, p.To + (bytes[j] << 24 | bytes[j + 1] << 16 | bytes[j + 2] << 8 | bytes[j + 3]));
                if (p.New == null) foreach (var m in old.Marks) if (m.Value == ScriptCode.Mark.Address && m.Key >= p.From && m.Key < p.End) Set(m.Key + 2 - p.From, Moved(old.IntAt(m.Key + 2)));
                head.AddRange(bytes);
            }
            return head.ToArray();
        }
    }
}
