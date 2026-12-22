using System;
using System.Collections.Generic;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>
    /// A folder in the place of an archive: master.dat unpacked into a folder with that name. The game takes both, and the
    /// Megamod comes like this. The list of files is read once; nothing is ever written here.
    /// </summary>
    public sealed class FolderArchive : IArchive
    {
        private readonly Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public FolderArchive(string dir)
        {
            string root = Path.GetFullPath(dir).TrimEnd('\\', '/');
            foreach (string path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                files[path.Substring(root.Length + 1).Replace('\\', '/').ToLowerInvariant()] = path;
        }

        /// <summary>True when the path is an archive file, or a folder that holds game files.</summary>
        public static bool IsArchive(string path)
        {
            return File.Exists(path) || Directory.Exists(path) && (Directory.Exists(Path.Combine(path, "art")) || Directory.Exists(Path.Combine(path, "proto")));
        }

        public static bool HasMaster(string gameFolder) { return IsArchive(Path.Combine(gameFolder, "master.dat")); }

        public IEnumerable<string> Keys { get { return files.Keys; } }
        public bool Contains(string relativePath) { return files.ContainsKey(relativePath); }
        public byte[] Read(string relativePath) { return files.TryGetValue(relativePath, out string path) && File.Exists(path) ? File.ReadAllBytes(path) : null; }
        public void Dispose() { }
    }
}
