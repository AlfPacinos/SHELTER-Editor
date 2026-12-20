using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Map edge files (.edg) used by the Fallout 1 and 2 high resolution patches.
    /// Header "EDGE" + big-endian version, then blocks of level and four edge hexes.
    /// </summary>
    public static class MapEdgeFile
    {
        public static List<EdgeBlock> CreateDefault(FalloutMap map)
        {
            var blocks = new List<EdgeBlock>();
            if (map == null) return blocks;
            foreach (int e in map.PresentElevations())
            {
                blocks.Add(new EdgeBlock { Elevation = e });
            }
            return blocks;
        }

        public static void EnsureBlocks(List<EdgeBlock> blocks, FalloutMap map)
        {
            if (blocks == null) return;
            var present = map.PresentElevations();
            blocks.RemoveAll(b => !present.Contains(b.Elevation));
            foreach (int e in present)
            {
                if (!blocks.Any(b => b.Elevation == e)) blocks.Add(new EdgeBlock { Elevation = e });
            }
            blocks.Sort((a, b) => a.Elevation.CompareTo(b.Elevation));
        }

        public static List<EdgeBlock> Read(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 8) throw new InvalidDataException("EDG file is too small.");
            if (data[0] != 'E' || data[1] != 'D' || data[2] != 'G' || data[3] != 'E')
                throw new InvalidDataException("Not an EDGE file (missing EDGE header).");
            int version = ReadI32(data, 4);
            if (version != 1 && version != 2) throw new InvalidDataException("Unsupported EDG version " + version + ".");
            var result = new List<EdgeBlock>();
            int pos = 8;
            bool[] firstSeen = new bool[MapConstants.ElevationCount];
            while (pos + 20 <= data.Length)
            {
                int level = ReadI32(data, pos);
                pos += 4;
                if (level < 0 || level >= MapConstants.ElevationCount) throw new InvalidDataException("Invalid EDG level " + level + ".");
                if (version == 2 && !firstSeen[level])
                {
                    if (pos + 24 > data.Length) throw new InvalidDataException("EDG version 2 block is cut short.");
                    pos += 20; // angled edge data + flags
                }
                firstSeen[level] = true;
                var block = new EdgeBlock();
                block.Elevation = level;
                block.Left = ReadI32(data, pos);
                block.Top = ReadI32(data, pos + 4);
                block.Right = ReadI32(data, pos + 8);
                block.Bottom = ReadI32(data, pos + 12);
                pos += 16;
                result.Add(block);
            }
            if (result.Count == 0) throw new InvalidDataException("EDG file has no edge blocks.");
            return result;
        }

        public static byte[] Write(IList<EdgeBlock> blocks, FalloutMap map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var list = blocks == null ? CreateDefault(map) : blocks.Where(b => map.HasElevation(b.Elevation)).OrderBy(b => b.Elevation).ToList();
            if (list.Count == 0) list = CreateDefault(map);
            var w = new BigEndianWriter();
            w.Bytes(Encoding.ASCII.GetBytes("EDGE"));
            w.Int32(1);
            foreach (var b in list)
            {
                w.Int32(b.Elevation);
                w.Int32(b.Left);
                w.Int32(b.Top);
                w.Int32(b.Right);
                w.Int32(b.Bottom);
            }
            return w.ToArray();
        }

        public static string GetEdgePath(string mapPath)
        {
            return Path.ChangeExtension(mapPath, ".edg");
        }

        private static int ReadI32(byte[] b, int p)
        {
            return (b[p] << 24) | (b[p + 1] << 16) | (b[p + 2] << 8) | b[p + 3];
        }
    }
}
