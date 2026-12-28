using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Makes stand-ins for the moves the user has no pictures for, out of the ones that are there.</summary>
    public static class CharacterFill
    {
        /// <summary>In words, what a stand-in is made of.</summary>
        public static string HowMade(string code)
        {
            switch (code)
            {
                case "ab": return "glides in its standing pose";
                case "an": case "ao": case "aq": return "a small move of its standing pose";
                case "ba": return "its standing pose tips over";
                case "ak": case "al": return "stands still for a moment";
                case "cj": case "ch": return "the fall, backwards";
                default: return "the last picture of the fall";
            }
        }

        /// <summary>The move made from others, or null when there is nothing to make it from. "find" gives placed moves.</summary>
        public static FrmAnimation Make(string code, Func<string, FrmAnimation> find)
        {
            FrmAnimation stand = find("aa");
            if (stand == null) return null;
            switch (code)
            {
                case "ab": return Glide(stand, 8, 40);
                case "an": return Nudge(stand, 0, -3, -6, -6, -3, 0);
                case "ao": return Nudge(stand, 0, -4, -3, -1, 0);
                case "aq": return Nudge(stand, 0, 4, 8, 4, 0);
                case "ak": case "al": return Nudge(stand, 0, 0, 0, 0);
                case "ba": return TipOver(stand);
                case "cj": return Turned(find("ba"));
                case "ch": return Turned(find("bb"));
                case "ro": return Last(find("bo") ?? find("ba"));
                case "rp": return Last(find("bp"));
            }
            return code[0] == 'r' ? Last(find("b" + code[1])) : null;
        }

        /// <summary>A stand-in the game does not ask for on its own, but does once the move it belongs to is there.</summary>
        public static bool FollowsFrom(string code, Func<string, bool> has)
        {
            return code == "ch" ? has("bb") : code[0] == 'r' && code != "ra" && code != "ro" && has("b" + code[1]);
        }

        private static FrmAnimation Each(FrmAnimation from, int fps, int action, Func<int, FrmFrame[]> make)
        {
            var a = new FrmAnimation { Fps = fps, Action = action };
            for (int d = 0; d < 6; d++) a.Dirs[d] = make(d);
            return a;
        }

        private static FrmAnimation Glide(FrmAnimation stand, int frames, int step)
        {
            return Each(stand, 10, 0, d =>
            {
                FrmFrame[] f = CritterPlace.Pick(stand.Dirs[d], new int[frames]);
                SpriteSheet.SetMoves(f, SheetTravel.Moves(d, step, frames));
                return f;
            });
        }

        /// <summary>The standing pose moved forward and back, in pixels to the side for a critter that faces right.</summary>
        private static FrmAnimation Nudge(FrmAnimation stand, params int[] forward)
        {
            return Each(stand, 10, Array.IndexOf(forward, forward.Max()), d =>
            {
                FrmFrame[] f = CritterPlace.Pick(stand.Dirs[d], new int[forward.Length]);
                var at = forward.Select(v => new Vector2Int(Mathf.RoundToInt(SheetTravel.Hex[d].x / 32f * v), Mathf.RoundToInt(SheetTravel.Hex[d].y / 32f * v))).ToArray();
                for (int i = 1; i < f.Length; i++) { f[i].OffsetX = at[i].x - at[i - 1].x; f[i].OffsetY = at[i].y - at[i - 1].y; }
                return f;
            });
        }

        private static FrmAnimation Last(FrmAnimation a)
        {
            return a == null ? null : Each(a, 10, 0, d => CritterPlace.Pick(a.Dirs[d], a.Count - 1));
        }

        private static FrmAnimation Turned(FrmAnimation a)
        {
            return a == null ? null : Each(a, a.Fps, 0, d => CritterPlace.Pick(a.Dirs[d], Enumerable.Range(0, a.Count).Reverse().ToArray()));
        }

        /// <summary>The standing pose turned step by step until it lies on its back, away from where it looks, with its middle on the hex.</summary>
        private static FrmAnimation TipOver(FrmAnimation stand)
        {
            float[] turn = { 15f, 40f, 70f, 90f, 90f };
            return Each(stand, 10, 0, d =>
            {
                FrmFrame f = stand.Dirs[d][0];
                int footX = f.Width / 2 - f.ArtOffsetX, footY = f.Height - 1 - f.ArtOffsetY, size = 2 * (f.Width + f.Height) + 8, mid = size / 2, side = SheetTravel.Hex[d].x > 0 ? 1 : -1;
                var frames = turn.Select(t =>
                {
                    float a = t * Mathf.Deg2Rad * side, cos = Mathf.Cos(a), sin = Mathf.Sin(a), slide = t / 90f * f.Height / 2f * side;
                    var cell = new byte[size * size];
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float dx = x - mid - slide, dy = y - mid;
                            int sx = Mathf.RoundToInt(footX + dx * cos - dy * sin), sy = Mathf.RoundToInt(footY + dx * sin + dy * cos);
                            if (sx >= 0 && sy >= 0 && sx < f.Width && sy < f.Height) cell[y * size + x] = f.Pixels[sy * f.Width + sx];
                        }
                    return cell;
                }).ToList();
                // Of a figure of a few pixels nothing may be left after turning it: then it just stays as it is.
                return SpriteSheet.Trim(frames, size, size, mid, mid) ?? CritterPlace.Pick(stand.Dirs[d], new int[turn.Length]);
            });
        }
    }
}
