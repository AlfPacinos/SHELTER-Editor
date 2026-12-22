using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The list of mods the game loads, top to bottom: a later one wins. sfall 4 has mods_order.txt with a name on each line. sfall 5
    /// (Nevada, Sonora, Resurrection, Olympus) has mods_order.ini with "name=1", and also loads .dat mods that are not in it.
    /// </summary>
    public static class ModOrder
    {
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        private static string At(string root, string name) { return Path.Combine(root, "mods", name); }
        private static bool IsIni(string root) { return !File.Exists(At(root, "mods_order.txt")) && File.Exists(At(root, "mods_order.ini")); }

        public static string FileName(string root) { return IsIni(root) ? "mods_order.ini" : "mods_order.txt"; }
        public static string PathOf(string root) { return At(root, FileName(root)); }

        /// <summary>The name on a line, and whether it is on; an empty name for a note.</summary>
        private static string NameOn(string line, bool ini, out bool on)
        {
            string s = GameFileSystem.CleanListLine(line);
            on = true;
            int at = ini ? s.LastIndexOf('=') : -1;
            if (ini && s.StartsWith("[", StringComparison.Ordinal)) return "";
            if (at < 0) return s;
            on = s.Substring(at + 1).Trim() != "0";
            return s.Substring(0, at).Trim();
        }

        public static List<string> Entries(string root)
        {
            var list = new List<string>();
            string path = PathOf(root);
            if (!File.Exists(path)) return list;
            bool ini = IsIni(root);
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadAllLines(path, Latin))
            {
                string name = NameOn(raw, ini, out bool on);
                if (name.Length == 0) continue;
                named.Add(name.TrimEnd('\\', '/'));
                if (on) list.Add(name);
            }
            if (!ini || !Finds(root)) return list;
            // Mods the list does not name go below the ones it does.
            IEnumerable<string> others = Directory.GetFileSystemEntries(Path.Combine(root, "mods")).Select(Path.GetFileName).Where(n => n.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) && !named.Contains(n));
            list.InsertRange(0, others.OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            return list;
        }

        private static bool Finds(string root)
        {
            string ddraw = Path.Combine(root, "ddraw.ini");
            return !File.Exists(ddraw) || !File.ReadAllLines(ddraw, Latin).Any(l => l.Replace(" ", "").StartsWith("AutoloadingMods=0", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsLineOf(string line, bool ini, string name, out bool on) { return NameOn(line, ini, out on).TrimEnd('\\', '/').Equals(name, StringComparison.OrdinalIgnoreCase); }

        public static bool IsOn(string root, string name)
        {
            string path = PathOf(root);
            bool ini = IsIni(root);
            return File.Exists(path) && File.ReadAllLines(path, Latin).Any(l => IsLineOf(l, ini, name, out bool on) && on);
        }

        /// <summary>Adds the mod's line at the end, where it wins over the others, or takes it out. All other lines stay.</summary>
        public static void SetOn(string root, string name, bool on)
        {
            if (IsOn(root, name) == on) return;
            bool ini = IsIni(root);
            string path = PathOf(root), text = File.Exists(path) ? File.ReadAllText(path, Latin) : "";
            text = string.Concat(text.Split('\n').Select((l, i) => (i > 0 ? "\n" : "") + l).Where(l => !IsLineOf(l, ini, name, out _))).TrimStart('\n');
            if (on) text += (text.Length > 0 && !text.EndsWith("\n") ? "\r\n" : "") + name + (ini ? "=1" : "") + "\r\n";
            SafeFile.WriteText(path, text, true);
        }
    }
}
