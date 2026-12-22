using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What the game's maps show of one building style: its doors and windows, whole houses, and the floor in them.</summary>
    internal sealed partial class StyleSamples
    {
        private sealed class House { public string Map; public int X0, Y0, W, H, Elevation; public Dictionary<int, uint> Roof; public string Kind; public double Score; }

        private readonly Dictionary<(uint, uint, uint, uint), int> floors = new Dictionary<(uint, uint, uint, uint), int>(), houseFloors = new Dictionary<(uint, uint, uint, uint), int>();
        private readonly List<House> found = new List<House>();

        public void Read(BuildingKit kit, FalloutMap map, int e, string mapName, BuildingTemplates.WallMap walls)
        {
            foreach (var cell in walls.At)
            {
                var (x, y) = cell.Key;
                foreach (MapObject o in cell.Value)
                {
                    if (!kit.Owns(o.Pid)) continue;
                    if (kit.IsOpening(o.Pid) || kit.IsDoorOrWindow(o.Pid)) continue;
                    for (int side = 0; side < 4; side++)
                        if (kit.IsWall(side, o.Pid) && !(side == BuildingKit.Front && kit.SameRows) && !(side == BuildingKit.Right && kit.SameColumns)) ReadOpening(kit, side, x, y, mapName, walls);
                    // The front wall tells the styles apart; several share their back wall.
                    if (kit.IsWall(BuildingKit.Front, o.Pid)) for (int d = 4; d <= 8; d += 4) CountFloor(map, e, x, kit.SameRows ? y + d : y - d, floors);
                    if (o.Pid == kit.Protos[kit.Corners[0]].Pid) ReadHouse(kit, map, e, mapName, walls, x, kit.Adobe ? y - 1 : y);
                    break;
                }
            }
        }

        /// <summary>Counts a block of 2 x 2 floor tiles whole, so tiles of different floors are never mixed.</summary>
        private static void CountFloor(FalloutMap map, int e, int x, int y, Dictionary<(uint, uint, uint, uint), int> into)
        {
            x &= ~3; y &= ~3;
            if (!BuildingGeometry.Inside(x, y) || !BuildingGeometry.Inside(x + 3, y + 3)) return;
            Func<int, int, uint> at = (dx, dy) => map.Tiles[e][BuildingGeometry.SquareOf(x + dx, y + dy)] & 0x0FFFu;
            var block = (at(0, 0), at(2, 0), at(0, 2), at(2, 2));
            if (block.Item1 <= MapConstants.NoTile || block.Item2 <= MapConstants.NoTile || block.Item3 <= MapConstants.NoTile || block.Item4 <= MapConstants.NoTile) return;
            into[block] = into.TryGetValue(block, out int c) ? c + 1 : 1;
        }

        /// <summary>A whole house: from the back left corner along all four walls to the other corners.</summary>
        private void ReadHouse(BuildingKit kit, FalloutMap map, int e, string mapName, BuildingTemplates.WallMap walls, int x0, int y0)
        {
            int[] corner = kit.Corners.Select(c => kit.Protos[c].Pid).ToArray();
            int x1 = x0 + 4, y1 = y0 + 4;
            while (x1 < x0 + BuildingTemplates.MaxSize && !walls.Any(x1, y0, p => p == corner[1])) x1 += 2;
            while (y1 < y0 + BuildingTemplates.MaxSize && !walls.Any(x0, y1, p => p == corner[2])) y1 += 2;
            bool closed = kit.Adobe ? walls.Any(x1 - 1, y1 + 1, p => p == corner[3]) : walls.Any(x1, y1, p => p == corner[3]);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (!closed || w < BuildingTemplate.MinSize || h < BuildingTemplate.MinSize || w >= BuildingTemplates.MaxSize || h >= BuildingTemplates.MaxSize) return;
            var roof = new Dictionary<int, uint>();
            int squares = 0, covered = 0;
            var over = new List<int>();
            for (int y = y0 - BuildingTemplate.RoofMargin; y < y0 + h + BuildingTemplate.RoofMargin; y++)
                for (int x = x0 - BuildingTemplate.RoofMargin; x < x0 + w + BuildingTemplate.RoofMargin; x++)
                {
                    if ((x & 1) != 0 || (y & 1) != 0 || !BuildingGeometry.Inside(x, y)) continue;
                    bool inside = x > x0 && y > y0 && x < x1 && y < y1;
                    int sq = BuildingGeometry.SquareOf(x, y);
                    uint tile = (map.Tiles[e][sq] >> 16) & 0xFFFFu;
                    if (inside) squares++;
                    if (inside && (x & 3) == 0 && (y & 3) == 0 && x + 3 < x1 && y + 3 < y1) CountFloor(map, e, x, y, houseFloors);
                    // Bit 0x1000 hides a tile: the game shows no roof there.
                    if ((tile & 0x0FFF) <= MapConstants.NoTile || (tile & 0x1000) != 0) continue;
                    roof[sq] = tile;
                    if (inside) { covered++; over.Add(sq); }
                }
            string kind = RoofKind(over.Select(s => roof[s]));
            KeepOwnRoof(roof, over);
            double share = squares == 0 ? 0 : covered / (double)squares;
            // A full roof matters most, then a middle size: small houses have no repeating middle.
            double score = (share > 0.95 ? 100 : 0) + Math.Min(w, 21) + Math.Min(h, 21) - Math.Max(0, w - 31) - Math.Max(0, h - 31) - (roof.Count > squares * 2 ? 20 : 0);
            found.Add(new House { Map = mapName, X0 = x0, Y0 = y0, W = w, H = h, Elevation = e, Roof = share > 0.95 ? roof : new Dictionary<int, uint>(), Kind = kind, Score = score });
        }

        public void Finish(BuildingTemplate s, int maxKinds)
        {
            BuildingKit kit = s.Kit;
            House best = Best();
            if (best != null)
            {
                s.SourceMap = best.Map; s.X0 = best.X0; s.Y0 = best.Y0; s.W = best.W; s.H = best.H; s.Elevation = best.Elevation; s.Uses = found.Count;
                foreach (var r in best.Roof) s.Roof[r.Key] = r.Value;
            }
            BuildingRoofs.Apply(s, db);
            var from = houseFloors.Count > 0 ? houseFloors : floors;
            if (from.Count > 0)
            {
                var block = from.OrderByDescending(f => f.Value).First().Key;
                s.Floor[0] = block.Item1; s.Floor[1] = block.Item2; s.Floor[2] = block.Item3; s.Floor[3] = block.Item4;
            }
            foreach (WallOpening o in openings.Values.OrderByDescending(o => o.Count).ThenBy(o => o.Length))
            {
                foreach (int side in Sides(kit, o.Side))
                {
                    List<WallOpening> list = o.IsDoor ? s.Doors : s.Windows;
                    if (list.Count(x => x.Side == side) >= maxKinds || !IsClean(kit, o, side)) continue;
                    var copy = new WallOpening { Side = side, Parity = o.Parity, Length = o.Length, IsDoor = o.IsDoor, Count = o.Count, Source = o.Source };
                    foreach (var c in o.Cells) copy.Cells[c.Key] = o.IsDoor ? c.Value : BuildingGlass.With(kit, c.Value);
                    copy.Ends.UnionWith(o.Ends);
                    list.Add(copy);
                }
            }
        }

        private static IEnumerable<int> Sides(BuildingKit kit, int side)
        {
            yield return side;
            if (side == BuildingKit.Back && kit.SameRows) yield return BuildingKit.Front;
            if (side == BuildingKit.Left && kit.SameColumns) yield return BuildingKit.Right;
        }
    }
}
