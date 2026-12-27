using System;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem
    {
        /// <summary>The file as the game and its mods bring it, without the copy in the write folder. Null when only that one has it.</summary>
        public byte[] ReadUnderData(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/'), data = System.IO.Path.GetFullPath(WriteFolder).TrimEnd('\\', '/');
            foreach (IFileSource source in sources)
            {
                if (source is LooseSource loose && string.Equals(loose.Dir, data, StringComparison.OrdinalIgnoreCase)) continue;
                byte[] found = Gives(source, rel) ? source.Read(rel) : null;
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>True when the write folder itself has the file.</summary>
        public bool InDataFolder(string relativePath) { return System.IO.File.Exists(GameList.PathOf(this, relativePath)); }
    }
}
