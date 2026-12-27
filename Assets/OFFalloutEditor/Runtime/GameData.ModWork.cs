using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Where the editor writes: the folder of the open mod, or the data folder when no mod is open.</summary>
    public sealed partial class GameFileSystem
    {
        private string workFolder;

        /// <summary>The name of the open mod, or null.</summary>
        public string OpenModName { get; private set; }
        public string WriteFolder { get { return workFolder ?? DataFolder; } }

        /// <summary>From now on files go into this mod. False when the game does not load it.</summary>
        public bool UseMod(string name)
        {
            workFolder = OpenModName = null;
            if (string.IsNullOrEmpty(name) || !ModWork.Exists(GameRoot, name)) return false;
            string dir = ModWork.FolderOf(GameRoot, name);
            if (!looseDirs.Any(d => SameFolder(d, dir))) return false;
            workFolder = dir;
            OpenModName = name;
            return true;
        }

        /// <summary>The path of the copy the game reads instead of the one in the write folder; null when that one counts.</summary>
        public string HiddenBy(string relative)
        {
            foreach (IFileSource source in sources)
            {
                var loose = source as LooseSource;
                if (loose != null && SameFolder(loose.Dir, WriteFolder)) return null;
                if (Gives(source, relative)) return loose != null ? Path.Combine(loose.Dir, relative.Replace('/', Path.DirectorySeparatorChar)) : ((ArchiveSource)source).File;
            }
            return null;
        }

        /// <summary>
        /// Stops a save that the game would not see. The mod gets the copy that is in the way, so nothing in it is lost when the user
        /// sets that copy aside.
        /// </summary>
        public void NeedVisible(params string[] files)
        {
            if (OpenModName == null) return;
            var hidden = files.Distinct(StringComparer.OrdinalIgnoreCase).Select(f => new KeyValuePair<string, string>(f, HiddenBy(f))).Where(h => h.Value != null).ToList();
            if (hidden.Count == 0) return;
            foreach (var h in hidden.Where(h => !ModPackage.Inside(h.Value, DataFolder)))
                throw new IOException("Not saved. Another mod comes later in mods\\" + ModOrder.FileName(GameRoot) + " and has its own " + h.Key + ", so the game would not use yours:\n" + h.Value + "\n\nOpen Mods... in the Map tab. Take the tick On in the game away from your mod, set it again and open the mod: that puts it last.");
            foreach (var h in hidden)
            {
                string mine = GameList.PathOf(this, h.Key);
                if (!File.Exists(mine)) SafeFile.Write(mine, File.ReadAllBytes(h.Value), false);
            }
            throw new IOException("Not saved yet. The data folder has its own copy, and the game reads that one before any mod:\n" + string.Join("\n", hidden.Select(h => h.Value)) + "\n\nYour mod has a copy too now. Open Mods... in the Map tab, click Set aside, and save again.");
        }

        /// <summary>The files of the open mod that the game does not use, with the copy that is in the way.</summary>
        public List<KeyValuePair<string, string>> HiddenFiles()
        {
            var list = new List<KeyValuePair<string, string>>();
            if (OpenModName == null) return list;
            string dir = Path.GetFullPath(WriteFolder).TrimEnd('\\', '/');
            foreach (string path in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string rel = path.Substring(dir.Length + 1).Replace('\\', '/').ToLowerInvariant(), by = ModFile.Never(rel) ? null : HiddenBy(rel);
                if (by != null) list.Add(new KeyValuePair<string, string>(rel, by));
            }
            return list;
        }
    }
}
