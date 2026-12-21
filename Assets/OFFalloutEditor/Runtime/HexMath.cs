using System;

namespace OFFalloutEditor
{
    /// <summary>Fast conversion from a world point to the nearest hex.</summary>
    public static class HexMath
    {
        /// <summary>Nearest hex to a world point, or -1 when the point is off the map.</summary>
        public static int WorldToHex(float x, float y, out float distanceSquared)
        {
            // HexCenter moves about (24, -6) per hex column and (16, 12) per hex row; invert that, then search nearby.
            float lx = x - 16f, ly = y - 8f;
            float column = (12f * lx - 16f * ly) / 384f;
            float row = (6f * lx + 24f * ly) / 384f;
            int baseHx = (int)Math.Round(column), baseHy = (int)Math.Round(row);
            int best = -1;
            float bestD = float.MaxValue;
            for (int hy = baseHy - 2; hy <= baseHy + 2; hy++)
            {
                if (hy < 0 || hy >= MapConstants.HexHeight) continue;
                for (int hx = baseHx - 2; hx <= baseHx + 2; hx++)
                {
                    if (hx < 0 || hx >= MapConstants.HexWidth) continue;
                    int tile = hy * MapConstants.HexWidth + (MapConstants.HexWidth - 1 - hx);
                    MapScenePainter.HexCenter(tile, out float cx, out float cy);
                    float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d < bestD) { bestD = d; best = tile; }
                }
            }
            distanceSquared = bestD;
            return best;
        }
    }
}
