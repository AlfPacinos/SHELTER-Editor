using System;

namespace OFFalloutEditor
{
    /// <summary>Soft chance: the same place always gives the same number, so a part of a map can be drawn again without a seam.</summary>
    public static class WorldNoise
    {
        public static float Soft(float from, float to, float x)
        {
            x = (x - from) / (to - from);
            x = x < 0 ? 0 : x > 1 ? 1 : x;
            return x * x * (3 - 2 * x);
        }

        /// <summary>From -1 to 1, with hills about "size" pixels wide.</summary>
        public static float At(float x, float y, float size, int seed)
        {
            x /= size;
            y /= size;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = Soft(0, 1, x - ix), fy = Soft(0, 1, y - iy);
            float a = Dice(ix, iy, seed), b = Dice(ix + 1, iy, seed), c = Dice(ix, iy + 1, seed), d = Dice(ix + 1, iy + 1, seed);
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        public static float Dice(int x, int y, int seed)
        {
            unchecked
            {
                uint v = (uint)(x * 374761393 + y * 668265263 + seed * 974711);
                v = (v ^ v >> 13) * 1274126177;
                return ((v ^ v >> 16) & 0xFFFF) / 32767.5f - 1;
            }
        }
    }
}
