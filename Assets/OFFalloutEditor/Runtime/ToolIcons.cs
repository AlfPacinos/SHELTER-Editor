using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The small pictures in the tool column: 12 by 12 dots, three signs for each row.</summary>
    public static class ToolIcons
    {
        private const int Side = 12, Grow = 4;
        private static readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>();

        public static readonly Dictionary<string, string> Dots = new Dictionary<string, string>
        {
            { "Select", "800C00E00F00F80FC0FE0FF0F80D808C00C0" },
            { "Area", "EF7801801000801801801801000801801EF7" },
            { "Object", "060198606801E079998618618616661F8060" },
            { "Delete", "0000607FE0003FC2942942942942943FC000" },
            { "Floor", "000060198606861198606801606198060000" },
            { "Roof", "0600F019830C606C03000402402402402000" },
            { "Entrance", "2003F83FC3FE3FC3F8200200200200700F80" },
            { "Building", "0601F87FEFFF4024DA4DA4024C24C24C27FE" },
            { "WallLine", "FFF841841FFFA11A11FFF841841FFF000000" },
            { "Door", "3FC204204204204214214204204204FFF000" },
            { "Window", "0007FE4624624627FE7FE4624624627FEFFF" },
            { "Fill", "0C0160230418FFA7FA3F71E70C7002000000" },
            { "FillRect", "AAA000BFA3F8BFA3F8BFA3F8BFA000AAA000" },
            { "Erase", "00001803C07E0FF17E23C4184302601C03FF" },
            { "Road", "0F009019816816830C264264666402462C63" },
            { "Blocker", "0F030C50248284182181140A40630C0F0000" },
            { "ExitGrid", "FE08008108188FC8FE8FC818810800FE0000" },
            { "Street", "C007801E047831E0C7C317881E007801E006" },
            { "Ruin", "808C0CC1CE1EF3EFFE886886FFEFFEFFF000" },
            { "Cave", "0F83FC7FE79EF0FE07E07C03C03C03C03000" },
            { "Basement", "FFF4024027E202213A10A10A7C23821027FE" },
            { "Upstairs", "0400E01F004004604603C03C1E01E0F00F00" },
            { "Spray", "530A30578A784FC0840B40B40B40840FC000" },
            { "Ground", "0001803C07E6FF7FFF000492000924000249" }
        };

        /// <summary>White on nothing, so that it takes any colour. Null for a name without a picture.</summary>
        public static Texture2D Of(string name)
        {
            if (made.TryGetValue(name, out Texture2D t) && t != null) return t;
            if (!Dots.TryGetValue(name, out string dots)) return null;
            int n = Side * Grow;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                int row = Convert.ToInt32(dots.Substring((Side - 1 - y / Grow) * 3, 3), 16);
                for (int x = 0; x < n; x++) pixels[y * n + x] = new Color32(255, 255, 255, (byte)((row >> (Side - 1 - x / Grow) & 1) * 255));
            }
            t = new Texture2D(n, n, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(pixels);
            t.Apply(true);
            made[name] = t;
            return t;
        }
    }
}
