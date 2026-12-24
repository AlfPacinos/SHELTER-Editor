using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Finds which maps of the open game folder contain a given prototype.</summary>
    public static class ProtoUsage
    {
        public sealed class Hit
        {
            public string Map = "";
            public int Count;
        }

        /// <summary>Maps (and how many times) the prototype with this pid is used.</summary>
        public static List<Hit> Find(GameFileSystem fs, ProtoDatabase protos, int pid)
        {
            var result = new List<Hit>();
            if (fs == null || protos == null) return result;
            foreach (string name in fs.ListMapNames())
            {
                byte[] data;
                FalloutMap m;
                try
                {
                    data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos.SubtypeOf);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                int count = 0;
                foreach (MapObject o in m.AllObjectsRecursive())
                    if (o != null && o.Pid == pid) count++;
                if (count > 0) result.Add(new Hit { Map = name, Count = count });
            }
            return result;
        }

        /// <summary>True when the text names a prototype id (decimal or 0x hex).</summary>
        public static bool TryParsePid(string text, out int pid)
        {
            pid = 0;
            string t = (text ?? "").Trim();
            if (t.Length == 0) return false;
            if (t.StartsWith("-", StringComparison.Ordinal)) return false;
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(t.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out pid) && pid >= 0;
            return int.TryParse(t, out pid) && pid >= 0 && t.IndexOfAny(new[] { ' ', '.', ',' }) < 0;
        }
    }
}
