using System;
using System.IO;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes files without leaving them half written: the data goes to a temporary file first, then replaces the old one.
    /// With keepBackup, the first time a file is replaced its old copy is kept as name.bak.
    /// Older backups are kept as name.bak.2, name.bak.3 and so on, up to keepVersions copies.
    /// </summary>
    public static class SafeFile
    {
        public const int DefaultBackupVersions = 5;

        public static void Write(string path, byte[] data, bool keepBackup)
        {
            Write(path, data, keepBackup, DefaultBackupVersions);
        }

        public static void Write(string path, byte[] data, bool keepBackup, int keepVersions)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (keepBackup) KeepBackup(path, keepVersions);
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, data);
            if (File.Exists(path))
            {
                // A read-only file cannot be replaced.
                FileAttributes was = File.GetAttributes(path);
                try
                {
                    File.SetAttributes(path, was & ~FileAttributes.ReadOnly);
                    // A virus scanner can hold a new file for a moment. Nothing has changed yet, so trying again is safe.
                    for (int left = 5; ; left--)
                        try { File.Replace(temp, path, null); break; }
                        catch (IOException) when (left > 0) { System.Threading.Thread.Sleep(100); }
                }
                catch (Exception)
                {
                    // The game deletes items and critters that are not read-only: a failed save must not take the mark away.
                    if (File.Exists(path)) File.SetAttributes(path, was);
                    if (File.Exists(temp)) File.Delete(temp);
                    throw;
                }
            }
            else File.Move(temp, path);
        }

        /// <summary>Copies the file to name.bak, unless there is one already.</summary>
        public static void KeepBackup(string path)
        {
            KeepBackup(path, DefaultBackupVersions);
        }

        /// <summary>Keeps up to keepVersions old copies: name.bak is the newest, then name.bak.2, name.bak.3 and so on.</summary>
        public static void KeepBackup(string path, int keepVersions)
        {
            if (!File.Exists(path)) return;
            if (keepVersions < 1) keepVersions = 1;
            // Drop copies beyond the requested count, including stale ones from a larger count.
            for (int i = 2; i <= 100; i++)
                if (i > keepVersions)
                {
                    string stale = path + ".bak." + i;
                    if (File.Exists(stale)) File.Delete(stale);
                }
            // Drop the oldest kept copy.
            string oldest = path + ".bak." + keepVersions;
            if (File.Exists(oldest)) File.Delete(oldest);
            // Shift the existing copies one step back.
            for (int i = keepVersions - 1; i >= 1; i--)
            {
                string from = i == 1 ? path + ".bak" : path + ".bak." + i;
                string to = path + ".bak." + (i + 1);
                if (File.Exists(from))
                {
                    if (File.Exists(to)) File.Delete(to);
                    File.Move(from, to);
                }
            }
            // Keep the current file as the newest backup.
            File.Copy(path, path + ".bak", true);
            File.SetAttributes(path + ".bak", File.GetAttributes(path + ".bak") & ~FileAttributes.ReadOnly);
        }

        public static void WriteText(string path, string text, bool keepBackup)
        {
            Write(path, Encoding.GetEncoding(28591).GetBytes(text), keepBackup);
        }
    }
}
