using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The user's characters: one file each, pictures inside, so a character can be changed later or given to others.</summary>
    public sealed class CharacterLibrary
    {
        public readonly string Folder;
        public readonly List<CharacterProject> Items = new List<CharacterProject>();
        /// <summary>Files that could not be read.</summary>
        public readonly List<string> Problems = new List<string>();

        public CharacterLibrary(string folder)
        {
            Folder = folder;
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*" + CharacterProject.Extension).OrderBy(p => p))
            {
                try { CharacterProject c = Read(path); c.Path = path; Items.Add(c); }
                catch (Exception ex) { Problems.Add(Path.GetFileName(path) + ": " + ex.Message); }
            }
        }

        public static CharacterProject Read(string path) { return CharacterProject.FromJson(File.ReadAllText(path, Encoding.UTF8)); }
        public static void Write(CharacterProject c, string path, bool backup) { SafeFile.Write(path, new UTF8Encoding(false).GetBytes(c.ToJson()), backup); }

        /// <summary>A file no other character uses. Two characters of the game may have the same name, their files may not.</summary>
        private string FreePath(CharacterProject c)
        {
            string name = Tileset.FileNameOf(c.Name);
            for (int i = 1; ; i++)
            {
                string path = Path.Combine(Folder, name + (i == 1 ? "" : " " + i) + CharacterProject.Extension);
                if (string.Equals(path, c.Path, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return path;
            }
        }

        /// <summary>Saves "now" in the place of "before" (null for a new one).</summary>
        public void Save(CharacterProject now, CharacterProject before)
        {
            string old = now.Path, path = FreePath(now);
            Write(now, path, false);
            now.Path = path;
            int at = before == null ? -1 : Items.IndexOf(before);
            if (at >= 0) Items[at] = now; else Items.Add(now);
            if (!string.IsNullOrEmpty(old) && !string.Equals(old, path, StringComparison.OrdinalIgnoreCase) && File.Exists(old)) File.Delete(old);
        }

        /// <summary>Copies a character somebody shared into the folder. It is not in this game yet.</summary>
        public CharacterProject Import(string path)
        {
            CharacterProject c = Read(path);
            Forget(c);
            Save(c, null);
            return c;
        }

        /// <summary>Makes it a character that is in no game yet.</summary>
        public static void Forget(CharacterProject c)
        {
            c.Path = "";
            c.Place = new CharacterPlace();
            c.Others.Clear();
        }

        public void Delete(CharacterProject c)
        {
            Items.Remove(c);
            if (!string.IsNullOrEmpty(c.Path) && File.Exists(c.Path)) File.Delete(c.Path);
        }
    }
}
