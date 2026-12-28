using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for Draw street, Draw cave and Print ruin, with renders to look at.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestShapes(string root)
        {
            if (!Directory.Exists(root)) return;
            using (GameFileSystem vfs = GameFileSystem.Open(root))
            {
                var art = new GameArt(vfs);
                ProtoDatabase db = ProtoDatabase.Load(vfs);
                TestConnect(vfs, db, art);
                var random = new Random(5);

                // Hex neighbours: 6 different hexes around any hex, whatever its column.
                foreach (int t in new[] { BuildingGeometry.Tile(100, 100), BuildingGeometry.Tile(101, 100) })
                {
                    var ring = HexLattice.Ring1(t).ToList();
                    Check(ring.Count == 6 && ring.Distinct().Count() == 6 && ring.All(n => HexLattice.Ring1(n).Contains(t)), "Hex " + t + " has 6 neighbours that list it back");
                }

                // Streets: two crossing streets of the most used kind.
                TileBlend blend = TileBlend.Learn(vfs, db);
                List<string> kinds = blend.Streets.Kinds();
                Lines.Add("INFO street kinds: " + string.Join(", ", kinds.Take(6).Select(k => blend.Streets.Label(k))));
                Check(kinds.Count > 0, "Street kinds are learned from the game maps (" + kinds.Count + ")");
                if (kinds.Count > 0)
                {
                    var map = FalloutMap.CreateNew("STREET.MAP", FalloutGame.Fallout2);
                    string ground = blend.Inner.Keys.Contains("edg") ? "edg" : blend.Inner.Keys.First();
                    for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, blend.InnerTile(ground, random, 2), 0, true);
                    int a = blend.Streets.Draw(map, 0, kinds[0], 50 * 100 + 35, 50 * 100 + 65, random);
                    int b = blend.Streets.Draw(map, 0, kinds[0], 38 * 100 + 50, 62 * 100 + 50, random);
                    Check(a > 0 && b > 0, "Draw street paints two crossing streets (" + a + " and " + b + " squares)");
                    SaveBuildingShot(map, art, "street_" + kinds[0].Replace('|', '_'), 100, 100, 0.55f, false);
                }

                // Caves: two rooms and a tunnel painted with the cave brush.
                CaveBrush caves = CaveBrush.Learn(vfs, db, art);
                Lines.Add("INFO cave styles: " + string.Join("; ", caves.Styles.Select(s => s.Label + " " + s.Samples.Count + " squares")));
                Check(caves.Styles.Count > 0, "Cave squares are learned from " + caves.MapsRead + " cave maps");
                foreach (string line in CaveBrush.LastReport) Lines.Add("INFO " + line);
                Lines.Add("INFO rock-top tiles: " + string.Join(", ", caves.RockTiles.Select(t => db.TileNames[t])));
                Func<CaveBrush.Style, int> desertFloor = st => st.Samples.Count(s => (s.Key & 256) == 0 && (db.TileNames[s.Floor].StartsWith("edg", StringComparison.OrdinalIgnoreCase) || db.TileNames[s.Floor].StartsWith("shore", StringComparison.OrdinalIgnoreCase)));
                Check(caves.Styles.Count > 0 && caves.Styles[0].Maps.Contains("CAVE6") && caves.Styles.All(st => desertFloor(st) == 0), "Cave styles have no desert floor and start with CAVE6 (" + string.Join(", ", caves.Styles.Select(st => st.Label + (desertFloor(st) > 0 ? " DESERT " + desertFloor(st) : ""))) + ")");
                foreach (var st in caves.Styles) Lines.Add("INFO cave style " + st.Label + " walkable floor: " + string.Join(", ", st.Samples.Where(s => (s.Key & 256) == 0).GroupBy(s => db.TileNames[s.Floor]).OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key + " x" + g.Count())));
                foreach (CaveBrush.Style style in caves.Styles.Where(s => s.Maps.Any(m => m == "CAVE6" || m == "CAVE7" || m == "ABBASEM")).DefaultIfEmpty(caves.Styles.FirstOrDefault()).Where(s => s != null))
                {
                    var map = FalloutMap.CreateNew("CAVE.MAP", FalloutGame.Fallout2);
                    var open = new HashSet<int>();
                    Action<int, int, int> room = (cx, cy, r) => { for (int y = cy - r; y <= cy + r; y++) for (int x = cx - r; x <= cx + r; x++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r + 1) open.Add(y * 100 + x); };
                    room(44, 46, 5);
                    room(58, 54, 4);
                    for (int i = 0; i <= 14; i++) { open.Add((46 + i / 2) * 100 + 44 + i); open.Add((47 + i / 2) * 100 + 44 + i); }
                    CaveGenerator.DrawFree(map, 0, db, CaveGenerator.PrepareModules(caves, style, db), open, new HashSet<int>(), 1, art, out int begin);
                    HashSet<int> walk = CaveCheck.Walk(begin, CaveCheck.Blocked(map, 0, db));
                    int pieces = map.Objects[0].Count(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid));
                    HashSet<int> near = CaveBrush.Around(open, 4);
                    bool closed = walk.Count > open.Count * 2 && walk.All(h => near.Contains(CaveBrush.SquareOf(h)));
                    Check(pieces > 0 && closed, style.Label + ": the cave brush paints " + open.Count + " walkable squares with " + pieces + " cliff pieces, and nobody can walk out of it");
                    SaveBuildingShot(map, art, "cave_" + style.Maps.First(), BuildingGeometry.Hx(CaveBrush.HexesOfSquare(50 * 100 + 50).First()), BuildingGeometry.Hy(CaveBrush.HexesOfSquare(50 * 100 + 50).First()), 0.55f, false);
                }

                TestGroups(vfs, db, art, blend);
                TestCavePlanner(db, art, caves);
                TestCaveLine(db, art, caves);
                TestCaveEntrances(db, art, caves);
                TestCaveMouthGround(db, art, caves);
                TestCaveEdge(vfs, db, art, caves);
                TestJoinedTools(db, art, caves);
                TestCaveIslands(db, art, caves);
                TestRandomCaves(db, art, caves);
                TestCaveTilesets(vfs, db, art, caves);
                TestCaveModules(db, art, caves);
                TestCaveFree(db, art, caves);

                foreach (string refMap in new[] { "V13ENT.MAP", "CAVE1.MAP", "CAVE6.MAP", "CAVE7.MAP", "ABBASEM.MAP" })
                {
                    string n = vfs.ListMapNames().FirstOrDefault(x => x.Equals(refMap, StringComparison.OrdinalIgnoreCase));
                    if (n == null) continue;
                    FalloutMap original = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(n), db.SubtypeOf);
                    var hexes = original.Objects[0].Where(o => o.ObjectType == ObjectType.Wall).Select(o => o.Tile).ToList();
                    int cx = (int)hexes.Average(t => BuildingGeometry.Hx(t)), cy = (int)hexes.Average(t => BuildingGeometry.Hy(t));
                    SaveBuildingShot(original, art, "ref_" + Path.GetFileNameWithoutExtension(n), cx, cy, 0.8f, true);
                }

                // Ruins: pieces of buildings cut from the city maps, placed as exact copies.
                RuinFragments ruins = RuinFragments.Learn(vfs, db, art);
                Lines.Add("INFO ruin pieces: " + string.Join(", ", ruins.Fragments.Take(8).Select(f => f.Label)));
                TestRuins(db, art, blend, ruins);
                Check(ruins.Fragments.Count > 5, "Ruin pieces are cut from the city maps (" + ruins.Fragments.Count + ")");
                if (ruins.Fragments.Count > 5)
                {
                    var map = FalloutMap.CreateNew("RUIN.MAP", FalloutGame.Fallout2);
                    for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, blend.InnerTile("edg", random, 2), 0, true);
                    int walls = 0;
                    var spots = new[] { (86, 86), (106, 86), (86, 104), (106, 104) };
                    for (int i = 0; i < spots.Length; i++)
                    {
                        RuinFragments.Fragment f = ruins.Fragments[i * 3 % ruins.Fragments.Count];
                        BuildingEdit placed = ruins.Place(map, 0, f, (spots[i].Item1 - f.Hx0, spots[i].Item2 - f.Hy0));
                        walls += f.Walls;
                        Check(placed.Done, placed.Message);
                    }
                    Check(map.Objects[0].Count(o => o.ObjectType == ObjectType.Wall) >= walls, "Placed ruins keep all their wall pieces (" + walls + ")");
                    SaveBuildingShot(map, art, "ruins_city", 100, 98, 0.6f, false);
                }
            }
        }
    }
}
