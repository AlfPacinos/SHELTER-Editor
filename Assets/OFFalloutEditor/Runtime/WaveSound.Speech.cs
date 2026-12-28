using System;
using System.Collections.Generic;
using System.IO;

namespace OFFalloutEditor
{
    public sealed partial class WaveSound
    {
        /// <summary>Middle of the game's own speech, in dB below full scale (half of the files are within 1.2 dB of it).</summary>
        public const double SpeechLevel = -18.6;
        public const double Margin = 0.06;

        private const double Highest = 0.9;

        /// <summary>From the bytes of a .wav to samples for AcmWriter: right rate, no long silence, loud as the game's speech.</summary>
        public static short[] SpeechFromWav(byte[] file)
        {
            return Read(file).ToSpeech().ToPcm();
        }

        public WaveSound ToSpeech()
        {
            return Resample(GameRate).WithoutHum().Trim().Leveled(SpeechLevel);
        }

        /// <summary>Loudness of the parts with speech, 1 = full scale. Quiet parts between the words do not count.</summary>
        public double Loudness()
        {
            double[] e = Energies(Rate / 50);
            if (e.Length == 0) return 0;
            Array.Sort(e);
            // the loudest 0.16 seconds find the speech, even one short word in a long recording
            int first = FirstAbove(e, e[Math.Max((int)((e.Length - 1) * 0.95), e.Length - 8)] * Quiet);
            double top = e[first + (int)((e.Length - 1 - first) * 0.95)], sum = 0;
            first = FirstAbove(e, top * Quiet);
            // a knock or a click may not count as much louder speech
            for (int i = first; i < e.Length; i++) sum += Math.Min(e[i], top * 4);
            return first == e.Length ? 0 : Math.Sqrt(sum / (e.Length - first));
        }

        // 25 dB below the loud parts
        private const double Quiet = 0.00316;

        private static int FirstAbove(double[] sorted, double limit)
        {
            int i = 0;
            while (i < sorted.Length && sorted[i] <= limit) i++;
            return i;
        }

        // mean square of each short part; a last bit that is too short counts only when it is the only one
        private double[] Energies(int size)
        {
            size = Math.Max(1, size);
            var list = new List<double>();
            for (int i = 0; i < Samples.Length && (i + size <= Samples.Length || i == 0); i += size)
            {
                double sum = 0;
                int to = Math.Min(Samples.Length, i + size);
                for (int j = i; j < to; j++) sum += (double)Samples[j] * Samples[j];
                list.Add(sum / (to - i));
            }
            return list.ToArray();
        }

        /// <summary>Takes away what is below about 20 Hz: a constant offset, wind, steps on the floor.</summary>
        public WaveSound WithoutHum()
        {
            var to = new float[Samples.Length];
            double keep = Math.Exp(-2 * Math.PI * 20 / Rate), mean = 0, before = 0, value = 0;
            foreach (float v in Samples) mean += v;
            if (Samples.Length > 0) before = mean / Samples.Length;
            for (int i = 0; i < to.Length; i++)
            {
                value = keep * (value + Samples[i] - before);
                before = Samples[i];
                to[i] = (float)value;
            }
            return new WaveSound(to, Rate);
        }

        /// <summary>Cuts the silence before and after the speech and leaves 60 ms on both sides.</summary>
        public WaveSound Trim()
        {
            double speech = Loudness();
            if (speech < 1e-5) throw new InvalidDataException("There is only silence in this sound.");
            int size = Math.Max(1, Rate / 100);
            double[] e = Energies(size);
            var sorted = (double[])e.Clone();
            Array.Sort(sorted);
            // a noisy room lifts the limit, but never near the speech itself
            double noise = Math.Sqrt(sorted[sorted.Length / 20]);
            double limit = Math.Max(speech * 0.03, Math.Min(noise * 1.7, speech * 0.06));
            int first = FirstLoud(e, limit * limit, 0, 1), last = FirstLoud(e, limit * limit, e.Length - 1, -1);
            if (first < 0 || last < first) { first = 0; last = e.Length - 1; }
            int margin = (int)(Margin * Rate), from = first * size - margin;
            int end = last == e.Length - 1 ? Samples.Length : (last + 1) * size, to = end + margin;
            var cut = new float[to - from];
            int a = Math.Max(0, from), b = Math.Min(Samples.Length, to);
            Array.Copy(Samples, a, cut, a - from, b - a);
            // soft ends, so that a noisy room does not start with a click
            int fade = Math.Max(1, Rate / 200);
            for (int i = 0; i < fade && i < b - a; i++)
            {
                float k = (i + 1f) / (fade + 1);
                cut[a - from + i] *= k;
                cut[b - 1 - from - i] *= k;
            }
            return new WaveSound(cut, Rate);
        }

        // The first part that is loud and stays loud: at least 2 of 6 parts, so that a single click does not count.
        private static int FirstLoud(double[] e, double limit, int at, int way)
        {
            for (; at >= 0 && at < e.Length; at += way)
            {
                if (e[at] <= limit) continue;
                int n = 0;
                for (int k = 0; k < 6; k++) if (at + k * way >= 0 && at + k * way < e.Length && e[at + k * way] > limit) n++;
                if (n >= 2) return at;
            }
            return -1;
        }

        /// <summary>Brings the speech to a loudness in dB. Peaks that would be too high are pressed down softly.</summary>
        public WaveSound Leveled(double decibels)
        {
            double loud = Loudness();
            if (loud < 1e-9) return this;
            double gain = Math.Min(300, Math.Pow(10, decibels / 20) / loud);
            int n = Samples.Length, reach = Math.Max(1, Rate / 200);
            // the lowest gain near each sample, then its running mean: never above what the peak allows
            var low = new float[n + 2 * reach];
            var line = new int[low.Length];
            int head = 0, tail = 0;
            for (int i = 0; i < low.Length; i++)
            {
                // low[i] covers the samples from i - 2 * reach to i
                if (i < n)
                {
                    float g = Allowed(i, gain);
                    while (tail > head && Allowed(line[tail - 1], gain) >= g) tail--;
                    line[tail++] = i;
                }
                while (tail > head && line[head] < i - 2 * reach) head++;
                low[i] = tail > head ? Allowed(line[head], gain) : 1;
            }
            var to = new float[n];
            double sum = 0;
            for (int i = 0; i < 2 * reach && i < low.Length; i++) sum += low[i];
            for (int i = 0; i < n; i++)
            {
                // mean of low[i] to low[i + 2 * reach]: each of them has seen sample i
                sum += low[i + 2 * reach];
                to[i] = (float)(Samples[i] * gain * (sum / (2 * reach + 1)));
                sum -= low[i];
            }
            return new WaveSound(to, Rate);
        }

        private float Allowed(int i, double gain)
        {
            double v = Math.Abs(Samples[i]) * gain;
            return v > Highest ? (float)(Highest / v) : 1;
        }

        public short[] ToPcm()
        {
            var pcm = new short[Samples.Length];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(Samples[i] * 32768.0)));
            return pcm;
        }
    }
}
