namespace OFFalloutEditor
{
    /// <summary>The colours the Empathy perk gives to replies: good is blue, neutral green, bad red; lighter under the mouse.</summary>
    public static class EmpathyColors
    {
        // Colours as the game's code names them (5 bits each of red, green, blue): good, neutral, bad.
        private static readonly int[] Plain = { 31, 992, 31744 };
        private static readonly int[] Hover = { 31775, 32747, 32074 };

        /// <summary>The colour as 0xRRGGBB. The game looks it up in color.pal: 256 colours, then a table from each 5-bit colour to one of them.</summary>
        public static int Of(Reaction reaction, bool hover, byte[] pal)
        {
            int code = (hover ? Hover : Plain)[(int)reaction];
            if (pal != null && pal.Length >= 768 + 32768)
            {
                int at = pal[768 + code] * 3;
                if (pal[at] < 64 && pal[at + 1] < 64 && pal[at + 2] < 64)
                    return Full(pal[at], 6) << 16 | Full(pal[at + 1], 6) << 8 | Full(pal[at + 2], 6);
            }
            return Full(code >> 10 & 31, 5) << 16 | Full(code >> 5 & 31, 5) << 8 | Full(code & 31, 5);
        }

        /// <summary>The same colour, made brighter until it reads well on the dark panels: the game's blue is nearly as dark as they are. White is added only when full brightness is not enough.</summary>
        public static int Readable(int rgb)
        {
            int top = System.Math.Max(1, System.Math.Max(rgb >> 16 & 255, System.Math.Max(rgb >> 8 & 255, rgb & 255)));
            for (int step = 0; step <= 100; step++)
            {
                int full = System.Math.Min(255, top + step * 10), white = System.Math.Max(0, step - (255 - top + 9) / 10) * 2;
                int r = Mix((rgb >> 16 & 255) * full / top, white), g = Mix((rgb >> 8 & 255) * full / top, white), b = Mix((rgb & 255) * full / top, white);
                if (Light(r) * 0.2126 + Light(g) * 0.7152 + Light(b) * 0.0722 >= 0.3) return r << 16 | g << 8 | b;
            }
            return 0xFFFFFF;
        }

        private static int Mix(int value, int white) { return value + (255 - value) * System.Math.Min(100, white) / 100; }
        private static double Light(int value) { return System.Math.Pow(value / 255.0, 2.2); }
        private static int Full(int value, int bits) { return value * 255 / ((1 << bits) - 1); }
    }
}
