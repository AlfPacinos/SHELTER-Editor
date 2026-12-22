using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for Print ruin and for the edges Fill the ground makes: whole walls, no hidden stops, no cut floor.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static bool IsSeenWall(MapObject o, GameArt art) { return o.ObjectType == ObjectType.Wall && !System.IO.Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? "").StartsWith("block", StringComparison.OrdinalIgnoreCase); }

        private static void TestRuins(ProtoDatabase db, GameArt art, TileBlend blend, RuinFragments ruins)
        {
            Check(ruins.Fragments.Count >= 25 && ruins.CutOff > 20 && ruins.Doubles > 20, "Ruins: " + ruins.Fragments.Count + " whole pieces; " + ruins.CutOff + " cut off by the edge of their map and " + ruins.Doubles + " doubles are left out");

            // A whole piece that is sawn through must be seen as cut off.
            int sawn = 0, tried = 0, stray = 0;
            foreach (RuinFragments.Fragment f in ruins.Fragments)
            {
                List<MapObject> walls = f.Objects.Where(o => IsSeenWall(o, art)).ToList();
                bool wide = f.Hx1 - f.Hx0 > f.Hy1 - f.Hy0;
                Func<MapObject, int> at = o => wide ? BuildingGeometry.Hx(o.Tile) : BuildingGeometry.Hy(o.Tile);
                int middle = (walls.Min(at) + walls.Max(at)) / 2;
                List<MapObject> half = walls.Where(o => at(o) <= middle).ToList();
                if (walls.Count >= 12 && half.Count >= 4) { tried++; if (ruins.IsCutOff(half)) sawn++; }
                var things = new HashSet<int>(f.Objects.Where(o => IsSeenWall(o, art) || o.ObjectType == ObjectType.Scenery && !BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
                stray += f.Objects.Count(o => !things.Contains(o.Tile) && !HexLattice.Disc(o.Tile, 4).Overlaps(things));
            }
            Check(ruins.Fragments.All(f => !ruins.IsCutOff(f.Objects.Where(o => IsSeenWall(o, art)).ToList())) && tried >= 10 && sawn >= tried * 0.7, "Ruins: no piece has a wall that was cut through; of " + tried + " pieces sawn in half " + sawn + " are seen as cut");
            Check(stray == 0, "Ruins: every hidden blocker stands at a wall or thing of its piece (" + stray + " in the open)");

            int placed = 0, lost = 0, seams = 0, outside = 0;
            string street = blend.Streets.Kinds()[0];
            foreach (RuinFragments.Fragment f in ruins.Fragments)
            {
                var own = new uint[10000];
                foreach (var kv in f.Floor) own[kv.Key] = (uint)kv.Value;
                int inside = blend.Roads.BrokenCorners(own).Count;
                foreach ((int x, int y) in new[] { (100, 100), (101, 93), (60, 131), (0, 0), (199, 199), (120, 99) })
                {
                    FalloutMap map = SandMap(blend);
                    if (x == 120) { blend.Streets.Draw(map, 0, street, Sq(20, 50), Sq(70, 50), new Random(1)); }
                    uint[] before = (uint[])map.Tiles[0].Clone();
                    (int dx, int dy) = RuinFragments.MoveTo(f, BuildingGeometry.Tile(x, y));
                    ruins.Place(map, 0, f, (dx, dy));
                    placed++;
                    if ((dx & 1) != 0 || (dy & 1) != 0 || map.Objects[0].Count != f.Objects.Count) lost++;
                    // On sand the floor may have only the breaks the game made inside the piece itself.
                    if (x != 120) seams += Math.Max(0, blend.Roads.BrokenCorners(map.Tiles[0]).Count - inside);
                    for (int s = 0; s < 10000; s++)
                    {
                        if (map.Tiles[0][s] == before[s]) continue;
                        int hx = BuildingGeometry.Hx(CaveBrush.HexesOfSquare(s).First()) - dx, hy = BuildingGeometry.Hy(CaveBrush.HexesOfSquare(s).First()) - dy;
                        if (hx < f.Hx0 - 7 || hx > f.Hx1 + 7 || hy < f.Hy0 - 7 || hy > f.Hy1 + 7) outside++;
                    }
                }
            }
            Check(lost == 0, "Ruins: " + placed + " copies, at the edges of the map too, keep every object and move by whole squares (" + lost + " did not)");
            Check(seams <= placed / 20 && outside == 0, "Ruins: their floor joins the sand with broken edges, right under the walls (" + seams + " straight cuts, " + outside + " squares in another place)");

            FalloutMap town = SandMap(blend);
            blend.Streets.Draw(town, 0, blend.Streets.Kinds()[4], Sq(25, 50), Sq(75, 50), new Random(3));
            blend.Streets.Draw(town, 0, blend.Streets.Kinds()[4], Sq(50, 30), Sq(50, 70), new Random(4));
            foreach ((int i, int x, int y) in new[] { (0, 116, 84), (2, 84, 84), (4, 84, 118), (6, 116, 120) }) ruins.Place(town, 0, ruins.Fragments[i], RuinFragments.MoveTo(ruins.Fragments[i], BuildingGeometry.Tile(199 - x, y)));
            SaveBuildingShot(town, art, "ruins_street", 100, 100, 0.5f, false);
            int objects = town.Objects[0].Count;
            BuildingEdit again = ruins.Place(town, 0, ruins.Fragments[0], RuinFragments.MoveTo(ruins.Fragments[0], BuildingGeometry.Tile(83, 84)));
            Check(town.Objects[0].Where(o => IsSeenWall(o, art)).GroupBy(o => o.Tile).All(g => g.Count() == 1) && again.Message.Contains("Left out") && again.Message.Contains(": 0 walls"), "Ruins: a second copy on the same place puts no wall on a wall: " + again.Message);

            using (var hand = new EditorHand(SandMap(blend), db, art))
            {
                hand.Set("ruins", ruins);
                uint[] start = (uint[])hand.Map.Tiles[0].Clone();
                int steps = hand.Get<MapHistory>("history").UndoCount;
                hand.Call("StartMapStep");
                hand.Call("PlaceRuinAt", BuildingGeometry.Tile(100, 100));
                hand.Call("CommitPendingEdit");
                bool there = hand.Map.Objects[0].Count > 20 && hand.Get<MapHistory>("history").UndoCount == steps + 1;
                hand.Undo();
                Check(there && hand.Map.Objects[0].Count == 0 && hand.Map.Tiles[0].SequenceEqual(start), "A ruin with its floor and blockers is one Undo step");
            }
        }

        /// <summary>Desert filled round a town gets broken edges at its roads; what was there stays.</summary>
        private static void TestGroundJoins(TileBlend blend, GroundLibrary lib, GameArt art)
        {
            int cuts = 0, left = 0, touched = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                FalloutMap map = SandMap(blend);
                blend.Streets.Draw(map, 0, blend.Streets.Kinds()[seed % 6], Sq(20, 50), Sq(70, 50), new Random(seed));
                // The town as somebody draws it on an empty map: only whole road and sidewalk, no edges yet.
                for (int s = 0; s < 10000; s++) { string c = lib.Roads.CornersOf(FloorAt(map.Tiles[0], s)); if (c == null || c.Any(RoadTiles.IsGround)) map.Tiles[0][s] = MapConstants.EmptySquare; }
                uint[] before = (uint[])map.Tiles[0].Clone();
                int[] floor = GroundFill.Desert(before, lib, seed, 20, true);
                for (int s = 0; s < 10000; s++) if (floor[s] != GroundFill.Keep) map.SetTileArtId(0, s, false, floor[s], 0, true);
                cuts += blend.Roads.BrokenCorners(map.Tiles[0]).Count;
                GroundFill.JoinRoads(map.Tiles[0], floor, lib.Roads, lib.Sand, seed);
                left += blend.Roads.BrokenCorners(map.Tiles[0]).Count;
                touched += Enumerable.Range(0, 10000).Count(s => floor[s] == GroundFill.Keep && map.Tiles[0][s] != before[s]);
                if (seed == 1) SaveBuildingShot(map, art, "ground_joins", 100, 100, 0.5f, false);
            }
            Check(cuts > 300 && left == 0 && touched == 0, "Ground: desert filled round streets that were there gets their broken edges (" + cuts + " straight cuts before, " + left + " after); the streets stay (" + touched + " changed)");

            // A house with a whole floor on an empty map: no broken floor may come out under its walls.
            FalloutMap house = SandMap(blend);
            int plank = Enumerable.Range(2, blend.FamilyOf.Length - 2).First(t => lib.Roads.CornersOf(t) == "TTTT");
            for (int s = 0; s < 10000; s++) house.Tiles[0][s] = s % 100 >= 40 && s % 100 < 50 && s / 100 >= 40 && s / 100 < 50 ? 1u << 16 | (uint)plank : MapConstants.EmptySquare;
            int[] round = GroundFill.Desert(house.Tiles[0], lib, 1, 20, true);
            for (int s = 0; s < 10000; s++) if (round[s] != GroundFill.Keep) house.SetTileArtId(0, s, false, round[s], 0, true);
            Check(GroundFill.JoinRoads(house.Tiles[0], round, lib.Roads, lib.Sand, 1) == 0, "Ground: desert filled round a house floor gets no broken floor outside the walls");
        }

        /// <summary>The fill with its edges is one Undo step, also after another seed; tools on a missing elevation take it back too.</summary>
        private static void TestJoinUndo(ProtoDatabase db, GameArt art, TileBlend blend, GroundLibrary lib)
        {
            var town = FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2);
            for (int s = 0; s < 10000; s++) town.Tiles[0][s] = MapConstants.EmptySquare;
            blend.Streets.Draw(town, 0, blend.Streets.Kinds()[0], Sq(30, 50), Sq(70, 50), new Random(1));
            using (var hand = new EditorHand(town, db, art))
            {
                hand.Set("tileBlend", blend); hand.Set("groundLibrary", lib);
                uint[] start = (uint[])hand.Map.Tiles[0].Clone();
                var history = hand.Get<MapHistory>("history");
                int steps = history.UndoCount;
                hand.Call("FillGround", false);
                hand.Set("groundSeed", 5);
                hand.Call("FillGround", false);
                int broken = blend.Roads.BrokenCorners(hand.Map.Tiles[0]).Count, made = history.UndoCount - steps;
                hand.Undo();
                Check(broken == 0 && made == 1 && hand.Map.Tiles[0].SequenceEqual(start), "Ground: a fill round a street, then another seed, is one Undo step with whole edges (" + broken + " broken corners)");
                hand.Set("activeElevation", 1);
                steps = history.UndoCount;
                hand.Call("StartMapStep");
                hand.Call("DrawStreet", Sq(35, 50), Sq(60, 50));
                hand.Call("CommitPendingEdit");
                bool there = hand.Map.HasElevation(1) && history.UndoCount == steps + 1;
                hand.Undo();
                Check(there && !hand.Map.HasElevation(1), "A street on an elevation that was not there makes it, and one Undo takes both away");
            }
        }
    }
}
