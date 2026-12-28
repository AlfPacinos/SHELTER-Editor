using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The spray brush: what lands where, taking it away, and one Undo step.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestSpray(ProtoDatabase db, GameArt art)
        {
            Dictionary<string, int[]> mixes = SprayBrush.Mixes(db, art);
            Check(mixes.Count == 8 && mixes.Values.All(m => m.All(p => db.TryGet(p, out ProtoInfo i) && SprayBrush.IsScenery(i))), "Spray: the ready mixes are made of scenery of this game (" + mixes.Count + ")");
            FalloutMap map = FalloutMap.CreateNew("SPRAY.MAP", FalloutGame.Fallout2);
            int middle = BuildingGeometry.Tile(60, 60);
            HashSet<int> disc = HexLattice.Disc(middle, 11);
            // Floor everywhere under the brush but one square, and a roof over another one.
            int bare = CaveBrush.SquareOf(middle), roofed = CaveBrush.SquareOf(BuildingGeometry.Tile(64, 60));
            foreach (int s in disc.Select(CaveBrush.SquareOf).Distinct()) map.SetTileArtId(0, s, false, s == bare ? 1 : 200, 0, false);
            map.SetTileArtId(0, roofed, true, 300, 0, false);
            int[] rock = { db.Catalog.First(p => SprayBrush.IsScenery(p) && (p.Flags & 0x10) == 0).Pid };
            var taken = SprayBrush.Taken(map, 0);
            var put = SprayBrush.Scatter(map, 0, db, disc, mixes["Desert plants"], 100, true, taken, new Random(1));
            var squares = new HashSet<int>(put.Select(p => CaveBrush.SquareOf(p.Key)));
            Check(put.Count > 300 && !squares.Contains(bare) && !squares.Contains(roofed) && put.Select(p => p.Key).Distinct().Count() == put.Count,
                "Spray: one thing on a hex, and none without floor or under a roof (" + put.Count + ")");
            var rocks = new HashSet<int>(SprayBrush.Scatter(map, 0, db, disc, rock, 100, true, SprayBrush.Taken(map, 0), new Random(1)).Select(p => p.Key));
            Check(rocks.Count > 20 && rocks.All(r => !HexLattice.Ring1(r).Any(rocks.Contains)), "Spray: things that block the way never stand side by side");
            using (var hand = new EditorHand(map, db, art))
            {
                hand.SetTool("Spray");
                hand.Set("sprayAmount", 40);
                int before = map.Objects[0].Count;
                hand.Call("SprayStroke", -1, middle);
                hand.Call("SprayStroke", middle, HexLattice.Step(middle, HexLattice.Offsets[0]));
                hand.Call("CommitPendingEdit");
                int sprayed = hand.Map.Objects[0].Count - before;
                hand.Get<MapHistory>("history").BreakGroup();
                hand.Set("sprayRemove", true);
                hand.Call("SprayStroke", -1, middle);
                hand.Call("CommitPendingEdit");
                int left = hand.Map.Objects[0].Count - before;
                hand.Undo();
                bool back = hand.Map.Objects[0].Count - before == sprayed;
                hand.Undo();
                Check(sprayed > 5 && left < sprayed && back && hand.Map.Objects[0].Count == before, "Spray: a stroke and taking away are one Undo step each (" + sprayed + ", " + left + ")");
                hand.Set("sprayRemove", false);
                hand.Call("TakeEntry", new PaletteEntry(PaletteKind.Object, rock[0]));
                Check(hand.Get<List<int>>("sprayOwn").SequenceEqual(rock) && hand.Get<string>("sprayMix") == SprayBrush.Own, "Spray: a click in the strip adds the picture to the own mix");
            }
        }
    }
}
