using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The personalities the user made, one small file each.</summary>
    public sealed class HeadManners
    {
        public const string Extension = ".personality";
        private readonly string folder;
        public readonly List<HeadManner> Items = new List<HeadManner>();

        public HeadManners(string folder)
        {
            this.folder = folder;
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*" + Extension).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                // One damaged file is left out; it stays on the disk.
                try { Items.Add(Read(File.ReadAllText(path, Encoding.UTF8))); }
                catch (Exception ex) { Debug.LogWarning("Personality not read: " + path + ": " + ex.Message); }
        }

        public static HeadManner Read(string json) { return JsonUtility.FromJson<HeadManner>(json).Fix(); }
        private string PathOf(string name) { return Path.Combine(folder, Tileset.FileNameOf(name) + Extension); }

        /// <summary>Another one with this name, or with the same file, is replaced.</summary>
        public HeadManner Save(HeadManner from, string name)
        {
            HeadManner own = from.Copy();
            own.Name = name.Trim();
            string path = PathOf(own.Name);
            SafeFile.Write(path, new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(own, true)), false);
            Items.RemoveAll(m => string.Equals(PathOf(m.Name), path, StringComparison.OrdinalIgnoreCase));
            Items.Add(own);
            return own;
        }

        public void Delete(HeadManner m)
        {
            Items.Remove(m);
            string path = PathOf(m.Name);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
