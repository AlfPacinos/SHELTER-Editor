using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// A compiled Fallout script (.int), read back into its variables, procedures and statements. The game itself has no other
    /// record of how a dialogue goes: only the words are in the .MSG file.
    /// </summary>
    public sealed partial class ScriptCode
    {
        public readonly List<ScriptProcedure> Procedures = new List<ScriptProcedure>();
        public readonly List<ScriptVariable> Globals = new List<ScriptVariable>(), Exported = new List<ScriptVariable>();
        public readonly SortedSet<string> Imported = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        private const int HeaderSize = 42, ProcedureSize = 24;
        private readonly byte[] d;
        private readonly int names, texts;

        /// <summary>Procedures that could not be read, with the reason.</summary>
        public IEnumerable<ScriptProcedure> Unread { get { return Procedures.Where(p => p.Problem != null); } }

        public ScriptProcedure Find(string name) { return Procedures.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); }

        /// <summary>Quick look: does the script say anything in the dialogue window?</summary>
        public static bool Talks(byte[] data)
        {
            for (int i = HeaderSize; data != null && i + 1 < data.Length; i += 1)
                if (data[i] == 0x81 && (data[i + 1] == 0x1E || data[i + 1] == 0x20)) return true;
            return false;
        }

        public static ScriptCode Read(byte[] data)
        {
            try { return new ScriptCode(data); }
            catch (Exception ex) when (ex is IndexOutOfRangeException || ex is ArgumentException || ex is KeyNotFoundException) { throw new InvalidDataException("This is not a compiled Fallout script, or it is damaged.", ex); }
        }

        private ScriptCode(byte[] data)
        {
            d = data;
            if (d == null || d.Length < HeaderSize + 4 || Op(0) != CriticalStart) throw new InvalidDataException("This is not a compiled Fallout script.");
            int count = Int(HeaderSize);
            names = HeaderSize + 4 + count * ProcedureSize;
            texts = names + 4 + Int(names) + 4;
            int textSize = Int(texts), code = textSize == -1 ? texts + 4 : texts + 4 + textSize + 4;
            for (int i = 0; i < count; i++)
            {
                int at = HeaderSize + 4 + i * ProcedureSize;
                Procedures.Add(new ScriptProcedure { Name = Text(names + Int(at)), Flags = Int(at + 4), Time = Int(at + 8), When = Int(at + 12), Body = Int(at + 16), ArgCount = Int(at + 20) });
            }
            ReadVariables(code);
            // A body goes on until the next one starts.
            List<int> starts = Procedures.Where(p => p.HasBody).Select(p => p.Body).Concat(Procedures.Where(p => (p.Flags & ScriptProcedure.Conditional) != 0).Select(p => p.When)).Concat(new[] { d.Length }).Distinct().OrderBy(s => s).ToList();
            foreach (ScriptProcedure p in Procedures.Where(p => p.HasBody))
            {
                p.End = starts.First(s => s > p.Body);
                // Some files have a few loose bytes behind the last procedure.
                int last = p.End;
                if (last == d.Length) for (int end = p.Body + (last - p.Body) / 2 * 2; end > p.Body + 2; end -= 2) if (Op(end - 2) == PopReturn) { last = end; break; }
                try { ReadProcedure(p, last); }
                catch (Exception ex) when (ex is NotSupportedException || ex is IndexOutOfRangeException || ex is ArgumentException || ex is InvalidOperationException) { p.Problem = ex.Message; p.Steps.Clear(); p.Locals.Clear(); }
            }
        }

        /// <summary>The start of the file: first values of the script's variables, and those it shares with other scripts.</summary>
        private void ReadVariables(int code)
        {
            int at = code;
            var found = new List<ScriptExpr>();
            var shared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Op(at) == SetGlobal) at += 2;
            for (; at < d.Length && Op(at) != Jump && Op(at) != CriticalDone; at += Size(at))
            {
                int op = Op(at);
                if (IsPush(op)) { found.Add(Push(at)); continue; }
                if (op == Negate && found.Count > 0) { found[found.Count - 1] = ScriptExpr.Of("-", found[found.Count - 1]); continue; }
                if (op == StoreExternal && found.Count > 1)
                {
                    string name = SharedName(found[found.Count - 1]);
                    ScriptVariable v = Exported.FirstOrDefault(x => x.Name == name);
                    if (v == null) { Exported.Add(v = new ScriptVariable { Name = name }); shared.Add(name); }
                    v.First = found[found.Count - 2];
                    found.RemoveRange(found.Count - 2, 2);
                }
                else if (op == ExportVariable && found.Count > 0)
                {
                    string name = SharedName(found[found.Count - 1]);
                    shared.Add(name);
                    if (Exported.All(x => x.Name != name)) Exported.Add(new ScriptVariable { Name = name });
                    found.RemoveAt(found.Count - 1);
                }
                else if (op == ExportProcedure && found.Count > 1) found.RemoveRange(found.Count - 2, 2);
            }
            ReadEntry(code, at, found);
            if (found.Count > 0 && Op(at) == CriticalDone) found.RemoveAt(found.Count - 1);
            // Names of the script's own variables are kept, in order, but not which is which. What is left after the others is theirs.
            var others = new HashSet<string>(Procedures.Select(p => p.Name).Concat(shared), StringComparer.OrdinalIgnoreCase);
            others.UnionWith(NamesUsed());
            List<string> own = AllNames().Where(n => !others.Contains(n)).ToList();
            for (int i = 0; i < found.Count; i++) Globals.Add(new ScriptVariable { Name = own.Count == found.Count ? own[i] : "gvar" + i, First = found[i] });
        }

        private List<string> AllNames()
        {
            var list = new List<string>();
            for (int at = names + 4, end = names + 4 + Int(names); at + 2 <= end; at += 2 + (d[at] << 8 | d[at + 1])) list.Add(Text(at + 2));
            return list;
        }

        /// <summary>Variables of other scripts this one uses.</summary>
        private IEnumerable<string> NamesUsed()
        {
            int from = Procedures.Where(p => p.HasBody).Select(p => p.Body).DefaultIfEmpty(d.Length).Min();
            for (int at = from; at + 1 < d.Length; at += Size(at))
                if ((Op(at) == FetchExternal || Op(at) == StoreExternal) && IsPush(Op(at - 6))) yield return SharedName(Push(at - 6));
        }

        /// <summary>The name of a shared variable stands among the names, not among the texts.</summary>
        private string SharedName(ScriptExpr e) { return Text(names + e.Number); }

        private string Text(int at)
        {
            int end = at;
            while (d[end] != 0) end++;
            return Encoding.GetEncoding(28591).GetString(d, at, end - at);
        }

        private int Op(int at) { return d[at] << 8 | d[at + 1]; }
        private int Int(int at) { return d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]; }
        private static bool IsPush(int op) { return (op & 0x0FFF) == 1 && op != 0x8001; }
        private int Size(int at) { return IsPush(Op(at)) ? 6 : 2; }

        private ScriptExpr Push(int at)
        {
            int op = Op(at), value = Int(at + 2);
            if (op == 0xC001) return new ScriptExpr { Kind = ExprKind.Number, Number = value, At = at };
            if (op == 0xA001) return new ScriptExpr { Kind = ExprKind.Decimal, Decimal = BitConverter.ToSingle(BitConverter.GetBytes(value), 0), At = at };
            // 9801 is a text made while running; in a file both mean a text of the script.
            return new ScriptExpr { Kind = ExprKind.Text, Number = value, Name = texts + value < d.Length ? Text(texts + value) : "", At = at };
        }
    }
}
