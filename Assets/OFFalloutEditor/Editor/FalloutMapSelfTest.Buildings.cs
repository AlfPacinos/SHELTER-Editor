using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for house templates and the building tools.</summary>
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
                var watch = Stopwatch.StartNew();
                BuildingTemplates.Rejects.Clear();
                var tents = new TentFinder();
                List<BuildingTemplate> styles = BuildingTemplates.Learn(vfs, db, art, tents: tents);
                TestTents(vfs, db, art, tents);
                Lines.Add("INFO skipped houses: " + string.Join(", ", BuildingTemplates.Rejects.Select(k => k.Key + " " + k.Value)));
                if (styles.Count == 0) return;
                Check(styles.Count >= 5, "House styles are found in the original maps (" + styles.Count + " in " + watch.ElapsedMilliseconds + " ms): "
                    + string.Join(", ", styles.Take(14).Select(s => s.Label + " " + s.W + "x" + s.H + " d" + s.Doors.Count + " w" + s.Windows.Count)));
                foreach (BuildingTemplate t in styles.Take(10)) TestTemplate(vfs, db, art, t);
                foreach (BuildingTemplate t in styles)
                {
                    var wm = FalloutMap.CreateNew("WALL.MAP", FalloutGame.Fallout2);
                    BuildingTemplates.DrawWall(wm, 0, db, t, BuildingGeometry.Tile(90, 96), BuildingGeometry.Tile(112, 97));
                    BuildingTemplates.DrawWall(wm, 0, db, t, BuildingGeometry.Tile(86, 100), BuildingGeometry.Tile(87, 116));
                    SaveBuildingShot(wm, art, "wall_" + t.Family, 100, 104, 1f, false);
                }
                TestWallLines(db, art, styles.FirstOrDefault(s => s.Family == "nec") ?? styles[0]);
            }
        }

        private static void TestTemplateAxis()
        {
            // Ends are copied, the middle repeats the slice.
            bool ok = BuildingTemplate.MapAxis(0, 20, 12, 5, 2) == 0 && BuildingTemplate.MapAxis(19, 20, 12, 5, 2) == 11
                && BuildingTemplate.MapAxis(4, 20, 12, 5, 2) == 5 && BuildingTemplate.MapAxis(5, 20, 12, 5, 2) == 6 && BuildingTemplate.MapAxis(6, 20, 12, 5, 2) == 5;
            Check(ok, "Stretching a house copies its corners and repeats the middle of each wall");
        }

        /// <summary>Same size, smaller and bigger copies of a house, with a door and a window, all rendered for a look.</summary>
        private static void TestTemplate(GameFileSystem vfs, ProtoDatabase db, GameArt art, BuildingTemplate t)
        {
            string name = t.Family + "_" + Path.GetFileNameWithoutExtension(t.SourceMap).ToLowerInvariant();
            FalloutMap original = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(t.SourceMap), db.SubtypeOf);
            SaveBuildingShot(original, art, "tpl_" + name + "_0orig", t.X0 + t.W / 2, t.Y0 + t.H / 2, 1f, true, t.Elevation);

            // The same size at the same place must give back the original walls.
            var same = FalloutMap.CreateNew("SAME.MAP", FalloutGame.Fallout2);
            t.Stamp(same, 0, db, t.X0, t.Y0, t.X0 + t.W - 1, t.Y0 + t.H - 1);
            int origAny = original.Objects[t.Elevation].Count(o => o.ObjectType == ObjectType.Wall && Within(o.Tile, t.X0, t.Y0, t.W, t.H));
            int sameWalls = same.Objects[0].Count(o => o.ObjectType == ObjectType.Wall);
            Check(sameWalls == origAny, "House " + t.Label + " drawn at its own size gives back its " + origAny + " wall pieces (" + sameWalls + ")");

            int bx = 100 - t.W, by = 96 - t.H / 2;
            var big = FalloutMap.CreateNew("BIG.MAP", FalloutGame.Fallout2);
            BuildingEdit r = t.Stamp(big, 0, db, bx, by, bx + t.W + 9, by + t.H + 5);
            int roofs = Enumerable.Range(0, MapConstants.SquareCount).Count(i => ((big.Tiles[0][i] >> 16) & 0xFFF) > 1);
            Check(r.Done && r.Objects > 0 && r.W >= t.W && r.H >= t.H, "House " + t.Label + " stretches to " + r.W + " x " + r.H + " hexes: " + r.Objects + " pieces, roof on " + roofs + " squares");
            // A door in the middle of every wall, and a window beside the front door.
            var spots = new (int x, int y, string name)[] { (r.X0 + r.W / 2, r.Y0, "back"), (r.X0 + r.W / 2, r.Y0 + r.H - 1, "front"), (r.X0, r.Y0 + r.H / 2, "left"), (r.X0 + r.W - 1, r.Y0 + r.H / 2, "right") };
            var doorWalls = new List<string>();
            foreach (var spot in spots)
            {
                int before = big.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid));
                BuildingEdit d = BuildingTemplates.AddOpening(big, 0, db, new List<BuildingTemplate> { t }, BuildingGeometry.Tile(spot.x, spot.y), true);
                if (d.Done && big.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid)) > before) doorWalls.Add(spot.name);
                else Lines.Add("INFO no " + spot.name + " door in " + t.Label + ": " + d.Message);
            }
            Check(doorWalls.Contains("front"), "Add door puts a door with its frame in the front wall of " + t.Label + " (doors on: " + string.Join(", ", doorWalls) + "; " + t.Doors.Count + " doors, " + t.Windows.Count + " windows learned)");
            BuildingEdit w = BuildingTemplates.AddOpening(big, 0, db, new List<BuildingTemplate> { t }, BuildingGeometry.Tile(r.X0 + r.W / 4, r.Y0 + r.H - 1), false);
            Lines.Add("INFO front window in " + t.Label + ": " + w.Message);
            // Add window on each wall of a fresh house must never bring a door or doorway with it.
            Check(!t.Windows.Any(s => BuildingTemplates.HasDoorway(s, db)), "No learned window of " + t.Label + " holds a door or doorway (" + t.Windows.Count + " windows)");
            var plain = FalloutMap.CreateNew("WIN.MAP", FalloutGame.Fallout2);
            BuildingEdit pr = t.Stamp(plain, 0, db, bx, by, bx + t.W + 9, by + t.H + 5);
            Func<int> doorish = () => plain.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid) || (db.TryGet(o.Pid, out ProtoInfo pi) && (pi.Name ?? "").ToLowerInvariant().Contains("door")));
            int doorsBefore = doorish(), windowsAdded = 0;
            foreach (var spot in new[] { (pr.X0 + pr.W / 4, pr.Y0), (pr.X0 + pr.W / 4, pr.Y0 + pr.H - 1), (pr.X0, pr.Y0 + pr.H / 4), (pr.X0 + pr.W - 1, pr.Y0 + pr.H / 4) })
                if (BuildingTemplates.AddOpening(plain, 0, db, new List<BuildingTemplate> { t }, BuildingGeometry.Tile(spot.Item1, spot.Item2), false).Done) windowsAdded++;
            Check(doorish() == doorsBefore, "Add window adds no door to " + t.Label + " (" + windowsAdded + " windows added, door pieces " + doorsBefore + " -> " + doorish() + ")");
            SaveBuildingShot(plain, art, "tpl_" + name + "_3windows", pr.X0 + pr.W / 2, pr.Y0 + pr.H / 2, 1f, true);
            SaveBuildingShot(big, art, "tpl_" + name + "_1big", r.X0 + r.W / 2, r.Y0 + r.H / 2, 1f, true);
            var small = FalloutMap.CreateNew("SMALL.MAP", FalloutGame.Fallout2);
            BuildingEdit s2 = t.Stamp(small, 0, db, 96, 96, 96, 96);
            SaveBuildingShot(small, art, "tpl_" + name + "_2small", s2.X0 + s2.W / 2, s2.Y0 + s2.H / 2, 1.5f, true);
        }

        private static bool Within(int tile, int x0, int y0, int w, int h)
        {
            if (tile < 0) return false;
            int x = BuildingGeometry.Hx(tile) - x0, y = BuildingGeometry.Hy(tile) - y0;
            return x >= 0 && y >= 0 && x < w && y < h && BuildingTemplate.InBand(x, y, w, h);
        }

        private static void TestWallLines(ProtoDatabase db, GameArt art, BuildingTemplate t)
        {
            var map = FalloutMap.CreateNew("LINES.MAP", FalloutGame.Fallout2);
            int x0 = 90, y0 = 90, x1 = 90 + t.W + 3, y1 = 90 + t.H + 3;
            BuildingEdit r1 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x0, y0), BuildingGeometry.Tile(x1, y0));
            BuildingEdit r2 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x1 - 1, y0), BuildingGeometry.Tile(x1 - 1, y1));
            BuildingEdit r3 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x0, y1 - 1), BuildingGeometry.Tile(x1, y1 - 1));
            Check(r1.Done && r1.Squares == 0 && r2.Squares == 0 && r3.Squares == 0, "Wall lines stay open walls until they close a box");
            BuildingEdit r4 = BuildingTemplates.DrawWall(map, 0, db, t, BuildingGeometry.Tile(x0, y0), BuildingGeometry.Tile(x0, y1));
            Check(r4.Squares > 5, "The fourth wall line closes a box and it becomes a whole " + t.Label + " house: " + r4.Message);
            SaveBuildingShot(map, art, "tpl_lines_" + t.Family, (x0 + x1) / 2, (y0 + y1) / 2, 1f, true);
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
