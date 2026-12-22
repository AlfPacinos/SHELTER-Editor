using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Leaves out doors and windows that would look broken in another house: holes, half windows, a door with a window.</summary>
    internal sealed partial class StyleSamples
    {
        /// <summary>The joints of the game's own art are up to 2 pixels wide; a missing wall is 13 or more.</summary>
        private const int HolePixels = 6, ThinPixels = 30;

        private bool IsClean(BuildingKit kit, WallOpening o, int side)
        {
            List<int> pids = o.Cells.Values.SelectMany(c => c).Select(p => p.Pid).ToList();
            if (o.IsDoor && pids.Any(kit.IsWindow)) return false;
            foreach (string group in BuildingKits.WholeWindows)
            {
                List<int> parts = BuildingKit.Names(group).Select(n => kit.Protos.TryGetValue(n, out ProtoInfo p) ? pids.Count(x => x == p.Pid) : 0).ToList();
                if (parts.Any(c => c != parts[0])) return false;
            }
            return HoleWidth(kit, o, side) < HolePixels;
        }

        /// <summary>How many pixels wide the wall is open to the ground, with plain wall on both ends of the opening.</summary>
        internal int HoleWidth(BuildingKit kit, WallOpening o, int side)
        {
            bool row = side < BuildingKit.Left;
            int start = o.Parity >= 0 && (101 & 1) != o.Parity ? 102 : 101;
            var pixels = new Dictionary<int, int>();
            Func<int, int, int> tile = (along, away) => row ? BuildingGeometry.Tile(start + along, 101 + away) : BuildingGeometry.Tile(101 + away, start + along);
            Action<int, int, int, int> add = (pid, along, away, rotation) =>
            {
                FrmFrame f = !BuildingTemplate.IsHiddenWall(pid) && db.TryGet(pid, out ProtoInfo p) ? art.GetObjectFrame(p.Fid, rotation, 0) : null;
                if (f == null) return;
                MapScenePainter.HexCenter(tile(along, away), out float x, out _);
                int left = (int)Math.Floor(x + f.ArtOffsetX + f.OffsetX - f.Width * 0.5f);
                for (int i = 0; i < f.Width; i++)
                {
                    int count = 0;
                    for (int j = 0; j < f.Height; j++) if (f.Pixels[j * f.Width + i] != 0) count++;
                    pixels[left + i] = (pixels.TryGetValue(left + i, out int c) ? c : 0) + count;
                }
            };
            foreach (var c in o.Cells) foreach (TemplatePiece p in c.Value) add(p.Pid, c.Key.Item1, c.Key.Item2, p.Rotation);
            foreach (int along in new[] { -3, -2, -1, o.Length, o.Length + 1, o.Length + 2 })
                add(kit.Protos[kit.WallAt(side, start + along, 81)].Pid, along, kit.Adobe && side == BuildingKit.Front && ((start + along) & 1) == 0 ? 1 : 0, 0);
            MapScenePainter.HexCenter(tile(-2, 0), out float a, out _);
            MapScenePainter.HexCenter(tile(o.Length + 1, 0), out float b, out _);
            int hole = 0;
            for (int x = (int)Math.Min(a, b); x <= (int)Math.Max(a, b); x++) if (!pixels.TryGetValue(x, out int c) || c < ThinPixels) hole++;
            return hole;
        }
    }
}
