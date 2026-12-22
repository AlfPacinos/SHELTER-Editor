using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Reads and changes the talking head in a compiled script (.int). The game takes it from the script's start_gdialog call,
    /// whose last two values are the head and the background. Values are changed in place, so nothing else in the file moves.
    /// </summary>
    public static class ScriptHead
    {
        private const int Push = 0xC001, Negate = 0x8046, FetchGlobal = 0x8012, FetchLocal = 0x8032, StartDialog = 0x80DE, Noop = 0x8000;

        /// <summary>One value given to the call: a plain number, or something the script works out itself.</summary>
        private struct Arg { public int At, Tail, Value; public bool Fixed; }

        public sealed class Call { public int Head, Background; public bool HeadFixed, BackgroundFixed; internal int HeadAt, HeadTail, BackAt, BackTail; }

        /// <summary>Every place where the script opens the dialogue window.</summary>
        public static List<Call> Find(byte[] d)
        {
            var calls = new List<Call>();
            for (int k = 14; d != null && k + 1 < d.Length; k++)
            {
                if (Op(d, k) != StartDialog || !ReadArg(d, k, out Arg back) || !ReadArg(d, back.At, out Arg head)) continue;
                calls.Add(new Call { Head = head.Value, HeadFixed = head.Fixed, HeadAt = head.At, HeadTail = head.Tail, Background = back.Value, BackgroundFixed = back.Fixed, BackAt = back.At, BackTail = back.Tail });
            }
            return calls;
        }

        /// <summary>A copy of the script with another head and background, or null when no call has a head that can be changed.</summary>
        public static byte[] Set(byte[] data, int head, int background)
        {
            List<Call> calls = Find(data).Where(c => c.HeadFixed).ToList();
            if (calls.Count == 0) return null;
            var copy = (byte[])data.Clone();
            foreach (Call c in calls)
            {
                Write(copy, c.HeadAt, c.HeadTail, head);
                if (c.BackgroundFixed) Write(copy, c.BackAt, c.BackTail, background);
            }
            return copy;
        }

        private static bool ReadArg(byte[] d, int end, out Arg a)
        {
            a = new Arg { Fixed = true };
            if (end < 6) return false;
            int last = Op(d, end - 2);
            if (end >= 8 && Op(d, end - 8) == Push && (last == Negate || last == FetchGlobal || last == FetchLocal || last == Noop))
            {
                a.At = end - 8;
                a.Tail = 2;
                a.Fixed = last == Negate || last == Noop;
                a.Value = last == Negate ? -Int(d, a.At + 2) : Int(d, a.At + 2);
                return true;
            }
            if (Op(d, end - 6) != Push) return false;
            a.At = end - 6;
            a.Value = Int(d, a.At + 2);
            return true;
        }

        private static void Write(byte[] d, int at, int tail, int value)
        {
            for (int i = 0; i < 4; i++) d[at + 2 + i] = (byte)(value >> (24 - 8 * i));
            // The number is written whole, so a "make it negative" after it becomes "do nothing".
            if (tail == 2) { d[at + 6] = Noop >> 8; d[at + 7] = Noop & 0xFF; }
        }

        private static int Op(byte[] d, int at) { return (d[at] << 8) | d[at + 1]; }
        private static int Int(byte[] d, int at) { return (d[at] << 24) | (d[at + 1] << 16) | (d[at + 2] << 8) | d[at + 3]; }
    }
}
