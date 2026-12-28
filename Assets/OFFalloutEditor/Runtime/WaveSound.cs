using System;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>A sound as mono samples between about -1 and 1. Reads .wav files and makes speech fit for the game.</summary>
    public sealed partial class WaveSound
    {
        public const int GameRate = 22050;
        public const double MaxSeconds = 300;

        public float[] Samples { get; private set; }
        public int Rate { get; private set; }
        public double Seconds { get { return Samples.Length / (double)Rate; } }

        public WaveSound(float[] samples, int rate)
        {
            Samples = samples ?? throw new ArgumentNullException(nameof(samples));
            if (rate < 1) throw new ArgumentOutOfRangeException(nameof(rate));
            Rate = rate;
        }

        private struct Format
        {
            public int Code, Channels, Rate, Bytes, Bits;
        }

        /// <summary>Reads a .wav file of any common kind. All channels are mixed into one.</summary>
        public static WaveSound Read(byte[] file)
        {
            if (file == null || file.Length < 12) throw new InvalidDataException("This is not a .wav file.");
            string kind = Tag(file, 0);
            if (kind == "RIFX") throw new InvalidDataException("This .wav is in an old format (RIFX). Save it again as PCM.");
            if (kind != "RIFF" && kind != "RF64" && kind != "BW64" || Tag(file, 8) != "WAVE")
                throw new InvalidDataException("This is not a .wav file.");

            bool hasFormat = false;
            var format = new Format();
            int from = -1;
            long size = 0, bigSize = -1;
            for (long at = 12; at + 8 <= file.Length;)
            {
                string tag = Tag(file, (int)at);
                long length = BitConverter.ToUInt32(file, (int)at + 4), body = at + 8, rest = file.Length - body;
                if (tag == "ds64" && length >= 16 && rest >= 16) bigSize = BitConverter.ToInt64(file, (int)body + 8);
                if (tag == "fmt " && !hasFormat)
                {
                    format = ReadFormat(file, (int)body, (int)Math.Min(length, rest));
                    hasFormat = true;
                }
                if (tag == "data" && from < 0)
                {
                    if (length == uint.MaxValue && bigSize > 0) length = bigSize;
                    // programs that write while they record leave 0 or a much too big number here
                    if (length > rest || length == 0 && !IsChunk(file, body)) length = WithoutTail(file, body);
                    from = (int)body;
                    size = length;
                }
                if (length > rest) break;
                at = body + length + (length & 1);
                // some programs forget the filling byte after an odd length
                if ((length & 1) == 1 && !IsChunk(file, at) && IsChunk(file, at - 1)) at--;
            }
            if (!hasFormat) throw new InvalidDataException("This .wav is damaged: it does not say how its sound is stored.");
            if (from < 0) throw new InvalidDataException("This .wav has no sound in it.");
            return new WaveSound(Mix(file, from, size, format), format.Rate);
        }

        private static string Tag(byte[] b, int at)
        {
            return new string(new[] { (char)b[at], (char)b[at + 1], (char)b[at + 2], (char)b[at + 3] });
        }

        // Is there something that looks like the name of a chunk, with room for its length?
        private static bool IsChunk(byte[] b, long at)
        {
            if (at + 8 > b.Length) return false;
            for (int i = 0; i < 4; i++)
            {
                byte c = b[at + i];
                bool ok = c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == ' ' || c == '_';
                if (!ok) return false;
            }
            return BitConverter.ToUInt32(b, (int)at + 4) <= b.Length - at - 8;
        }

        // Length of the sound when the file does not say it: up to the end, but without a last chunk of names and notes, which would crackle.
        private static long WithoutTail(byte[] b, long from)
        {
            for (long at = b.Length - 8; at >= from && at > b.Length - 65536; at--)
            {
                if (b[at] != 'L' && b[at] != 'i' || !IsChunk(b, at)) continue;
                string tag = Tag(b, (int)at);
                if ((tag == "LIST" || tag == "id3 ") && at + 9 + BitConverter.ToUInt32(b, (int)at + 4) >= b.Length) return at - from;
            }
            return b.Length - from;
        }

        private static Format ReadFormat(byte[] b, int at, int length)
        {
            if (length < 14) throw new InvalidDataException("This .wav is damaged: its header is too short.");
            var f = new Format { Code = BitConverter.ToUInt16(b, at), Channels = BitConverter.ToUInt16(b, at + 2) };
            long rate = BitConverter.ToUInt32(b, at + 4);
            int align = BitConverter.ToUInt16(b, at + 12);
            f.Bits = length >= 16 ? BitConverter.ToUInt16(b, at + 14) : 0;
            // the extended kind keeps the real code in the first bytes of a long id
            if (f.Code == 0xFFFE && length >= 26) f.Code = BitConverter.ToUInt16(b, at + 24);
            if (f.Code != 1 && f.Code != 3) throw new InvalidDataException("This .wav is compressed. Save it again as PCM, 16 bit.");
            if (f.Channels < 1 || f.Channels > 64) throw new InvalidDataException("This .wav is damaged: wrong number of channels.");
            if (rate < 4000 || rate > 192000) throw new InvalidDataException("The sample rate must be from 4000 to 192000.");
            f.Rate = (int)rate;
            if (f.Bits == 0) f.Bits = align / f.Channels * 8;
            f.Bytes = (f.Bits + 7) / 8;
            // 20 or 24 bit values may stand in 4 bytes
            if (f.Code == 1 && align % f.Channels == 0 && align / f.Channels > f.Bytes && align / f.Channels <= 4) f.Bytes = align / f.Channels;
            bool known = f.Code == 1 ? f.Bytes >= 1 && f.Bytes <= 4 : f.Bits == 32 || f.Bits == 64;
            if (!known) throw new InvalidDataException("This .wav has " + f.Bits + " bit samples. Save it again as PCM, 16 bit.");
            return f;
        }

        private static float[] Mix(byte[] b, int from, long size, Format f)
        {
            int frame = f.Bytes * f.Channels, count = (int)(size / frame);
            if (count == 0) throw new InvalidDataException("This .wav has no sound in it.");
            if (count > MaxSeconds * f.Rate) throw new InvalidDataException("The sound is longer than 5 minutes.");
            var mono = new float[count];
            var power = new double[f.Channels];
            double all = 0;
            for (int i = 0, p = from; i < count; i++)
            {
                double sum = 0;
                for (int c = 0; c < f.Channels; c++, p += f.Bytes)
                {
                    double v = Value(b, p, f);
                    power[c] += v * v;
                    sum += v;
                }
                sum /= f.Channels;
                all += sum * sum;
                mono[i] = (float)sum;
            }
            int best = 0;
            for (int c = 1; c < f.Channels; c++) if (power[c] > power[best]) best = c;
            // two channels that are each other's mirror would cancel out: then only the loudest one counts
            if (f.Channels == 2 && all < power[best] * 0.05)
                for (int i = 0; i < count; i++) mono[i] = (float)Value(b, from + i * frame + best * f.Bytes, f);
            return mono;
        }

        private static double Value(byte[] b, int p, Format f)
        {
            if (f.Code == 3)
            {
                double v = f.Bytes == 4 ? BitConverter.ToSingle(b, p) : BitConverter.ToDouble(b, p);
                // also catches values that are no numbers
                return v > -1000 && v < 1000 ? v : 0;
            }
            switch (f.Bytes)
            {
                case 1: return (b[p] - 128) / 128.0;
                case 2: return (short)(b[p] | b[p + 1] << 8) / 32768.0;
                case 3: return (b[p] << 8 | b[p + 1] << 16 | b[p + 2] << 24) / 2147483648.0;
                default: return (b[p] | b[p + 1] << 8 | b[p + 2] << 16 | b[p + 3] << 24) / 2147483648.0;
            }
        }
    }
}
