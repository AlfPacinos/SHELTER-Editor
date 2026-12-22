using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Map files and their numbers, both ways. Fallout 2 goes by data\maps.txt, Fallout 1 by the number in each map.</summary>
    public sealed class MapNumbers
    {
        private readonly Dictionary<string, int> numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, string> files = new Dictionary<int, string>();

        /// <summary>True when the numbers come from data\maps.txt: a map that is not in it cannot be reached.</summary>
        public bool FromList { get; private set; }

        public static MapNumbers Build(GameFileSystem fs)
        {
            var n = new MapNumbers();
            if (fs == null) return n;
            MapMusic list = fs.IsFallout1 ? null : MapMusic.Load(fs);
            n.FromList = list != null;
            if (list != null) { foreach (var m in list.Maps()) n.Add(m.index, m.name + ".MAP"); return n; }
            foreach (string name in fs.ListMapNames())
            {
                byte[] data;
                try { data = fs.ReadMapForEdit(name); } catch (Exception) { continue; }
                if (data != null && data.Length >= 0x38) n.Add((data[0x34] << 24) | (data[0x35] << 16) | (data[0x36] << 8) | data[0x37], name);
            }
            return n;
        }

        private void Add(int index, string file)
        {
            if (!numbers.ContainsKey(file)) numbers[file] = index;
            if (!files.ContainsKey(index)) files[index] = file.ToUpperInvariant();
        }

        public int NumberOf(string file) { return numbers.TryGetValue(file ?? "", out int n) ? n : -1; }
        public string FileFor(int number) { return files.TryGetValue(number, out string f) ? f : null; }

        /// <summary>Why nothing can lead to a map; null when it can be a target.</summary>
        public string WhyNot(string file)
        {
            int n = NumberOf(file);
            if (n > 0) return null;
            if (n == 0) return file + " is map 0. The game reads 0 as \"no map\", so nothing can lead to it.";
            return file + " has no number" + (FromList ? " in the game's list of maps (data\\maps.txt), so nothing can lead to it. Open it, name it and pick its Map music in the Map tab: that adds it to the list." : ", so nothing can lead to it.");
        }
    }
}
