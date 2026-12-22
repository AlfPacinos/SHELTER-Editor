using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The mods made with this editor. Each has a folder of its own in the game's mods folder, with a small text file about it, and
    /// a line in mods_order.txt while it is on.
    /// </summary>
    public sealed class ModWork
    {
        public const string InfoFile = "shelter_mod.txt", AsideEnding = ".aside";
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        public string Name = "", Author = "", About = "";
        public bool On;

        public static string FolderOf(string gameRoot, string name) { return Path.Combine(gameRoot, "mods", name); }
        private static string InfoOf(string gameRoot, string name) { return Path.Combine(FolderOf(gameRoot, name), InfoFile); }
        private static string OrderOf(string gameRoot) { return Path.Combine(gameRoot, "mods", "mods_order.txt"); }
        public static bool Exists(string gameRoot, string name) { return File.Exists(InfoOf(gameRoot, name)); }

        public static List<ModWork> All(string gameRoot)
        {
            string mods = Path.Combine(gameRoot, "mods");
            if (!Directory.Exists(mods)) return new List<ModWork>();
            return Directory.GetDirectories(mods).Select(Path.GetFileName).Where(n => Exists(gameRoot, n)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => Load(gameRoot, n)).ToList();
        }

        public static ModWork Load(string gameRoot, string name)
        {
            var mod = new ModWork { Name = name, On = IsOn(gameRoot, name) };
            foreach (string line in File.ReadAllLines(InfoOf(gameRoot, name), Encoding.UTF8))
            {
                if (line.StartsWith("author=", StringComparison.Ordinal)) mod.Author = line.Substring(7);
                else if (line.StartsWith("about=", StringComparison.Ordinal)) mod.About = line.Substring(6).Replace("\\n", "\n");
            }
            return mod;
        }

        /// <summary>Why a mod cannot have this name; null when it can.</summary>
        public static string WrongName(string gameRoot, string name)
        {
            if (name.Length == 0) return "Give the mod a name: small letters, digits, _ or -.";
            string path = FolderOf(gameRoot, name);
            return Directory.Exists(path) || File.Exists(path) || File.Exists(path + ".dat") ? "There is already a mod named " + name + " in the mods folder." : null;
        }

        /// <summary>Makes the folder of a new mod and switches it on.</summary>
        public static void Create(string gameRoot, string name, string author, string about)
        {
            string wrong = WrongName(gameRoot, name);
            if (wrong != null) throw new InvalidOperationException(wrong);
            Directory.CreateDirectory(Path.Combine(FolderOf(gameRoot, name), "maps"));
            string text = "A mod made with S.H.E.L.T.E.R. The game does not need this file.\r\nauthor=" + OneLine(author) + "\r\nabout=" + OneLine(about) + "\r\n";
            SafeFile.Write(InfoOf(gameRoot, name), new UTF8Encoding(false).GetBytes(text), false);
            SetOn(gameRoot, name, true);
        }

        private static string OneLine(string s) { return (s ?? "").Trim().Replace("\r", "").Replace("\n", "\\n"); }

        private static bool IsLineOf(string line, string name) { return GameFileSystem.CleanListLine(line).TrimEnd('\\', '/').Equals(name, StringComparison.OrdinalIgnoreCase); }

        public static bool IsOn(string gameRoot, string name)
        {
            string order = OrderOf(gameRoot);
            return File.Exists(order) && File.ReadAllLines(order, Latin).Any(l => IsLineOf(l, name));
        }

        /// <summary>Adds the mod's line at the end of mods_order.txt, where it wins over the others, or takes it out. All other lines stay.</summary>
        public static void SetOn(string gameRoot, string name, bool on)
        {
            if (IsOn(gameRoot, name) == on) return;
            string order = OrderOf(gameRoot), text = File.Exists(order) ? File.ReadAllText(order, Latin) : "";
            if (on) text += (text.Length > 0 && !text.EndsWith("\n") ? "\r\n" : "") + name + "\r\n";
            else text = string.Concat(text.Split('\n').Select((l, i) => (i > 0 ? "\n" : "") + l).Where(l => !IsLineOf(l, name)));
            SafeFile.WriteText(order, on ? text : text.TrimStart('\n'), true);
        }

        /// <summary>Renames a file of the data folder, so that the game reads the mod's one. Returns false when an older one is already set aside.</summary>
        public static bool SetAside(string path)
        {
            if (File.Exists(path + AsideEnding)) return false;
            File.Move(path, path + AsideEnding);
            return true;
        }

        public static List<string> Aside(string dataFolder)
        {
            return Directory.Exists(dataFolder) ? Directory.GetFiles(dataFolder, "*" + AsideEnding, SearchOption.AllDirectories).ToList() : new List<string>();
        }

        /// <summary>Gives a file its name back. Returns false when the data folder has a new one with that name.</summary>
        public static bool PutBack(string aside)
        {
            string path = aside.Substring(0, aside.Length - AsideEnding.Length);
            if (File.Exists(path)) return false;
            File.Move(aside, path);
            return true;
        }
    }
}
