using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The user's tilesets: one file each in a folder. They use art names, so every game folder shares them.</summary>
    public sealed class TilesetLibrary
    {
        public readonly string Folder;
        public readonly List<Tileset> Items = new List<Tileset>();
        /// <summary>Files that could not be read.</summary>
        public readonly List<string> Problems = new List<string>();

        public TilesetLibrary(string folder)
        {
            Folder = folder;
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*" + Tileset.Extension).OrderBy(p => p))
            {
                try { Tileset t = Read(path); t.Path = path; Items.Add(t); }
                catch (Exception ex) { Problems.Add(Path.GetFileName(path) + ": " + ex.Message); }
            }
        }

        public static Tileset Read(string path) { return Tileset.FromJson(File.ReadAllText(path, Encoding.UTF8)); }
        public static void Write(Tileset t, string path, bool backup) { SafeFile.Write(path, new UTF8Encoding(false).GetBytes(t.ToJson()), backup); }

        /// <summary>A name no other tileset has: lists, streets and cave modules know a tileset by its name.</summary>
        public string FreeName(string name, Tileset except = null)
        {
            name = (name ?? "").Replace('\t', ' ').Trim();
            if (name.Length == 0) name = "My tileset";
            bool Taken(string n) { return Items.Any(t => t != except && (string.Equals(t.Name, n, StringComparison.OrdinalIgnoreCase) || string.Equals(Tileset.FileNameOf(t.Name), Tileset.FileNameOf(n), StringComparison.OrdinalIgnoreCase))); }
            if (!Taken(name)) return name;
            int i = 2;
            while (Taken(name + " " + i)) i++;
            return name + " " + i;
        }

        /// <summary>Saves the tileset in the folder. After a new name, the file under the old name goes.</summary>
        public void Save(Tileset t)
        {
            t.Name = FreeName(t.Name, t);
            string path = Path.Combine(Folder, Tileset.FileNameOf(t.Name) + Tileset.Extension), old = t.Path;
            Write(t, path, true);
            t.Path = path;
            if (!Items.Contains(t)) Items.Add(t);
            if (!string.IsNullOrEmpty(old) && !string.Equals(old, path, StringComparison.OrdinalIgnoreCase) && File.Exists(old)) File.Delete(old);
        }

        /// <summary>Copies a tileset file somebody shared into the folder.</summary>
        public Tileset Import(string path)
        {
            Tileset t = Read(path);
            t.Path = "";
            t.Name = FreeName(t.Name);
            Save(t);
            return t;
        }

        public void Delete(Tileset t)
        {
            Items.Remove(t);
            if (!string.IsNullOrEmpty(t.Path) && File.Exists(t.Path)) File.Delete(t.Path);
        }
    }
}
