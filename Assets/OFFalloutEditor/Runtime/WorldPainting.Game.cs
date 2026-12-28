using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The way of a painted map into the game, and back out.</summary>
    public sealed partial class WorldPainting
    {
        /// <summary>What files that are new in the game had to show before: the picture or mask that several tiles shared.</summary>
        private readonly Dictionary<string, byte[]> first = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every file the game needs for this map that is not as it should be.</summary>
        private Dictionary<string, byte[]> Files(GameFileSystem fs)
        {
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var wanted = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var masked = new Dictionary<int, string>();
            var pictured = new Dictionary<int, string>();
            List<string> lines = Encoding.GetEncoding(28591).GetString(fs.ReadFile(WorldTiles.PictureList)).Replace("\r", "").Split('\n').ToList();
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            var used = new HashSet<string>(Tiles.Tiles.Where(t => t.MaskName != null).Select(t => t.MaskName), StringComparer.OrdinalIgnoreCase);
            var added = new List<string>();
            first.Clear();
            for (int i = 0; i < Tiles.Tiles.Count; i++)
            {
                WorldTiles.Tile t = Tiles.Tiles[i];
                byte[] was = fs.ReadFile(t.Picture), frm = (byte[])was.Clone();
                for (int y = 0; y < Tiles.TileHeight; y++) Buffer.BlockCopy(Paint.Result, Tiles.At(i, 0, y), frm, 0x4A + y * Tiles.TileWidth, Tiles.TileWidth);
                string picture = t.Picture;
                if (Taken(picture, frm))
                {
                    // Some mods show one picture at several places. A tile that is not like the others now gets a picture of its own.
                    int n = i;
                    while (fs.ReadFile(WorldTiles.Pictures + "wmtile" + n.ToString("00") + ".frm") != null || wanted.ContainsKey(WorldTiles.Pictures + "wmtile" + n.ToString("00") + ".frm")) n++;
                    picture = WorldTiles.Pictures + "wmtile" + n.ToString("00") + ".frm";
                    pictured[i] = (lines.Count + added.Count).ToString();
                    added.Add("wmtile" + n.ToString("00") + ".frm");
                    first[GameList.PathOf(fs, picture)] = was;
                }
                Need(picture, frm);
                byte[] mask = Tiles.MaskOf(i, masks[i], Paint);
                // A mask that this painting gave the tile must go empty again when its lake is gone.
                if (mask == null && t.Mask != null) mask = new byte[Tiles.MaskRow * Tiles.TileHeight];
                if (mask == null) continue;
                string name = t.MaskName;
                if (name == null || Taken("data/" + name + ".msk", mask))
                {
                    byte[] shared = name == null ? null : t.Mask;
                    name = null;
                    for (int n = i; name == null; n++) if (used.Add("wrldmp" + n.ToString("00"))) name = "wrldmp" + n.ToString("00");
                    masked[i] = name;
                    if (shared != null) first[GameList.PathOf(fs, "data/" + name + ".msk")] = shared;
                }
                Need("data/" + name + ".msk", mask);
            }
            if (added.Count > 0) files[WorldTiles.PictureList] = Encoding.GetEncoding(28591).GetBytes(string.Join("\r\n", lines.Concat(added)) + "\r\n");
            byte[] had = fs.ReadFile(EncounterBook.List);
            EncounterBook book = EncounterBook.Load(fs);
            ChangeSquares(book);
            string text = WorldTiles.WithLines(WorldTiles.WithLines(book.Write(), "walk_mask_name", masked), "art_idx", pictured);
            byte[] list = Encoding.GetEncoding(28591).GetBytes(text);
            if (!list.SequenceEqual(had)) files[EncounterBook.List] = list;
            return files;

            bool Taken(string file, byte[] data) { return wanted.TryGetValue(file, out byte[] other) && !other.AsSpan().SequenceEqual(data); }

            void Need(string file, byte[] data)
            {
                wanted[file] = data;
                byte[] now = fs.ReadFile(file);
                if (now == null || !now.AsSpan().SequenceEqual(data)) files[file] = data;
            }
        }

        /// <summary>Puts the map into the game: all files or none. Returns how many were written.</summary>
        public int Save(GameFileSystem fs)
        {
            var ownWas = own.ToList();
            Dictionary<string, byte[]> files = Files(fs);
            try { WriteAll(fs, files.ToDictionary(f => f.Key, f => f.Value, StringComparer.OrdinalIgnoreCase)); }
            catch { own.Clear(); own.UnionWith(ownWas); throw; }
            Tiles = WorldTiles.Load(fs, out _) ?? Tiles;
            saved = (byte[])Paint.Result.Clone();
            rules = Rules();
            kept = -1;
            return files.Count;
        }

        private void WriteAll(GameFileSystem fs, Dictionary<string, byte[]> files)
        {
            CheckSeen(fs, files.Keys);
            var undo = new List<KeyValuePair<string, byte[]>>();
            try
            {
                foreach (var f in files)
                {
                    string path = GameList.PathOf(fs, f.Key);
                    byte[] was = File.Exists(path) ? File.ReadAllBytes(path) : null;
                    undo.Add(new KeyValuePair<string, byte[]>(path, was));
                    GameList.Write(fs, f.Key, f.Value, true, false);
                }
            }
            catch
            {
                foreach (var u in undo) PutBack(u.Key, u.Value);
                throw;
            }
            string pictures = GameList.PathOf(fs, WorldTiles.PictureList);
            foreach (var u in undo)
                if (!before.ContainsKey(u.Key) && !u.Key.Equals(pictures,
                    StringComparison.OrdinalIgnoreCase)) before[u.Key] = first.TryGetValue(u.Key, out byte[] f) ? f : u.Value;
        }

        private static void CheckSeen(GameFileSystem fs, IEnumerable<string> files)
        {
            fs.NeedVisible(files.ToArray());
            string hidden = files.Select(fs.HiddenBy).FirstOrDefault(h => h != null);
            if (hidden != null)
                throw new IOException("Not saved: the game would not show your map. " + Path.GetFileName(hidden) + " has its own world map, and the game uses that one before the data folder.\n\nStart a new mod under Mods, or open one of yours: a mod can come after it.");
        }

        private static void PutBack(string path, byte[] data)
        {
            if (data != null) SafeFile.Write(path, data, false);
            else if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>
        /// The old map comes back into the game: all of it or nothing. The painting stays, to be used again. Changes to encounters since
        /// then stay too, only painted squares get their old ones.
        /// </summary>
        public void TakeOut(GameFileSystem fs)
        {
            string list = GameList.PathOf(fs, EncounterBook.List);
            var back = new List<KeyValuePair<string, byte[]>>();
            foreach (var f in before)
                if (!f.Key.Equals(list, StringComparison.OrdinalIgnoreCase) && !f.Key.EndsWith(".msk", StringComparison.OrdinalIgnoreCase)) back.Add(f);
            // A mask that had no file before stays named in the list, so it is emptied and not deleted.
            for (int i = 0; i < Tiles.Tiles.Count; i++)
            {
                WorldTiles.Tile t = Tiles.Tiles[i];
                if (t.MaskName == null || !before.TryGetValue(GameList.PathOf(fs, t.MaskFile), out byte[] was)) continue;
                if (was == null && masks[i] == null) was = new byte[Tiles.MaskRow * Tiles.TileHeight];
                back.Add(new KeyValuePair<string, byte[]>(GameList.PathOf(fs, t.MaskFile), was));
            }
            if (own.Count > 0)
            {
                CheckSeen(fs, new[] { EncounterBook.List });
                EncounterBook book = EncounterBook.Load(fs);
                foreach (EncounterBook.Square s in book.Squares.Values) if (own.Contains((s.X, s.Y))) Give(s, squares[(s.X, s.Y)]);
                back.Add(new KeyValuePair<string, byte[]>(list, Encoding.GetEncoding(28591).GetBytes(book.Write())));
            }
            var now = back.Select(f => new KeyValuePair<string, byte[]>(f.Key, File.Exists(f.Key) ? File.ReadAllBytes(f.Key) : null)).ToList();
            int done = 0;
            try { foreach (var f in back) { done++; PutBack(f.Key, f.Value); } }
            catch
            {
                foreach (var f in now.Take(done)) PutBack(f.Key, f.Value);
                throw;
            }
            own.Clear();
            before.Clear();
            Tiles = WorldTiles.Load(fs, out _) ?? Tiles;
            saved = (byte[])Tiles.Map.Clone();
            rules = rulesWas;
            kept = -1;
        }
    }
}
