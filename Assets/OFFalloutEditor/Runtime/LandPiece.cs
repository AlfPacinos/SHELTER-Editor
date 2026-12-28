using System;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>
    /// Some squares copied from a world map, with a strip of the land around them. That strip is what lets a copied square go over into
    /// any neighbour without a seam.
    /// </summary>
    public sealed class LandPiece
    {
        private const string Mark = "SHELTER land 1";
        public const string Extension = ".land";
        public const int Around = 40, MostSquares = 40;
        private const int Size = EncounterBook.SquareSize;

        public string Name = "";
        /// <summary>In squares, without the strip around it.</summary>
        public int Across, Down;
        public byte[] Rgb;
        /// <summary>Water, where one cannot walk, and roads, which lead over water.</summary>
        public bool[] Sea, Block, Road;
        /// <summary>For each square: how high the land is, from 0 to 16, and the word of the game for it.</summary>
        public byte[] High;
        public string[] Words;

        public int Width { get { return Across * Size + 2 * Around; } }
        public int Height { get { return Down * Size + 2 * Around; } }

        public LandPiece(int across, int down)
        {
            Across = across;
            Down = down;
            Rgb = new byte[Width * Height * 3];
            Sea = new bool[Width * Height];
            Block = new bool[Width * Height];
            Road = new bool[Width * Height];
            High = new byte[across * down];
            Words = new string[across * down];
            for (int i = 0; i < Words.Length; i++) Words[i] = "";
        }

        /// <summary>A quarter turn to the right, or its mirror image.</summary>
        public LandPiece Turned(bool mirror)
        {
            var p = new LandPiece(mirror ? Across : Down, mirror ? Down : Across) { Name = Name };
            for (int y = 0; y < p.Height; y++)
                for (int x = 0; x < p.Width; x++)
                {
                    int to = y * p.Width + x, from = mirror ? y * Width + Width - 1 - x : (Height - 1 - x) * Width + y;
                    for (int k = 0; k < 3; k++) p.Rgb[to * 3 + k] = Rgb[from * 3 + k];
                    p.Sea[to] = Sea[from];
                    p.Block[to] = Block[from];
                    p.Road[to] = Road[from];
                }
            for (int y = 0; y < p.Down; y++)
                for (int x = 0; x < p.Across; x++)
                {
                    int from = mirror ? y * Across + Across - 1 - x : (Down - 1 - x) * Across + y;
                    p.High[y * p.Across + x] = High[from];
                    p.Words[y * p.Across + x] = Words[from];
                }
            return p;
        }

        public void Write(BinaryWriter o)
        {
            o.Write(Mark);
            o.Write(Name); o.Write(Across); o.Write(Down); o.Write(Rgb);
            var bits = new byte[Sea.Length];
            for (int i = 0; i < bits.Length; i++) bits[i] = (byte)((Sea[i] ? 1 : 0) | (Block[i] ? 2 : 0) | (Road[i] ? 4 : 0));
            o.Write(bits);
            o.Write(High);
            foreach (string w in Words) o.Write(w);
        }

        public static LandPiece Read(BinaryReader r)
        {
            if (LandGround.Words(r) != Mark) throw new InvalidDataException("This is not a piece of land of the world map painter.");
            string name = LandGround.Words(r);
            int across = r.ReadInt32(), down = r.ReadInt32();
            if (across < 1 || down < 1 || across > MostSquares || down > MostSquares) throw new InvalidDataException("This piece of land has a wrong size.");
            var p = new LandPiece(across, down) { Name = name };
            Fill(r, p.Rgb);
            var bits = new byte[p.Sea.Length];
            Fill(r, bits);
            for (int i = 0; i < bits.Length; i++) { p.Sea[i] = (bits[i] & 1) != 0; p.Block[i] = (bits[i] & 2) != 0; p.Road[i] = (bits[i] & 4) != 0; }
            Fill(r, p.High);
            for (int i = 0; i < p.High.Length; i++) p.High[i] = Math.Min((byte)16, p.High[i]);
            for (int i = 0; i < p.Words.Length; i++) p.Words[i] = LandGround.Words(r);
            return p;
        }

        private static void Fill(BinaryReader r, byte[] into)
        {
            byte[] d = r.ReadBytes(into.Length);
            if (d.Length != into.Length) throw new EndOfStreamException();
            Buffer.BlockCopy(d, 0, into, 0, d.Length);
        }

        public byte[] ToFile() { return LandGround.Pack(Write); }
        public static LandPiece FromFile(byte[] data) { return LandGround.Unpack(data, Read); }
    }
}
