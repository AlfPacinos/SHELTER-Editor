using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The floor of one level, kept as a template. Tiles are kept by name, because numbers differ between games and mods.</summary>
    [Serializable]
    public sealed class SavedGround
    {
        public const int FormatVersion = 1;
        public int Version = FormatVersion;
        public string Name = "";
        /// <summary>The tiles it uses. The first one is always empty: no floor.</summary>
        public string[] GroundTiles = { "" };
        /// <summary>The squares from 0 on, as pairs: how many, and which tile of the list.</summary>
        public int[] Runs = new int[0];
        [NonSerialized] public string Path = "";

        public static SavedGround From(uint[] tiles, ArtNames names, string name)
        {
            var list = new List<string> { "" };
            var runs = new List<int>();
            foreach (uint value in tiles)
            {
                string tile = names.OfTile(GroundFill.Floor(value));
                int at = list.IndexOf(tile);
                if (at < 0) { at = list.Count; list.Add(tile); }
                if (runs.Count > 0 && runs[runs.Count - 1] == at) runs[runs.Count - 2]++;
                else { runs.Add(1); runs.Add(at); }
            }
            return new SavedGround { Name = name, GroundTiles = list.ToArray(), Runs = runs.ToArray() };
        }

        /// <summary>The floor in the numbers of the loaded game. Missing gets the names this game does not have; those squares stay empty.</summary>
        public uint[] ToTiles(ArtNames names, List<string> missing)
        {
            missing.AddRange(GroundTiles.Where(n => n.Length > 0 && !names.Tiles.ContainsKey(n)));
            uint[] tiles = FalloutMap.CreateEmptyTileBlock();
            int s = 0;
            for (int i = 0; i < Runs.Length; i += 2)
                for (int n = 0; n < Runs[i]; n++, s++) tiles[s] = tiles[s] & 0xFFFF0000u | (uint)names.Tile(GroundTiles[Runs[i + 1]]);
            return tiles;
        }

        public static SavedGround Read(string path)
        {
            SavedGround g;
            try { g = JsonUtility.FromJson<SavedGround>(File.ReadAllText(path, Encoding.UTF8)); }
            catch (ArgumentException) { g = null; }
            if (g == null || g.Runs == null || g.GroundTiles == null || g.GroundTiles.Length == 0) throw new InvalidDataException("This is not a ground template.");
            if (g.Version > FormatVersion) throw new InvalidDataException("This template was made with a newer version of the editor.");
            long squares = 0;
            bool good = g.Runs.Length % 2 == 0;
            for (int i = 0; good && i < g.Runs.Length; i += 2) { good = g.Runs[i] > 0 && g.Runs[i + 1] >= 0 && g.Runs[i + 1] < g.GroundTiles.Length; squares += g.Runs[i]; }
            if (!good || squares != MapConstants.SquareCount) throw new InvalidDataException("This template is damaged.");
            g.GroundTiles = g.GroundTiles.Select(n => (n ?? "").Trim().ToLowerInvariant()).ToArray();
            g.Name = (g.Name ?? "").Trim();
            if (g.Name.Length == 0) g.Name = System.IO.Path.GetFileNameWithoutExtension(path);
            g.Path = path;
            return g;
        }
    }

    /// <summary>The user's ground templates: one file each in a folder, shared by every game folder.</summary>
    public sealed class SavedGrounds
    {
        public const string Extension = ".ground";
        private readonly string folder;
        public readonly List<SavedGround> Items = new List<SavedGround>();
        public readonly List<string> Problems = new List<string>();

        public SavedGrounds(string folder)
        {
            this.folder = folder;
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*" + Extension).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                try { Items.Add(SavedGround.Read(path)); }
                catch (Exception ex) { Problems.Add(Path.GetFileName(path) + ": " + ex.Message); }
            }
        }

        private string FileOf(string name) { return Path.Combine(folder, Tileset.FileNameOf(name) + Extension); }

        /// <summary>A name with no template and no file yet, not even one that could not be read.</summary>
        private string FreeName(string name, SavedGround except)
        {
            name = (name ?? "").Replace('\t', ' ').Trim();
            if (name.Length == 0) name = "My ground";
            bool Taken(string n)
            {
                return Items.Any(g => g != except && string.Equals(g.Name, n, StringComparison.OrdinalIgnoreCase))
                    || File.Exists(FileOf(n)) && (except == null || !string.Equals(except.Path, FileOf(n), StringComparison.OrdinalIgnoreCase));
            }
            string free = name;
            for (int i = 2; Taken(free); i++) free = name + " " + i;
            return free;
        }

        /// <summary>Saves under a free name. After a new name, the file under the old name goes.</summary>
        public void Save(SavedGround g, string name)
        {
            string old = g.Path, oldName = g.Name;
            g.Name = FreeName(name, string.IsNullOrEmpty(old) ? null : g);
            string path = FileOf(g.Name);
            try { SafeFile.Write(path, new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(g)), false); }
            catch (Exception) { g.Name = oldName; throw; }
            g.Path = path;
            if (!Items.Contains(g)) Items.Add(g);
            if (!string.IsNullOrEmpty(old) && !string.Equals(old, path, StringComparison.OrdinalIgnoreCase) && File.Exists(old)) File.Delete(old);
        }

        public void Delete(SavedGround g)
        {
            if (File.Exists(g.Path)) File.Delete(g.Path);
            Items.Remove(g);
        }
    }
}
