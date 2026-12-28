using System;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>Simple measurements of a recording for each 10 ms: loudness, spectral shape, voicing, zero crossings.</summary>
    public sealed class LipSound
    {
        public const int Rate = 22050, Size = 15;
        public const double Step = Rate / 100.0;
        public const int MaxSeconds = 600;
        private const int Window = 512, Bands = 18, Shapes = 11;

        public readonly int Count;
        /// <summary>Count times Size numbers.</summary>
        public readonly float[] Values;
        /// <summary>Loudness of each step in decibels, 0 is the loudest speech of the recording.</summary>
        public readonly float[] Loud;
        /// <summary>Steps that belong to a pause: quiet for at least a tenth of a second.</summary>
        public readonly bool[] Quiet;
        public readonly float QuietLevel;

        private static readonly float[] hann = MakeWindow();
        private static readonly int[] edges = MakeEdges();

        public LipSound(float[] samples)
        {
            if (samples == null || samples.Length < 64) throw new InvalidDataException("The recording is empty.");
            if (samples.Length > MaxSeconds * Rate) throw new InvalidDataException("The recording is longer than ten minutes.");
            Count = (int)Math.Ceiling(samples.Length / Step);
            Values = new float[Count * Size];
            Loud = new float[Count];
            Quiet = new bool[Count];
            float[] re = new float[Window], im = new float[Window];
            var band = new double[Bands];
            for (int t = 0; t < Count; t++)
            {
                Measure(samples, (int)((t + 0.5) * Step) - Window / 2, re, im, band, t);
            }
            // Loudest speech and floor of noise of this recording.
            var sorted = (float[])Loud.Clone();
            Array.Sort(sorted);
            // In a long recording with little speech the first number would be the noise, so the loudest tenth of a second counts too.
            float top = Math.Max(sorted[(int)((Count - 1) * 0.95)], sorted[Math.Max(0, Count - 10)] - 15);
            float floor = Math.Max(top - 65, sorted[(int)((Count - 1) * 0.03)]);
            QuietLevel = Math.Max(-38, Math.Min(-22, (floor - top) + 9));
            if (top < -80) { Silence(); return; }
            var mean = new double[Shapes];
            int speech = 0;
            for (int t = 0; t < Count; t++)
            {
                Loud[t] = Math.Max(-65, Loud[t] - top);
                if (Loud[t] < -25) continue;
                speech++;
                for (int k = 0; k < Shapes; k++) mean[k] += Values[t * Size + k];
            }
            for (int t = 0; t < Count; t++)
            {
                int o = t * Size;
                for (int k = 0; k < Shapes; k++) Values[o + k] = (float)(Values[o + k] - mean[k] / Math.Max(1, speech));
                Values[o + Shapes] = (Loud[t] + 20) / 15;
                Values[o + Shapes + 1] = Math.Min(3, (Loud[t] - (floor - top)) / 15) - 1.5f;
            }
            FindQuiet().CopyTo(Quiet, 0);
        }

        // Nothing to hear in the whole recording.
        private void Silence()
        {
            for (int t = 0; t < Count; t++) { Quiet[t] = true; Loud[t] = -65; }
            Array.Clear(Values, 0, Values.Length);
        }

        private bool[] FindQuiet()
        {
            var q = new bool[Count];
            for (int t = 0; t < Count;)
            {
                int e = t;
                while (e < Count && Loud[e] < QuietLevel) e++;
                if (e - t >= 10 || e > t && (t == 0 || e == Count)) for (int i = t; i < e; i++) q[i] = true;
                t = e + 1;
            }
            return q;
        }

        private void Measure(float[] s, int at, float[] re, float[] im, double[] band, int t)
        {
            double sum = 0, power = 0;
            for (int i = 0; i < Window; i++)
            {
                float v = at + i >= 0 && at + i < s.Length ? s[at + i] : 0;
                if (float.IsNaN(v) || v > 4 || v < -4) v = 0;
                re[i] = v;
                sum += v;
            }
            float mean = (float)(sum / Window), last = 0;
            int cross = 0;
            for (int i = 0; i < Window; i++)
            {
                float v = re[i] - mean;
                if (v > 0.0005f && last < 0 || v < -0.0005f && last > 0) cross++;
                if (v > 0.0005f || v < -0.0005f) last = v;
                re[i] = v * hann[i];
                power += re[i] * re[i];
                im[i] = 0;
            }
            Loud[t] = (float)(10 * Math.Log10(power / Window + 1e-9));
            Fourier(re, im);
            // The power spectrum gives the bands, its own transform the voicing.
            Array.Clear(band, 0, Bands);
            for (int i = 0; i <= Window / 2; i++)
            {
                float p = re[i] * re[i] + im[i] * im[i];
                re[i] = p;
                if (i > 0) re[Window - i == Window ? 0 : Window - i] = p;
                im[i] = 0;
                if (i > 0) im[Window - i] = 0;
            }
            for (int b = 0; b < Bands; b++)
            {
                int lo = edges[b], mid = edges[b + 1], hi = edges[b + 2];
                for (int i = lo; i < hi; i++)
                    band[b] += re[i] * (i < mid ? (i - lo + 1.0) / (mid - lo + 1) : (hi - i) / (double)(hi - mid));
                band[b] = Math.Log(band[b] + 1e-5);
            }
            int o = t * Size;
            for (int k = 0; k < Shapes; k++)
            {
                double c = 0;
                for (int b = 0; b < Bands; b++) c += band[b] * Math.Cos(Math.PI * (k + 1) * (b + 0.5) / Bands);
                Values[o + k] = (float)(c / Bands * (1 + k * 0.25));
            }
            // Above 2 kHz there is little voice: leave it out.
            for (int i = 47; i <= Window - 47; i++) re[i] = 0;
            Fourier(re, im);
            float best = 0;
            for (int lag = Rate / 400; lag < Rate / 75; lag++) best = Math.Max(best, re[lag] / (1 - lag / (float)Window));
            Values[o + Shapes + 2] = re[0] > 1e-6f ? Math.Min(1.2f, best / re[0]) * 3 - 1.5f : -1.5f;
            Values[o + Shapes + 3] = (float)(Math.Sqrt(cross / (double)Window) * 5 - 1.5);
        }

        private static float[] MakeWindow()
        {
            var w = new float[Window];
            for (int i = 0; i < Window; i++) w[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * (i + 0.5) / Window));
            return w;
        }

        // Bands as the ear hears them, from 100 to 8000 Hz.
        private static int[] MakeEdges()
        {
            var e = new int[Bands + 2];
            double lo = 1127 * Math.Log(1 + 100 / 700.0), hi = 1127 * Math.Log(1 + 8000 / 700.0);
            for (int i = 0; i < e.Length; i++)
            {
                double hz = 700 * (Math.Exp((lo + (hi - lo) * i / (e.Length - 1)) / 1127) - 1);
                e[i] = (int)Math.Round(hz * Window / Rate);
                if (i > 0 && e[i] <= e[i - 1]) e[i] = e[i - 1] + 1;
            }
            return e;
        }

        private static void Fourier(float[] re, float[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i >= j) continue;
                float r = re[i], m = im[i];
                re[i] = re[j]; im[i] = im[j];
                re[j] = r; im[j] = m;
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double a = -2 * Math.PI / len;
                float wr = (float)Math.Cos(a), wi = (float)Math.Sin(a);
                for (int i = 0; i < n; i += len)
                {
                    float cr = 1, ci = 0;
                    for (int k = i; k < i + len / 2; k++)
                    {
                        int q = k + len / 2;
                        float xr = re[q] * cr - im[q] * ci, xi = re[q] * ci + im[q] * cr;
                        re[q] = re[k] - xr; im[q] = im[k] - xi;
                        re[k] += xr; im[k] += xi;
                        float nr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nr;
                    }
                }
            }
        }
    }
}
