using System;
using System.IO;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes files without leaving them half written: the data goes to a temporary file first, then replaces the old one.
    /// With keepBackup, the first old file stays as name.bak for ever: the editor compares with it, and it brings the game back. name.bak.2 is
    /// the newest copy after that, then name.bak.3 and so on.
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

        public static void KeepBackup(string path) { KeepBackup(path, DefaultBackupVersions); }

        /// <summary>Keeps the first old file as name.bak, and up to keepVersions - 1 newer ones after it. Nothing is kept twice in a row.</summary>
        public static void KeepBackup(string path, int keepVersions)
        {
            if (!File.Exists(path)) return;
            string first = path + ".bak", newest = first + ".2";
            if (!File.Exists(first)) { Copy(path, first); return; }
            if (keepVersions < 2 || Same(path, File.Exists(newest) ? newest : first)) return;
            string oldest = first + "." + keepVersions;
            if (File.Exists(oldest)) { File.SetAttributes(oldest, FileAttributes.Normal); File.Delete(oldest); }
            for (int i = keepVersions - 1; i >= 2; i--)
                if (File.Exists(first + "." + i)) File.Move(first + "." + i, first + "." + (i + 1));
            Copy(path, newest);
        }

        private static void Copy(string from, string to)
        {
            File.Copy(from, to);
            File.SetAttributes(to, File.GetAttributes(to) & ~FileAttributes.ReadOnly);
        }

        private static bool Same(string a, string b)
        {
            return new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));
        }

        public static void WriteText(string path, string text, bool keepBackup)
        {
            Write(path, Encoding.GetEncoding(28591).GetBytes(text), keepBackup);
        }
    }
}
