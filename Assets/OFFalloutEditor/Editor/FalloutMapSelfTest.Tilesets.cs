using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for tilesets of the user: building, floor, road and cave files, and new pictures in the game.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static Tileset SaveAndLoad(Tileset t) { return Tileset.FromJson(t.ToJson()); }

        /// <summary>What a map looks like, for comparing two of them.</summary>
        private static string Picture(FalloutMap map, ArtNames names)
        {
            return string.Join(",", map.Objects[0].Select(o => o.Tile + ":" + names.OfPid(o.Pid) + ":" + o.Rotation + ":" + o.Flags).OrderBy(s => s, StringComparer.Ordinal)) + "|" + string.Join(",", map.Tiles[0].Select(q => names.OfTile((int)(q & 0x0FFF)) + "/" + names.OfTile((int)(q >> 16) & 0x0FFF)));
        }

        private static void TestTilesets(GameFileSystem vfs, ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            var names = new ArtNames(db, art);
            foreach (BuildingTemplate style in styles)
            {
                var problems = new List<string>();
                BuildingTemplate own = SaveAndLoad(Tileset.FromStyle(style, names, "Copy")).ToStyle(names, problems);
                if (own != null)
                {
                    var maps = new[] { FalloutMap.CreateNew("A.MAP", FalloutGame.Fallout2), FalloutMap.CreateNew("A.MAP", FalloutGame.Fallout2) };
                    for (int i = 0; i < 2; i++)
                    {
                        var list = new List<BuildingTemplate> { i == 0 ? style : own };
                        list[0].Stamp(maps[i], 0, db, 81, 81, 111, 107);
                        foreach (int tile in new[] { BuildingGeometry.Tile(95, 81), BuildingGeometry.Tile(95, 107), BuildingGeometry.Tile(81, 93), BuildingGeometry.Tile(111, 93) })
                            foreach (bool door in new[] { true, false })
                            {
                                bool did = BuildingTemplates.AddOpening(maps[i], 0, db, list, door ? tile : tile + (tile / 200 == 81 || tile / 200 == 107 ? 8 : 1600), door).Done;
                                if (i == 0) problems.Add(did ? "1" : "0"); else { if (problems[0] != (did ? "1" : "0")) problems.Add("one of them refuses a " + (door ? "door" : "window")); problems.RemoveAt(0); }
                            }
                    }
                    if (Picture(maps[0], names) != Picture(maps[1], names)) problems.Add("the house differs: " + Differences(maps[0], maps[1], names));
                    if (style.Family == "brick" || style.Family == "adobe") SaveBuildingShot(maps[1], art, "tileset_" + style.Family, 96, 94, 1f, true);
                }
                Check(problems.Count == 0, "Tileset copied from " + style.Label + " draws the same house, doors and windows" + (problems.Count > 0 ? " PROBLEMS " + string.Join("; ", problems) : ""));
            }
            TestTilesetErrors(names, styles[0]);
            TestGroundTilesets(vfs, db, art, names);
            TestTilesetLibrary(names, styles[0]);
            TestPictureImport(vfs, db, art, names);
            TestGameFiles(vfs, db, art);
            TestProtos(vfs, db, art);
            TestCharacters(vfs, db, art);
        }

        private static string Differences(FalloutMap a, FalloutMap b, ArtNames names)
        {
            List<string> Of(FalloutMap m) { return m.Objects[0].Select(o => BuildingGeometry.Hx(o.Tile) + "," + BuildingGeometry.Hy(o.Tile) + " " + names.OfPid(o.Pid) + " r" + o.Rotation + " f" + o.Flags.ToString("x")).ToList(); }
            List<string> x = Of(a), y = Of(b);
            int tiles = Enumerable.Range(0, MapConstants.SquareCount).Count(s => a.Tiles[0][s] != b.Tiles[0][s]);
            return tiles + " squares; only in the first: " + string.Join(" / ", x.Except(y).Take(5)) + "; only in the copy: " + string.Join(" / ", y.Except(x).Take(5));
        }

        private static void TestTilesetErrors(ArtNames names, BuildingTemplate style)
        {
            bool Refused(Action<Tileset> spoil, string word)
            {
                Tileset t = Tileset.FromStyle(style, names, "Bad");
                spoil(t);
                var problems = new List<string>();
                return SaveAndLoad(t).ToStyle(names, problems) == null && problems.Any(p => p.Contains(word));
            }
            Check(Refused(t => t.Corners[2] = "", "corner") && Refused(t => t.Back[0] = "nosuch", "nosuch") && Refused(t => t.Front = new[] { t.Front[0] }, "pairs") && Refused(t => t.Left = new string[0], "left") && Refused(t => t.Roof.Set(3, 3, "nosuch"), "nosuch"),
                "A building tileset with a missing corner, wall, pair or sprite is refused, and says which");
            int refused = 0;
            foreach (string text in new[] { "", "{", "{}", "[1]", "{\"Name\":\"x\"}", new Tileset { Version = 99 }.ToJson() })
                try { Tileset.FromJson(text); } catch (InvalidDataException) { refused++; }
            Check(refused == 6, "Files that are not tilesets are refused with a message (" + refused + " of 6)");
        }

        private static void TestGroundTilesets(GameFileSystem vfs, ProtoDatabase db, GameArt art, ArtNames names)
        {
            var problems = new List<string>();
            var t = new Tileset { Kind = TilesetKind.Floor, Name = "Floor", Pattern = new TileGrid(3, 2) };
            string[] some = names.Tiles.Keys.Where(n => n.StartsWith("edg500")).Take(6).ToArray();
            for (int i = 0; i < 6; i++) t.Pattern.Names[i] = some[i];
            FloorPattern p = SaveAndLoad(t).ToPattern(names, problems);
            Check(p != null && p.At(0) == names.Tile(some[0]) && p.At(1) == names.Tile(some[1]) && p.At(3) == p.At(0) && p.At(100) == names.Tile(some[3]) && p.At(200) == p.At(0), "A floor pattern repeats its block over the map");
            Check(new Tileset { Kind = TilesetKind.Floor }.ToPattern(names, problems) == null && problems.Count == 1, "An empty floor pattern is refused");

            TileBlend blend = TileBlend.Learn(vfs, db);
            string kind = blend.Streets.Kinds()[0];
            problems.Clear();
            StreetStyles.Profile[] road = SaveAndLoad(Tileset.FromStreet(blend.Streets, kind, names, "My road")).ToRoad(names, problems);
            Check(road != null, "A road tileset copied from " + blend.Streets.Label(kind) + " is complete" + (problems.Count > 0 ? ": " + string.Join(" ", problems) : ""));
            if (road == null) return;
            string own = blend.Streets.AddOwn(road);
            var map = FalloutMap.CreateNew("ROAD.MAP", FalloutGame.Fallout2);
            var random = new Random(5);
            for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, blend.InnerTile("edg", random, 2), 0, true);
            int a = blend.Streets.Draw(map, 0, own, 50 * 100 + 35, 50 * 100 + 65, random), b = blend.Streets.Draw(map, 0, own, 38 * 100 + 50, 62 * 100 + 50, random);
            // On the crossing the road goes on: no curb is left across either of them.
            int curbs = 0;
            for (int y = 0; y < road[0].Width; y++) for (int x = 0; x < road[1].Width; x++)
                if (!road[0].RoadTiles.Contains((int)(map.Tiles[0][(50 - road[0].Width / 2 + y) * 100 + 50 - road[1].Width / 2 + x] & 0x0FFF))) curbs++;
            Check(blend.Streets.Kinds()[0] == own && a > 0 && b > 0 && curbs == 0, "Your own road is listed first and two of them cross without a curb between (" + a + " and " + b + " squares, " + curbs + " curbs left)");
            SaveBuildingShot(map, art, "tileset_road", 100, 100, 0.55f, false);
            Check(Tileset.NewRoad("x", 3).ToRoad(names, new List<string>()) == null, "A road with empty slots is refused");
        }

        private static void TestTilesetLibrary(ArtNames names, BuildingTemplate style)
        {
            string folder = Path.Combine(Path.GetTempPath(), "of_tilesets");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            var lib = new TilesetLibrary(folder);
            Tileset one = Tileset.FromStyle(style, names, "One");
            lib.Save(one);
            string first = one.Path;
            one.Name = "Two / new";
            lib.Save(one);
            string x = one.ToJson(), y = new TilesetLibrary(folder).Items.Single().ToJson();
            int d = Enumerable.Range(0, Math.Min(x.Length, y.Length)).FirstOrDefault(i => x[i] != y[i]);
            Check(!File.Exists(first) && File.Exists(one.Path) && x == y, "A renamed tileset keeps one file, and reads back the same" + (x == y ? "" : ": " + (x.Substring(Math.Max(0, d - 200), 300) + " //// " + y.Substring(Math.Max(0, d - 200), 300)).Replace("\n", " ").Replace("  ", "")));
            Tileset shared = lib.Import(one.Path);
            File.WriteAllText(Path.Combine(folder, "broken" + Tileset.Extension), "{ nothing");
            var again = new TilesetLibrary(folder);
            Check(shared.Name != one.Name && again.Items.Count == 2 && again.Problems.Count == 1, "A loaded tileset with a name in use gets a new one; a broken file is named and skipped");
            lib.Delete(shared);
            Check(new TilesetLibrary(folder).Items.Count == 1, "A deleted tileset is gone from the folder");
            Directory.Delete(folder, true);
        }
    }
}
