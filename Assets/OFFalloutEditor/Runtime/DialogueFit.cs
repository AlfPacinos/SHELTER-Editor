using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Whether the player's replies fit the dialogue window, counted the way the engine does it (game_dialog.cc in Fallout 2
    /// CE): replies start at pixel 5 and end before 112, a line of the font takes 10, and each reply adds 2. That is nine
    /// lines, or eight replies of one line. A reply that does not fit gets no button: the player can never pick it.
    /// </summary>
    public static class DialogueFit
    {
        private const int Top = 5, Bottom = 112, LineHeight = 10, ReplyGap = 2, AreaWidth = 383;
        /// <summary>Letter widths of the game's dialogue font (font1.aaf), with the space after each; 0 = not known.</summary>
        private static int[] widths;

        /// <summary>Reads the real letter widths from the game's font. Without them an average width is used.</summary>
        public static void UseFont(byte[] aaf)
        {
            widths = null;
            if (aaf == null || aaf.Length < 12 + 256 * 8 || aaf[0] != 'A' || aaf[1] != 'A' || aaf[2] != 'F') return;
            int Short(int at) { return (short)(aaf[at] << 8 | aaf[at + 1]); }
            int letter = Short(6), word = Short(8);
            var w = new int[256];
            for (int i = 0; i < 256; i++) w[i] = (i == ' ' ? word : Short(12 + i * 8)) + letter;
            widths = w;
        }

        public static int Width(string text) { return text.Sum(c => widths != null && c < 256 && widths[c] > 0 ? widths[c] : c == ' ' ? 5 : 7); }

        /// <summary>Lines the engine sets aside for a reply: its whole width, with the bullet, shared over the box.</summary>
        public static int Lines(string text) { return Math.Max(1, (Width("\x95 " + (text ?? "")) + AreaWidth - 1) / AreaWidth); }

        /// <summary>How many of these replies get no button when all of them show.</summary>
        public static int Hidden(IEnumerable<string> replies)
        {
            int top = Top, hidden = 0;
            foreach (string text in replies)
            {
                int height = Lines(text) * LineHeight + ReplyGap;
                if (top + height < Bottom) top += height; else hidden++;
            }
            return hidden;
        }

        /// <summary>Replies that are cut off when every condition passes. Smart and dumb replies are never on screen together.</summary>
        public static int Hidden(DialogueNode n)
        {
            return Math.Max(Hidden(n.Replies.Where(r => r.MinIq >= 0).Select(r => r.Text)), Hidden(n.Replies.Where(r => r.MinIq <= LowIq).Select(r => r.Text)));
        }

        /// <summary>The highest Intelligence that gets the dumb replies.</summary>
        public const int LowIq = 3;

        /// <summary>True when a player with low Intelligence has something to say.</summary>
        public static bool LowIntCanAnswer(DialogueNode n) { return n.Replies.Any(r => r.MinIq <= LowIq); }
    }
}
