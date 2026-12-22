using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Where the pictures of a move stand on the hex. When the game goes from one move to the next, it adds the place of the old
    /// file to the critter, and then draws with the place of the new file as well. So a hit or a fall file only holds the
    /// difference from the move before it. Here every move is "placed": it holds the whole place, and is changed on the way in and out.
    /// </summary>
    public static class CritterPlace
    {
        /// <summary>The move the game shows before this one; null when it puts the critter back on the hex first.</summary>
        public static string Before(string code)
        {
            if (code == "aa" || code == "na" || code[0] == 'r' || CritterCodes.IsWalk(code)) return null;
            if (code == "bo" || code == "cj") return "ba";
            if (code == "bp" || code == "ch") return "bb";
            return CritterCodes.IsWeapon(code) && code[1] != 'a' && code[1] != 'c' ? code[0] + "a" : "aa";
        }

        /// <summary>Place of each frame of a direction, with all moves up to it.</summary>
        public static Vector2Int[] Places(FrmFrame[] frames)
        {
            var at = new Vector2Int(frames[0].ArtOffsetX, frames[0].ArtOffsetY);
            return frames.Select(f => at += new Vector2Int(f.OffsetX, f.OffsetY)).ToArray();
        }

        private static Vector2Int End(string code, FrmFrame[] frames)
        {
            // Standing still is the start of everything, whatever frame it shows.
            return code == "aa" || (CritterCodes.IsWeapon(code) && code[1] == 'a') ? new Vector2Int(frames[0].ArtOffsetX, frames[0].ArtOffsetY) : Places(frames).Last();
        }

        public static FrmAnimation ToFile(string code, FrmAnimation placed, Func<string, FrmAnimation> find) { return Move(code, placed, find, -1); }

        public static FrmAnimation ToPlaced(string code, FrmAnimation file, Func<string, FrmAnimation> find) { return Move(code, file, find, 1); }

        private static FrmAnimation Move(string code, FrmAnimation a, Func<string, FrmAnimation> find, int sign)
        {
            string before = Before(code);
            FrmAnimation start = before == null ? null : find(before);
            if (start == null) return a;
            Vector2Int[] by = Enumerable.Range(0, 6).Select(d => End(before, start.Dirs[d]) * sign).ToArray();
            return Shift(a, by);
        }

        /// <summary>The same pictures on other places. Directions go on sharing their frames when they move alike.</summary>
        public static FrmAnimation Shift(FrmAnimation a, Vector2Int[] by)
        {
            var b = new FrmAnimation { Fps = a.Fps, Action = a.Action };
            for (int d = 0; d < 6; d++)
                b.Dirs[d] = d > 0 && a.Dirs[d] == a.Dirs[d - 1] && by[d] == by[d - 1] ? b.Dirs[d - 1] : a.Dirs[d].Select(f => Copy(f, f.ArtOffsetX + by[d].x, f.ArtOffsetY + by[d].y, f.OffsetX, f.OffsetY)).ToArray();
            return b;
        }

        public static FrmFrame Copy(FrmFrame f, int artX, int artY, int x, int y)
        {
            return new FrmFrame { Width = f.Width, Height = f.Height, Pixels = f.Pixels, ArtOffsetX = artX, ArtOffsetY = artY, OffsetX = x, OffsetY = y, Direction = f.Direction };
        }

        /// <summary>Frames in a new order, each on the place it had.</summary>
        public static FrmFrame[] Pick(FrmFrame[] frames, params int[] order)
        {
            Vector2Int[] at = Places(frames);
            return order.Select((k, i) =>
            {
                Vector2Int move = i == 0 ? Vector2Int.zero : at[k] - at[order[i - 1]];
                return Copy(frames[k], at[order[0]].x, at[order[0]].y, move.x, move.y);
            }).ToArray();
        }

        /// <summary>Reads one move of a critter of the game as it is in its file. Falls can be split in six files, one for each direction.</summary>
        public static FrmAnimation ReadFile(Func<string, byte[]> read)
        {
            FrmAnimation whole = FrmAnimation.Read(read(".frm"));
            if (whole != null) return whole;
            FrmAnimation first = FrmAnimation.Read(read(".fr0"));
            if (first == null) return null;
            var a = new FrmAnimation { Fps = first.Fps, Action = first.Action };
            for (int d = 0; d < 6; d++)
            {
                FrmAnimation part = d == 0 ? first : FrmAnimation.Read(read(".fr" + d));
                // The game takes direction 0 for a file that is not there.
                a.Dirs[d] = part != null && part.Count == first.Count ? part.Dirs[d] : first.Dirs[d];
            }
            return a;
        }

        /// <summary>One move of a critter of the game, placed.</summary>
        public static FrmAnimation ReadPlaced(GameFileSystem fs, string critter, string code)
        {
            FrmAnimation Read(string c) { return ReadFile(ext => fs.ReadFile("art/critters/" + critter + c + ext)); }
            FrmAnimation file = Read(code);
            return file == null ? null : ToPlaced(code, file, c => Placed(c, Read));
        }

        /// <summary>Placed, with the moves before it read from the same critter.</summary>
        public static FrmAnimation Placed(string code, Func<string, FrmAnimation> file)
        {
            FrmAnimation a = file(code);
            return a == null ? null : ToPlaced(code, a, c => Placed(c, file));
        }
    }
}
