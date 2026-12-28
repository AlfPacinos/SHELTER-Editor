using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace OFFalloutEditor
{
    /// <summary>
    /// One ground a world map can be made of: water, flat land, high land, or a line such as a river or a road. It says how it looks,
    /// how it meets its neighbours, whether one can walk there, and what the game calls it.
    /// </summary>
    public sealed class LandGround
    {
        public enum Shape { Water, Flat, High, River, Road }
        /// <summary>Whose picture it uses: that of the map of the game, or its own.</summary>
        public enum From { Plain, Hills, Sea, Own }

        private const string Mark = "SHELTER ground 1";
        public const string Extension = ".ground";
        public const int MostPixels = 2048;

        public string Id = "", Name = "";
        public Shape Is = Shape.Flat;
        public From Look = From.Plain;
        /// <summary>The own picture: red, green and blue for each point.</summary>
        public byte[] Picture;
        public int PictureWidth, PictureHeight;
        public int Brightness = 100, Contrast = 100, Colour = 100, Red = 100, Green = 100, Blue = 100;
        /// <summary>How ragged the edge is, how high it stands over flat land, and how wide a line is, in pixels.</summary>
        public int Edge = 50, Height = 100, Width = 8;
        public bool Walk = true;
        /// <summary>The word of the game for its random maps and encounters. Empty: the square keeps its own.</summary>
        public string Word = "";
        public bool Own;

        public bool IsWater { get { return Is == Shape.Water || Is == Shape.River; } }
        public bool IsLine { get { return Is == Shape.River || Is == Shape.Road; } }
        public LandGround Copy() { return (LandGround)MemberwiseClone(); }

        public static List<LandGround> Ready()
        {
            return new List<LandGround>
            {
                new LandGround { Id = "sea", Name = "Sea", Is = Shape.Water, Look = From.Sea, Walk = false, Word = "Ocean" },
                new LandGround { Id = "plain", Name = "Plain", Word = "Desert" },
                new LandGround { Id = "hills", Name = "Mountains", Is = Shape.High, Look = From.Hills, Word = "Mountain" },
                new LandGround { Id = "snow", Name = "Snowy mountains", Is = Shape.High, Look = From.Hills, Brightness = 145, Contrast = 85, Colour = 25, Blue = 104, Word = "Mountain" },
                new LandGround { Id = "river", Name = "River", Is = Shape.River, Look = From.Sea, Walk = false, Width = 9, Brightness = 80 },
                new LandGround { Id = "road", Name = "Road", Is = Shape.Road, Width = 3 },
            };
        }

        /// <summary>No setting changes its colours.</summary>
        public bool AsItIs { get { return Brightness == 100 && Contrast == 100 && Colour == 100 && Red == 100 && Green == 100 && Blue == 100; } }

        /// <summary>Takes a picture of the ground from above. A very large one is made smaller.</summary>
        public void TakePicture(uint[] pixels, int w, int h)
        {
            // A long strip keeps its height, and loses its end instead.
            int part = Math.Max(1, Math.Min((Math.Max(w, h) + 1023) / 1024, Math.Min(w, h) / 30));
            PictureWidth = Math.Min(MostPixels, w / part);
            PictureHeight = Math.Min(MostPixels, h / part);
            Picture = new byte[PictureWidth * PictureHeight * 3];
            for (int y = 0; y < PictureHeight; y++)
                for (int x = 0; x < PictureWidth; x++)
                    for (int k = 0; k < 3; k++)
                    {
                        int sum = 0;
                        for (int j = 0; j < part; j++) for (int i = 0; i < part; i++) sum += (int)(pixels[(y * part + j) * w + x * part + i] >> 16 -
                            8 * k & 255);
                        Picture[(y * PictureWidth + x) * 3 + k] = (byte)(sum / (part * part));
                    }
            Look = From.Own;
        }

        /// <summary>The colour of a point after the settings.</summary>
        public void Adjust(float[] c)
        {
            float grey = c[0] * 0.3f + c[1] * 0.59f + c[2] * 0.11f;
            for (int k = 0; k < 3; k++)
            {
                float v = (grey + (c[k] - grey) * Colour / 100f) * Brightness / 100f;
                v = (v - 90) * Contrast / 100f + 90;
                c[k] = Math.Max(0, Math.Min(245, v * (k == 0 ? Red : k == 1 ? Green : Blue) / 100f));
            }
        }

        // ---- Its file

        public void Write(BinaryWriter o)
        {
            o.Write(Mark);
            o.Write(Id); o.Write(Name); o.Write((byte)Is); o.Write((byte)Look); o.Write(Word); o.Write(Walk); o.Write(Own);
            foreach (int v in new[] { Brightness, Contrast, Colour, Red, Green, Blue, Edge, Height, Width }) o.Write(v);
            o.Write(Look == From.Own && Picture != null ? PictureWidth : 0);
            if (Look != From.Own || Picture == null) return;
            o.Write(PictureHeight);
            o.Write(Picture);
        }

        /// <summary>Files can come from others, so every number is checked.</summary>
        public static LandGround Read(BinaryReader r)
        {
            if (Words(r) != Mark) throw new InvalidDataException("This is not a ground of the world map painter.");
            var g = new LandGround { Id = Words(r), Name = Words(r), Is = (Shape)Math.Min((byte)4, r.ReadByte()),
                Look = (From)Math.Min((byte)3, r.ReadByte()), Word = Words(r) };
            g.Walk = r.ReadBoolean();
            g.Own = r.ReadBoolean();
            g.Brightness = Within(r, 0, 400); g.Contrast = Within(r, 0, 400); g.Colour = Within(r, 0, 400);
            g.Red = Within(r, 0, 400); g.Green = Within(r, 0, 400); g.Blue = Within(r, 0, 400);
            g.Edge = Within(r, 0, 100); g.Height = Within(r, 0, 200); g.Width = Within(r, 2, 40);
            int w = r.ReadInt32();
            if (w == 0) { if (g.Look == From.Own) g.Look = From.Plain; return g; }
            int h = r.ReadInt32();
            if (w < 8 || h < 8 || w > MostPixels || h > MostPixels) throw new InvalidDataException("The picture of this ground has a wrong size.");
            g.PictureWidth = w;
            g.PictureHeight = h;
            g.Picture = r.ReadBytes(w * h * 3);
            if (g.Picture.Length != w * h * 3) throw new EndOfStreamException();
            return g;
        }

        /// <summary>A short text out of a file. The file says how long it is, and could lie.</summary>
        internal static string Words(BinaryReader r)
        {
            int n = 0;
            for (int shift = 0, b = 128; b >= 128; shift += 7)
            {
                if (shift > 14) throw new InvalidDataException("A text in this file is too long.");
                b = r.ReadByte();
                n |= (b & 127) << shift;
            }
            if (n > 4096) throw new InvalidDataException("A text in this file is too long.");
            byte[] d = r.ReadBytes(n);
            if (d.Length != n) throw new EndOfStreamException();
            string s = System.Text.Encoding.UTF8.GetString(d);
            return s.Length > 40 ? s.Substring(0, 40) : s;
        }

        private static int Within(BinaryReader r, int from, int to) { return Math.Max(from, Math.Min(to, r.ReadInt32())); }

        public byte[] ToFile() { return Pack(Write); }
        public static LandGround FromFile(byte[] data) { return Unpack(data, Read); }

        public static byte[] Pack(Action<BinaryWriter> write)
        {
            var m = new MemoryStream();
            using (var z = new GZipStream(m, CompressionLevel.Fastest, true)) using (var o = new BinaryWriter(z)) write(o);
            return m.ToArray();
        }

        /// <summary>Any damage ends as one kind of error.</summary>
        public static T Unpack<T>(byte[] data, Func<BinaryReader, T> read)
        {
            try { using (var r = new BinaryReader(new GZipStream(new MemoryStream(data), CompressionMode.Decompress))) return read(r); }
            catch (Exception ex) when (ex is IOException || ex is FormatException || ex is ArgumentException || ex is IndexOutOfRangeException
                || ex is OverflowException) { throw new InvalidDataException("The file is damaged.", ex); }
        }
    }
}
