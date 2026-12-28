using System;

namespace OFFalloutEditor
{
    public static partial class LipSync
    {
        // Without words: the likeliest mouth from the sound alone.
        private static int[] Guess(LipSound s, float[] judge)
        {
            const int n = LipFile.PhonemeCount, m = LipFile.MouthCount;
            var fit = new float[s.Count * m];
            for (int t = 0; t < s.Count; t++)
            {
                var sum = new double[m];
                for (int p = 0; p < n; p++) sum[LipFile.MouthOf(p)] += Math.Exp(judge[t * n + p]);
                for (int k = 0; k < m; k++) fit[t * m + k] = (float)Math.Log(sum[k] + 1e-4);
            }
            int[] mouth = Hold(s, fit, SwitchCost);
            var o = new int[s.Count];
            for (int t = 0; t < s.Count;)
            {
                int e = t;
                while (e < s.Count && mouth[e] == mouth[t]) e++;
                int best = 0;
                double most = double.MinValue;
                for (int p = 0; p < n; p++)
                {
                    if (LipFile.MouthOf(p) != mouth[t]) continue;
                    double v = 0;
                    for (int k = t; k < e; k++) v += judge[k * n + p];
                    if (v > most) { most = v; best = p; }
                }
                for (; t < e; t++) o[t] = best;
            }
            return o;
        }

        // Takes away mouths that are too short to be seen, but keeps closed lips and teeth on the lip before others.
        private static int[] Settle(LipSound s, int[] raw)
        {
            const int m = LipFile.MouthCount;
            var fit = new float[s.Count * m];
            for (int t = 0; t < s.Count; t++)
            {
                int k = LipFile.MouthOf(raw[t]);
                fit[t * m + k] = k == 6 || k == 4 ? 2 : 1;
            }
            int[] mouth = Hold(s, fit, 0.01f);
            var o = new int[s.Count];
            for (int t = 0; t < s.Count; t++)
            {
                // Stays -1 when only the search for the best row wanted this mouth: at rest.
                o[t] = -1;
                for (int d = 0; d < s.Count && o[t] < 0; d++)
                {
                    if (t - d >= 0 && LipFile.MouthOf(raw[t - d]) == mouth[t]) o[t] = Math.Max(0, raw[t - d]);
                    else if (t + d < s.Count && LipFile.MouthOf(raw[t + d]) == mouth[t]) o[t] = Math.Max(0, raw[t + d]);
                    else if (t - d < 0 && t + d >= s.Count) break;
                }
                o[t] = Math.Max(0, o[t]);
            }
            return o;
        }

        // The best row of mouths in which each one stays for at least MinHold steps; pauses are always at rest.
        private static int[] Hold(LipSound s, float[] fit, float change)
        {
            const int m = LipFile.MouthCount;
            int T = s.Count;
            var sum = new double[(T + 1) * m];
            for (int t = 0; t < T; t++)
                for (int k = 0; k < m; k++) sum[(t + 1) * m + k] = sum[t * m + k] + fit[t * m + k] + (s.Quiet[t] && k == 0 ? 30 : 0);
            var best = new double[(T + 1) * m];
            var from = new int[(T + 1) * m];
            var top = new int[T + 1];
            for (int t = 1; t <= T; t++)
            {
                for (int k = 0; k < m; k++)
                {
                    int i = t * m + k, b = Math.Max(0, t - MinHold);
                    // Go on with the same mouth, or start it MinHold steps ago.
                    double v = double.MinValue / 4;
                    if (t >= MinHold || t == T) { v = best[b * m + top[b]] - (b > 0 ? change : 0) + sum[i] - sum[b * m + k]; from[i] = b; }
                    if (t > MinHold)
                    {
                        double stay = best[i - m] + sum[i] - sum[i - m];
                        if (stay >= v) { v = stay; from[i] = from[i - m]; }
                    }
                    best[i] = v;
                }
                for (int k = 1; k < m; k++) if (best[t * m + k] > best[t * m + top[t]]) top[t] = k;
            }
            var o = new int[T];
            for (int t = T; t > 0;)
            {
                int k = top[t], b = from[t * m + k];
                for (int i = b; i < t; i++) o[i] = k;
                t = b;
            }
            return o;
        }
    }
}
