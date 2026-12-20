using System;
using System.Collections.Generic;
using System.IO;

namespace OFFalloutEditor
{
    public sealed class FrmFrame
    {
        public int Width;
        public int Height;
        public byte[] Pixels;
        public int OffsetX;
        public int OffsetY;
        public int ArtOffsetX;
        public int ArtOffsetY;
        public string Path = "";
        public int Direction;
    }

    /// <summary>
    /// Reads Fallout palettes and FRM art without using Unity APIs, so the same code runs in the editor and in standalone builds.
    /// </summary>
    public sealed class GameArt
    {
        private readonly GameFileSystem vfs;
        private readonly List<string>[] lists = new List<string>[6];
        private readonly Dictionary<int, string> tilePathCache = new Dictionary<int, string>();
        private readonly Dictionary<int, string> objectPathCache = new Dictionary<int, string>();
        private readonly Dictionary<string, FrmFrame> frameCache = new Dictionary<string, FrmFrame>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> frameCacheOrder = new Queue<string>();
        private const int FrameCacheLimit = 100000;

        public bool Ready { get; private set; }
        public uint[] PaletteArgb { get; private set; }

        public GameArt(GameFileSystem vfs)
        {
            this.vfs = vfs;
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<string>();
            LoadPalette();
            LoadLists();
            Ready = lists[4].Count > 0 || lists[1].Count > 0 || lists[2].Count > 0;
        }

        public void Dispose() { }

        /// <summary>Reads the tile and object art a map uses, so the first draw is fast.</summary>
        public void Preload(FalloutMap map)
        {
            if (!Ready || map == null) return;
            for (int elevation = 0; elevation < MapConstants.ElevationCount; elevation++)
            {
                uint[] tiles = map.Tiles[elevation];
                if (tiles == null) continue;
                foreach (uint value in tiles)
                {
                    int floorId = (int)(value & 0x0FFF);
                    if (floorId != 0 && floorId != MapConstants.NoTile) GetTileFrame(floorId);
                    int roofId = (int)((value >> 16) & 0x0FFF);
                    if (roofId != 0 && roofId != MapConstants.NoTile) GetTileFrame(roofId);
                }
                foreach (MapObject obj in map.Objects[elevation])
                {
                    if (obj != null) GetObjectFrame(obj.Fid, obj.Rotation, obj.Frame);
                }
            }
        }

        public string ResolveTileArt(int tileId)
        {
            if (tileId <= 0) return null;
            string cached;
            if (tilePathCache.TryGetValue(tileId, out cached)) return string.IsNullOrEmpty(cached) ? null : cached;
            var list = lists[4];
            if (tileId >= list.Count) { tilePathCache[tileId] = ""; return null; }
            string token = CleanToken(list[tileId]);
            if (string.IsNullOrEmpty(token) || token.StartsWith("reserved", StringComparison.OrdinalIgnoreCase))
            {
                tilePathCache[tileId] = "";
                return null;
            }
            if (!token.EndsWith(".frm", StringComparison.OrdinalIgnoreCase)) token += ".frm";
            string path = "art/tiles/" + token.ToLowerInvariant();
            tilePathCache[tileId] = path;
            return path;
        }

        public string ResolveObjectArt(int fid)
        {
            string cached;
            if (objectPathCache.TryGetValue(fid, out cached)) return string.IsNullOrEmpty(cached) ? null : cached;
            int type = (fid >> 24) & 0x0F;
            int index = fid & 0x0FFF;
            if (type < 0 || type > 5 || index < 0)
            {
                objectPathCache[fid] = "";
                return null;
            }
            var list = lists[type];
            if (index >= list.Count)
            {
                objectPathCache[fid] = "";
                return null;
            }
            string token = CleanToken(list[index]);
            if (string.IsNullOrEmpty(token) || token.StartsWith("reserved", StringComparison.OrdinalIgnoreCase))
            {
                objectPathCache[fid] = "";
                return null;
            }

            string folder = ArtFolder(type);
            string fileName;
            if (type == 1)
            {
                int comma = token.IndexOf(',');
                if (comma >= 0) token = token.Substring(0, comma).Trim();
                int anim = (fid >> 16) & 0xFF;
                int weapon = (fid >> 12) & 0x0F;
                char primaryWeapon;
                char primaryAnim;
                if (anim == 0) { primaryWeapon = weapon == 0 ? 'a' : (char)('d' + Math.Min(10, weapon) - 1); primaryAnim = 'a'; }
                else if (anim == 1) { primaryWeapon = weapon == 0 ? 'a' : (char)('d' + Math.Min(10, weapon) - 1); primaryAnim = 'b'; }
                else if (anim >= 20 && anim <= 35) { primaryWeapon = 'b'; primaryAnim = (char)('a' + anim - 20); }
                else if (anim >= 48 && anim <= 63) { primaryWeapon = 'r'; primaryAnim = (char)('a' + anim - 48); }
                else { primaryWeapon = 'a'; primaryAnim = 'a'; }

                string[] candidates = new string[]
                {
                    token + primaryWeapon + primaryAnim + ".frm",
                    token + 'a' + primaryAnim + ".frm",
                    token + "aa.frm"
                };
                fileName = null;
                foreach (string candidate in candidates)
                {
                    if (vfs.FileExists("art/" + folder + "/" + candidate.ToLowerInvariant()))
                    {
                        fileName = candidate;
                        break;
                    }
                }
                if (fileName == null) fileName = token + primaryWeapon + primaryAnim + ".frm";
            }
            else
            {
                fileName = token;
                if (!fileName.EndsWith(".frm", StringComparison.OrdinalIgnoreCase)) fileName += ".frm";
            }

            string path = "art/" + folder + "/" + fileName.ToLowerInvariant();
            objectPathCache[fid] = path;
            return path;
        }

        public FrmFrame GetTileFrame(int tileId)
        {
            string path = ResolveTileArt(tileId);
            return path == null ? null : GetFrame(path, 0, 0);
        }

        public FrmFrame GetObjectFrame(int fid, int rotation, int frameIndex)
        {
            string path = ResolveObjectArt(fid);
            return path == null ? null : GetFrame(path, rotation, frameIndex);
        }

        public FrmFrame GetFrame(string path, int direction, int frameIndex)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int dir = direction;
            if (dir < 0 || dir > 5) dir = 0;
            if (frameIndex < 0) frameIndex = 0;
            string key = path + "|" + dir + "|" + frameIndex;
            FrmFrame cached;
            if (frameCache.TryGetValue(key, out cached)) return cached;

            byte[] data = vfs.ReadFile(path);
            if (data == null || data.Length < 0x3E)
            {
                CacheFrame(key, null);
                return null;
            }

            int version = (int)ReadBe32(data, 0x00);
            int framesPerDirection = ReadBe16(data, 0x08);
            if (framesPerDirection <= 0) framesPerDirection = 1;

            short[] xOffsets = new short[6];
            short[] yOffsets = new short[6];
            uint[] dataOffsets = new uint[6];
            for (int i = 0; i < 6; i++)
            {
                xOffsets[i] = ReadBe16Signed(data, 0x0A + i * 2);
                yOffsets[i] = ReadBe16Signed(data, 0x16 + i * 2);
                dataOffsets[i] = ReadBe32(data, 0x22 + i * 4);
            }

            // Non-directional art stores every rotation at offset 0. Walk back to the first equal offset.
            int normalizedDir = dir;
            while (normalizedDir > 0 && dataOffsets[normalizedDir] == dataOffsets[normalizedDir - 1]) normalizedDir--;

            if (frameIndex >= framesPerDirection) frameIndex = 0;

            long position = 0x3E + dataOffsets[normalizedDir];
            for (int i = 0; i < frameIndex; i++)
            {
                if (position + 12 > data.Length) break;
                int w = ReadBe16(data, (int)position);
                int h = ReadBe16(data, (int)position + 2);
                uint size = ReadBe32(data, (int)position + 4);
                int bytes = size == 0 ? w * h : (int)size;
                if (bytes < 0) bytes = 0;
                position += 12 + bytes;
            }

            if (position + 12 > data.Length)
            {
                CacheFrame(key, null);
                return null;
            }

            int width = ReadBe16(data, (int)position);
            int height = ReadBe16(data, (int)position + 2);
            uint sizeField = ReadBe32(data, (int)position + 4);
            short frameX = ReadBe16Signed(data, (int)position + 8);
            short frameY = ReadBe16Signed(data, (int)position + 10);
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
            {
                CacheFrame(key, null);
                return null;
            }

            int pixelCount = width * height;
            if (position + 12 + pixelCount > data.Length)
            {
                CacheFrame(key, null);
                return null;
            }

            byte[] pixels = new byte[pixelCount];
            Array.Copy(data, (int)position + 12, pixels, 0, pixelCount);

            var frame = new FrmFrame
            {
                Width = width,
                Height = height,
                Pixels = pixels,
                OffsetX = frameX,
                OffsetY = frameY,
                ArtOffsetX = xOffsets[normalizedDir],
                ArtOffsetY = yOffsets[normalizedDir],
                Path = path,
                Direction = normalizedDir
            };
            CacheFrame(key, frame);
            return frame;
        }

        private void CacheFrame(string key, FrmFrame frame)
        {
            if (frameCache.Count >= FrameCacheLimit)
            {
                int removeCount = Math.Max(1, frameCache.Count / 4);
                for (int i = 0; i < removeCount && frameCacheOrder.Count > 0; i++)
                {
                    string oldKey = frameCacheOrder.Dequeue();
                    frameCache.Remove(oldKey);
                }
            }
            frameCache[key] = frame;
            frameCacheOrder.Enqueue(key);
        }

        private void LoadPalette()
        {
            PaletteArgb = new uint[256];
            byte[] pal = vfs.ReadFile("color.pal");
            byte[] rgb = new byte[768];
            if (pal != null && pal.Length >= 768) Array.Copy(pal, 0, rgb, 0, 768);

            for (int i = 0; i < 256; i++)
            {
                if (i == 0)
                {
                    PaletteArgb[i] = 0;
                    continue;
                }
                if (i == 255)
                {
                    PaletteArgb[i] = 0xFFFFFFFF;
                    continue;
                }
                if (i >= 229 && i <= 254)
                {
                    PaletteArgb[i] = AnimatedColor(i);
                    continue;
                }
                int r = rgb[i * 3];
                int g = rgb[i * 3 + 1];
                int b = rgb[i * 3 + 2];
                if (r > 63 || g > 63 || b > 63)
                {
                    // Some mods store full 0..255 components. Keep them as-is.
                }
                else
                {
                    r = (r << 2) | (r >> 4);
                    g = (g << 2) | (g >> 4);
                    b = (b << 2) | (b >> 4);
                }
                PaletteArgb[i] = 0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
            }
        }

        private static uint AnimatedColor(int index)
        {
            // Approximate Fallout color-cycle ranges. Exact phase animation is not needed for a static map view.
            if (index <= 232) return ColorRgb(0, 120 + (index - 229) * 35, 0);
            if (index <= 236) return ColorRgb(0, 0, 120 + (index - 233) * 35);
            if (index <= 240) return ColorRgb(255, 170 - (index - 237) * 40, 0);
            if (index <= 244) return ColorRgb(0, 180 + (index - 241) * 20, 180 + (index - 241) * 20);
            if (index <= 248) return ColorRgb(180 + (index - 245) * 20, 0, 180 + (index - 245) * 20);
            if (index <= 252) return ColorRgb(220, 220, 80 + (index - 249) * 40);
            return ColorRgb(220, 40, 40);
        }

        private static uint ColorRgb(int r, int g, int b)
        {
            return 0xFF000000u | ((uint)Math.Max(0, Math.Min(255, r)) << 16) | ((uint)Math.Max(0, Math.Min(255, g)) << 8) | (uint)Math.Max(0, Math.Min(255, b));
        }

        private void LoadLists()
        {
            string[] folders = new string[] { "items", "critters", "scenery", "walls", "tiles", "misc" };
            for (int i = 0; i < folders.Length; i++)
            {
                lists[i] = ReadList("art/" + folders[i] + "/" + folders[i] + ".lst");
            }
        }

        private List<string> ReadList(string path)
        {
            var result = new List<string>();
            byte[] bytes = vfs.ReadFile(path);
            if (bytes == null) return result;
            foreach (string line in ProtoDatabase.SplitLines(bytes))
            {
                string token = CleanToken(line);
                result.Add(token);
            }
            return result;
        }

        private static string CleanToken(string line)
        {
            string token = (line ?? "").Trim();
            int cut = token.IndexOfAny(new char[] { ' ', '\t', ';', ',' });
            if (cut >= 0) token = token.Substring(0, cut);
            return token.Trim();
        }

        private static string ArtFolder(int type)
        {
            switch (type)
            {
                case 0: return "items";
                case 1: return "critters";
                case 2: return "scenery";
                case 3: return "walls";
                case 4: return "tiles";
                case 5: return "misc";
                default: return "items";
            }
        }

        private static int ReadBe16(byte[] data, int offset)
        {
            if (offset < 0 || offset + 2 > data.Length) return 0;
            return (data[offset] << 8) | data[offset + 1];
        }

        private static short ReadBe16Signed(byte[] data, int offset)
        {
            int value = ReadBe16(data, offset);
            if (value >= 0x8000) value -= 0x10000;
            return (short)value;
        }

        private static uint ReadBe32(byte[] data, int offset)
        {
            if (offset < 0 || offset + 4 > data.Length) return 0;
            return (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
        }
    }
}