using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public sealed class Dat1Archive : IArchive
    {
        private sealed class Entry
        {
            public uint Type;
            public uint UnpackedSize;
            public uint Offset;
        }

        private readonly FileStream stream;
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        /// <summary>True when the file starts with a Fallout 1 DAT1 header.</summary>
        public static bool HasDat1Header(string path)
        {
            try
            {
                using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (s.Length < 20) return false;
                    byte[] h = new byte[16];
                    if (s.Read(h, 0, 16) != 16) return false;
                    uint folders = ReadU32(h, 0);
                    uint unknown = ReadU32(h, 4);
                    uint zero = ReadU32(h, 8);
                    return folders >= 1 && folders <= 20000 && unknown >= 1 && unknown <= 100000 && zero == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public Dat1Archive(string path)
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                LoadDirectory(path);
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }

        private void LoadDirectory(string path)
        {
            long size = stream.Length;
            if (size < 20) throw new InvalidDataException("DAT1 archive is too small: " + path);
            uint folderCount = ReadU32At(0);
            if (folderCount < 1 || folderCount > 20000) throw new InvalidDataException("Not a Fallout 1 DAT archive: " + path);
            stream.Position = 16;
            var folderNames = new List<string>();
            for (int i = 0; i < folderCount; i++)
            {
                string name = ReadPString();
                if (name == ".") name = "";
                folderNames.Add(name);
            }
            foreach (string folder in folderNames)
            {
                uint fileCount = ReadU32Stream();
                Skip(12);
                if (fileCount > 200000) throw new InvalidDataException("DAT1 folder has too many entries: " + path);
                for (int i = 0; i < fileCount; i++)
                {
                    string file = ReadPString();
                    var e = new Entry();
                    e.Type = ReadU32Stream();
                    e.Offset = ReadU32Stream();
                    e.UnpackedSize = ReadU32Stream();
                    ReadU32Stream(); // packed size; the LZSS block headers give the real length
                    if (e.Offset > size || e.UnpackedSize > 64u * 1024 * 1024) throw new InvalidDataException("DAT1 entry is invalid: " + file);
                    string key = (folder.Length > 0 ? folder + "/" + file : file).Replace('\\', '/').TrimStart('/').ToLowerInvariant();
                    entries[key] = e;
                }
            }
        }

        public bool Contains(string relativePath)
        {
            return entries.ContainsKey(Normalize(relativePath));
        }

        public IEnumerable<string> Keys { get { return entries.Keys; } }

        public byte[] Read(string relativePath)
        {
            Entry e;
            if (!entries.TryGetValue(Normalize(relativePath), out e)) return null;
            return (e.Type & 0x40u) != 0 ? DecodeLzss(e.Offset, (int)e.UnpackedSize) : ReadAt(e.Offset, (int)e.UnpackedSize);
        }

        /// <summary>Fallout 1 LZSS: signed 16-bit big-endian block headers; negative = raw block, positive = LZSS block.</summary>
        private byte[] DecodeLzss(long offset, int unpackedSize)
        {
            byte[] output = new byte[unpackedSize];
            int outPos = 0;
            byte[] header = new byte[2];
            stream.Position = offset;
            while (outPos < unpackedSize)
            {
                if (!ReadExact(header, 2)) break;
                short n = (short)((header[0] << 8) | header[1]);
                if (n == 0) break;
                if (n < 0)
                {
                    int rawSize = Math.Min(-n, unpackedSize - outPos);
                    var raw = new byte[-n];
                    if (!ReadExact(raw, raw.Length)) throw new EndOfStreamException("DAT1 raw block is cut short.");
                    Array.Copy(raw, 0, output, outPos, rawSize);
                    outPos += rawSize;
                }
                else
                {
                    var block = new byte[n];
                    if (!ReadExact(block, n)) throw new EndOfStreamException("DAT1 compressed block is cut short.");
                    outPos = DecodeLzssBlock(block, n, output, outPos);
                }
            }
            if (outPos != unpackedSize) Array.Resize(ref output, outPos);
            return output;
        }

        private static int DecodeLzssBlock(byte[] block, int length, byte[] output, int outPos)
        {
            const int RingSize = 4096;
            const int MatchLimit = 18;
            byte[] ring = new byte[RingSize + MatchLimit];
            for (int i = 0; i < RingSize - MatchLimit; i++) ring[i] = 0x20;
            int r = RingSize - MatchLimit;
            int flags = 0;
            int inPos = 0;
            while (inPos < length && outPos < output.Length)
            {
                flags >>= 1;
                if ((flags & 0x100) == 0)
                {
                    flags = block[inPos++] | 0xFF00;
                    if (inPos > length) break;
                }
                if ((flags & 1) != 0)
                {
                    if (inPos >= length) break;
                    byte c = block[inPos++];
                    output[outPos++] = c;
                    ring[r++] = c;
                    r &= RingSize - 1;
                }
                else
                {
                    if (inPos + 1 >= length) break;
                    int i = block[inPos++];
                    int j = block[inPos++];
                    i |= (j & 0xF0) << 4;
                    j = (j & 0x0F) + 2;
                    for (int k = 0; k <= j && outPos < output.Length; k++)
                    {
                        byte c = ring[(i + k) & (RingSize - 1)];
                        output[outPos++] = c;
                        ring[r++] = c;
                        r &= RingSize - 1;
                    }
                }
            }
            return outPos;
        }

        private string ReadPString()
        {
            int length = stream.ReadByte();
            if (length <= 0) throw new InvalidDataException("DAT1 directory name is invalid.");
            byte[] bytes = new byte[length];
            if (!ReadExact(bytes, length)) throw new EndOfStreamException("DAT1 directory is cut short.");
            return Encoding.GetEncoding(28591).GetString(bytes);
        }

        private uint ReadU32At(long offset)
        {
            return ReadU32(ReadAt(offset, 4), 0);
        }

        private uint ReadU32Stream()
        {
            byte[] b = new byte[4];
            if (!ReadExact(b, 4)) throw new EndOfStreamException("DAT1 directory is cut short.");
            return ReadU32(b, 0);
        }

        private void Skip(int count)
        {
            if (stream.Position + count > stream.Length) throw new EndOfStreamException("DAT1 directory is cut short.");
            stream.Position += count;
        }

        private bool ReadExact(byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0) return false;
                total += read;
            }
            return true;
        }

        private byte[] ReadAt(long offset, int count)
        {
            if (offset < 0 || offset + count > stream.Length) throw new EndOfStreamException("DAT1 offset is outside the archive.");
            var buffer = new byte[count];
            stream.Position = offset;
            if (!ReadExact(buffer, count)) throw new EndOfStreamException("Unexpected end of DAT1 archive.");
            return buffer;
        }

        private static string Normalize(string path)
        {
            return (path ?? "").Replace('\\', '/').TrimStart('/').ToLowerInvariant();
        }

        private static uint ReadU32(byte[] b, int p)
        {
            return ((uint)b[p] << 24) | ((uint)b[p + 1] << 16) | ((uint)b[p + 2] << 8) | b[p + 3];
        }

        public void Dispose()
        {
            stream.Dispose();
        }
    }

    /// <summary>Game files in engine load order: loose patch folders, sfall mods, patch files and base DAT archives.</summary>
}
