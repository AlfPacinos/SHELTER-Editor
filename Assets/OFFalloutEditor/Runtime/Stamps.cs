using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Stamps: a part of a map, such as a house or a camp, saved as a small map file of its own.
    /// Put it down again on any map, also after the editor was started again.
    /// </summary>
    public static class Stamps
    {
        public static string Dir
        {
            get { return Path.Combine(Application.persistentDataPath, "Stamps"); }
        }

        private static string PathOf(string safe) { return Path.Combine(Dir, safe + ".map"); }

        /// <summary>Letters, numbers, spaces, - and _ only; up to 40 characters.</summary>
        public static string SafeName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim())
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') sb.Append(c);
            string value = sb.ToString().Trim();
            return value.Length > 40 ? value.Substring(0, 40).Trim() : value;
        }

        public static bool Exists(string name) { string safe = SafeName(name); return safe.Length > 0 && File.Exists(PathOf(safe)); }

        /// <summary>The stamps on disk, the oldest name first.</summary>
        public static List<string> Names()
        {
            var list = new List<string>();
            try
            {
                if (Directory.Exists(Dir))
                    foreach (string file in Directory.GetFiles(Dir, "*.map")) list.Add(Path.GetFileNameWithoutExtension(file));
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static void Delete(string name)
        {
            try { File.Delete(PathOf(SafeName(name))); }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not remove stamp " + name + ": " + ex.Message); }
        }

        /// <summary>Writes the copy as a small map: its floor, roof, objects with the items in them, and their scripts.</summary>
        public static void Save(string name, GroupClip clip, FalloutGame game, Func<int, int?> resolver)
        {
            FalloutMap stamp = FalloutMap.CreateNew("STAMP.MAP", game);
            stamp.EnsureElevation(0);
            Vector2Int by = clip.StepTo(stamp.EnteringTile);
            if (clip.Pieces.Whole && HexShift.Whole(by, out int columns, out int rows))
            {
                foreach (var p in clip.Pieces.Floor)
                {
                    int s = HexShift.Square(p.Key, columns, rows);
                    if (s >= 0) stamp.Tiles[0][s] = (stamp.Tiles[0][s] & 0xFFFF0000u) | p.Value;
                }
                foreach (var p in clip.Pieces.Roof)
                {
                    int s = HexShift.Square(p.Key, columns, rows);
                    if (s >= 0) stamp.Tiles[0][s] = (stamp.Tiles[0][s] & 0xFFFFu) | (p.Value << 16);
                }
            }
            clip.Paste(stamp, 0, by);
            Directory.CreateDirectory(Dir);
            SafeFile.Write(PathOf(SafeName(name)), FalloutMapIO.WriteBytes(stamp, resolver), true);
        }

        /// <summary>Reads a stamp as a copy that can be put down: new numbers and its own scripts when it lands.</summary>
        public static GroupClip Load(string name, ProtoDatabase db, GameArt art, string[] tileNames, Func<SandBlock> sand, string gameFolder)
        {
            Func<int, int?> kinds = db == null ? (Func<int, int?>)null : db.SubtypeOf;
            FalloutMap stamp = FalloutMapIO.ReadBytes(File.ReadAllBytes(PathOf(SafeName(name))), kinds);
            return ClipOf(stamp, db, art, tileNames, sand, gameFolder, false);
        }

        /// <summary>Everything on a small map as a copy that can be put down. All its floor goes along when asked, also plain ground beside walls.</summary>
        public static GroupClip ClipOf(FalloutMap stamp, ProtoDatabase db, GameArt art, string[] tileNames, Func<SandBlock> sand,
            string gameFolder, bool allFloor)
        {
            var squares = new HashSet<int>();
            for (int s = 0; s < MapConstants.SquareCount; s++)
            {
                uint tile = stamp.Tiles[0][s];
                if (!GroundFill.IsEmpty(tile) || allFloor && !GroundFill.IsEmpty(tile >> 16)) squares.Add(s);
            }
            foreach (MapObject o in stamp.Objects[0])
            {
                if (o.Tile < 0 || o.Tile >= MapConstants.HexCount) continue;
                squares.Add(HexShift.SquareOf(o.Tile));
            }
            if (squares.Count == 0) return null;
            MapGroup group = MapGroup.Pick(stamp, 0, squares, db, art);
            // Tile names are only needed up to the highest tile number; a short list is left out.
            string[] names = tileNames != null && tileNames.Length >= MapConstants.ArtLimit ? tileNames : null;
            GroupOptions options = GroupOptions.All;
            options.TakeGround = allFloor;
            GroupLift lift = GroupLift.Take(stamp, group, options, names, sand);
            return GroupClip.Of(stamp, group, lift, gameFolder);
        }
    }
}
