using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Makes the mouth movements for a recording, from its words or from the sound alone.</summary>
    public static partial class LipSync
    {
        private const int MaxLength = 40, MinHold = 6, Gap = -1;
        // Weights of the parts of the search, found on lines of the game that were not used for learning.
        internal static float SoundWeight = 0.18f, LengthWeight = 1.2f, CommonWeight = 0.5f, SkipWeight = 3f, Unknown = -1f, Stretch = 0.08f;
        internal static float[] GapCost = { 8f, 2f, 0.5f };
        internal static float SwitchCost = 2f, FillLevel = -1.5f;
        internal static int FillLength = 12;

        private struct State { public int Phoneme; public float Skip, Cost; }

        /// <summary>Samples: mono, 22050 a second. Name: of the sound file, up to 8 letters. Words may be empty.</summary>
        public static LipFile Make(string name, float[] samples, string words)
        {
            var s = new LipSound(samples);
            int[] raw = Steps(s, words);
            var phonemes = new List<byte>();
            var starts = new List<int>();
            for (int t = 0; t < raw.Length; t++)
            {
                if (t > 0 && raw[t] == raw[t - 1]) continue;
                phonemes.Add((byte)raw[t]);
                starts.Add((int)(t * LipSound.Step));
            }
            return LipFile.Build(name, phonemes, starts, samples.Length);
        }

        /// <summary>The sound (0 to 41) of each 10 ms.</summary>
        internal static int[] Steps(LipSound s, string words)
        {
            if (Array.IndexOf(s.Quiet, false) < 0) return new int[s.Count];
            float[] judge = Judge(s);
            List<LipWord> list = LipText.Words(words);
            int[] raw = list.Count > 0 ? Align(s, judge, list) : null;
            return raw == null ? Guess(s, judge) : Settle(s, Early(Fill(s, judge, raw)));
        }

        // Speech that has no words in the text (a cough, a laugh, a word left out) still moves the mouth.
        private static int[] Fill(LipSound s, float[] judge, int[] raw)
        {
            int[] guess = null;
            for (int t = 0; t < raw.Length;)
            {
                int e = t;
                float rest = 0;
                while (e < raw.Length && raw[e] == Gap && !s.Quiet[e]) rest += judge[e++ * LipFile.PhonemeCount];
                if (e - t >= FillLength && rest / (e - t) < FillLevel)
                {
                    guess = guess ?? Guess(s, judge);
                    for (int i = t; i < e; i++) raw[i] = guess[i];
                }
                t = Math.Max(e, t + 1);
            }
            return raw;
        }

        // Lips move a little before they are heard.
        private static int[] Early(int[] raw)
        {
            for (int t = 0; t + 1 < raw.Length; t++) raw[t] = raw[t + 1];
            return raw;
        }

        // Finds the best place for each sound: every sound may be short, long, or left out; between words there may be a pause.
        internal static int[] Align(LipSound s, float[] judge, List<LipWord> words)
        {
            var states = new List<State> { new State { Phoneme = Gap } };
            int real = 0;
            for (int w = 0; w < words.Count; w++)
            {
                foreach (byte p in words[w].Phonemes) { states.Add(new State { Phoneme = p, Skip = Skip[p] * SkipWeight }); real++; }
                int pause = w == words.Count - 1 ? 2 : words[w].Pause;
                states.Add(new State { Phoneme = Gap, Cost = w == words.Count - 1 ? 0 : GapCost[pause] });
            }
            int spoken = 0;
            foreach (bool q in s.Quiet) if (!q) spoken++;
            // More words than anybody can say in this time: they do not belong to this recording.
            if (spoken < real * 2) return null;

            int T = s.Count, S = states.Count;
            float[][] sums = Sums(s, judge);
            int[] mid = Expected(s, states);
            int half = Math.Max(800, Math.Min(T, 1000 + T / 20));
            // Only the window of a sound is ever read, so two rows are enough and need no cleaning.
            float[] enter = new float[T + 1], next = new float[T + 1];
            var back = new ushort[S][];
            var from = new int[S];
            enter[0] = 0;
            int lo = 0, hi = 0;
            for (int i = 0; i < S; i++)
            {
                int nlo = Math.Max(lo, Math.Min(T, mid[i] - half)), nhi = i == S - 1 ? T : Math.Max(nlo, Math.Min(T, mid[i] + half));
                back[i] = new ushort[nhi - nlo + 1];
                from[i] = nlo;
                Place(states[i], sums, enter, next, lo, hi, nlo, nhi, back[i]);
                float[] old = enter;
                enter = next;
                next = old;
                lo = nlo;
                hi = nhi;
            }
            if (enter[T] <= float.MinValue / 2) return null;
            var raw = new int[T];
            for (int i = S - 1, t = T; i >= 0; i--)
            {
                int n = back[i][t - from[i]];
                for (int k = t - n; k < t; k++) raw[k] = states[i].Phoneme;
                t -= n;
            }
            return raw;
        }

        // One sound: from the best score before it to the best score after it, for every time in the window.
        private static void Place(State st, float[][] sums, float[] enter, float[] next, int lo, int hi, int nlo, int nhi, ushort[] back)
        {
            bool gap = st.Phoneme == Gap;
            float[] sum = sums[gap ? LipFile.PhonemeCount : st.Phoneme];
            var cost = new float[MaxLength + 1];
            for (int d = 1; d <= MaxLength; d++)
            {
                if (gap) { cost[d] = st.Cost + (d < 4 ? 3 : 0); continue; }
                float z = ((float)Math.Log(d) - Length[st.Phoneme]) / Spread[st.Phoneme];
                cost[d] = LengthWeight * 0.5f * Math.Min(z * z, 25);
            }
            float loop = gap ? 0 : Stretch, run = float.MinValue;
            int runFrom = 0;
            for (int t = lo; t <= nhi; t++)
            {
                float best = t <= hi && enter[t] > float.MinValue ? enter[t] - (gap ? 0 : st.Skip) : float.MinValue;
                int length = 0;
                for (int d = Math.Max(1, t - hi), last = Math.Min(MaxLength, t - lo); d <= last; d++)
                {
                    if (enter[t - d] == float.MinValue) continue;
                    float v = enter[t - d] + sum[t] - sum[t - d] - cost[d];
                    if (v > best) { best = v; length = d; }
                }
                // Longer than the table: each further step costs the same.
                if (run > float.MinValue) run -= loop;
                int b = t - MaxLength - 1;
                if (b >= lo && b <= hi && enter[b] > float.MinValue)
                {
                    float v = enter[b] - sum[b] - cost[MaxLength] - loop;
                    if (v > run) { run = v; runFrom = b; }
                }
                if (run > float.MinValue && run + sum[t] > best) { best = run + sum[t]; length = t - runFrom; }
                if (t < nlo) continue;
                next[t] = best;
                back[t - nlo] = (ushort)length;
            }
        }

        // Running sums of the fit of each sound; the last row is for pauses, which may also hold noise nobody wrote down.
        private static float[][] Sums(LipSound s, float[] judge)
        {
            const int n = LipFile.PhonemeCount;
            var o = new float[n + 1][];
            for (int p = 0; p <= n; p++) o[p] = new float[s.Count + 1];
            for (int t = 0; t < s.Count; t++)
            {
                for (int p = 0; p < n; p++)
                {
                    float v = SoundWeight * (judge[t * n + p] - CommonWeight * Common[p]);
                    if (s.Quiet[t]) v -= p == 0 ? 0 : 2;
                    o[p][t + 1] = o[p][t] + v;
                }
                float rest = SoundWeight * (judge[t * n] - CommonWeight * Common[0]);
                o[n][t + 1] = o[n][t] + (s.Quiet[t] ? Math.Max(rest, 0.5f) : Math.Max(rest, Unknown));
            }
            return o;
        }

        // Where each sound would be if speech ran evenly: the search looks around it.
        private static int[] Expected(LipSound s, List<State> states)
        {
            double all = 0, at = 0;
            foreach (State st in states) all += st.Phoneme == Gap ? 0 : Math.Exp(Length[st.Phoneme]);
            var times = new List<int>();
            for (int t = 0; t < s.Count; t++) if (!s.Quiet[t]) times.Add(t);
            var o = new int[states.Count];
            for (int i = 0; i < o.Length; i++)
            {
                at += states[i].Phoneme == Gap ? 0 : Math.Exp(Length[states[i].Phoneme]);
                o[i] = times.Count == 0 ? 0 : times[Math.Min(times.Count - 1, (int)(at / Math.Max(1, all) * times.Count))];
            }
            return o;
        }
    }
}
