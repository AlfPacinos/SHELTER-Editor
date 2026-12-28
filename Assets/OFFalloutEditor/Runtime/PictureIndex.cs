using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The pictures of one game by what they show, to find the same one in another game, where it has another number and name.</summary>
    public sealed class PictureIndex
    {
        private const int HeaderSkip = 8, SignX = 8, SignY = 6;
        private readonly GameFileSystem fs;
        private readonly GameArt art;
        private readonly Dictionary<string, Dictionary<string, int>> byPicture = new Dictionary<string, Dictionary<string, int>>();
        private readonly Dictionary<string, string[]> names = new Dictionary<string, string[]>();
        private List<KeyValuePair<int, float[]>> tileLooks;

        public PictureIndex(GameFileSystem fs, GameArt art) { this.fs = fs; this.art = art; }

        public static string ListOf(string folder) { return "art/" + folder + "/" + folder + ".lst"; }

        /// <summary>The file names of an art list, in order. Line 0 is number 0.</summary>
        public string[] Names(string folder)
        {
            if (names.TryGetValue(folder, out string[] list)) return list;
            byte[] data = fs.ReadFile(ListOf(folder));
            return names[folder] = data == null ? new string[0] : ProtoDatabase.SplitLines(data).Select(Clean).ToArray();
        }

        private static string Clean(string line)
        {
            string s = line.Trim().Split(' ', '\t', ',', ';')[0].ToLowerInvariant();
            return s.Length > 0 && !s.EndsWith(".frm", StringComparison.Ordinal) ? s + ".frm" : s;
        }

        public byte[] File(string folder, int number)
        {
            string[] list = Names(folder);
            return number < 0 || number >= list.Length || list[number].Length == 0 ? null : fs.ReadFile("art/" + folder + "/" + list[number]);
        }

        /// <summary>What a picture shows. The first numbers of the file, its version and speed, do not count.</summary>
        public static string Sign(byte[] frm)
        {
            if (frm == null || frm.Length <= HeaderSkip) return null;
            using (var md5 = MD5.Create()) return Convert.ToBase64String(md5.ComputeHash(frm, HeaderSkip, frm.Length - HeaderSkip));
        }

        /// <summary>The number of the same picture in this game, or -1.</summary>
        public int Find(string folder, string sign)
        {
            if (sign == null) return -1;
            if (!byPicture.TryGetValue(folder, out Dictionary<string, int> all))
            {
                byPicture[folder] = all = new Dictionary<string, int>();
                int count = Math.Min(Names(folder).Length, MapConstants.ArtLimit);
                for (int i = 0; i < count; i++)
                {
                    string s = Sign(File(folder, i));
                    if (s != null && !all.ContainsKey(s)) all[s] = i;
                }
            }
            return all.TryGetValue(sign, out int at) ? at : -1;
        }

        /// <summary>The average colours of a tile in a small grid. Null for no picture.</summary>
        public static float[] Look(FrmFrame f, uint[] palette)
        {
            if (f == null || f.Pixels == null || f.Width < SignX || f.Height < SignY) return null;
            var sum = new float[SignX * SignY * 4];
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    int p = f.Pixels[y * f.Width + x];
                    if (p == 0) continue;
                    int at = (y * SignY / f.Height * SignX + x * SignX / f.Width) * 4;
                    uint c = palette[p];
                    sum[at] += c >> 16 & 255; sum[at + 1] += c >> 8 & 255; sum[at + 2] += c & 255; sum[at + 3]++;
                }
            for (int i = 0; i < sum.Length; i += 4) if (sum[i + 3] > 0) { sum[i] /= sum[i + 3]; sum[i + 1] /= sum[i + 3]; sum[i + 2] /= sum[i + 3];
                sum[i + 3] = 1f; }
            return sum;
        }

        /// <summary>The tile of this game that looks most like another one.</summary>
        public int NearestTile(float[] look)
        {
            if (tileLooks == null)
            {
                tileLooks = new List<KeyValuePair<int, float[]>>();
                for (int i = 2; i < Math.Min(Names("tiles").Length, MapConstants.ArtLimit); i++)
                {
                    float[] l = Look(art.GetTileFrame(i), art.PaletteArgb);
                    if (l != null) tileLooks.Add(new KeyValuePair<int, float[]>(i, l));
                }
            }
            int best = MapConstants.NoTile;
            float least = float.MaxValue;
            foreach (KeyValuePair<int, float[]> t in tileLooks)
            {
                float d = 0f;
                for (int i = 0; i < look.Length && d < least; i += 4)
                {
                    if (look[i + 3] != t.Value[i + 3]) { d += 30000f; continue; }
                    float r = look[i] - t.Value[i], g = look[i + 1] - t.Value[i + 1], b = look[i + 2] - t.Value[i + 2];
                    d += r * r + g * g + b * b;
                }
                if (d < least) { least = d; best = t.Key; }
            }
            return best;
        }
    }
}
