using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public interface IArchive : IDisposable
    {
        bool Contains(string relativePath);
        IEnumerable<string> Keys { get; }
        byte[] Read(string relativePath);
    }

    /// <summary>Read-only view of a Fallout 2 DAT archive (little-endian directory at the end).</summary>
    public sealed class DatArchive : IArchive
    {
        private sealed class Entry
        {
            public bool Compressed;
            public uint RealSize;
            public uint PackedSize;
            public uint Offset;
        }

        private readonly FileStream stream;
        private readonly long dataOffset;
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public DatArchive(string path)
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            long size = stream.Length;
            if (size < 16) throw new InvalidDataException("DAT archive is too small: " + path);
            byte[] footer = ReadAt(size - 8, 8);
            uint treeSize = ReadU32(footer, 0);
            uint archiveSize = ReadU32(footer, 4);
            if (treeSize < 4 || treeSize > 128u * 1024 * 1024 || archiveSize < 8 || archiveSize > (ulong)size)
                throw new InvalidDataException("Not a Fallout 2 DAT archive: " + path);
            dataOffset = size - archiveSize;
            long treeStart = size - 8 - treeSize;
            if (treeStart < 0) throw new InvalidDataException("DAT directory is outside the file: " + path);
            byte[] tree = ReadAt(treeStart, (int)treeSize);
            uint count = ReadU32(tree, 0);
            if (count > 500000) throw new InvalidDataException("DAT directory has too many entries: " + path);
            int pos = 4;
            for (int i = 0; i < count; i++)
            {
                if (pos + 4 > tree.Length) throw new InvalidDataException("DAT directory is cut short: " + path);
                uint nameLength = ReadU32(tree, pos);
                pos += 4;
                if (nameLength > 1024 || pos + (int)nameLength + 13 > tree.Length)
                    throw new InvalidDataException("DAT directory entry is invalid: " + path);
                string name = Encoding.GetEncoding(28591).GetString(tree, pos, (int)nameLength).Replace('\\', '/').ToLowerInvariant();
                pos += (int)nameLength;
                var e = new Entry();
                e.Compressed = tree[pos] != 0;
                e.RealSize = ReadU32(tree, pos + 1);
                e.PackedSize = ReadU32(tree, pos + 5);
                e.Offset = ReadU32(tree, pos + 9);
                pos += 13;
                entries[name] = e;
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
            byte[] packed = ReadAt(dataOffset + e.Offset, (int)e.PackedSize);
            byte[] raw = e.Compressed ? DecompressZlib(packed, e.RealSize) : packed;
            if (raw.Length != e.RealSize) throw new InvalidDataException("DAT member has wrong size: " + relativePath);
            return raw;
        }

        private static byte[] DecompressZlib(byte[] packed, uint realSize)
        {
            if (realSize == 0) return new byte[0];
            if (packed.Length < 6) throw new InvalidDataException("Compressed DAT member is too short.");
            using (var input = new MemoryStream(packed, 2, packed.Length - 6, false))
            using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream((int)realSize))
            {
                deflate.CopyTo(output);
                return output.ToArray();
            }
        }

        private byte[] ReadAt(long offset, int count)
        {
            if (offset < 0 || offset + count > stream.Length) throw new EndOfStreamException("DAT offset is outside the archive.");
            var buffer = new byte[count];
            stream.Position = offset;
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0) throw new EndOfStreamException("Unexpected end of DAT archive.");
                total += read;
            }
            return buffer;
        }

        private static string Normalize(string path)
        {
            return (path ?? "").Replace('\\', '/').TrimStart('/').ToLowerInvariant();
        }

        private static uint ReadU32(byte[] b, int p)
        {
            return (uint)(b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24));
        }

        public void Dispose()
        {
            stream.Dispose();
        }
    }


    public static class MsgFile
    {
        public static Dictionary<int, string> Read(byte[] bytes)
        {
            var result = new Dictionary<int, string>();
            if (bytes == null) return result;
            string text = Encoding.GetEncoding(28591).GetString(bytes).Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = text.Split('\n');
            int currentId = -1;
            var body = new StringBuilder();
            Action flush = () =>
            {
                if (currentId >= 0) result[currentId] = Clean(body.ToString());
                body.Length = 0;
            };
            foreach (string line in lines)
            {
                if (line.StartsWith("{", StringComparison.Ordinal))
                {
                    int close1 = line.IndexOf('}');
                    int open2 = close1 >= 0 ? line.IndexOf('{', close1 + 1) : -1;
                    int close2 = open2 >= 0 ? line.IndexOf('}', open2 + 1) : -1;
                    int open3 = close2 >= 0 ? line.IndexOf('{', close2 + 1) : -1;
                    int id;
                    if (open3 >= 0 && int.TryParse(line.Substring(1, close1 - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                    {
                        flush();
                        currentId = id;
                        int lastClose = line.LastIndexOf('}');
                        if (lastClose > open3) body.Append(line.Substring(open3 + 1, lastClose - open3 - 1));
                        continue;
                    }
                }
                if (currentId >= 0) body.Append(' ').Append(line);
            }
            flush();
            return result;
        }

        private static string Clean(string text)
        {
            return text.Replace("\\n", " ").Replace("\n", " ").Trim();
        }
    }
}
