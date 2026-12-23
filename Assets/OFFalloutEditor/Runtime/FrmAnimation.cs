using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>
    /// Every frame of an FRM, for its six directions. In each frame ArtOffset is the place of the direction, and Offset how far
    /// the frame moves from the one before it: while it plays, the game adds these moves up.
    /// </summary>
    public sealed class FrmAnimation
    {
        public const int Directions = 6;
        private const int Header = 0x3E;
        /// <summary>Frames in a second. A file with 0 plays at 10.</summary>
        public int Fps = 10;
        /// <summary>The frame where the blow lands or the shot leaves.</summary>
        public int Action;
        /// <summary>Pixels of a sheet that touch the edge of their cell: there the figure is probably cut off.</summary>
        public int AtCellEdge;
        public readonly FrmFrame[][] Dirs = new FrmFrame[Directions][];
        public int Count { get { return Dirs[0] == null ? 0 : Dirs[0].Length; } }

        private static int U16(byte[] d, long at) { return d[at] << 8 | d[at + 1]; }
        private static int I16(byte[] d, long at) { return (short)U16(d, at); }
        private static int I32(byte[] d, long at) { return d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]; }

        /// <summary>Null when the file is not an FRM or is cut off.</summary>
        public static FrmAnimation Read(byte[] frm)
        {
            if (frm == null || frm.Length < Header + 12) return null;
            int count = U16(frm, 0x08), fps = U16(frm, 0x04);
            if (count == 0 || count > 1000) return null;
            var a = new FrmAnimation { Fps = fps == 0 ? 10 : fps, Action = U16(frm, 0x06) };
            for (int d = 0; d < Directions; d++)
            {
                int start = I32(frm, 0x22 + d * 4);
                // Art without directions stores the same place for all six.
                if (d > 0 && start == I32(frm, 0x22 + (d - 1) * 4)) { a.Dirs[d] = a.Dirs[d - 1]; continue; }
                if ((a.Dirs[d] = ReadFrames(frm, Header + (long)start, count, I16(frm, 0x0A + d * 2), I16(frm, 0x16 + d * 2), d)) == null) return null;
            }
            return a;
        }

        private static FrmFrame[] ReadFrames(byte[] frm, long at, int count, int artX, int artY, int direction)
        {
            var frames = new FrmFrame[count];
            for (int i = 0; i < count; i++)
            {
                if (at < Header || at + 12 > frm.Length) return null;
                int w = U16(frm, at), h = U16(frm, at + 2), size = I32(frm, at + 4);
                if (w == 0 || h == 0 || at + 12 + (long)w * h > frm.Length) return null;
                var f = new FrmFrame { Width = w, Height = h, Pixels = new byte[w * h], OffsetX = I16(frm, at + 8), OffsetY = I16(frm, at + 10), ArtOffsetX = artX, ArtOffsetY = artY, Direction = direction };
                Array.Copy(frm, at + 12, f.Pixels, 0, f.Pixels.Length);
                frames[i] = f;
                at += 12 + (size <= 0 ? w * h : size);
            }
            return frames;
        }

        /// <summary>The file as the game reads it. Directions that share the frames of the first one share its place too.</summary>
        public byte[] Write()
        {
            var body = new List<byte[]>();
            var head = new byte[Header];
            int size = 0;
            FrmPicture.Be(head, 0x00, 4, 4);
            FrmPicture.Be(head, 0x04, Fps, 2);
            FrmPicture.Be(head, 0x06, Action, 2);
            FrmPicture.Be(head, 0x08, Count, 2);
            for (int d = 0; d < Directions; d++)
            {
                FrmFrame[] frames = Dirs[d];
                if (frames == null || frames.Length != Count || Count == 0) throw new InvalidOperationException("Every direction needs the same number of frames.");
                FrmPicture.Be(head, 0x0A + d * 2, frames[0].ArtOffsetX, 2);
                FrmPicture.Be(head, 0x16 + d * 2, frames[0].ArtOffsetY, 2);
                bool shared = d > 0 && frames == Dirs[d - 1];
                int start = shared ? I32(head, 0x22 + (d - 1) * 4) : size;
                FrmPicture.Be(head, 0x22 + d * 4, start, 4);
                if (shared) continue;
                foreach (FrmFrame f in frames)
                {
                    var b = new byte[12 + f.Pixels.Length];
                    FrmPicture.Be(b, 0, f.Width, 2); FrmPicture.Be(b, 2, f.Height, 2); FrmPicture.Be(b, 4, f.Pixels.Length, 4);
                    FrmPicture.Be(b, 8, f.OffsetX, 2); FrmPicture.Be(b, 10, f.OffsetY, 2);
                    Array.Copy(f.Pixels, 0, b, 12, f.Pixels.Length);
                    body.Add(b);
                    size += b.Length;
                }
            }
            FrmPicture.Be(head, 0x3A, size, 4);
            var file = new byte[Header + size];
            Array.Copy(head, file, Header);
            int at = Header;
            foreach (byte[] b in body) { Array.Copy(b, 0, file, at, b.Length); at += b.Length; }
            return file;
        }
    }
}
