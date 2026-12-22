using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public enum ModKind { Map, List, Script, Text, Proto, Art, Music, Source, Other, OtherMod }

    /// <summary>One file that can go into the mod: where it is now, what it is, and why it is in the list.</summary>
    public sealed class ModFile
    {
        /// <summary>Path below the data folder, or below the game folder when AtRoot. Small letters, with "/".</summary>
        public string Rel = "";
        public bool AtRoot;
        /// <summary>The file on disk. Null when it is inside a mod's .dat.</summary>
        public string Path;
        public ModKind Kind;
        public long Size;
        public bool On, New;
        /// <summary>Somebody else's file, as it is. InGame: the original game has a file with this name too.</summary>
        public bool Foreign, InGame;
        public string Why = "", Warn = "";
        /// <summary>The installed mod whose file this is, or whose file it was made from.</summary>
        public string Mod = "";
        /// <summary>The maps in the list that use it.</summary>
        public readonly SortedSet<string> UsedBy = new SortedSet<string>(StringComparer.Ordinal);

        public string Name { get { return System.IO.Path.GetFileName(Rel); } }
        public bool IsMap { get { return Kind == ModKind.Map && Rel.EndsWith(".map", StringComparison.Ordinal); } }

        public byte[] Read(GameFileSystem fs)
        {
            byte[] data = Path != null ? File.ReadAllBytes(Path) : fs.ReadFile(Rel);
            if (data == null) throw new FileNotFoundException("Could not read " + Rel + ".");
            return data;
        }

        public static readonly string[] KindNames =
        {
            "Maps", "Lists (each one replaces the whole list)", "Scripts", "Dialogue and texts", "Items, critters, scenery and walls (prototypes)", "Pictures", "Music",
            "Sources (the game does not need them)", "Other files", "Files of other mods that your maps use"
        };

        // The lists the editor writes, or that a map maker changes by hand.
        private static readonly string[] Lists = { "data/maps.txt", "data/city.txt", "data/worldmap.txt", "data/quests.txt", "data/vault13.gam", "scripts/scripts.lst", FixboyBook.File };
        private static readonly string[] ArtEndings = { ".frm", ".fr0", ".fr1", ".fr2", ".fr3", ".fr4", ".fr5", ".rix", ".pal", ".msk", ".mve" };
        private static readonly string[] NeverEndings = { ".db", ".tmp", ".sav", ".dat", ".cfg", ".ini", ".exe", ".dll", ".log", ".lnk", ".zip", ".7z", ".rar" };

        /// <summary>Saved games, backups, settings and archives never go into a mod.</summary>
        public static bool Never(string rel)
        {
            // The recipes of the Fix-Boy are game data, though their name ends like a settings file.
            if (rel == FixboyBook.File) return false;
            string name = System.IO.Path.GetFileName(rel);
            return rel == ModWork.InfoFile || name.EndsWith(ModWork.AsideEnding, StringComparison.Ordinal) || rel.StartsWith("savegame/", StringComparison.Ordinal) || name.EndsWith("bak", StringComparison.Ordinal) || name.Contains(".bak.") || name.StartsWith(".", StringComparison.Ordinal) || NeverEndings.Any(e => name.EndsWith(e, StringComparison.Ordinal));
        }

        public static ModKind KindOf(string rel)
        {
            string ext = System.IO.Path.GetExtension(rel);
            int depth = rel.Count(c => c == '/');
            if (rel.StartsWith("maps/", StringComparison.Ordinal) && depth == 1 && (ext == ".map" || ext == ".edg" || ext == ".gam")) return ModKind.Map;
            if (Lists.Contains(rel) || (ext == ".lst" && depth == 2 && (rel.StartsWith("art/", StringComparison.Ordinal) || rel.StartsWith("proto/", StringComparison.Ordinal)))) return ModKind.List;
            if (rel.StartsWith("scripts/", StringComparison.Ordinal) && ext == ".int") return ModKind.Script;
            if (rel.StartsWith("text/", StringComparison.Ordinal) && ext == ".msg") return ModKind.Text;
            if (rel.StartsWith("proto/", StringComparison.Ordinal) && ext == ".pro") return ModKind.Proto;
            if (rel.StartsWith("art/", StringComparison.Ordinal) && ArtEndings.Contains(ext)) return ModKind.Art;
            if (rel.StartsWith("sound/music/", StringComparison.Ordinal) && ext == ".acm") return ModKind.Music;
            if (ext == ".ssl" || ext == CharacterProject.Extension || ext == Tileset.Extension) return ModKind.Source;
            return ModKind.Other;
        }

        /// <summary>Files that hold the work of many: the last mod that is loaded wins, and the others lose their lines.</summary>
        public bool Shared { get { return Kind == ModKind.List || (Kind == ModKind.Text && Rel.Contains("/game/")); } }

        /// <summary>The list with the number of this file, or null when it needs none.</summary>
        public string ListOf()
        {
            if (Kind == ModKind.Script) return "scripts/scripts.lst";
            if (Kind != ModKind.Proto && Kind != ModKind.Art) return null;
            string[] p = Rel.Split('/');
            return p.Length == 3 ? p[0] + "/" + p[1] + "/" + p[1] + ".lst" : null;
        }

        public static string SizeText(long bytes) { return bytes < 10240 ? bytes + " bytes" : bytes < 10485760 ? bytes / 1024 + " KB" : bytes / 1048576 + " MB"; }
    }
}
