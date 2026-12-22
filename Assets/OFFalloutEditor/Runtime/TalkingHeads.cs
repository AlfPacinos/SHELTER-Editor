using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The talking heads and backgrounds of the dialogue window, by their line in heads.lst and backgrnd.lst.</summary>
    public sealed class TalkingHeads
    {
        public sealed class Entry { public int Index; public string Name, Path; }

        public const int Width = 388, Height = 200;
        public readonly List<Entry> Heads = new List<Entry>(), Backgrounds = new List<Entry>();

        public static TalkingHeads Load(GameFileSystem fs)
        {
            var t = new TalkingHeads();
            if (fs == null) return t;
            // Heads need their three moods; mods list many names with no pictures.
            Read(fs, "art/heads/heads.lst", (i, name) =>
            {
                string p = "art/heads/" + name;
                if (fs.FileExists(p + "nf1.frm") && fs.FileExists(p + "gf1.frm") && fs.FileExists(p + "bf1.frm")) t.Heads.Add(new Entry { Index = i, Name = name, Path = p + "nf1.frm" });
            });
            Read(fs, "art/backgrnd/backgrnd.lst", (i, name) =>
            {
                string p = "art/backgrnd/" + name;
                if (i > 0 && fs.FileExists(p)) t.Backgrounds.Add(new Entry { Index = i, Name = System.IO.Path.GetFileNameWithoutExtension(name), Path = p });
            });
            return t;
        }

        private static void Read(GameFileSystem fs, string list, System.Action<int, string> add)
        {
            byte[] data = fs.ReadFile(list);
            if (data == null) return;
            string[] lines = Encoding.GetEncoding(28591).GetString(data).Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string name = lines[i].Split(',', ';', ' ', '\t')[0].Trim().ToLowerInvariant();
                if (name.Length > 0) add(i, name);
            }
        }

        public Entry Head(int index) { return Heads.Find(h => h.Index == index); }
        public Entry Background(int index) { return Backgrounds.Find(b => b.Index == index); }

        /// <summary>The picture as the dialogue window shows it, every "step" pixels. Null when neither exists.</summary>
        public Texture2D Picture(GameArt art, int head, int background, int step)
        {
            Entry h = Head(head), b = Background(background);
            FrmFrame hf = h != null ? art.GetFrame(h.Path, 0, 0) : null, bf = b != null ? art.GetFrame(b.Path, 0, 0) : null;
            if (hf == null && bf == null) return null;
            int w = Width / step, tall = Height / step;
            var px = new Color32[w * tall];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(12, 12, 14, 255);
            if (bf != null) Draw(px, w, tall, bf, 0, 0, step, art.PaletteArgb, false);
            // The head stands on the lower edge, in the middle, moved by its own offsets, as in the game.
            if (hf != null) Draw(px, w, tall, hf, (Width - hf.Width) / 2 + hf.ArtOffsetX + hf.OffsetX, Height - hf.Height + hf.ArtOffsetY, step, art.PaletteArgb, true);
            var tex = new Texture2D(w, tall, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static void Draw(Color32[] px, int w, int tall, FrmFrame f, int left, int top, int step, uint[] pal, bool see)
        {
            for (int y = 0; y < tall; y++)
                for (int x = 0; x < w; x++)
                {
                    int sx = x * step - left, sy = y * step - top;
                    if (sx < 0 || sy < 0 || sx >= f.Width || sy >= f.Height) continue;
                    byte index = f.Pixels[sy * f.Width + sx];
                    if (see && index == 0) continue;
                    uint c = pal[index];
                    px[(tall - 1 - y) * w + x] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
        }
    }
}
