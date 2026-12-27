using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum PaletteKind { Object, Floor, Roof }

    public struct PaletteEntry : IEquatable<PaletteEntry>
    {
        public PaletteKind Kind;
        /// <summary>The prototype number of an object, or the number of a tile.</summary>
        public int Id;

        public PaletteEntry(PaletteKind kind, int id) { Kind = kind; Id = id; }
        public bool Equals(PaletteEntry other) { return Kind == other.Kind && Id == other.Id; }
        public override bool Equals(object other) { return other is PaletteEntry p && Equals(p); }
        public override int GetHashCode() { return Id * 3 + (int)Kind; }
    }

    /// <summary>What was placed or painted last, and what has a star. Kept as one line of text.</summary>
    public sealed class MapPalette
    {
        public const int MostRecent = 24;
        public readonly List<PaletteEntry> Recent = new List<PaletteEntry>(), Stars = new List<PaletteEntry>();
        /// <summary>Goes up with every change, so that lists know when to look again.</summary>
        public int Changes { get; private set; }

        /// <summary>Those with a star first, then the newest.</summary>
        public IEnumerable<PaletteEntry> All { get { return Stars.Concat(Recent.Where(r => !Stars.Contains(r))); } }

        /// <summary>False when it was the newest already.</summary>
        public bool Use(PaletteEntry entry)
        {
            if (Recent.Count > 0 && Recent[0].Equals(entry)) return false;
            Recent.Remove(entry);
            Recent.Insert(0, entry);
            if (Recent.Count > MostRecent) Recent.RemoveRange(MostRecent, Recent.Count - MostRecent);
            Changes++;
            return true;
        }

        public void ToggleStar(PaletteEntry entry)
        {
            if (!Stars.Remove(entry)) Stars.Add(entry);
            Changes++;
        }

        public string ToText()
        {
            string Line(List<PaletteEntry> list) { return string.Join(",", list.Select(p => (int)p.Kind + ":" + p.Id)); }
            return Line(Stars) + "|" + Line(Recent);
        }

        public static MapPalette FromText(string text)
        {
            var palette = new MapPalette();
            string[] parts = (text ?? "").Split('|');
            for (int i = 0; i < parts.Length && i < 2; i++)
                foreach (string item in parts[i].Split(','))
                {
                    string[] pair = item.Split(':');
                    if (pair.Length != 2 || !int.TryParse(pair[0], out int kind) || kind < 0 || kind > 2 || !int.TryParse(pair[1], out int id)) continue;
                    (i == 0 ? palette.Stars : palette.Recent).Add(new PaletteEntry((PaletteKind)kind, id));
                }
            return palette;
        }
    }
}
