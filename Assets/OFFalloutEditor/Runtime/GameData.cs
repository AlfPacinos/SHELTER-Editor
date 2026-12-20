using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Read-only view of a game DAT archive (Fallout 1 DAT1 or Fallout 2 DAT2).</summary>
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

    /// <summary>Read-only view of a Fallout 1 DAT1 archive (big-endian directory at the start, LZSS blocks).</summary>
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
    public sealed class GameFileSystem : IDisposable
    {
        public string GameRoot { get; private set; }
        public string DataFolder { get { return System.IO.Path.Combine(GameRoot, "data"); } }
        public bool IsFallout1 { get; private set; }

        // All file sources in engine priority order. Loose folders and DAT archives share one list,
        // so a later mod in mods_order.txt wins even when one mod is a folder and the other a .dat.
        private interface IFileSource { byte[] Read(string relativePath); bool Has(string relativePath); }
        private sealed class LooseSource : IFileSource
        {
            public readonly string Dir;
            public LooseSource(string dir) { Dir = dir; }
            public byte[] Read(string relativePath)
            {
                string candidate = System.IO.Path.Combine(Dir, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
                return File.Exists(candidate) ? File.ReadAllBytes(candidate) : null;
            }
            public bool Has(string relativePath)
            {
                return File.Exists(System.IO.Path.Combine(Dir, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            }
        }
        private sealed class ArchiveSource : IFileSource
        {
            public readonly IArchive Archive;
            public ArchiveSource(IArchive archive) { Archive = archive; }
            public byte[] Read(string relativePath)
            {
                return Archive.Contains(relativePath) ? Archive.Read(relativePath) : null;
            }
            public bool Has(string relativePath) { return Archive.Contains(relativePath); }
        }

        private readonly List<IFileSource> sources = new List<IFileSource>();
        private readonly List<IArchive> archives = new List<IArchive>();
        private readonly List<string> looseDirs = new List<string>();
        private readonly HashSet<string> looseDirKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> baseArchiveNames = new List<string>();
        public readonly List<string> ModNames = new List<string>();
        public string ArchiveSummary { get; private set; }
        public string ModSummary { get { return string.Join(", ", ModNames.ToArray()); } }

        private GameFileSystem() { }

        public static GameFileSystem Open(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                throw new DirectoryNotFoundException("The game folder does not exist: " + folder);
            string full = System.IO.Path.GetFullPath(folder).TrimEnd('\\', '/');
            string root = full;
            if (!File.Exists(System.IO.Path.Combine(root, "master.dat")))
            {
                string parent = System.IO.Path.GetDirectoryName(root);
                if (!string.IsNullOrEmpty(parent) && File.Exists(System.IO.Path.Combine(parent, "master.dat"))) root = parent;
            }
            var vfs = new GameFileSystem();
            vfs.GameRoot = root;

            // Engine order from ddraw.ini: master_patches > critter_patches > mods_order.txt > PatchFileXX > patchXXX.dat > sfall.dat > critter.dat > f2_res_patches > f2_res_dat > master.dat
            Dictionary<string, string> cfg = IniValues(System.IO.Path.Combine(root, "fallout2.cfg"), "system");
            vfs.AddLooseDir(vfs.ResolvePath(root, CfgValue(cfg, "master_patches", "data")));
            vfs.AddLooseDir(vfs.ResolvePath(root, CfgValue(cfg, "critter_patches", "data")));
            vfs.AddLooseDir(vfs.DataFolder);

            // sfall mods: mods/mods_order.txt is loaded top to bottom, so later lines override earlier lines.
            var modEntries = new List<string>();
            string modOrderPath = System.IO.Path.Combine(root, "mods", "mods_order.txt");
            if (File.Exists(modOrderPath))
            {
                foreach (string raw in File.ReadAllLines(modOrderPath))
                {
                    string line = CleanListLine(raw);
                    if (line.Length > 0) modEntries.Add(line);
                }
            }
            for (int i = modEntries.Count - 1; i >= 0; i--) vfs.AddModEntry(root, modEntries[i], true, modEntries[i]);
            vfs.ModNames.Reverse();

            // ddraw.ini [ExtraPatches] PatchFileXX: larger numbers take precedence over smaller numbers.
            Dictionary<string, string> extra = IniValues(System.IO.Path.Combine(root, "ddraw.ini"), "ExtraPatches");
            var patchFiles = new List<KeyValuePair<int, string>>();
            foreach (var pair in extra)
            {
                int index;
                if (!pair.Key.StartsWith("PatchFile", StringComparison.OrdinalIgnoreCase)) continue;
                if (!int.TryParse(pair.Key.Substring(9), out index)) continue;
                string value = CleanListLine(pair.Value);
                if (value.Length > 0) patchFiles.Add(new KeyValuePair<int, string>(index, value));
            }
            patchFiles.Sort((a, b) => b.Key.CompareTo(a.Key));
            foreach (var pair in patchFiles) vfs.AddModEntry(root, pair.Value, false, null);

            // patchXXX.dat files: larger numbers take precedence over smaller numbers.
            var patchDats = new List<string>();
            foreach (string path in Directory.GetFiles(root, "patch*.dat"))
            {
                string name = System.IO.Path.GetFileName(path);
                if (name.Length == 12 && name.StartsWith("patch", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) && IsDigits(name.Substring(5, 3)))
                    patchDats.Add(name);
            }
            patchDats.Sort((a, b) => b.CompareTo(a));
            foreach (string name in patchDats) vfs.AddArchive(System.IO.Path.Combine(root, name), null);

            // Base archives in engine priority order: sfall.dat > critter.dat > f2_res_patches > f2_res_dat > master.dat.
            vfs.AddArchive(System.IO.Path.Combine(root, "sfall.dat"), null);
            vfs.AddArchive(System.IO.Path.Combine(root, "critter.dat"), null);
            string f2ResPatches = CfgValue(IniValues(System.IO.Path.Combine(root, "f2_res.ini"), "MAIN"), "f2_res_patches", "");
            if (f2ResPatches.Length > 0) vfs.AddModEntry(root, f2ResPatches, false, null);
            string f2ResDat = CfgValue(cfg, "f2_res_dat", "");
            if (f2ResDat.Length > 0) vfs.AddModEntry(root, f2ResDat, false, null);
            vfs.AddArchive(System.IO.Path.Combine(root, "master.dat"), null);
            vfs.IsFallout1 = vfs.archives.Any(a => a is Dat1Archive);

            // Loose files in the game root stay available (old behavior), below every archive.
            vfs.AddLooseDir(root);

            string summary = vfs.baseArchiveNames.Count == 0 ? "no DAT archives" : string.Join(", ", vfs.baseArchiveNames.ToArray());
            if (vfs.ModNames.Count > 0) summary += " + " + vfs.ModNames.Count + " mod(s) from mods_order.txt";
            vfs.ArchiveSummary = summary;
            return vfs;
        }

        public bool HasArchives { get { return archives.Count > 0; } }

        /// <summary>True when any source has the file. Does not read or unpack it.</summary>
        public bool FileExists(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return false;
            foreach (var source in sources)
            {
                if (source.Has(rel)) return true;
            }
            return false;
        }

        public byte[] ReadFile(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return null;
            foreach (var source in sources)
            {
                byte[] data = source.Read(rel);
                if (data != null) return data;
            }
            return null;
        }

        /// <summary>Base map names (with extension) found in loose folders and archives.</summary>
        public List<string> ListMapNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in looseDirs)
            {
                string mapsDir = System.IO.Path.Combine(dir, "maps");
                if (!Directory.Exists(mapsDir)) continue;
                foreach (string file in Directory.GetFiles(mapsDir))
                {
                    string ext = System.IO.Path.GetExtension(file).ToUpperInvariant();
                    if (ext == ".MAP" || ext == ".SAV") set.Add(System.IO.Path.GetFileNameWithoutExtension(file).ToUpperInvariant() + ".MAP");
                }
            }
            foreach (var archive in archives)
            {
                foreach (string key in archive.Keys)
                {
                    if (!key.StartsWith("maps/")) continue;
                    string rest = key.Substring(5);
                    if (rest.Contains('/')) continue;
                    if (rest.EndsWith(".map")) set.Add(System.IO.Path.GetFileNameWithoutExtension(rest).ToUpperInvariant() + ".MAP");
                }
            }
            return set.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Dialogue .MSG names found in the loose text folder and in the archives.</summary>
        public List<string> ListDialogueNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in looseDirs)
            {
                string dialogDir = System.IO.Path.Combine(dir, "text", "english", "dialog");
                if (!Directory.Exists(dialogDir)) continue;
                foreach (string file in Directory.GetFiles(dialogDir, "*.msg")) set.Add(System.IO.Path.GetFileName(file).ToUpperInvariant());
            }
            foreach (var archive in archives)
            {
                foreach (string key in archive.Keys)
                {
                    if (!key.StartsWith("text/english/dialog/")) continue;
                    string rest = key.Substring("text/english/dialog/".Length);
                    if (rest.Contains('/')) continue;
                    if (rest.EndsWith(".msg")) set.Add(System.IO.Path.GetFileName(rest).ToUpperInvariant());
                }
            }
            return set.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static bool IsGzip(byte[] data)
        {
            return data != null && data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B;
        }

        public static byte[] DecompressGzip(byte[] packed)
        {
            using (var input = new MemoryStream(packed, false))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                gzip.CopyTo(output);
                return output.ToArray();
            }
        }

        public byte[] ReadMapForEdit(string mapName)
        {
            string normalized = MapNaming.Normalize(mapName);
            string stem = MapNaming.BaseName(normalized).ToLowerInvariant();
            // First clean .MAP file in engine priority order. A loose map in data\maps wins over
            // archive maps (for example a map written by Test in Game), but a higher-priority mod
            // still wins over a lower-priority loose map.
            foreach (var source in sources)
            {
                var loose = source as LooseSource;
                if (loose != null)
                {
                    string candidate = System.IO.Path.Combine(loose.Dir, "maps", stem + ".map");
                    if (File.Exists(candidate)) return File.ReadAllBytes(candidate);
                    continue;
                }
                byte[] data = ((ArchiveSource)source).Archive.Read("maps/" + stem + ".map");
                if (data != null) return data;
            }
            // Loose .SAV working copies are gzip-compressed saved maps. They come after every clean .MAP.
            foreach (string dir in looseDirs)
            {
                string candidate = System.IO.Path.Combine(dir, "maps", stem + ".sav");
                if (!File.Exists(candidate)) continue;
                byte[] data = File.ReadAllBytes(candidate);
                if (IsGzip(data)) data = DecompressGzip(data);
                return data;
            }
            return null;
        }

        private static string CleanListLine(string raw)
        {
            string line = (raw ?? "").Trim().Trim('"');
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) return "";
            int comment = line.IndexOf(';');
            if (comment >= 0) line = line.Substring(0, comment).Trim();
            return line;
        }

        private static bool IsDigits(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
            {
                if (c < '0' || c > '9') return false;
            }
            return true;
        }

        private string ResolvePath(string baseDir, string relative)
        {
            if (string.IsNullOrEmpty(relative)) return baseDir;
            string cleaned = relative.Replace('\\', '/').TrimStart('/');
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(baseDir, cleaned.Replace('/', System.IO.Path.DirectorySeparatorChar)));
        }

        private void AddLooseDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string fullDir = System.IO.Path.GetFullPath(dir).TrimEnd('\\', '/');
            if (!looseDirKeys.Add(fullDir)) return;
            looseDirs.Add(fullDir);
            sources.Add(new LooseSource(fullDir));
        }

        private void AddArchive(string path, string label)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                IArchive archive = Dat1Archive.HasDat1Header(path) ? (IArchive)new Dat1Archive(path) : new DatArchive(path);
                archives.Add(archive);
                sources.Add(new ArchiveSource(archive));
                if (label != null) ModNames.Add(label);
                else baseArchiveNames.Add(System.IO.Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("Old Fallout Map Editor: could not open " + path + ": " + ex.Message);
            }
        }

        private void AddModEntry(string root, string entry, bool fromModsFolder, string label)
        {
            string[] bases = fromModsFolder
                ? new[] { System.IO.Path.Combine(root, "mods"), root }
                : new[] { root, System.IO.Path.Combine(root, "mods") };
            foreach (string baseDir in bases)
            {
                string path = ResolvePath(baseDir, entry);
                if (Directory.Exists(path))
                {
                    AddLooseDir(path);
                    if (label != null) ModNames.Add(label + "/");
                    return;
                }
                if (!File.Exists(path)) continue;
                if (!System.IO.Path.GetExtension(path).Equals(".dat", StringComparison.OrdinalIgnoreCase)) continue;
                AddArchive(path, label);
                return;
            }
        }

        private static Dictionary<string, string> IniValues(string path, string section)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return values;
            bool inside = false;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    int end = line.IndexOf(']');
                    inside = end > 1 && line.Substring(1, end - 1).Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inside) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return values;
        }

        private static string CfgValue(Dictionary<string, string> cfg, string key, string fallback)
        {
            string value;
            return cfg.TryGetValue(key, out value) && !string.IsNullOrEmpty(value) ? value : fallback;
        }

        public void Dispose()
        {
            foreach (var archive in archives) archive.Dispose();
            archives.Clear();
        }
    }

    public sealed class ProtoInfo
    {
        public int Pid;
        public int MessageId;
        public int Fid;
        public int Flags;
        public int Sid = -1;
        public int? Subtype;
        public string Name = "";
        public string FileName = "";
        public string TypeName = "";
        public string SubtypeName = "";

        public int LightDistance;
        public int LightIntensity;
        public int MaxHp;
        public int MaxAp;
        public int AiPacket;
        public int Team;
        public int AmmoTypePid;
        public int AmmoCapacity;
        public int Quantity;
        public int Charges;
        public int KeyCode;
        public int OpenFlags;
        public int DestBuiltTile;
        public int DestMap;

        public string DisplayLabel
        {
            get
            {
                string kind = string.IsNullOrEmpty(SubtypeName) ? TypeName : SubtypeName;
                return (string.IsNullOrEmpty(Name) ? FileName : Name) + "  [" + kind + ", 0x" + ((uint)Pid).ToString("X8") + "]";
            }
        }
    }

    public sealed class ProtoDatabase
    {
        public readonly Dictionary<int, ProtoInfo> ByPid = new Dictionary<int, ProtoInfo>();
        public readonly List<ProtoInfo> Catalog = new List<ProtoInfo>();
        public string[] ScriptNames = new string[0];
        public string[] TileNames = new string[0];
        public int LoadedFileCount;
        public int MissingFileCount;

        private struct ListDef
        {
            public string Folder;
            public string Lst;
            public string Msg;
            public string TypeName;
        }

        public static ProtoDatabase Load(GameFileSystem vfs)
        {
            var db = new ProtoDatabase();
            bool isFallout1 = vfs.IsFallout1;
            db.LoadScriptList(vfs);
            db.LoadTileList(vfs);
            var defs = new[]
            {
                new ListDef { Folder = "proto/items", Lst = "proto/items/items.lst", Msg = "text/english/game/pro_item.msg", TypeName = "Item" },
                new ListDef { Folder = "proto/critters", Lst = "proto/critters/critters.lst", Msg = "text/english/game/pro_crit.msg", TypeName = "Critter" },
                new ListDef { Folder = "proto/scenery", Lst = "proto/scenery/scenery.lst", Msg = "text/english/game/pro_scen.msg", TypeName = "Scenery" },
                new ListDef { Folder = "proto/walls", Lst = "proto/walls/walls.lst", Msg = "text/english/game/pro_wall.msg", TypeName = "Wall" },
                new ListDef { Folder = "proto/misc", Lst = "proto/misc/misc.lst", Msg = "text/english/game/pro_misc.msg", TypeName = "Misc" }
            };

            foreach (var def in defs)
            {
                byte[] listBytes = vfs.ReadFile(def.Lst);
                if (listBytes == null) continue;
                string[] relNames = SplitLines(listBytes);
                Dictionary<int, string> messages = MsgFile.Read(vfs.ReadFile(def.Msg));
                for (int line = 0; line < relNames.Length; line++)
                {
                    string file = relNames[line];
                    int cut = file.IndexOfAny(new[] { ' ', '\t', ';', ',' });
                    if (cut >= 0) file = file.Substring(0, cut);
                    if (string.IsNullOrEmpty(file)) continue;
                    if (!file.EndsWith(".pro", StringComparison.OrdinalIgnoreCase)) file += ".pro";
                    byte[] raw = vfs.ReadFile(def.Folder + "/" + file);
                    // Misc prototypes are only 28 bytes; item/critter/scenery/wall files are longer.
                    if (raw == null || raw.Length < 28) { db.MissingFileCount++; continue; }
                    try
                    {
                        var info = Parse(raw, def.TypeName, file, isFallout1);
                        if (info.Pid == 0) continue;
                        if (messages.TryGetValue(info.MessageId, out string name)) info.Name = name;
                        if (string.IsNullOrEmpty(info.Name)) info.Name = System.IO.Path.GetFileNameWithoutExtension(file);
                        db.ByPid[info.Pid] = info;
                        db.Catalog.Add(info);
                        db.LoadedFileCount++;
                    }
                    catch
                    {
                        db.MissingFileCount++;
                    }
                }
            }
            // Engine built-in misc prototypes that have no .pro file on disk.
            AddBuiltin(db, 0x0500000C, 0x05000001, "Scroll Blocker");
            for (int i = 0; i < 8; i++) AddBuiltin(db, 0x05000010 + i, 0x05000011 + i, "Exit Grid " + (i + 1));
            db.Catalog.Sort((a, b) => a.Pid.CompareTo(b.Pid));
            return db;
        }

        private static void AddBuiltin(ProtoDatabase db, int pid, int fid, string name)
        {
            if (db.ByPid.ContainsKey(pid)) return;
            var info = new ProtoInfo { Pid = pid, Fid = fid, Name = name, TypeName = "Misc", SubtypeName = "Built-in", FileName = "(built-in)", MessageId = -1, Sid = -1 };
            db.ByPid[pid] = info;
            db.Catalog.Add(info);
        }

        private void LoadScriptList(GameFileSystem vfs)
        {
            byte[] bytes = vfs.ReadFile("scripts/scripts.lst");
            if (bytes == null) return;
            string[] lines = SplitLines(bytes);
            var names = new List<string>();
            foreach (string line in lines)
            {
                int cut = line.IndexOf(".int", StringComparison.OrdinalIgnoreCase);
                names.Add(cut >= 0 ? line.Substring(0, cut) : line.Trim());
            }
            ScriptNames = names.ToArray();
        }

        private void LoadTileList(GameFileSystem vfs)
        {
            byte[] bytes = vfs.ReadFile("art/tiles/tiles.lst");
            if (bytes == null) return;
            string[] lines = SplitLines(bytes);
            var names = new List<string>();
            foreach (string raw in lines)
            {
                int cut = raw.IndexOfAny(new[] { ' ', ',', ';', '\t' });
                names.Add(cut >= 0 ? raw.Substring(0, cut) : raw);
            }
            TileNames = names.ToArray();
        }

        public string ScriptName(int index)
        {
            return index >= 0 && index < ScriptNames.Length ? ScriptNames[index] : null;
        }

        public string TileName(int id)
        {
            return id >= 0 && id < TileNames.Length ? TileNames[id] : null;
        }

        public bool TryGet(int pid, out ProtoInfo info)
        {
            return ByPid.TryGetValue(pid, out info);
        }

        public int? SubtypeOf(int pid)
        {
            ProtoInfo info;
            return ByPid.TryGetValue(pid, out info) ? info.Subtype : null;
        }

        public static string[] SplitLines(byte[] bytes)
        {
            if (bytes == null) return new string[0];
            string text = Encoding.GetEncoding(28591).GetString(bytes);
            if (text.Length > 0 && text[text.Length - 1] == '\n') text = text.Substring(0, text.Length - 1);
            return text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        }

        private static int ReadI32(byte[] raw, int offset)
        {
            if (offset < 0 || offset + 4 > raw.Length) return 0;
            return (raw[offset] << 24) | (raw[offset + 1] << 16) | (raw[offset + 2] << 8) | raw[offset + 3];
        }

        private static ProtoInfo Parse(byte[] raw, string typeName, string fileName, bool isFallout1)
        {
            var p = new ProtoInfo();
            p.Pid = ReadI32(raw, 0);
            p.MessageId = ReadI32(raw, 4);
            p.Fid = ReadI32(raw, 8);
            p.LightDistance = ReadI32(raw, 0x0C);
            p.LightIntensity = ReadI32(raw, 0x10);
            p.Flags = ReadI32(raw, 0x14);
            p.TypeName = typeName;
            p.FileName = fileName;
            int type = PidUtil.TypeOf(p.Pid);
            // Tile and Misc PRO records have no script field (Misc files are only 0x1C bytes long).
            bool hasScript = type != (int)ObjectType.Tile && type != (int)ObjectType.Misc && raw.Length >= 0x20;
            p.Sid = hasScript ? ReadI32(raw, 0x1C) : -1;

            if (type == (int)ObjectType.Item)
            {
                p.Subtype = ReadI32(raw, 0x20);
                p.SubtypeName = PidUtil.ItemSubtypeName(p.Subtype.Value);
                if (p.Subtype.Value == 3)
                {
                    p.AmmoTypePid = ReadI32(raw, 0x39 + 14 * 4);
                    p.AmmoCapacity = ReadI32(raw, 0x39 + 15 * 4);
                }
                else if (p.Subtype.Value == 4) p.Quantity = ReadI32(raw, 0x39 + 1 * 4);
                else if (p.Subtype.Value == 5) p.Charges = ReadI32(raw, 0x39 + 2 * 4);
                else if (p.Subtype.Value == 6) p.KeyCode = ReadI32(raw, 0x39);
            }
            else if (type == (int)ObjectType.Critter)
            {
                p.AiPacket = ReadI32(raw, 0x24);
                p.Team = ReadI32(raw, 0x28);
                p.MaxHp = ReadI32(raw, 0x30 + 7 * 4) + ReadI32(raw, 0x30 + 35 * 4 + 7 * 4);
                p.MaxAp = ReadI32(raw, 0x30 + 8 * 4) + ReadI32(raw, 0x30 + 35 * 4 + 8 * 4);
            }
            else if (type == (int)ObjectType.Scenery)
            {
                p.Subtype = ReadI32(raw, 0x20);
                p.SubtypeName = PidUtil.ScenerySubtypeName(p.Subtype.Value);
                if (p.Subtype.Value == 0) p.OpenFlags = ReadI32(raw, 0x29);
                else if (p.Subtype.Value == 1 || p.Subtype.Value == 2)
                {
                    // Fallout 1 stairs store destination map first, then destination tile.
                    // Fallout 2 stairs and both elevators store destination tile first, then map.
                    if (isFallout1 && p.Subtype.Value == 1)
                    {
                        p.DestMap = ReadI32(raw, 0x29);
                        p.DestBuiltTile = ReadI32(raw, 0x2D);
                    }
                    else
                    {
                        p.DestBuiltTile = ReadI32(raw, 0x29);
                        p.DestMap = ReadI32(raw, 0x2D);
                    }
                }
                else if (p.Subtype.Value == 3 || p.Subtype.Value == 4) p.DestBuiltTile = ReadI32(raw, 0x29);
            }
            return p;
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
