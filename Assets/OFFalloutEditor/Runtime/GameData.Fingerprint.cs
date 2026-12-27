using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem
    {
        /// <summary>
        /// A short key for the files the prototypes come from: the game folder, every loose folder (each file's name, size
        /// and date) and every archive. Change a mod or its files and the key changes, so an old cache is not used.
        /// </summary>
        public string Fingerprint()
        {
            var sb = new StringBuilder();
            sb.Append(GameRoot).Append('|').Append(IsFallout1);
            if (projectMode) sb.Append("|project");
            foreach (var source in sources)
            {
                if (!string.IsNullOrEmpty(FilterFor(source))) sb.Append("|F:").Append(FilterFor(source));
                if (source is LooseSource loose) { Walk(loose.Dir, sb); continue; }
                if (source is ArchiveSource archive)
                {
                    sb.Append("|A:").Append(archive.File);
                    try
                    {
                        var info = new FileInfo(archive.File);
                        if (info.Exists) sb.Append(':').Append(info.Length).Append(':').Append(info.LastWriteTimeUtc.Ticks);
                    }
                    catch (Exception ex) { Debug.LogWarning(ex.Message); }
                }
            }
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder();
                foreach (byte b in hash) hex.Append(b.ToString("x2"));
                return hex.ToString(0, 32);
            }
        }

        private static void Walk(string dir, StringBuilder sb)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                sb.Append("|L:").Append(dir);
                var files = new List<string>(Directory.GetFiles(dir, "*", SearchOption.AllDirectories));
                files.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    // The editor's own list of files written by Test in Game changes when the editor writes, not the game data.
                    if (string.Equals(Path.GetFileName(file), "ofeditor_test_files.txt", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        var info = new FileInfo(file);
                        sb.Append('|').Append(file.Substring(dir.Length)).Append(':').Append(info.Length).Append(':').Append(info.LastWriteTimeUtc.Ticks);
                    }
                    catch (Exception ex) { Debug.LogWarning(ex.Message); }
                }
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
        }
    }
}
