using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The sounds a critter makes in a fight: files named after its art, such as MADDOGAQ.ACM. The game finds them only when they stand in
    /// sndlist.lst, which it searches as a sorted list. People without files of their own get HMXXXX or HFXXXX; creatures stay silent.
    /// </summary>
    public static class CritterSounds
    {
        public const string List = "sound/sfx/sndlist.lst", Like = "auto", None = "";
        private const string Folder = "sound/sfx/";

        private sealed class Entry { public string Name, Data, Size; }

        /// <summary>The first line says how many there are, then four lines for each: name, length of the sound, length of the file, number.</summary>
        private static List<Entry> Read(GameFileSystem fs, out string[] rest)
        {
            rest = new string[0];
            byte[] data = fs.ReadFile(List);
            if (data == null) return null;
            string[] l = Encoding.GetEncoding(28591).GetString(data).Split('\n').Select(s => s.TrimEnd('\r')).ToArray();
            if (!int.TryParse(l[0].Trim(), out int count) || count < 0 || l.Length < 1 + count * 4) return null;
            rest = l.Skip(1 + count * 4).Where(s => s.Length > 0).ToArray();
            return Enumerable.Range(0, count).Select(i => new Entry { Name = l[1 + i * 4], Data = l[2 + i * 4], Size = l[3 + i * 4] }).ToList();
        }

        private static bool Of(Entry e, string art) { return e.Name.Length == 12 && e.Name.StartsWith(art, StringComparison.OrdinalIgnoreCase); }

        /// <summary>The art names of the critters that have sounds of their own.</summary>
        public static List<string> Critters(GameFileSystem fs)
        {
            List<Entry> all = Read(fs, out _);
            byte[] art = fs.ReadFile("art/critters/critters.lst");
            if (all == null || art == null) return new List<string>();
            var has = new HashSet<string>(all.Where(e => e.Name.Length == 12).Select(e => e.Name.Substring(0, 6).ToLowerInvariant()));
            return ProtoDatabase.SplitLines(art).Select(l => l.Split(',')[0].Trim().ToLowerInvariant()).Where(has.Contains).Distinct().OrderBy(n => n).ToList();
        }

        /// <summary>Gives a critter the sounds of another one, or takes them away with an empty name. Returns the files written.</summary>
        public static List<string> Give(GameFileSystem fs, string art, string from)
        {
            var written = new List<string>();
            List<Entry> all = Read(fs, out string[] rest);
            if (all == null || from.Equals(art, StringComparison.OrdinalIgnoreCase)) return written;
            List<Entry> theirs = from.Length == 0 ? new List<Entry>() : all.Where(e => Of(e, from) && fs.FileExists(Folder + e.Name)).ToList();
            List<Entry> now = all.Where(e => !Of(e, art)).ToList();
            foreach (Entry e in theirs)
            {
                string name = art.ToUpperInvariant() + e.Name.Substring(6).ToUpperInvariant(), file = Folder + name.ToLowerInvariant();
                byte[] sound = fs.ReadFile(Folder + e.Name), old = fs.ReadFile(file);
                if (old == null || !old.SequenceEqual(sound)) GameList.Write(fs, file, sound, false, false);
                written.Add(file);
                now.Add(new Entry { Name = name, Data = e.Data, Size = e.Size });
            }
            if (theirs.Count == 0 && now.Count == all.Count) return written;
            // The game looks a name up by halving the list, so the order must be right.
            now = now.OrderBy(e => e.Name.ToLowerInvariant(), StringComparer.Ordinal).ToList();
            var text = new StringBuilder().Append(now.Count).Append("\r\n");
            for (int i = 0; i < now.Count; i++)
                text.Append(now[i].Name).Append("\r\n").Append(now[i].Data).Append("\r\n").Append(now[i].Size).Append("\r\n").Append(2 * i + 2).Append("\r\n");
            foreach (string s in rest) text.Append(s).Append("\r\n");
            byte[] data = Encoding.GetEncoding(28591).GetBytes(text.ToString());
            if (!fs.ReadFile(List).SequenceEqual(data)) GameList.Write(fs, List, data, true, false);
            written.Add(List);
            return written;
        }
    }
}
