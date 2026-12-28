using System;

namespace OFFalloutEditor
{
    public sealed partial class WaveSound
    {
        // The filter: a sinc with a Kaiser window. Nothing above the new middle rate comes through (about -90 dB).
        private const int Crossings = 64, Fine = 512;
        private const double Beta = 9, Edge = 0.956;

        /// <summary>The same sound with another sample rate.</summary>
        public WaveSound Resample(int rate)
        {
            if (rate < 1) throw new ArgumentOutOfRangeException(nameof(rate));
            if (rate == Rate || Samples.Length == 0) return new WaveSound((float[])Samples.Clone(), rate);
            int a = Rate, b = rate;
            while (b != 0) { int t = a % b; a = b; b = t; }
            int up = rate / a, down = Rate / a;
            // width of the filter in samples of the old sound
            double cut = Math.Min(1.0, rate / (double)Rate), reach = Crossings / cut;
            int half = (int)Math.Ceiling(reach), taps = 2 * half;
            float[] kernel = Kernel();
            // odd rates need too many different rows: then two of 256 are mixed
            bool exact = (long)up * taps <= 4000000;
            var rows = new float[exact ? up : 257][];
            var result = new float[(int)Math.Max(1, ((long)Samples.Length * up + down - 1) / down)];
            for (int i = 0; i < result.Length; i++)
            {
                long place = (long)i * down;
                int middle = (int)(place / up), phase = (int)(place % up);
                double fine = exact ? phase : phase * 256.0 / up;
                int n = (int)fine;
                float[] row = rows[n] = rows[n] ?? Row(kernel, n / (exact ? (double)up : 256), half, cut);
                int first = middle - half + 1, from = Math.Max(0, -first), to = Math.Min(taps, Samples.Length - first);
                float sum = 0;
                for (int k = from; k < to; k++) sum += Samples[first + k] * row[k];
                result[i] = sum;
                if (exact) continue;
                row = rows[n + 1] = rows[n + 1] ?? Row(kernel, (n + 1) / 256.0, half, cut);
                float next = 0;
                for (int k = from; k < to; k++) next += Samples[first + k] * row[k];
                result[i] = sum + (next - sum) * (float)(fine - n);
            }
            return new WaveSound(result, rate);
        }

        private static float[] Row(float[] kernel, double part, int half, double cut)
        {
            var row = new float[2 * half];
            double sum = 0;
            for (int k = 0; k < row.Length; k++)
            {
                double x = Math.Abs(k - half + 1 - part) * cut * Fine;
                int n = (int)x;
                row[k] = n >= kernel.Length - 1 ? 0 : (float)(kernel[n] + (kernel[n + 1] - kernel[n]) * (x - n));
                sum += row[k];
            }
            for (int k = 0; k < row.Length; k++) row[k] = (float)(row[k] / sum);
            return row;
        }

        private static float[] Kernel()
        {
            var k = new float[Crossings * Fine + 1];
            for (int i = 0; i < k.Length; i++)
            {
                double x = i / (double)Fine, w = x / Crossings, y = Math.PI * x * Edge;
                k[i] = (float)((i == 0 ? 1 : Math.Sin(y) / y) * Bessel(Beta * Math.Sqrt(Math.Max(0, 1 - w * w))) / Bessel(Beta));
            }
            return k;
        }

        private static double Bessel(double x)
        {
            double sum = 1, term = 1;
            for (int n = 1; n < 60; n++)
            {
                term *= x / (2 * n) * (x / (2 * n));
                sum += term;
            }
            return sum;
        }
    }
}
