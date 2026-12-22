using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Small dark spots of rock top that show between the floor and the foot of a cliff, most of them at the corners.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>A square may show this many pixels of floor in front of the rock when it closes a dark spot. The originals have such slivers too.</summary>
        private const int MayStick = 14;

        private static CavePicture Picture(Kit kit, HashSet<int> squares, List<CaveLine.Step> rows)
        {
            if (kit.Art == null || rows.Count == 0) return null;
            var picture = new CavePicture();
            foreach (int s in squares) picture.AddFloor(s);
            foreach (CaveLine.Step r in rows) picture.AddObject(kit.Line.Pieces[r.Kind], r.Tile, kit.Art);
            return picture;
        }

        private static int FillSlits(Kit kit, HashSet<int> squares, List<CaveLine.Step> rows)
        {
            CavePicture picture = Picture(kit, squares, rows);
            if (picture == null) return 0;
            // A dark patch with cliffs all round it is the top of a pillar of rock, and stays.
            int filled = 0;
            List<int> near = CaveBrush.Around(squares, 1).Where(s => !squares.Contains(s)).ToList();
            var dark = new HashSet<int>(picture.SmallPatches(false, near, 1, 6000).Where(picture.BesideFloor).SelectMany(p => p.Pixels));
            if (dark.Count == 0) return 0;
            foreach (int s in near)
            {
                int closes = 0, sticks = 0;
                CavePicture.Diamond(s, p => { if (dark.Contains(p)) closes++; else if (!picture.Hidden[p] && !picture.Floor[p]) sticks++; });
                if (closes < 20 || sticks > MayStick) continue;
                squares.Add(s);
                filled++;
            }
            return filled;
        }

        /// <summary>Scraps of floor that show on the far side of a cliff go, but never floor to stand on.</summary>
        private static void DropScraps(Kit kit, HashSet<int> squares, HashSet<int> floor, List<CaveLine.Step> rows)
        {
            CavePicture picture = Picture(kit, squares, rows);
            if (picture == null) return;
            List<int> edge = squares.Where(s => CaveBrush.HexesOfSquare(s).Count(floor.Contains) <= 1).ToList();
            var scraps = new HashSet<int>(picture.SmallPatches(true, edge, 1, 3000).SelectMany(p => p.Pixels));
            foreach (int s in edge)
            {
                int shown = 0, scrap = 0;
                CavePicture.Diamond(s, p => { if (!picture.Hidden[p]) { shown++; if (scraps.Contains(p)) scrap++; } });
                if (shown > 0 && shown == scrap) squares.Remove(s);
            }
        }

        /// <summary>Exit grids whose mark would show on the rock outside the cliffs go, as long as five are left.</summary>
        private static void DropMarksOnRock(FalloutMap map, int elevation, Kit kit, HashSet<int> squares, List<CaveLine.Step> rows)
        {
            CavePicture picture = Picture(kit, squares, rows);
            if (picture == null) return;
            var bad = new List<(MapObject grid, int outside)>();
            List<MapObject> grids = map.Objects[elevation].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid)).ToList();
            foreach (MapObject g in grids)
            {
                int outside = 0, all = 0;
                CavePicture.Solid(g, g.Tile, kit.Art, p => { all++; if (!picture.Hidden[p] && !picture.Floor[p]) outside++; });
                if (outside * 12 > all) bad.Add((g, outside));
            }
            // Every entrance keeps its own five.
            foreach (var b in bad.OrderByDescending(b => b.outside))
            {
                List<MapObject> near = grids.Where(g => System.Math.Abs(g.Tile % HW - b.grid.Tile % HW) < 30 && System.Math.Abs(g.Tile / HW - b.grid.Tile / HW) < 30).ToList();
                if (near.Count <= 5) continue;
                map.RemoveObject(b.grid);
                grids.Remove(b.grid);
            }
        }
    }
}
