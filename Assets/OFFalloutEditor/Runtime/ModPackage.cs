using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>How the mod is laid out: files for the game's data folder, or a folder of its own for sfall's list of mods.</summary>
    public enum ModLayout { Sfall, Loose }

    /// <summary>
    /// Writes the chosen files as a folder, a .zip or both. Both hold what goes into the game folder, so a player only copies or
    /// unpacks them there. Everything is read back afterwards.
    /// </summary>
    public sealed class ModPackage
    {
        public string Name = "mymod", Author = "", About = "";
        public ModLayout Layout = ModLayout.Sfall;
        public bool AsFolder = true, AsZip = true;

        private readonly GameFileSystem fs;
        private readonly List<ModFile> files;
        /// <summary>A zip is made in memory.</summary>
        private const long MostBytes = 1L << 30;

        /// <summary>Installed mods the files need or were made from.</summary>
        public readonly List<string> Needs;

        public ModPackage(GameFileSystem fs, IList<ModFile> all)
        {
            this.fs = fs;
            Needs = ModAdvice.NeededMods(all);
            files = all.Where(f => f.On).OrderBy(f => f.Kind).ThenBy(f => f.Rel, StringComparer.Ordinal).ToList();
        }

        public IList<ModFile> Files { get { return files; } }
        public string ReadmeName { get { return Name + "_readme.txt"; } }

        /// <summary>A name that works as a folder and as a line of mods_order.txt.</summary>
        public static string CleanName(string name)
        {
            string s = new string((name ?? "").Trim().ToLowerInvariant().Select(c => c == ' ' ? '_' : c).Where(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-').ToArray()).Trim('-');
            if (s.Length > 40) s = s.Substring(0, 40);
            // Windows keeps these names for itself.
            return System.Text.RegularExpressions.Regex.IsMatch(s, "^(con|prn|aux|nul|com[0-9]|lpt[0-9])$") ? s + "_mod" : s;
        }

        /// <summary>Where a file goes, seen from the game folder. Music and sources do not work from a mod's folder.</summary>
        public string PlaceOf(ModFile f) { return f.AtRoot ? f.Rel : (Layout == ModLayout.Loose ? "data/" : "mods/" + Name + "/") + f.Rel; }

        public static bool Inside(string path, string folder)
        {
            string a = Path.GetFullPath(path).TrimEnd('\\', '/') + "\\", b = Path.GetFullPath(folder).TrimEnd('\\', '/') + "\\";
            return a.Replace('/', '\\').StartsWith(b.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Why the mod cannot be written there; null when it can.</summary>
        public static string WrongPlace(string target, string gameRoot)
        {
            if (string.IsNullOrEmpty(target) || !Directory.Exists(target)) return "The folder does not exist.";
            if (Inside(target, gameRoot)) return "This is inside your game folder. The mod is a copy to share, so choose a folder outside the game.";
            if (GameFileSystem.FindGameRootOf(Path.Combine(target, "x")) != null) return "This is inside a Fallout game folder. The mod is a copy to share, so choose a folder outside the game.";
            return null;
        }

        public string FolderIn(string target) { return Path.Combine(target, Name); }
        public string ZipIn(string target) { return Path.Combine(target, Name + ".zip"); }

        /// <summary>The same for this mod: an old folder with its name is renamed, and that must never happen to a game.</summary>
        public string WrongPlace(string target)
        {
            string wrong = WrongPlace(target, fs.GameRoot);
            if (wrong != null || !AsFolder) return wrong;
            string folder = FolderIn(target);
            return Inside(fs.GameRoot, folder) || HoldsGame(folder, 4) ? "The folder " + Name + " there holds a Fallout game. Give the mod another name, or choose another folder." : null;
        }

        private static bool HoldsGame(string dir, int deep)
        {
            try { return Directory.Exists(dir) && (File.Exists(Path.Combine(dir, "master.dat")) || (deep > 0 && Directory.GetDirectories(dir).Any(d => HoldsGame(d, deep - 1)))); }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>What is in the way: ask before writing.</summary>
        public List<string> InTheWay(string target)
        {
            var list = new List<string>();
            if (AsFolder && File.Exists(FolderIn(target))) list.Add("There is a file named " + Name + " there. It is renamed to " + Path.GetFileName(FreeOld(FolderIn(target))) + ".");
            if (AsFolder && Directory.Exists(FolderIn(target)) && Directory.EnumerateFileSystemEntries(FolderIn(target)).Any())
                list.Add("The folder " + Name + " already has files. It is renamed to " + Path.GetFileName(FreeOld(FolderIn(target))) + ", and the mod gets a new folder. Nothing is deleted.");
            if (AsZip && File.Exists(ZipIn(target))) list.Add(Name + ".zip is already there. It is replaced. The first old one is kept as " + Name + ".zip.bak.");
            return list;
        }

        private static string FreeOld(string path)
        {
            for (int n = 1; ; n++) { string old = path + "_old" + (n == 1 ? "" : n.ToString()); if (!Directory.Exists(old) && !File.Exists(old)) return old; }
        }

        /// <summary>Everything that goes into the package, by its place in the game folder.</summary>
        private IEnumerable<(string place, Func<byte[]> read)> Contents()
        {
            byte[] readme = ModReadme.Bytes(this);
            yield return (ReadmeName, () => readme);
            foreach (ModFile f in files) yield return (PlaceOf(f), () => f.Read(fs));
        }

        private bool ReadOnly(string place) { return Layout == ModLayout.Loose && place.StartsWith("data/", StringComparison.Ordinal) && GameList.MustBeReadOnly(place.Substring(5)); }

        /// <summary>Writes and reads back. Returns the problems found when reading back: none when all is well.</summary>
        public List<string> Write(string target, Func<int, int?> subtypeOf)
        {
            string wrong = WrongPlace(target);
            if (wrong != null) throw new InvalidOperationException(wrong);
            if (CleanName(Name) != Name || Name.Length == 0) throw new InvalidOperationException("The mod needs a name of small letters, digits, _ or -.");
            if (files.Count == 0) throw new InvalidOperationException("Tick at least one file.");
            if (!AsFolder && !AsZip) throw new InvalidOperationException("Choose a folder, a .zip file, or both.");
            if (AsZip && files.Sum(f => Math.Max(0, f.Size)) > MostBytes) throw new InvalidOperationException("This is too big for the editor's .zip. Write only the folder, and pack it with another program.");
            var problems = new List<string>();
            if (AsFolder)
            {
                WriteFolder(FolderIn(target));
                problems.AddRange(Check("folder", ReadFolder(FolderIn(target)), subtypeOf));
            }
            if (AsZip)
            {
                SafeFile.Write(ZipIn(target), Zip(), true);
                problems.AddRange(Check(".zip", ReadZip(ZipIn(target)), subtypeOf));
            }
            return problems;
        }

        /// <summary>Written beside its place first, so that a write that stops half way leaves no half mod.</summary>
        private void WriteFolder(string folder)
        {
            string part = FreeOld(folder + ".part");
            Directory.CreateDirectory(part);
            try
            {
                foreach (var (place, read) in Contents())
                {
                    string path = Path.Combine(part, place.Replace('/', Path.DirectorySeparatorChar));
                    SafeFile.Write(path, read(), false);
                    if (ReadOnly(place)) File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
                }
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
                if (Directory.Exists(folder)) Directory.Move(folder, FreeOld(folder));
                else if (File.Exists(folder)) File.Move(folder, FreeOld(folder));
                Directory.Move(part, folder);
            }
            catch (Exception)
            {
                // Only what was written here just now.
                if (Directory.Exists(part))
                {
                    foreach (string f in Directory.GetFiles(part, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                    Directory.Delete(part, true);
                }
                throw;
            }
        }

        private byte[] Zip()
        {
            using (var memory = new MemoryStream())
            {
                using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
                    foreach (var (place, read) in Contents())
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(place, System.IO.Compression.CompressionLevel.Optimal);
                        if (ReadOnly(place)) entry.ExternalAttributes = (int)FileAttributes.ReadOnly;
                        byte[] data = read();
                        using (Stream s = entry.Open()) s.Write(data, 0, data.Length);
                    }
                return memory.ToArray();
            }
        }

        public static Dictionary<string, byte[]> ReadFolder(string folder)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\', '/');
            return Directory.GetFiles(root, "*", SearchOption.AllDirectories).ToDictionary(f => f.Substring(root.Length + 1).Replace('\\', '/'), File.ReadAllBytes, StringComparer.Ordinal);
        }

        public static Dictionary<string, byte[]> ReadZip(string path)
        {
            var found = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (var zip = new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read))
                foreach (ZipArchiveEntry e in zip.Entries)
                    using (Stream s = e.Open())
                    using (var data = new MemoryStream()) { s.CopyTo(data); found[e.FullName] = data.ToArray(); }
            return found;
        }

        /// <summary>Compares what was written with its sources and opens every map again.</summary>
        public List<string> Check(string what, Dictionary<string, byte[]> found, Func<int, int?> subtypeOf)
        {
            var problems = new List<string>();
            var wanted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (place, read) in Contents())
            {
                wanted.Add(place);
                if (!found.TryGetValue(place, out byte[] data)) problems.Add("The " + what + " has no " + place + ".");
                else if (!data.AsSpan().SequenceEqual(read())) problems.Add(place + " in the " + what + " is not the same as your file.");
                else if (place.EndsWith(".map", StringComparison.Ordinal))
                    try { FalloutMapIO.ReadBytes(data, subtypeOf); }
                    catch (Exception ex) { problems.Add(place + " in the " + what + " does not open: " + ex.Message); }
            }
            foreach (string extra in found.Keys.Where(k => !wanted.Contains(k))) problems.Add("The " + what + " has a file that does not belong to the mod: " + extra + ".");
            return problems;
        }
    }
}
