using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The own grounds or the copied pieces of land of the user: one file for each, in the folder of the editor.</summary>
    public sealed class LandLibrary<T> where T : class
    {
        private readonly string folder, extension;
        private readonly Func<T, string> nameOf;
        private readonly Func<T, byte[]> write;
        private readonly Dictionary<T, string> files = new Dictionary<T, string>();
        public readonly List<T> Items = new List<T>();

        public LandLibrary(string folder, string extension, Func<byte[], T> read, Func<T, byte[]> write, Func<T, string> nameOf)
        {
            this.folder = folder;
            this.extension = extension;
            this.write = write;
            this.nameOf = nameOf;
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*" + extension).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                // One damaged file is left out; it stays on the disk.
                try { T t = read(File.ReadAllBytes(path)); Items.Add(t); files[t] = path; }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException
                    || ex is UnauthorizedAccessException) { Debug.LogWarning("Not read: " + path + ": " + ex.Message); }
        }

        /// <summary>Keeps an item under its name. Another file with that name is never written over.</summary>
        public void Save(T item, T instead = null)
        {
            string old = instead != null && files.TryGetValue(instead, out string f) ? f
                : null, start = Path.Combine(folder, Tileset.FileNameOf(nameOf(item))), path = start + extension;
            for (int i = 2; File.Exists(path) && !string.Equals(path, old, StringComparison.OrdinalIgnoreCase); i++) path = start + " " + i + extension;
            SafeFile.Write(path, write(item), false);
            if (old != null && !string.Equals(path, old, StringComparison.OrdinalIgnoreCase)) File.Delete(old);
            int at = instead == null ? -1 : Items.IndexOf(instead);
            if (at >= 0) Items[at] = item; else Items.Add(item);
            if (instead != null) files.Remove(instead);
            files[item] = path;
        }

        public void Delete(T item)
        {
            if (files.TryGetValue(item, out string path) && File.Exists(path)) File.Delete(path);
            files.Remove(item);
            Items.Remove(item);
        }
    }
}
