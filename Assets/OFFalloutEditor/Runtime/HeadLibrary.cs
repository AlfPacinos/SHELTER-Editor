using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The user's talking heads, one file each with everything inside, so that one can be changed later or given to others.</summary>
    public sealed class HeadLibrary
    {
        private readonly string folder;
        public readonly List<HeadProject> Items = new List<HeadProject>();
        /// <summary>Files that could not be read.</summary>
        public readonly List<string> Problems = new List<string>();

        public HeadLibrary(string folder)
        {
            this.folder = folder;
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*" + HeadProject.Extension).OrderBy(p => p))
            {
                try { HeadProject h = Read(path); h.Path = path; Items.Add(h); }
                catch (Exception ex) { Problems.Add(Path.GetFileName(path) + ": " + ex.Message); }
            }
        }

        public static HeadProject Read(string path) { return HeadProject.FromJson(File.ReadAllText(path, Encoding.UTF8)); }
        public static void Write(HeadProject h, string path, bool backup) { SafeFile.Write(path, new UTF8Encoding(false).GetBytes(h.ToJson()), backup); }

        private string FreePath(HeadProject h)
        {
            string name = Tileset.FileNameOf(h.Name);
            for (int i = 1; ; i++)
            {
                string path = Path.Combine(folder, name + (i == 1 ? "" : " " + i) + HeadProject.Extension);
                if (string.Equals(path, h.Path, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return path;
            }
        }

        /// <summary>Saves "now" in the place of "before" (null for a new one).</summary>
        public void Save(HeadProject now, HeadProject before)
        {
            string old = now.Path, path = FreePath(now);
            Write(now, path, false);
            now.Path = path;
            int at = before == null ? -1 : Items.IndexOf(before);
            if (at >= 0) Items[at] = now; else Items.Add(now);
            if (!string.IsNullOrEmpty(old) && !string.Equals(old, path, StringComparison.OrdinalIgnoreCase) && File.Exists(old)) File.Delete(old);
        }

        public void Delete(HeadProject h)
        {
            Items.Remove(h);
            if (!string.IsNullOrEmpty(h.Path) && File.Exists(h.Path)) File.Delete(h.Path);
        }
    }
}
