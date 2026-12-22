using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests that look for the faults a drawn house can have: holes, bare floor, roof in the wrong place, doors nobody can use.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Large, long, narrow and smallest, started on odd and on even hexes.</summary>
        private static readonly (int ax, int ay, int bx, int by)[] HouseSizes =
        {
            (81, 81, 111, 107), (82, 82, 110, 104), (78, 94, 122, 102), (77, 95, 117, 103), (95, 83, 103, 113), (94, 84, 101, 119), (91, 91, 91, 91), (90, 90, 97, 97), (87, 88, 99, 98),
        };
        private const uint PlainGround = 175;

        private static int BHex(int x, int y) { return BuildingGeometry.Tile(x, y); }

        private static FalloutMap Ground()
        {
            var map = FalloutMap.CreateNew("HOUSE.MAP", FalloutGame.Fallout2);
            for (int i = 0; i < MapConstants.SquareCount; i++) map.Tiles[0][i] = ((uint)MapConstants.NoTile << 16) | PlainGround;
            return map;
        }

        private static void TestBuildingDefects(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            string[] names = { "back", "front", "left", "right" };
            int houses = 0;
            foreach (BuildingTemplate t in styles)
            {
                var problems = new List<string>();
                foreach (var s in HouseSizes)
                {
                    FalloutMap map = Ground();
                    BuildingEdit r = t.Stamp(map, 0, db, s.ax, s.ay, s.bx, s.by);
                    houses++;
                    string at = r.W + "x" + r.H + ": ";
                    string plain = Picture(map);
                    problems.AddRange(HouseProblems(map, db, art, t, r).Select(p => at + p));
                    for (int side = 0; side < 4; side++)
                        foreach (bool door in new[] { true, false })
                        {
                            FalloutMap one = map.Clone();
                            bool row = side < BuildingKit.Left;
                            int x = row ? r.X0 + r.W / 2 : side == BuildingKit.Left ? r.X0 : r.X0 + r.W - 1, y = !row ? r.Y0 + r.H / 2 : side == BuildingKit.Back ? r.Y0 : r.Y0 + r.H - 1;
                            BuildingEdit add = BuildingTemplates.AddOpening(one, 0, db, styles, BHex(x, y), door);
                            string who = at + names[side] + (door ? " door: " : " window: ");
                            if (!add.Done)
                            {
                                bool has = (door ? t.Doors : t.Windows).Any(o => o.Side == side);
                                if (Picture(one) != plain) problems.Add(who + "refused, but changed the map");
                                if (!add.Message.StartsWith(has ? "No room" : "The game has no picture") || (has && door && s.Equals(HouseSizes[0]))) problems.Add(who + add.Message);
                                continue;
                            }
                            problems.AddRange(HouseProblems(one, db, art, t, r).Select(p => who + p));
                            if (!door) continue;
                            List<MapObject> doors = one.Objects[0].Where(o => BuildingTemplate.IsDoor(db, o.Pid)).ToList();
                            if (doors.Count == 0) problems.Add(who + "no door in the frame");
                            if (doors.Any(o => Math.Abs(BuildingGeometry.Hx(o.Tile) - x) > (row ? 5 : 1) || Math.Abs(BuildingGeometry.Hy(o.Tile) - y) > (row ? 1 : 5))) problems.Add(who + "far from the click");
                            if (!CanEnter(one, db, r, true)) problems.Add(who + "nobody can walk in");
                        }
                }
                Check(problems.Count == 0, t.Label + " has no fault in " + HouseSizes.Length + " sizes, plain and with each door and window" + (problems.Count > 0 ? ": " + problems.Count + " PROBLEMS " + string.Join("; ", problems.Take(8)) : ""));
            }
            // The search itself must see a fault.
            FalloutMap broken = Ground();
            BuildingEdit b = styles[0].Stamp(broken, 0, db, 81, 81, 111, 107);
            foreach (MapObject o in broken.Objects[0].Where(o => o.Tile == BHex(96, 81) || o.Tile == BHex(97, 81)).ToList()) broken.RemoveObject(o);
            broken.Tiles[0][BuildingGeometry.SquareOf(90, 90)] = 0x00010001;
            List<string> seen = HouseProblems(broken, db, art, styles[0], b);
            Check(seen.Count == 4, "A house with a broken wall, floor and roof is found out: " + string.Join("; ", seen));
            Check(houses == styles.Count * HouseSizes.Length, "Looked for building faults in " + houses + " houses");
        }

        /// <summary>Every fault of one house whose doors are shut.</summary>
        private static List<string> HouseProblems(FalloutMap map, ProtoDatabase db, GameArt art, BuildingTemplate t, BuildingEdit r)
        {
            var found = new List<string>();
            int x1 = r.X0 + r.W - 1, y1 = r.Y0 + r.H - 1, bare = 0, spill = 0, open = 0, far = 0, odd = 0;
            var roofTiles = new HashSet<uint>(t.Roof.Values.Select(v => v & 0x0FFF));
            for (int y = 60; y < 140; y += 2)
                for (int x = 60; x < 140; x += 2)
                {
                    uint tile = map.Tiles[0][BuildingGeometry.SquareOf(x, y)], floor = tile & 0x0FFF, roof = (tile >> 16) & 0x0FFF;
                    bool inside = x > r.X0 && x < x1 && y > r.Y0 && y < y1, outside = x < r.X0 || x > x1 || y < r.Y0 || y > y1;
                    if (inside && (floor <= MapConstants.NoTile || floor == PlainGround)) bare++;
                    // The floor runs on under the back wall, but not past its left end.
                    bool under = y == r.Y0 - 1 && x > r.X0 + 2 && x < x1;
                    if (under && (floor <= MapConstants.NoTile || floor == PlainGround)) bare++;
                    if (outside && !under && floor != PlainGround) spill++;
                    bool roofed = roof > MapConstants.NoTile;
                    if (inside && !roofed && t.Roof.Count > 0) open++;
                    if (roofed && (x < r.X0 - 2 || x > x1 + 2 || y < r.Y0 - 2 || y > y1 + 2)) far++;
                    if (roofed && (!roofTiles.Contains(roof) || (tile & 0x10000000u) != 0)) odd++;
                }
            if (bare > 0) found.Add(bare + " squares without floor");
            if (spill > 0) found.Add(spill + " floor squares outside");
            if (open > 0) found.Add(open + " squares without roof");
            if (far > 0) found.Add(far + " roof squares too far out");
            if (odd > 0) found.Add(odd + " wrong roof tiles");
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            foreach (MapObject o in map.Objects[0]) if (BuildingTemplate.IsDoor(db, o.Pid)) blocked.Add(o.Tile);
            if (CaveCheck.Walk(BHex(40, 40), blocked).Contains(BHex(r.X0 + r.W / 2, r.Y0 + r.H / 2))) found.Add("a gap people walk through");
            for (int side = 0; side < 4; side++)
            {
                int hole = WallHole(map, db, art, side, r);
                if (hole > MaxSeam) found.Add("a hole of " + hole + " pixels in wall " + side);
            }
            return found;
        }

        /// <summary>The joints of the game's own art are up to 2 pixels wide.</summary>
        private const int MaxSeam = 2;

        /// <summary>The widest strip of a wall, corners included, where no wall picture stands.</summary>
        private static int WallHole(FalloutMap map, ProtoDatabase db, GameArt art, int side, BuildingEdit r)
        {
            bool row = side < BuildingKit.Left;
            int line = side == BuildingKit.Back ? r.Y0 : side == BuildingKit.Front ? r.Y0 + r.H - 1 : side == BuildingKit.Left ? r.X0 : r.X0 + r.W - 1;
            int from = row ? r.X0 : r.Y0, to = from + (row ? r.W : r.H) - 1;
            var drawn = new Dictionary<int, int>();
            foreach (MapObject o in map.Objects[0])
            {
                int x = BuildingGeometry.Hx(o.Tile), y = BuildingGeometry.Hy(o.Tile);
                // The rounded front corner of adobe stands one row further out.
                if (Math.Abs((row ? y : x) - line) > 1 || (row ? x : y) < from || (row ? x : y) > to + 1 || BuildingTemplate.IsHiddenWall(o.Pid)) continue;
                FrmFrame f = db.TryGet(o.Pid, out ProtoInfo p) ? art.GetObjectFrame(p.Fid, o.Rotation, 0) : null;
                if (f == null) continue;
                MapScenePainter.HexCenter(o.Tile, out float cx, out _);
                int left = (int)Math.Floor(cx + f.ArtOffsetX + f.OffsetX - f.Width * 0.5f);
                for (int i = 0; i < f.Width; i++)
                {
                    int n = 0;
                    for (int j = 0; j < f.Height; j++) if (f.Pixels[j * f.Width + i] != 0) n++;
                    drawn[left + i] = (drawn.TryGetValue(left + i, out int c) ? c : 0) + n;
                }
            }
            MapScenePainter.HexCenter(row ? BHex(from, line) : BHex(line, from), out float a, out _);
            MapScenePainter.HexCenter(row ? BHex(to, line) : BHex(line, to), out float b, out _);
            int widest = 0, run = 0;
            for (int x = (int)Math.Min(a, b); x <= (int)Math.Max(a, b); x++)
            {
                run = drawn.TryGetValue(x, out int n) && n >= 30 ? 0 : run + 1;
                widest = Math.Max(widest, run);
            }
            return widest;
        }
    }
}
