using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for houses drawn on closed ground that is no building: a cave, or a map closed by blockers.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A house with a room and a house next door, then a third building merged with it.</summary>
        private static void TestMergeKeepsRoofs(ProtoDatabase db, List<BuildingTemplate> styles)
        {
            var problems = new List<string>();
            foreach (BuildingTemplate t in styles.Where(s => !s.Kit.Adobe && s.Roof.Count > 0))
            {
                FalloutMap map = Ground();
                t.Stamp(map, 0, db, 81, 81, 111, 107);
                BuildingTemplates.DrawWall(map, 0, db, t, BHex(97, 83), BHex(97, 105), styles);
                BuildingTemplates.DrawWall(map, 0, db, t, BHex(99, 95), BHex(109, 95), styles);
                BuildingRooms.Box(map, 0, db, styles, t, 63, 83, 81, 97).Draw();
                uint[] before = (uint[])map.Tiles[0].Clone();
                if (BuildingMerge.Find(map, 0, db, styles, t, 101, 101, 121, 121)?.Draw().Done != true) { problems.Add(t.Family + ": no merge"); continue; }
                int holes = 0, next = 0;
                for (int y = 82; y < 107; y += 2)
                    for (int x = 64; x < 111; x += 2)
                    {
                        int sq = BuildingGeometry.SquareOf(x, y);
                        if (x > 82 && ((map.Tiles[0][sq] >> 16) & 0x0FFF) <= MapConstants.NoTile) holes++;
                        if (x < 81 && y > 83 && y < 97 && ((before[sq] >> 16) & 0x0FFF) > MapConstants.NoTile && ((map.Tiles[0][sq] >> 16) & 0x0FFF) <= MapConstants.NoTile) next++;
                    }
                if (holes + next > 0) problems.Add(t.Family + ": " + holes + " holes, " + next + " lost next door");
            }
            Check(problems.Count == 0, "A merge keeps the roof over the other rooms and over the house next door" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""));
        }

        private static void TestBuildingsInCaves(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            ProtoInfo rock = BuildingKit.IndexArt(db, art).Values.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall && !BuildingTemplate.IsHiddenWall(p.Pid) && !styles.Any(s => s.Kit.Owns(p.Pid) || s.Inner.Kit.Owns(p.Pid)));
            ProtoInfo block = db.Catalog.First(p => BuildingTemplate.IsBlocker(db, p.Pid));
            foreach (ProtoInfo edge in new[] { rock, block })
            {
                var problems = new List<string>();
                foreach (BuildingTemplate t in styles)
                    foreach (string how in new[] { "box", "walls", "box at the edge" })
                    {
                        FalloutMap map = Ground();
                        map.EnteringTile = BHex(30, 30);
                        for (int i = 71; i <= 141; i++)
                            foreach (int h in new[] { BHex(i, 71), BHex(i, 141), BHex(71, i), BHex(141, i) }.Distinct())
                                map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, edge, h, 0, 0, true));
                        int x0 = how == "box at the edge" ? 71 : 91;
                        using (var hand = new EditorHand(map, db, art))
                        {
                            hand.Set("buildingStyles", styles);
                            hand.Set("selectedStyle", t);
                            void Drag(string tool, int ax, int ay, int bx, int by)
                            {
                                hand.SetTool(tool);
                                hand.Call("BeginBuildDrag", BHex(ax, ay));
                                hand.Call("UpdateBuildDrag", BHex(bx, by));
                                hand.Call("FinishBuildDrag");
                            }
                            if (how != "walls") Drag("Building", x0, 91, x0 + 20, 107);
                            else foreach (var w in new[] { (91, 91, 111, 91), (91, 91, 91, 107), (111, 91, 111, 107), (91, 107, 111, 107) }) Drag("WallLine", w.Item1, w.Item2, w.Item3, w.Item4);
                            uint tile = hand.Map.Tiles[0][BuildingGeometry.SquareOf(x0 + 10, 98)];
                            bool roofed = ((tile >> 16) & 0x0FFF) > MapConstants.NoTile || t.Roof.Count == 0, closed = !Reaches(hand.Map, db, false, 120, 120, x0 + 10, 98);
                            if ((tile & 0x0FFF) == PlainGround || !roofed || !closed) problems.Add(t.Family + " " + how + ": " + hand.Status);
                        }
                    }
                Check(problems.Count == 0, "A house drawn on ground closed by " + (edge == rock ? "rock walls" : "blockers") + " is a whole house in every style" + (problems.Count > 0 ? ": " + problems.Count + " PROBLEMS " + string.Join("; ", problems.Take(6)) : ""));
            }
        }
    }
}
