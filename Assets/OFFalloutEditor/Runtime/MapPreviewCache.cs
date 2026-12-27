using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keeps the pictures of the maps picked in the map browser, so going back to a map does not draw it again.</summary>
    public sealed class MapPreviewCache
    {
        private sealed class Entry
        {
            public Texture2D Texture;
            public string Info;
            public LinkedListNode<string> Node;
        }

        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly LinkedList<string> order = new LinkedList<string>();
        private readonly int limit;

        public int Count { get { return entries.Count; } }

        public MapPreviewCache(int limit = 24) { this.limit = Mathf.Max(1, limit); }

        /// <summary>False when the map was not drawn yet; then texture is null and info is empty.</summary>
        public bool TryGet(string key, out Texture2D texture, out string info)
        {
            info = "";
            texture = null;
            if (!entries.TryGetValue(key, out Entry entry)) return false;
            order.Remove(entry.Node);
            order.AddLast(entry.Node);
            texture = entry.Texture;
            info = entry.Info;
            return true;
        }

        public void Put(string key, Texture2D texture, string info)
        {
            if (entries.TryGetValue(key, out Entry old))
            {
                order.Remove(old.Node);
                if (old.Texture != null && old.Texture != texture) Object.DestroyImmediate(old.Texture);
                entries.Remove(key);
            }
            var entry = new Entry { Texture = texture, Info = info ?? "", Node = order.AddLast(key) };
            entries[key] = entry;
            while (entries.Count > limit)
            {
                string first = order.First.Value;
                order.RemoveFirst();
                if (!entries.TryGetValue(first, out Entry gone)) continue;
                if (gone.Texture != null) Object.DestroyImmediate(gone.Texture);
                entries.Remove(first);
            }
        }

        public void Clear()
        {
            foreach (Entry entry in entries.Values)
                if (entry.Texture != null) Object.DestroyImmediate(entry.Texture);
            entries.Clear();
            order.Clear();
        }
    }
}
