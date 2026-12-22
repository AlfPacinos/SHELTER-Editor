using System;
using System.IO;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes files without leaving them half written: the data goes to a temporary file first, then replaces the old one.
    /// With keepBackup, the first time a file is replaced its old copy is kept as name.bak.
    /// </summary>
    public static class SafeFile
    {
        public static void Write(string path, byte[] data, bool keepBackup)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (keepBackup) KeepBackup(path);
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
            if (!File.Exists(path) || File.Exists(path + ".bak")) return;
            File.Copy(path, path + ".bak");
            File.SetAttributes(path + ".bak", File.GetAttributes(path + ".bak") & ~FileAttributes.ReadOnly);
        }

        public static void WriteText(string path, string text, bool keepBackup)
        {
            Write(path, Encoding.GetEncoding(28591).GetBytes(text), keepBackup);
        }
    }
}
