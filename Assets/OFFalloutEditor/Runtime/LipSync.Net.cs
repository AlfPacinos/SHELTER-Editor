using System;
using System.Globalization;

namespace OFFalloutEditor
{
    public static partial class LipSync
    {
        // A small table machine: measurements around a step -> how likely each of the 42 sounds is.
        internal const int Hidden = 56, Inputs = LipSound.Size * 5;
        internal static readonly int[] Around = { -8, -4, 0, 4, 8 };
        internal static float[] First, Second;
        internal static float[] Common = new float[LipFile.PhonemeCount], Length = new float[LipFile.PhonemeCount];
        internal static float[] Spread = new float[LipFile.PhonemeCount], Skip = new float[LipFile.PhonemeCount];

        static LipSync() { Unpack(); }

        internal static void Input(LipSound s, int t, float[] x)
        {
            for (int a = 0, o = 0; a < Around.Length; a++)
            {
                int p = Math.Max(0, Math.Min(s.Count - 1, t + Around[a])) * LipSound.Size;
                for (int k = 0; k < LipSound.Size; k++) x[o++] = s.Values[p + k];
            }
        }

        /// <summary>For each step and sound the logarithm of its likelihood, one row of 42 for each step.</summary>
        internal static float[] Judge(LipSound s)
        {
            const int n = LipFile.PhonemeCount;
            var o = new float[s.Count * n];
            float[] x = new float[Inputs], h = new float[Hidden];
            for (int t = 0; t < s.Count; t++)
            {
                Input(s, t, x);
                Forward(First, Second, x, h, o, t * n);
            }
            return o;
        }

        internal static void Forward(float[] first, float[] second, float[] x, float[] h, float[] o, int at)
        {
            const int n = LipFile.PhonemeCount;
            for (int j = 0, w = 0; j < Hidden; j++)
            {
                float v = 0;
                for (int i = 0; i < Inputs; i++) v += first[w++] * x[i];
                v += first[w++];
                h[j] = (float)Math.Tanh(v);
            }
            double max = double.MinValue, sum = 0;
            for (int k = 0, w = 0; k < n; k++)
            {
                float v = 0;
                for (int j = 0; j < Hidden; j++) v += second[w++] * h[j];
                v += second[w++];
                o[at + k] = v;
                max = Math.Max(max, v);
            }
            for (int k = 0; k < n; k++) sum += Math.Exp(o[at + k] - max);
            float all = (float)(max + Math.Log(sum));
            for (int k = 0; k < n; k++) o[at + k] = Math.Max(-12, o[at + k] - all);
        }

        private static void Unpack()
        {
            First = Bytes(firstText, firstScale);
            Second = Bytes(secondText, secondScale);
            string[] rows = sounds.Split(';');
            for (int i = 0; i < rows.Length; i++)
            {
                string[] c = rows[i].Split(' ');
                Common[i] = Number(c[0]);
                Length[i] = Number(c[1]);
                Spread[i] = Number(c[2]);
                Skip[i] = Number(c[3]);
            }
        }

        private static float Number(string s) { return int.Parse(s, CultureInfo.InvariantCulture) / 100f; }

        private static float[] Bytes(string text, float scale)
        {
            byte[] b = Convert.FromBase64String(text);
            var o = new float[b.Length];
            for (int i = 0; i < b.Length; i++)
            {
                // Small numbers keep more detail than large ones.
                float v = (sbyte)b[i] / 127f;
                o[i] = v * Math.Abs(v) * scale;
            }
            return o;
        }
    }
}
