using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What the numbers in the code stand for. A part of a script can only be moved when its addresses are known.</summary>
    public sealed partial class ScriptCode
    {
        internal enum Mark { Address, Procedure, Global, Name }

        /// <summary>Numbers that are more than a number, by their place in the file.</summary>
        internal readonly Dictionary<int, Mark> Marks = new Dictionary<int, Mark>();
        /// <summary>Where the code starts, and where the first values of the script's variables end.</summary>
        internal int CodeStart, VariablesEnd;
        internal byte[] Data { get { return d; } }
        internal int Names { get { return names; } }
        internal int Texts { get { return texts; } }
        internal int OpAt(int at) { return Op(at); }
        internal int IntAt(int at) { return Int(at); }
        internal int SizeAt(int at) { return Size(at); }
        internal static bool Pushes(int op) { return IsPush(op); }
        internal string TextAt(int offset) { return Text(texts + offset); }
        internal string NameAt(int offset) { return Text(names + offset); }

        private ScriptExpr Is(Mark mark, ScriptExpr e)
        {
            if (e.At > 0) Marks[e.At] = mark;
            return e;
        }

        /// <summary>Finds what comes behind the variables: the call that starts the script.</summary>
        private void ReadEntry(int code, int at, List<ScriptExpr> found)
        {
            CodeStart = code;
            // The last number belongs to that call, not to a variable.
            VariablesEnd = found.Count > 0 && Op(at - 6) == 0xC001 ? at - 6 : at;
            if (Op(at) == CriticalDone) at += 2;
            if (Op(at) == Jump) Marks[at - 6] = Mark.Address;
            else if (Op(at) == 0xC001 && Op(at + 6) == Jump) Marks[at] = Mark.Address;
        }

        /// <summary>Every jump takes one address. When the counts differ, a number was missed, and the code cannot be moved safely.</summary>
        internal void CheckMarks()
        {
            ScriptProcedure bad = Unread.FirstOrDefault();
            if (bad != null) throw new InvalidDataException("The procedure " + bad.Name + " of this script cannot be read: " + bad.Problem + ".");
            int jumps = 0;
            for (int at = CodeStart; at + 1 < d.Length; at += Size(at))
            {
                int op = Op(at);
                if (op == Jump || op == If || op == While || op == DToA && Op(at + 2) != SwapA) jumps++;
            }
            int known = Marks.Values.Count(m => m == Mark.Address);
            if (jumps != known) throw new InvalidDataException("This script has " + jumps + " jumps, but only " + known + " could be followed. Its nodes cannot be replaced one by one.");
        }
    }
}
