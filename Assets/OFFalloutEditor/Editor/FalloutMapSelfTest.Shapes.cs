using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for Draw street, Draw cave and Draw ruin, with renders to look at.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestShapes(string root)
        {
            if (!Directory.Exists(root)) return;
            using (GameFileSystem vfs = GameFileSystem.Open(root))
            {
                var art = new GameArt(vfs);
                ProtoDatabase db = ProtoDatabase.Load(vfs);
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

                // Caves: an open area of two blobs, closed by learned rock pieces.
                TerrainKits kits = TerrainKits.Learn(vfs, db, art);
                Lines.Add("INFO caves: " + string.Join(", ", kits.Caves.Take(5).Select(k => k.Label + " " + k.BySignature.Count + " patterns")) + "; rubble kinds " + kits.Rubble.Count + " from " + kits.CityMaps + " city maps");
                Check(kits.Caves.Count > 0 && kits.Rubble.Count > 0, "Cave walls and ruin rubble are learned from " + kits.CaveMaps + " cave and " + kits.CityMaps + " city maps");
                if (kits.Caves.Count > 0)
                {
                    var map = FalloutMap.CreateNew("CAVE.MAP", FalloutGame.Fallout2);
                    for (int s = 0; s < 10000; s++) map.Tiles[0][s] = 1;
                    var open = HexLattice.Disc(BuildingGeometry.Tile(94, 96), 10);
                    open.UnionWith(HexLattice.Disc(BuildingGeometry.Tile(118, 108), 8));
                    for (int i = 0; i <= 24; i++) open.UnionWith(HexLattice.Disc(BuildingGeometry.Tile(94 + i, 96 + i / 2), 2));
                    int pieces = TerrainDraw.DrawCave(map, 0, db, kits.Caves[0], open, random);
                    int edge = TerrainDraw.Edge(open).Count;
                    bool closed = TerrainDraw.Edge(open).All(t => map.Objects[0].Any(o => o.Tile == t));
                    Check(closed && pieces > 0, "Draw cave closes the open area: every one of its " + edge + " edge hexes has a rock piece or a blocker (" + pieces + " rock pieces)");
                    SaveBuildingShot(map, art, "cave_" + kits.Caves[0].Family, 106, 100, 0.55f, true);
                }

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
                        BuildingEdit placed = ruins.Place(map, 0, f, spots[i].Item1, spots[i].Item2);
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
