using System;

namespace OFFalloutEditor
{
    public static partial class AcmWriter
    {
        // Bits that one column (16 values of one band) needs in the best of the game's formats.
        private static int BestFormat(int[] q, int at, int stride, out int format)
        {
            int lo = 0, hi = 0, ones = 0, more = 0, lone = 0, pairs = 0;
            bool open = false;
            for (int r = 0; r < Rows; r++, at += stride)
            {
                int v = q[at];
                if (v == 0)
                {
                    if (open) { pairs++; lone--; open = false; } else { lone++; open = true; }
                    continue;
                }
                open = false;
                if (v < lo) lo = v; else if (v > hi) hi = v;
                if (v == 1 || v == -1) ones++; else more++;
            }
            int big = Math.Max(-lo, hi);
            format = 0;
            if (big == 0) return 0;
            int zeros = lone + 2 * pairs, used = ones + more;
            // a single zero in the last row takes one bit, the others two
            int runs = pairs + 2 * lone - (open ? 1 : 0);
            int best = int.MaxValue;
            if (big <= 1)
            {
                Try(17, runs + 3 * used, ref best, ref format);
                Try(18, zeros + 2 * used, ref best, ref format);
                Try(19, (Rows + 2) / 3 * 5, ref best, ref format);
            }
            else if (big <= 2)
            {
                Try(20, runs + 4 * used, ref best, ref format);
                Try(21, zeros + 3 * used, ref best, ref format);
                Try(22, (Rows + 2) / 3 * 7, ref best, ref format);
            }
            if (big == 2 || big == 3)
            {
                Try(23, runs + 4 * ones + 5 * more, ref best, ref format);
                Try(24, zeros + 3 * ones + 4 * more, ref best, ref format);
            }
            if (big == 3 || big == 4)
            {
                Try(26, runs + 5 * used, ref best, ref format);
                Try(27, zeros + 4 * used, ref best, ref format);
            }
            if (big <= 5) Try(29, (Rows + 1) / 2 * 7, ref best, ref format);
            int plain = Math.Max(3, BitLength(Math.Max(hi, -lo - 1)) + 1);
            Try(plain, Rows * plain, ref best, ref format);
            return best;
        }

        private static void Try(int format, int bits, ref int best, ref int chosen)
        {
            if (bits >= best) return;
            best = bits;
            chosen = format;
        }

        private static int BitLength(int v)
        {
            int n = 0;
            for (; v > 0; v >>= 1) n++;
            return n;
        }

        private static byte[] Pack(int[] q, int[] steps, int count, int rate)
        {
            var w = new BitWriter(q.Length);
            w.Put(0x01032897, 32);
            w.Put((uint)count, 32);
            // all of the game's speech says 2 here, though it is mono; the game does not read it for speech
            w.Put(2, 16);
            w.Put((uint)rate, 16);
            w.Put(Level | Rows << 4, 16);
            var column = new int[Rows];
            for (int b = 0; b < steps.Length; b++)
            {
                int top = 1;
                for (int i = b * Block; i < (b + 1) * Block; i++) top = Math.Max(top, Math.Abs(q[i]));
                w.Put((uint)BitLength(top), 4);
                w.Put((uint)steps[b], 16);
                for (int c = 0; c < Cols; c++)
                {
                    for (int r = 0; r < Rows; r++) column[r] = q[b * Block + r * Cols + c];
                    BestFormat(column, 0, 1, out int format);
                    w.Put((uint)format, 5);
                    if (format >= 3 && format <= 16) foreach (int v in column) w.Put((uint)(v + (1 << (format - 1))), format);
                    else if (format == 19) PutGroups(w, column, 3, 3, 5);
                    else if (format == 22) PutGroups(w, column, 5, 3, 7);
                    else if (format == 29) PutGroups(w, column, 11, 2, 7);
                    else if (format != 0) PutRuns(w, column, format);
                }
            }
            return w.Done();
        }

        // two or three values as digits of one number
        private static void PutGroups(BitWriter w, int[] column, int digits, int size, int bits)
        {
            for (int r = 0; r < Rows; r += size)
            {
                int n = 0;
                for (int k = size - 1; k >= 0; k--) n = n * digits + (r + k < Rows ? column[r + k] + digits / 2 : 0);
                w.Put((uint)n, bits);
            }
        }

        // short codes for zeros; formats 17, 20, 23 and 26 also have one for two zeros
        private static void PutRuns(BitWriter w, int[] column, int format)
        {
            bool pairs = format == 17 || format == 20 || format == 23 || format == 26;
            for (int r = 0; r < Rows; r++)
            {
                int v = column[r];
                if (v == 0)
                {
                    if (!pairs) w.Put(0, 1);
                    else if (r + 1 >= Rows) w.Put(0, 1);
                    else if (column[r + 1] == 0) { w.Put(0, 1); r++; }
                    else w.Put(1, 2);
                    continue;
                }
                if (pairs) w.Put(3, 2); else w.Put(1, 1);
                if (format <= 18) w.Put(v > 0 ? 1u : 0, 1);
                else if (format <= 21) w.Put((uint)(v < 0 ? v + 2 : v + 1), 2);
                else if (format >= 26) w.Put((uint)(v < 0 ? v + 4 : v + 3), 3);
                else if (v == 1 || v == -1) w.Put(v > 0 ? 2u : 0, 2);
                else w.Put(1 | (uint)(v < 0 ? v + 3 : v) << 1, 3);
            }
        }

        private sealed class BitWriter
        {
            private byte[] data;
            private int size, held;
            private ulong hold;

            public BitWriter(int capacity) { data = new byte[capacity + 64]; }

            public void Put(uint value, int bits)
            {
                hold |= (ulong)value << held;
                held += bits;
                if (size + 8 > data.Length) Array.Resize(ref data, data.Length * 2);
                for (; held >= 8; held -= 8, hold >>= 8) data[size++] = (byte)hold;
            }

            public byte[] Done()
            {
                if (held > 0) data[size++] = (byte)hold;
                Array.Resize(ref data, size);
                return data;
            }
        }
    }
}
