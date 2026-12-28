using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The mouth movements of one spoken line, as the game stores them next to the sound.</summary>
    public sealed class LipFile
    {
        public const int PhonemeCount = 42, MouthCount = 9, Rate = 22050, MinMarkers = 6;
        private const int HeaderSize = 44, MaxEntries = 1 << 20;

        // Which of the nine mouth pictures the game shows for each sound.
        private static readonly byte[] mouths =
        {
            0, 3, 1, 1, 3, 1, 1, 1, 7, 8, 7, 3, 1, 8, 1, 7, 7, 6, 6, 2, 2,
            2, 2, 4, 4, 5, 5, 2, 2, 2, 2, 2, 6, 2, 2, 5, 8, 2, 2, 2, 2, 8
        };

        public int Version = 2, Unknown4 = 22528, Flags, Unknown10, SoundBytes, Unknown28;
        /// <summary>Name of the sound without folder and ending. The game loads the sound by THIS name.</summary>
        public string Name = "";
        public string Kind = "VOC";
        public byte[] Phonemes = new byte[0];
        /// <summary>Sound i runs from Positions[i] to Positions[i + 1], in bytes of 16-bit mono samples.</summary>
        public int[] Positions = new int[0];
        /// <summary>1: placed on the sound, 0: spread evenly between two placed ones. The game does not care.</summary>
        public int[] Marks = new int[0];
        private byte[] rawName, rawKind, tail = new byte[0];

        public static int MouthOf(int phoneme) { return phoneme >= 0 && phoneme < PhonemeCount ? mouths[phoneme] : 0; }

        public static LipFile Read(byte[] data)
        {
            if (data == null || data.Length < HeaderSize) throw new InvalidDataException("This is not a lip file: it is too short.");
            var f = new LipFile { Version = Int(data, 0) };
            if (f.Version != 2) throw new InvalidDataException("Lip files of version " + f.Version + " are not supported.");
            f.Unknown4 = Int(data, 4);
            f.Flags = Int(data, 8);
            f.Unknown10 = Int(data, 12);
            f.SoundBytes = Int(data, 16);
            int sounds = Int(data, 20), markers = Int(data, 28);
            f.Unknown28 = Int(data, 24);
            f.rawName = Part(data, 32, 8);
            f.rawKind = Part(data, 40, 4);
            f.Name = Text(f.rawName);
            f.Kind = Text(f.rawKind);
            if (sounds < 0 || markers < 0 || sounds > MaxEntries || markers > MaxEntries || HeaderSize + (long)sounds + markers * 8L > data.Length)
                throw new InvalidDataException("The lip file is damaged: it ends too early.");
            f.Phonemes = Part(data, HeaderSize, sounds);
            f.Positions = new int[markers];
            f.Marks = new int[markers];
            int at = HeaderSize + sounds;
            for (int i = 0; i < markers; i++, at += 8)
            {
                f.Marks[i] = Int(data, at);
                f.Positions[i] = Int(data, at + 4);
            }
            f.tail = Part(data, at, data.Length - at);
            return f;
        }

        public byte[] Write()
        {
            var o = new byte[HeaderSize + Phonemes.Length + Positions.Length * 8 + tail.Length];
            int[] head = { Version, Unknown4, Flags, Unknown10, SoundBytes, Phonemes.Length, Unknown28, Positions.Length };
            for (int i = 0; i < head.Length; i++) Put(o, i * 4, head[i]);
            PutText(o, 32, 8, Name, rawName);
            PutText(o, 40, 4, Kind, rawKind);
            Phonemes.CopyTo(o, HeaderSize);
            int at = HeaderSize + Phonemes.Length;
            for (int i = 0; i < Positions.Length; i++, at += 8)
            {
                Put(o, at, i < Marks.Length ? Marks[i] : 1);
                Put(o, at + 4, Positions[i]);
            }
            tail.CopyTo(o, at);
            return o;
        }

        /// <summary>Builds a file from sounds and the sample at which each starts. The game needs at least six markers and the last one at
        /// the end of the sound, or it cuts the voice off.</summary>
        public static LipFile Build(string name, IList<byte> phonemes, IList<int> starts, int samples)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 8) throw new InvalidDataException("The name of a speech file has 1 to 8 letters.");
            foreach (char c in name)
                if (c <= ' ' || c > '~' || "\\/:*?\"<>|.".IndexOf(c) >= 0)
                    throw new InvalidDataException("The name of a speech file has a letter the game cannot use.");
            if (phonemes.Count != starts.Count) throw new InvalidDataException("Each sound needs one start.");
            if (samples < MinMarkers || samples > int.MaxValue / 2) throw new InvalidDataException("The recording is empty or too long.");
            var sounds = new List<byte>();
            var at = new List<int>();
            for (int i = 0; i < phonemes.Count; i++)
            {
                if (phonemes[i] >= PhonemeCount) throw new InvalidDataException("Unknown sound number " + phonemes[i] + ".");
                int start = Math.Max(0, Math.Min(samples - 1, starts[i]));
                if (at.Count > 0 && start <= at[at.Count - 1]) continue;
                if (at.Count == 0 && start > 0) { sounds.Add(0); at.Add(0); }
                sounds.Add(phonemes[i]);
                at.Add(start);
            }
            if (at.Count == 0) { sounds.Add(0); at.Add(0); }
            Fill(sounds, at, samples);
            at.Add(samples);
            var f = new LipFile { Name = name.ToUpperInvariant(), SoundBytes = samples * 2, Phonemes = sounds.ToArray() };
            f.Positions = new int[at.Count];
            f.Marks = new int[at.Count];
            for (int i = 0; i < at.Count; i++) { f.Positions[i] = at[i] * 2; f.Marks[i] = 1; }
            return f;
        }

        // Cuts the longest sounds in two until there are enough markers.
        private static void Fill(List<byte> sounds, List<int> at, int samples)
        {
            while (at.Count < MinMarkers - 1)
            {
                int best = 0, length = 0;
                for (int i = 0; i < at.Count; i++)
                {
                    int l = (i + 1 < at.Count ? at[i + 1] : samples) - at[i];
                    if (l > length) { length = l; best = i; }
                }
                at.Insert(best + 1, at[best] + length / 2);
                sounds.Insert(best + 1, sounds[best]);
            }
        }

        /// <summary>The mouth picture at a sample, by the rules of the game.</summary>
        public int MouthAt(int sample)
        {
            long pos = sample * 2L;
            int lo = 0, hi = Math.Min(Phonemes.Length, Positions.Length);
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (pos > Positions[mid]) lo = mid + 1; else hi = mid;
            }
            return Phonemes.Length == 0 ? 0 : MouthOf(Phonemes[Math.Max(0, lo - 1)]);
        }

        private static int Int(byte[] b, int p) { return b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]; }

        private static void Put(byte[] b, int p, int v)
        {
            b[p] = (byte)(v >> 24);
            b[p + 1] = (byte)(v >> 16);
            b[p + 2] = (byte)(v >> 8);
            b[p + 3] = (byte)v;
        }

        private static byte[] Part(byte[] b, int at, int n)
        {
            var o = new byte[n];
            Array.Copy(b, at, o, 0, n);
            return o;
        }

        private static string Text(byte[] b)
        {
            int n = Array.IndexOf(b, (byte)0);
            return Encoding.ASCII.GetString(b, 0, n < 0 ? b.Length : n);
        }

        // Originals carry leftovers behind the name: kept as long as the name is not changed.
        private static void PutText(byte[] o, int at, int size, string text, byte[] raw)
        {
            if (raw != null && Text(raw) == text) { raw.CopyTo(o, at); return; }
            var b = Encoding.ASCII.GetBytes(text ?? "");
            Array.Copy(b, 0, o, at, Math.Min(size, b.Length));
        }
    }
}
