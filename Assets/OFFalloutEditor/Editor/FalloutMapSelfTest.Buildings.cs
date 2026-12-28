using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the building styles and the building tools.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static string BuildingShotDir { get { return Path.Combine(Path.GetTempPath(), "of_buildings"); } }

        private static void TestBuildings(string root)
        {
            TestTemplateAxis();
            if (!Directory.Exists(root)) { Lines.Add("SKIP House styles: no game folder at " + root); return; }
            using (var vfs = GameFileSystem.Open(root))
            {
                var db = ProtoDatabase.Load(vfs);
                var art = new GameArt(vfs);
                TestKitTable(db, art);
                var watch = Stopwatch.StartNew();
                var tents = new TentFinder();
                List<BuildingTemplate> styles = BuildingTemplates.Learn(vfs, db, art, tents: tents);
                TestHouseLevels(styles, db, art);
                long ms = watch.ElapsedMilliseconds;
                TestDrawOrder();
                TestOpeningsAlone(db, styles);
                TestTents(vfs, db, art, tents);
                Check(styles.Count == BuildingKits.All().Count, "Every building style is found in the game (" + styles.Count + " in " + ms + " ms): " + string.Join(", ", styles.Select(s => s.Label)));
                foreach (BuildingTemplate t in styles) TestStyle(db, art, styles, t);
                foreach (BuildingTemplate t in styles) TestWallLines(db, art, t);
                TestBuildingDefects(db, art, styles);
                TestBuildingRooms(db, art, styles);
                TestMerge(db, art, styles);
                TestBackFloors(db, art, styles);
                TestMergePairs(db, art, styles, tents.Styles());
                TestBlockersKeep(db, art, styles);
                TestTilesets(vfs, db, art, styles);
            }
        }

        private static void TestTemplateAxis()
        {
            // Ends are copied, the middle repeats the slice.
            bool ok = BuildingTemplate.MapAxis(0, 20, 12, 5, 2) == 0 && BuildingTemplate.MapAxis(19, 20, 12, 5, 2) == 11
                && BuildingTemplate.MapAxis(4, 20, 12, 5, 2) == 5 && BuildingTemplate.MapAxis(5, 20, 12, 5, 2) == 6 && BuildingTemplate.MapAxis(6, 20, 12, 5, 2) == 5;
            Check(ok, "Stretching a roof copies its corners and repeats the middle");
        }

        /// <summary>Every sprite named in the style table must exist in the game, and be used where it says.</summary>
        private static void TestKitTable(ProtoDatabase db, GameArt art)
        {
            Dictionary<string, ProtoInfo> byArt = BuildingKit.IndexArt(db, art);
            var missing = new List<string>();
            foreach (BuildingKit k in BuildingKits.All())
                missing.AddRange(k.Walls.SelectMany(w => w).Concat(k.Corners).Concat(k.Extra).Concat(k.Openings).Concat(k.Doors).Concat(k.Joints == null ? new string[0] : k.Joints.Names).Where(n => !byArt.ContainsKey(n)).Select(n => k.Key + ":" + n));
            Check(missing.Count == 0, "Every sprite in the building style table exists in the game" + (missing.Count == 0 ? "" : ", missing: " + string.Join(" ", missing.Distinct())));
        }

        /// <summary>Walls, doors and window pieces on the map that are not of the style. Must always be empty.</summary>
        private static string Foreign(FalloutMap map, ProtoDatabase db, BuildingTemplate t)
        {
            return string.Join(", ", map.Objects[0].Where(o => !t.Kit.Owns(o.Pid) && !BuildingTemplate.IsHiddenWall(o.Pid))
                .Select(o => db.TryGet(o.Pid, out ProtoInfo p) ? p.Name + " " + (o.Pid & 0xFFFF) : "?").Distinct());
        }

        /// <summary>True when somebody outside can walk to the middle of the building. Doors count as open when asked.</summary>
        private static bool CanEnter(FalloutMap map, ProtoDatabase db, BuildingEdit r, bool openDoors)
        {
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            foreach (MapObject o in map.Objects[0]) if (BuildingTemplate.IsDoor(db, o.Pid)) { if (openDoors) blocked.Remove(o.Tile); else blocked.Add(o.Tile); }
            return CaveCheck.Walk(BuildingGeometry.Tile(40, 40), blocked).Contains(BuildingGeometry.Tile(r.X0 + r.W / 2, r.Y0 + r.H / 2));
        }

        /// <summary>One style in a big and a small size, with a door and a window tried on every wall.</summary>
        private static void TestStyle(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles, BuildingTemplate t)
        {
            var map = FalloutMap.CreateNew("BIG.MAP", FalloutGame.Fallout2);
            BuildingEdit r = t.Stamp(map, 0, db, 81, 81, 111, 107);
            SaveBuildingShot(map, art, "kit_" + t.Family + "_1plain", r.X0 + r.W / 2, r.Y0 + r.H / 2, 1f, true);
            string foreign = Foreign(map, db, t);
            Check(r.Done && r.W == 31 && r.H == 27 && foreign.Length == 0 && !CanEnter(map, db, r, true),
                t.Label + " builds closed walls from its own sprites only: " + r.Message + (foreign.Length > 0 ? " FOREIGN " + foreign : "") + (CanEnter(map, db, r, true) ? " GAP in the walls" : ""));
            var spots = new (int x, int y, string name)[] { (r.X0 + r.W / 2, r.Y0, "back"), (r.X0 + r.W / 2, r.Y0 + r.H - 1, "front"), (r.X0, r.Y0 + r.H / 2, "left"), (r.X0 + r.W - 1, r.Y0 + r.H / 2, "right") };
            foreach (bool door in new[] { true, false })
            {
                var done = new List<string>();
                var problems = new List<string>();
                foreach (var spot in spots)
                {
                    // Windows go beside the doors, a quarter along the wall.
                    int tile = BuildingGeometry.Tile(door || spot.x != r.X0 + r.W / 2 ? spot.x : r.X0 + 7, door || spot.x == r.X0 + r.W / 2 ? spot.y : r.Y0 + 6);
                    int doorsBefore = map.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid) && !t.Kit.IsWindow(o.Pid)), walls = map.Objects[0].Count;
                    BuildingEdit add = BuildingTemplates.AddOpening(map, 0, db, styles, tile, door);
                    bool known = (door ? t.Doors : t.Windows).Any(o => o.Side == Array.IndexOf(spots, spot));
                    if (add.Done) done.Add(spot.name);
                    if (add.Done != known) problems.Add(spot.name + ": " + add.Message);
                    int doorsAfter = map.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid) && !t.Kit.IsWindow(o.Pid));
                    if (!door && doorsAfter != doorsBefore) problems.Add("a window changed the doors in the " + spot.name + " wall");
                }
                foreign = Foreign(map, db, t);
                if (foreign.Length > 0) problems.Add("foreign pieces " + foreign);
                List<WallOpening> list = door ? t.Doors : t.Windows;
                Check(problems.Count == 0 && (!door || done.Count > 0), "Add " + (door ? "door" : "window") + " on " + t.Label + " uses only its own pieces, on: " + (done.Count == 0 ? "no wall" : string.Join(", ", done))
                    + " (" + list.Count + " kinds)" + (problems.Count > 0 ? " PROBLEMS " + string.Join("; ", problems) : ""));
            }
            Check(!CanEnter(map, db, r, false) && CanEnter(map, db, r, true), t.Label + " has no gap beside its doors and windows, and its doors lead inside");
            SaveBuildingShot(map, art, "kit_" + t.Family + "_2doors", r.X0 + r.W / 2, r.Y0 + r.H / 2, 1f, false);
            var small = FalloutMap.CreateNew("SMALL.MAP", FalloutGame.Fallout2);
            BuildingEdit s = t.Stamp(small, 0, db, 96, 96, 96, 96);
            SaveBuildingShot(small, art, "kit_" + t.Family + "_3small", s.X0 + s.W / 2, s.Y0 + s.H / 2, 1.5f, true);
            FalloutMap again = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf);
            Check(again.Objects[0].Count == map.Objects[0].Count, t.Label + " survives saving and loading");
        }

        private static void TestWallLines(ProtoDatabase db, GameArt art, BuildingTemplate t)
        {
            var map = FalloutMap.CreateNew("LINES.MAP", FalloutGame.Fallout2);
            int x0 = 90, y0 = 90, x1 = 111, y1 = 109;
            BuildingEdit r1 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x0, y0), BuildingGeometry.Tile(x1, y0));
            BuildingEdit r2 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x1 - 1, y0), BuildingGeometry.Tile(x1 - 1, y1));
            BuildingEdit r3 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x0, y1 - 1), BuildingGeometry.Tile(x1, y1 - 1));
            bool open = r1.Done && r1.Squares == 0 && r2.Squares == 0 && r3.Squares == 0;
            SaveBuildingShot(map, art, "kit_" + t.Family + "_4lines", 100, 100, 1f, false);
            BuildingEdit r4 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x0, y0), BuildingGeometry.Tile(x0, y1));
            string foreign = Foreign(map, db, t);
            Check(open && r4.Squares > 5 && foreign.Length == 0, "Wall lines of " + t.Label + " stay open until the fourth closes a building: " + r4.Message + (foreign.Length > 0 ? " FOREIGN " + foreign : ""));
        }

        /// <summary>Renders an area without (and optionally with) roofs into PNG files for a visual check.</summary>
        private static void SaveBuildingShot(FalloutMap map, GameArt art, string name, int hx, int hy, float zoom = 1f, bool withRoofs = true, int elevation = 0)
        {
            Directory.CreateDirectory(BuildingShotDir);
            foreach (bool roofs in withRoofs ? new[] { false, true } : new[] { false })
            {
                FalloutMap copy = map.Clone();
                if (!roofs) for (int i = 0; i < MapConstants.SquareCount; i++) copy.Tiles[elevation][i] = (copy.Tiles[elevation][i] & 0xFFFFu) | ((uint)MapConstants.NoTile << 16);
                MapScenePainter.HexCenter(BuildingGeometry.Tile(hx, hy), out float cx, out float cy);
                const int W = 900, H = 640;
                var buf = new uint[W * H];
                MapScenePainter.Render(buf, W, H, copy, elevation, art, zoom, W / 2f - (cx - MapScenePainter.WorldCenterX) * zoom, H / 2f - (cy - 40f - MapScenePainter.WorldCenterY) * zoom, out int ts, out int os);
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { uint v = buf[y * W + x]; px[(H - 1 - y) * W + x] = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255); }
                tex.SetPixels32(px);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(BuildingShotDir, name + (roofs ? "_roof" : "") + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
