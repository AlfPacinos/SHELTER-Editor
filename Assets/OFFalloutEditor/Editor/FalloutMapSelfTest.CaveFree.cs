using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the free cave brush: many strokes, on a map that holds other things.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A stroke taken back with Undo leaves nothing: the next stroke does not touch that ground.</summary>
        private static void TestCaveFreeUndo(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var map = FalloutMap.CreateNew("UNDO.MAP", FalloutGame.Fallout2);
            for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, 100, 0, true);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("caveBrushData", caves);
                void Stroke(int x0, int y0, int w, int h)
                {
                    // As a mouse press does: each stroke is an Undo step of its own.
                    hand.Get<MapHistory>("history").BreakGroup();
                    var stroke = hand.Get<HashSet<int>>("caveStroke");
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) stroke.Add((y0 + y) * 100 + x0 + x);
                    hand.Call("DrawCaveStroke");
                    hand.Call("CommitPendingEdit");
                }
                int Desert() { return hand.Map.Tiles[0].Count(t => (t & 0x0FFF) == 100); }
                Stroke(40, 40, 8, 8);
                byte[] one = Bytes(hand.Map, db);
                int afterOne = Desert();
                Stroke(47, 42, 25, 6);
                int afterTwo = Desert();
                hand.Undo();
                bool back = Bytes(hand.Map, db).SequenceEqual(one);
                Stroke(40, 46, 6, 6);
                bool far = Enumerable.Range(0, 100).Where(y => y > 34 && y < 60).All(y => (hand.Map.Tiles[0][y * 100 + 65] & 0x0FFF) == 100);
                Check(back && afterTwo < afterOne && far, "Cave brush: after Undo the next stroke leaves the ground of the undone one alone (" + afterOne + " " + afterTwo + " " + back + far + ")");
            }
        }

        private static void TestCaveFree(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var problems = new List<string>();
            foreach (CaveBrush.Style style in caves.Styles.GroupBy(s => s.Family).Select(g => g.First()))
            {
                CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
                var map = FalloutMap.CreateNew("FREE.MAP", FalloutGame.Fallout2);
                for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, 100, 0, true);
                // A pillar far away (the one loose piece of the check), and a person inside: both stay.
                ProtoInfo wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall), man = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter);
                MapObject far = MapObjectFactory.CreateFromProto(map, wall, BuildingGeometry.Tile(20, 20), 0, 0, false), inside = MapObjectFactory.CreateFromProto(map, man, CaveBrush.HexesOfSquare(5050).First(), 0, 0, true);
                map.Objects[0].Add(far); map.Objects[0].Add(inside);
                int entering = map.EnteringTile;
                var open = new HashSet<int>();
                var drawn = new HashSet<int>();
                void Stroke(int x0, int y0, int x1, int y1)
                {
                    for (int i = 0; i <= 20; i++) for (int k = 0; k < 25; k++) open.Add((y0 + (y1 - y0) * i / 20 + k / 5 - 2) * 100 + x0 + (x1 - x0) * i / 20 + k % 5 - 2);
                    CaveGenerator.DrawFree(map, 0, db, kit, open, drawn, 1, art, out int start);
                    map.EnteringTile = start;
                    var plan = new CavePlan();
                    foreach (int s in open) plan.Cells[s] = CavePlan.Floor;
                    CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
                    int twice = map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid)).GroupBy(o => (o.Tile, o.Pid)).Count(g => g.Count() > 1);
                    if (start < 0 || c.RockLeaks + c.UnreachedCells + c.CoveredFloor + (c.LooseWalls - 1) + twice > 0) problems.Add(style.Label + " after " + open.Count + " squares: " + c + ", doubled " + twice);
                }
                Stroke(40, 50, 60, 50);
                Stroke(60, 50, 60, 66);
                Stroke(50, 50, 44, 66);
                map.EnteringTile = entering;
                bool rest = map.Objects[0].Contains(far) && map.Objects[0].Contains(inside) && Enumerable.Range(0, 3000).All(s => (map.Tiles[0][s] & 0x0FFF) == 100);
                if (!rest) problems.Add(style.Label + " changed the rest of the map");
            }
            TestCaveFreeUndo(db, art, caves);
            Check(problems.Count == 0, "Cave brush: three strokes make one whole cave in every kind of rock, and the rest of the map stays" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""));
        }
    }
}
