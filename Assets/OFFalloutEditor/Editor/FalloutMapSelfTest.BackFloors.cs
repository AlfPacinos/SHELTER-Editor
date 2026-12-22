using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Houses of an older version, without floor under the back wall, get the floor a new house has.</summary>
        private static void TestBackFloors(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            List<BuildingKit> kits = BackFloors.Kits(db, art);
            var problems = new List<string>();
            foreach (BuildingTemplate t in styles)
                foreach (bool sand in new[] { false, true })
                {
                    FalloutMap map = OldHouse(db, t, sand, out uint[] good);
                    BackFloors found = BackFloors.Find(map, 0, db, kits);
                    found.Fill(map, 0);
                    if (found.Houses.Count != 1 || !map.Tiles[0].SequenceEqual(good) || BackFloors.Find(map, 0, db, kits).Houses.Count != 0) problems.Add(t.Label + (sand ? " on sand" : "") + " " + found.Houses.Count + " houses, " + Enumerable.Range(0, MapConstants.SquareCount).Count(s => map.Tiles[0][s] != good[s]) + " squares differ");
                }
            Check(problems.Count == 0, "Back walls: old houses of every style get their floor back, exactly as a new one has it" + (problems.Count > 0 ? " PROBLEMS " + string.Join(", ", problems) : ""));

            FalloutMap old = OldHouse(db, styles.First(s => s.Family == "adobe"), false, out uint[] whole);
            old.EnteringTile = BHex(30, 30);
            using (var hand = new EditorHand(old, db, art))
            {
                uint[] before = (uint[])hand.Map.Tiles[0].Clone();
                hand.Call("RefreshCheckLists");
                IssueGroup hint = hand.Get<List<IssueGroup>>("missingGroups").FirstOrDefault(g => g.Fix == MapFix.BackFloor);
                hand.Call("FixOne", MapFix.BackFloor);
                bool done = hand.Map.Tiles[0].SequenceEqual(whole);
                string said = hand.Status;
                hand.Call("RefreshCheckLists");
                done &= hand.Get<List<IssueGroup>>("missingGroups").All(g => g.Fix != MapFix.BackFloor);
                hand.Undo();
                Check(hint != null && hint.Count == 1 && done && hand.Map.Tiles[0].SequenceEqual(before), "Back walls: the Check tab lists the house, Fix repairs it and one Undo takes it back: " + said);
            }
        }

        private static FalloutMap OldHouse(ProtoDatabase db, BuildingTemplate t, bool sand, out uint[] good)
        {
            FalloutMap map = FalloutMap.CreateNew("OLD.MAP", FalloutGame.Fallout2);
            if (sand) for (int s = 0; s < MapConstants.SquareCount; s++) map.Tiles[0][s] = (map.Tiles[0][s] & 0xFFFF0000u) | (uint)PlainGround;
            var ground = (uint[])map.Tiles[0].Clone();
            BuildingEdit r = t.Stamp(map, 0, db, 81, 81, 101, 97);
            BuildingTemplates.AddOpening(map, 0, db, new List<BuildingTemplate> { t }, BHex(91, 81), true);
            good = (uint[])map.Tiles[0].Clone();
            for (int x = r.X0 - 1; x <= r.X0 + r.W; x++)
            {
                int s = BuildingGeometry.SquareOf(x, r.Y0);
                map.Tiles[0][s] = (map.Tiles[0][s] & 0xFFFF0000u) | (ground[s] & 0xFFFFu);
            }
            return map;
        }
    }
}
