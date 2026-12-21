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
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>Copies the file to name.bak, unless there is one already.</summary>
        public static void KeepBackup(string path)
        {
            if (File.Exists(path) && !File.Exists(path + ".bak")) File.Copy(path, path + ".bak");
        }

        public static void WriteText(string path, string text, bool keepBackup)
        {
            Write(path, Encoding.GetEncoding(28591).GetBytes(text), keepBackup);
        }
    }
}
