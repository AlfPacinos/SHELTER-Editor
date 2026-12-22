using System;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem
    {
        /// <summary>The file as the game and its mods bring it, without the copy in the data folder. Null when only the data folder has it.</summary>
        public byte[] ReadUnderData(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/'), data = System.IO.Path.GetFullPath(DataFolder).TrimEnd('\\', '/');
            foreach (IFileSource source in sources)
            {
                if (source is LooseSource loose && string.Equals(loose.Dir, data, StringComparison.OrdinalIgnoreCase)) continue;
                byte[] found = source.Read(rel);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>True when the data folder itself has the file.</summary>
        public bool InDataFolder(string relativePath) { return System.IO.File.Exists(GameList.PathOf(this, relativePath)); }
    }
}
