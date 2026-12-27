using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Turns FRM frames into small Unity textures for the sprite strip, prototype lists and the placement preview.</summary>
    public sealed class SpriteThumbnails
    {
        public const int MaxCached = 600;

        private sealed class Entry
        {
            public Texture2D Texture;
            public LinkedListNode<string> Node;
        }

        private readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
        private readonly LinkedList<string> order = new LinkedList<string>();
        private readonly HashSet<string> missing = new HashSet<string>();

        public int Count { get { return cache.Count; } }

        public Texture2D ForObject(GameArt art, int fid, int rotation)
        {
            if (art == null || !art.Ready) return null;
            string key = "o" + fid + "/" + rotation;
            return Get(key, () => art.GetObjectFrame(fid, rotation, 0), art);
        }

        public Texture2D ForTile(GameArt art, int tileId)
        {
            if (art == null || !art.Ready || tileId <= 1) return null;
            return Get("t" + tileId, () => art.GetTileFrame(tileId), art);
        }

        private Texture2D Get(string key, System.Func<FrmFrame> load, GameArt art)
        {
            if (cache.TryGetValue(key, out Entry entry) && entry.Texture != null)
            {
                order.Remove(entry.Node);
                order.AddLast(entry.Node);
                return entry.Texture;
            }
            if (missing.Contains(key)) return null;
            FrmFrame frame = load();
            Texture2D tex = FromFrame(frame, art.PaletteArgb);
            if (tex == null) { missing.Add(key); return null; }
            entry = new Entry { Texture = tex, Node = order.AddLast(key) };
            cache[key] = entry;
            while (cache.Count > MaxCached)
            {
                string old = order.First.Value;
                order.RemoveFirst();
                if (!cache.TryGetValue(old, out Entry gone)) continue;
                if (gone.Texture != null) Object.DestroyImmediate(gone.Texture);
                cache.Remove(old);
            }
            return tex;
        }

        /// <summary>A texture with the frame's pixels; palette index 0 is transparent.</summary>
        public static Texture2D FromFrame(FrmFrame frame, uint[] palette)
        {
            if (frame == null || frame.Pixels == null || frame.Width <= 0 || frame.Height <= 0 || palette == null) return null;
            var tex = new Texture2D(frame.Width, frame.Height, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[frame.Width * frame.Height];
            for (int y = 0; y < frame.Height; y++)
            {
                int dst = (frame.Height - 1 - y) * frame.Width; // Unity rows go bottom-up
                int src = y * frame.Width;
                for (int x = 0; x < frame.Width; x++)
                {
                    byte index = frame.Pixels[src + x];
                    uint c = index != 0 && index < palette.Length ? palette[index] : 0u;
                    px[dst + x] = c == 0 ? new Color32(0, 0, 0, 0) : new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        public void Clear()
        {
            foreach (Entry entry in cache.Values) if (entry.Texture != null) Object.DestroyImmediate(entry.Texture);
            cache.Clear();
            order.Clear();
            missing.Clear();
        }
    }
}
