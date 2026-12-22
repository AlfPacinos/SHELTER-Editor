using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class GameArt
    {
        /// <summary>How many pictures the art of an object has in each direction.</summary>
        public int FrameCount(int fid)
        {
            string path = ResolveObjectArt(fid);
            byte[] d = path == null ? null : vfs.ReadFile(path);
            return d == null || d.Length < 0x3E ? 0 : System.Math.Max(1, (int)ReadBe16(d, 0x08));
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
            long size = FrameBytes(frame);
            if (frameCacheBytes + size > FrameCacheByteLimit)
            {
                // Drop the oldest quarter of the frames.
                int removeCount = Math.Max(1, frameCache.Count / 4);
                for (int i = 0; i < removeCount && frameCacheOrder.Count > 0; i++)
                {
                    string oldKey = frameCacheOrder.Dequeue();
                    FrmFrame old;
                    if (frameCache.TryGetValue(oldKey, out old)) frameCacheBytes -= FrameBytes(old);
                    frameCache.Remove(oldKey);
                }
            }
            frameCache[key] = frame;
            frameCacheOrder.Enqueue(key);
            frameCacheBytes += size;
        }

        // Pixel bytes plus a small fixed cost, so empty (null) entries also count.
        private static long FrameBytes(FrmFrame frame)
        {
            return 64 + (frame != null && frame.Pixels != null ? frame.Pixels.Length : 0);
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
            lists[InventoryArt] = ReadList("art/inven/inven.lst");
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
                case InventoryArt: return "inven";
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
