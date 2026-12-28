using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// The picture of the world map as the game keeps it: tiles beside each other, each a picture of the interface and, where one cannot
    /// walk, a mask with one bit for every point.
    /// </summary>
    public sealed class WorldTiles
    {
        public const string Pictures = "art/intrface/", PictureList = "art/intrface/intrface.lst";
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        public sealed class Tile
        {
            public int Number;
            public string Picture, MaskName;
            /// <summary>The bits of the mask, or null when one can walk everywhere.</summary>
            public byte[] Mask;
            public string MaskFile { get { return MaskName == null ? null : "data/" + MaskName + ".msk"; } }
        }

        public readonly List<Tile> Tiles = new List<Tile>();
        public int Across, TileWidth, TileHeight;
        public int Width { get { return Across * TileWidth; } }
        public int Height { get { return Tiles.Count / Across * TileHeight; } }
        public int MaskRow { get { return (TileWidth + 7) / 8; } }
        /// <summary>The whole map in the colours of the game.</summary>
        public byte[] Map;

        /// <summary>Null, with the reason, when this game keeps its map in another way.</summary>
        public static WorldTiles Load(GameFileSystem fs, out string why)
        {
            why = "This game has no " + EncounterBook.List + ".";
            byte[] book = fs.ReadFile(EncounterBook.List), list = fs.ReadFile(PictureList);
            if (book == null || list == null) return null;
            string[] names = Latin.GetString(list).Replace("\r", "").Split('\n');
            var t = new WorldTiles { Across = 4 };
            foreach (string raw in Latin.GetString(book).Replace("\r", "").Split('\n'))
            {
                string line = raw.Split(';')[0].Trim();
                Match m = Regex.Match(line, @"^\[Tile (\d+)\]", RegexOptions.IgnoreCase);
                if (m.Success) { t.Tiles.Add(new Tile { Number = int.Parse(m.Groups[1].Value) }); continue; }
                int at = line.IndexOf('=');
                if (at < 0) continue;
                string key = line.Substring(0, at).Trim().ToLowerInvariant(), value = line.Substring(at + 1).Trim();
                if (key == "num_horizontal_tiles" && int.TryParse(value, out int n) && n > 0) t.Across = n;
                if (t.Tiles.Count == 0) continue;
                Tile tile = t.Tiles[t.Tiles.Count - 1];
                if (key == "art_idx" && int.TryParse(value, out int art) && art >= 0
                    && art < names.Length) tile.Picture = Pictures + names[art].Split(' ', '\t', ';', ',')[0].ToLowerInvariant();
                if (key == "walk_mask_name" && value.Length > 0) tile.MaskName = value;
            }
            why = "The tiles of the world map are not in one row after the other.";
            if (t.Tiles.Count == 0 || t.Tiles.Count % t.Across != 0 || t.Tiles.Where((x, i) => x.Number != i).Any()) return null;
            for (int i = 0; i < t.Tiles.Count; i++)
            {
                Tile tile = t.Tiles[i];
                byte[] data = tile.Picture == null ? null : fs.ReadFile(tile.Picture);
                MainMenuArt.Indexed p = data == null ? null : MainMenuArt.Read(data);
                why = "The picture of tile " + i + " of the world map cannot be read" + (tile.Picture == null ? "." : ": " + tile.Picture + ".");
                if (p == null) return null;
                if (i == 0) { t.TileWidth = p.Width; t.TileHeight = p.Height; t.Map = new byte[t.Width * t.Height]; }
                why = "The pictures of the world map are not all of one size: " + tile.Picture + ".";
                if (p.Width != t.TileWidth || p.Height != t.TileHeight) return null;
                for (int y = 0; y < p.Height; y++) Buffer.BlockCopy(p.Pixels, y * p.Width, t.Map, t.At(i, 0, y), p.Width);
                byte[] mask = tile.MaskName == null ? null : fs.ReadFile(tile.MaskFile);
                if (mask != null && mask.Length >= t.MaskRow * t.TileHeight) tile.Mask = mask;
            }
            why = null;
            return t;
        }

        /// <summary>The place of a point of a tile in the whole map.</summary>
        public int At(int tile, int x, int y) { return (tile / Across * TileHeight + y) * Width + tile % Across * TileWidth + x; }

        /// <summary>Where nobody can walk. Games without masks only call the ground of a square ocean.</summary>
        public bool[] Sea(Func<int, int, string> ground)
        {
            var sea = new bool[Map.Length];
            for (int i = 0; i < Tiles.Count; i++)
                for (int y = 0; y < TileHeight; y++)
                    for (int x = 0; x < TileWidth; x++)
                    {
                        int at = At(i, x, y);
                        byte[] m = Tiles[i].Mask;
                        sea[at] = m != null ? (m[y * MaskRow + x / 8] >> 7 - x % 8 & 1) != 0
                            : string.Equals(ground(at % Width / EncounterBook.SquareSize, at / Width / EncounterBook.SquareSize), "ocean",
                                StringComparison.OrdinalIgnoreCase);
                    }
            return sea;
        }

        /// <summary>
        /// The mask of a tile after painting. The game looks only at every eighth point, and not at the bit one expects, so a painted
        /// byte is all water or all land. Null when nothing blocks and nothing did.
        /// </summary>
        public byte[] MaskOf(int tile, byte[] old, WorldPaint paint)
        {
            var m = old != null ? (byte[])old.Clone() : new byte[MaskRow * TileHeight];
            bool any = old != null;
            for (int y = 0; y < TileHeight; y++)
                for (int b = 0; b < MaskRow; b++)
                {
                    int painted = 0, sea = 0, road = 0, all = Math.Min(8, TileWidth - b * 8);
                    for (int x = 0; x < all; x++)
                    {
                        int at = At(tile, b * 8 + x, y);
                        if (paint.What(at) != 0 && paint.What(at) != WorldPaint.UserPicture) painted++;
                        if (paint.Blocked(at)) sea++;
                        if (paint.Leading(at)) road++;
                    }
                    if (painted == 0) continue;
                    bool water = road == 0 && sea * 2 > all;
                    m[y * MaskRow + b] = (byte)(water ? 255 : 0);
                    any |= water;
                }
            return any ? m : null;
        }

        /// <summary>Gives tiles another mask or picture in the text of worldmap.txt: a changed line, or a new one at the head of the section.</summary>
        public static string WithLines(string text, string key, IDictionary<int, string> values)
        {
            string end = text.Contains("\r\n") ? "\r\n" : "\n";
            List<string> lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            foreach (var n in values)
            {
                int at = lines.FindIndex(l => Regex.IsMatch(l, @"^\s*\[Tile 0*" + n.Key + @"\]", RegexOptions.IgnoreCase));
                if (at < 0) throw new InvalidDataException("Tile " + n.Key + " is gone from " + EncounterBook.List + ".");
                int stop = lines.FindIndex(at + 1, l => l.TrimStart().StartsWith("["));
                if (stop < 0) stop = lines.Count;
                int was = lines.FindIndex(at + 1, stop - at - 1, l => l.TrimStart().StartsWith(key, StringComparison.OrdinalIgnoreCase));
                if (was >= 0) lines[was] = key + "=" + n.Value;
                else
                {
                    int art = lines.FindIndex(at + 1, stop - at - 1, l => l.TrimStart().StartsWith("art_idx", StringComparison.OrdinalIgnoreCase));
                    lines.Insert((art < 0 ? at : art) + 1, key + "=" + n.Value);
                }
            }
            return string.Join(end, lines);
        }
    }
}
