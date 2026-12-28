using System;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>Writes the game's .acm sound from 16 bit mono samples. Never makes a value that is too big for the game's decoder.</summary>
    public static partial class AcmWriter
    {
        /// <summary>The game's own speech has 4. One more bit is about 6 dB less noise.</summary>
        public const double DefaultBits = 4.5;
        public const int MaxSamples = 60 * 60 * 22050;

        private const int Level = 7, Cols = 1 << Level, Rows = 16, Block = Rows * Cols;
        private const int MaxValue = 32767;
        // steps smaller than this part of the loudness only make the file bigger
        private const double FinestStep = 0.004, CoarsestStep = 0.5;

        /// <summary>samples: mono; they should start silent, because the format cannot start at full loudness.
        /// bits: wanted size of one sample. Clear or silent sounds get smaller files.</summary>
        public static byte[] Write(short[] samples, int rate = 22050, double bits = DefaultBits)
        {
            if (samples == null || samples.Length == 0) throw new InvalidDataException("There is no sound to write.");
            if (samples.Length > MaxSamples) throw new InvalidDataException("The sound is too long.");
            if (rate < 4096 || rate > 65535) throw new InvalidDataException("The .acm format cannot hold this sample rate.");
            if (!(bits >= 1 && bits <= 12)) throw new ArgumentOutOfRangeException(nameof(bits));
            int blocks = (samples.Length + Block - 1) / Block;
            double[] weight = Weights(samples, blocks);
            var q = new int[blocks * Block];
            var steps = new int[blocks];
            var gain = new double[blocks];
            Array.Fill(gain, 1);
            double size = 0;
            // too loud places get a little less loud, until nothing in the game's decoder goes over 16 bit
            for (int turn = 1; ; turn++)
            {
                double[] bands = Split(samples, blocks, gain);
                bool good = Lower(gain, b => TopValue(bands, b), 32000, turn);
                if (good)
                {
                    if (size == 0) size = FindStep(bands, weight, bits);
                    Quantize(bands, weight, size, steps, q);
                    int[] sound = Decode(q, steps);
                    good = Lower(gain, b => TopSample(sound, b, samples.Length), MaxValue, turn);
                }
                if (good) break;
                // hardly ever needed; makes sure that this ends
                if (turn > 10) for (int b = 0; b < blocks; b++) gain[b] *= 0.7;
            }
            return Pack(q, steps, samples.Length, rate);
        }

        private static bool Lower(double[] gain, Func<int, double> top, double limit, int turn)
        {
            bool good = true;
            for (int b = 0; b < gain.Length; b++)
            {
                double v = top(b);
                if (v <= limit) continue;
                good = false;
                gain[b] *= Math.Min(1 - 0.005 * turn, limit * 0.998 / v);
            }
            return good;
        }

        private static double TopValue(double[] bands, int block)
        {
            double top = 0;
            for (int i = block * Block; i < (block + 1) * Block; i++) top = Math.Max(top, Math.Abs(bands[i]));
            return top;
        }

        // 32768 stands for a sample that is too low
        private static double TopSample(int[] sound, int block, int count)
        {
            int top = 0;
            for (int i = block * Block; i < Math.Min(count, (block + 1) * Block); i++) top = Math.Max(top, sound[i] < 0 ? -sound[i] - 1 : sound[i]);
            return top;
        }

        // Undoes the decoder's seven steps, the last one first. Values stand as the decoder wants them: row * 128 + band.
        private static double[] Split(short[] samples, int blocks, double[] gain)
        {
            // one more block after the end, so that the last samples come out right
            var v = new double[(blocks + 1) * Block];
            for (int b = 0; b < blocks; b++)
            {
                double g0 = Math.Min(gain[Math.Max(0, b - 1)], gain[b]), g1 = Math.Min(gain[Math.Min(blocks - 1, b + 1)], gain[b]);
                int from = b * Block, to = Math.Min(samples.Length, from + Block);
                for (int i = from; i < to; i++) v[i] = samples[i] * Cols * (g0 + (g1 - g0) * (i - from) / Block);
            }
            // the sound fades after its end: a hard edge there would cost quality
            double last = v[samples.Length - 1];
            for (int i = samples.Length, k = 0; i < v.Length && k < 512; i++, k++) v[i] = last * (0.5 + 0.5 * Math.Cos(Math.PI * k / 512));
            int half = v.Length / 2;
            double[] even = new double[half + 1], odd = new double[half + 1], low = new double[half], high = new double[half], c = new double[half];
            for (int i = 0; i < half; i++) c[i] = 1 / (6 - (i > 0 ? c[i - 1] : 0));
            for (int skip = 1; skip < Cols; skip *= 2)
            {
                int n = half / skip;
                for (int start = 0; start < skip; start++)
                {
                    for (int i = 0, p = start; i < n; i++, p += 2 * skip) { even[i] = v[p]; odd[i] = v[p + skip]; }
                    even[n] = odd[n] = 0;
                    for (int i = 0; i < n; i++)
                    {
                        low[i] = even[i] + even[i + 1] + 2 * odd[i];
                        high[i] = 2 * even[i + 1] - odd[i] - odd[i + 1];
                    }
                    Solve(low, c, n);
                    Solve(high, c, n);
                    for (int i = 0, p = start; i < n; i++, p += 2 * skip) { v[p] = low[i]; v[p + skip] = high[i]; }
                }
            }
            return v;
        }

        // u[i - 1] + 6 u[i] + u[i + 1] = v[i]
        private static void Solve(double[] v, double[] c, int n)
        {
            v[0] *= c[0];
            for (int i = 1; i < n; i++) v[i] = (v[i] - v[i - 1]) * c[i];
            for (int i = n - 2; i >= 0; i--) v[i] -= c[i] * v[i + 1];
        }

        // How much noise each block may have. A block that is partly quiet gets less, or the noise would be heard before a word.
        private static double[] Weights(short[] samples, int blocks)
        {
            const int Part = 256;
            var weight = new double[blocks];
            for (int b = 0; b < blocks; b++)
            {
                double sum = 0;
                for (int part = 0; part < Block / Part; part++)
                {
                    double e = 0;
                    int from = b * Block + part * Part, to = Math.Min(samples.Length, from + Part);
                    for (int i = from; i < to; i++) e += (double)samples[i] * samples[i];
                    sum += Math.Log(e / Part + 400);
                }
                weight[b] = Math.Exp(sum / (Block / Part) * 0.5 * Follow);
            }
            return weight;
        }

        private const double Follow = 0.5;

        private static int StepOf(double size, double weight)
        {
            return (int)Math.Max(1, Math.Min(MaxValue, Math.Round(size * weight)));
        }

        // The step size that gives the wanted number of bits.
        private static double FindStep(double[] bands, double[] weight, double bits)
        {
            double loud = 0;
            foreach (double w in weight) loud = Math.Max(loud, w);
            // the loudest block's own loudness, brought to the scale of the weights
            double unit = Math.Pow(loud, 1 / Follow) / loud;
            double lo = Math.Log(FinestStep * unit), hi = Math.Log(CoarsestStep * unit), wanted = bits * weight.Length * Block;
            var column = new int[Rows];
            for (int turn = 0; turn < 12; turn++)
            {
                double mid = (lo + hi) / 2, size = Math.Exp(mid);
                long sum = 14 * 8;
                for (int b = 0; b < weight.Length && sum <= wanted; b++)
                {
                    int step = StepOf(size, weight[b]);
                    sum += 20;
                    for (int c = 0; c < Cols; c++)
                    {
                        Column(bands, b * Block + c, step, column, 0, 1);
                        sum += 5 + BestFormat(column, 0, 1, out _);
                    }
                }
                if (sum > wanted) lo = mid; else hi = mid;
            }
            return Math.Exp(hi);
        }

        private static void Column(double[] bands, int from, int step, int[] to, int at, int stride)
        {
            double k = 1.0 / step;
            int limit = MaxValue / step;
            for (int r = 0; r < Rows; r++, from += Cols, at += stride)
            {
                double v = bands[from] * k;
                int n = v < 0 ? -(int)(0.5 - v) : (int)(v + 0.5);
                to[at] = n > limit ? limit : n < -limit ? -limit : n;
            }
        }

        private static void Quantize(double[] bands, double[] weight, double size, int[] steps, int[] q)
        {
            for (int b = 0; b < steps.Length; b++)
            {
                steps[b] = StepOf(size, weight[b]);
                for (int c = 0; c < Cols; c++) Column(bands, b * Block + c, steps[b], q, b * Block + c, Cols);
            }
        }

        // The same sums as in the game's decoder.
        private static int[] Decode(int[] q, int[] steps)
        {
            var s = new int[q.Length];
            for (int i = 0; i < s.Length; i++) s[i] = q[i] * steps[i / Block];
            for (int skip = Cols / 2; skip > 0; skip /= 2)
            {
                for (int start = 0; start < skip; start++)
                {
                    int a = 0, b = 0;
                    for (int p = start; p < s.Length; p += 2 * skip)
                    {
                        int x = s[p], y = s[p + skip];
                        s[p] = 2 * b + a + x;
                        s[p + skip] = 2 * x - b - y;
                        a = x;
                        b = y;
                    }
                }
                if (skip == Cols / 2) for (int p = 0; p < s.Length; p += skip) s[p]++;
            }
            for (int i = 0; i < s.Length; i++) s[i] >>= Level;
            return s;
        }
    }
}
