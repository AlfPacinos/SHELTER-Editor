using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>Whose file it is: the data folder's, an installed mod's, or the original game's.</summary>
    public enum FileOwner { None, Data, Mod, Game }

    public sealed partial class GameFileSystem
    {
        /// <summary>One copy of a file below the data folder, read only when asked.</summary>
        public sealed class Copy
        {
            public FileOwner Owner;
            public string Name = "";
            public Func<byte[]> Read;
        }

        private static readonly Regex GameArchive = new Regex(@"^(master|critter|sfall|ce|f2_res|patch\d{3})\.dat$", RegexOptions.IgnoreCase);

        private FileOwner OwnerOf(IFileSource source, out string name)
        {
            if (source is ArchiveSource a)
            {
                name = Path.GetFileName(a.File);
                return GameArchive.IsMatch(name) ? FileOwner.Game : FileOwner.Mod;
            }
            string dir = ((LooseSource)source).Dir;
            name = Path.GetFileName(dir);
            // The game folder itself is only searched by the editor, not by the game.
            return SameFolder(dir, DataFolder) || SameFolder(dir, WriteFolder) ? FileOwner.Data : SameFolder(dir, GameRoot) ? FileOwner.None : FileOwner.Mod;
        }

        /// <summary>Every copy of a file below the data folder, in the order the game looks.</summary>
        public IEnumerable<Copy> Under(string relative)
        {
            foreach (IFileSource source in sources)
            {
                FileOwner owner = OwnerOf(source, out string name);
                if (owner == FileOwner.None || owner == FileOwner.Data || !Gives(source, relative)) continue;
                IFileSource from = source;
                yield return new Copy { Owner = owner, Name = name, Read = () => from.Read(relative) };
            }
        }

        /// <summary>Who brings the copy that the game uses.</summary>
        public FileOwner OwnerOf(string relative, out string name)
        {
            foreach (IFileSource source in sources)
            {
                FileOwner owner = OwnerOf(source, out name);
                if (owner != FileOwner.None && Gives(source, relative)) return owner;
            }
            name = "";
            return FileOwner.None;
        }

        /// <summary>The names of all files right inside a folder such as "art/critters", from every source, in small letters.</summary>
        public HashSet<string> NamesIn(string folder)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            string prefix = folder.ToLowerInvariant() + "/";
            foreach (IFileSource source in sources)
            {
                IEnumerable<string> its;
                if (source is LooseSource loose)
                {
                    string full = Path.Combine(loose.Dir, folder.Replace('/', Path.DirectorySeparatorChar));
                    its = Directory.Exists(full) ? Directory.GetFiles(full).Select(Path.GetFileName) : new string[0];
                }
                else its = ((ArchiveSource)source).Archive.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && k.IndexOf('/', prefix.Length) < 0).Select(k => k.Substring(prefix.Length));
                names.UnionWith(its.Select(n => n.ToLowerInvariant()).Where(n => Allows(source, prefix + n)));
            }
            return names;
        }
    }
}
