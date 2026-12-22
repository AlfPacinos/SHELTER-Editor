using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for inner walls, rooms and buildings that share a wall, in every style and through the editor's own drag.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static bool Reaches(FalloutMap map, ProtoDatabase db, bool openDoors, int fromX, int fromY, int toX, int toY)
        {
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            foreach (MapObject o in map.Objects[0]) if (BuildingTemplate.IsDoor(db, o.Pid)) { if (openDoors) blocked.Remove(o.Tile); else blocked.Add(o.Tile); }
            return CaveCheck.Walk(BHex(fromX, fromY), blocked).Contains(BHex(toX, toY));
        }

        /// <summary>Pieces no part of the style draws.</summary>
        private static string ForeignRooms(FalloutMap map, ProtoDatabase db, BuildingTemplate t)
        {
            return string.Join(", ", map.Objects[0].Where(o => !t.Kit.Owns(o.Pid) && !t.Inner.Kit.Owns(o.Pid) && !BuildingTemplate.IsHiddenWall(o.Pid)).Select(o => o.Pid.ToString("X")).Distinct());
        }

        private static void TestBuildingRooms(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            foreach (BuildingTemplate t in styles)
            {
                var problems = new List<string>();
                void Want(bool ok, string what) { if (!ok) problems.Add(what); }

                // An inner wall in both directions, with a door in each. The outer walls must stay as they are.
                foreach (bool row in new[] { false, true })
                {
                    string which = row ? "wall along the back: " : "wall along the side: ";
                    FalloutMap map = Ground();
                    BuildingEdit house = t.Stamp(map, 0, db, 81, 81, 111, 107);
                    BuildingEdit e = row ? BuildingTemplates.DrawWall(map, 0, db, t, BHex(83, 95), BHex(109, 95), styles) : BuildingTemplates.DrawWall(map, 0, db, t, BHex(97, 83), BHex(97, 105), styles);
                    (int x, int y) a = row ? (96, 88) : (88, 94), b = row ? (96, 101) : (104, 94);
                    Want(e.Done && !Reaches(map, db, true, a.x, a.y, b.x, b.y), which + "does not part the rooms: " + e.Message);
                    problems.AddRange(HouseProblems(map, db, art, t, house).Select(p => which + p));
                    BuildingEdit door = BuildingTemplates.AddOpening(map, 0, db, styles, row ? BHex(90, 95) : BHex(97, 88), true);
                    bool known = t.Inner.Doors.Any(o => row ? o.Side < BuildingKit.Left : o.Side >= BuildingKit.Left);
                    Want(door.Done ? Reaches(map, db, true, a.x, a.y, b.x, b.y) && !Reaches(map, db, false, a.x, a.y, b.x, b.y) : door.Message.StartsWith("The game has no picture"), which + "door: " + door.Message);
                    Want(door.Done || t.Family == "brickworn" || t.Family == "temple" || !known, which + "no door though the style has one");
                    Want(ForeignRooms(map, db, t).Length == 0, which + "foreign pieces " + ForeignRooms(map, db, t));
                }

                // A room in the middle and one in the corner.
                FalloutMap rooms = Ground();
                BuildingEdit outer = t.Stamp(rooms, 0, db, 81, 81, 111, 107);
                uint[] tiles = (uint[])rooms.Tiles[0].Clone();
                foreach (var b in new[] { (89, 89, 101, 99), (101, 81, 111, 91) })
                {
                    BuildingRooms plan = BuildingRooms.Box(rooms, 0, db, styles, t, b.Item1, b.Item2, b.Item3, b.Item4);
                    Want(plan != null && plan.Draw().Done && !Reaches(rooms, db, true, 85, 103, (b.Item1 + b.Item3) / 2, (b.Item2 + b.Item4) / 2), "room " + b + " is not closed");
                }
                Want(tiles.SequenceEqual(rooms.Tiles[0]), "a room changed the floor or roof");
                problems.AddRange(HouseProblems(rooms, db, art, t, outer).Select(p => "rooms: " + p));

                // A building against the wall of another one, whose door then leads from one to the other.
                foreach (bool lines in new[] { false, true })
                {
                    string which = lines ? "three walls against a house: " : "shared wall: ";
                    FalloutMap map = Ground();
                    t.Stamp(map, 0, db, 91, 81, 107, 99);
                    BuildingEdit door = BuildingTemplates.AddOpening(map, 0, db, styles, BHex(91, 90), true);
                    int doors = map.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid));
                    string before = Picture(map);
                    BuildingEdit e;
                    if (lines)
                    {
                        BuildingTemplates.DrawWall(map, 0, db, t, BHex(81, 83), BHex(90, 83), styles);
                        BuildingTemplates.DrawWall(map, 0, db, t, BHex(81, 83), BHex(81, 97), styles);
                        Want(Reaches(map, db, false, 40, 40, 86, 90), which + "closed before the last wall");
                        e = BuildingTemplates.DrawWall(map, 0, db, t, BHex(81, 97), BHex(90, 97), styles);
                    }
                    else e = BuildingRooms.Box(map, 0, db, styles, t, 81, 83, 91, 97)?.Draw() ?? new BuildingEdit { Message = "no plan" };
                    if (t.Kit.Adobe) { Want(e.Message.Contains("Adobe walls are rounded") && (lines || Picture(map) == before), which + "adobe was not refused: " + e.Message); continue; }
                    Want(e.Done && e.Message.Contains("shares a wall"), which + e.Message);
                    Want(door.Done && map.Objects[0].Count(o => BuildingTemplate.IsDoor(db, o.Pid)) == doors, which + "the door is gone");
                    Want(!Reaches(map, db, true, 40, 40, 86, 90) && Reaches(map, db, true, 86, 90, 99, 90) && !Reaches(map, db, false, 86, 90, 99, 90), which + "the door does not join the two");
                    problems.AddRange(HouseProblems(map, db, art, t, new BuildingEdit { X0 = 81, Y0 = 83, W = 11, H = 15 }).Where(p => !p.Contains("outside") && !p.Contains("too far")).Select(p => which + p));
                    Want(ForeignRooms(map, db, t).Length == 0, which + "foreign pieces " + ForeignRooms(map, db, t));
                }

                // A wall that would end on a door is refused and changes nothing.
                FalloutMap blocked = Ground();
                t.Stamp(blocked, 0, db, 81, 81, 111, 107);
                if (BuildingTemplates.AddOpening(blocked, 0, db, styles, BHex(81, 95), true).Done)
                {
                    MapObject at = blocked.Objects[0].First(o => BuildingTemplate.IsDoor(db, o.Pid));
                    int y = BuildingGeometry.Hy(at.Tile) | 1;
                    string before = Picture(blocked);
                    BuildingEdit e = BuildingTemplates.DrawWall(blocked, 0, db, t, BHex(83, y), BHex(109, y), styles);
                    Want(!e.Done && e.Message.Contains("door or window") && Picture(blocked) == before, "wall on a door: " + e.Message);
                }
                Check(problems.Count == 0, t.Label + ": inner walls, rooms and " + (t.Kit.Adobe ? "the refusal of a shared wall" : "shared walls") + " are closed, whole and joined by doors" + (problems.Count > 0 ? ": " + problems.Count + " PROBLEMS " + string.Join("; ", problems.Take(8)) : ""));
            }
            TestBuildingDrags(db, art, styles);
            TestBuildingsInCaves(db, art, styles);
            TestMergeKeepsRoofs(db, styles);
        }

        /// <summary>The same through the editor: one Undo per drag, and a refused drag leaves the map alone.</summary>
        private static void TestBuildingDrags(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            FalloutMap map = Ground();
            map.EnteringTile = BHex(30, 30);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("buildingStyles", styles);
                bool Drag(string family, string tool, int ax, int ay, int bx, int by)
                {
                    hand.Get<MapHistory>("history").BreakGroup();
                    hand.Set("selectedStyle", styles.First(s => s.Family == family));
                    hand.SetTool(tool);
                    hand.Call("BeginBuildDrag", BHex(ax, ay));
                    hand.Call("UpdateBuildDrag", BHex(bx, by));
                    string was = Picture(hand.Map);
                    hand.Call("FinishBuildDrag");
                    hand.Call("CommitPendingEdit");
                    return Picture(hand.Map) != was;
                }
                var steps = new List<string> { Picture(hand.Map) };
                bool all = true;
                foreach (var d in new[] { ("Building", 81, 81, 111, 107), ("WallLine", 97, 83, 97, 105), ("Building", 83, 97, 91, 105), ("Building", 111, 85, 125, 99) })
                {
                    all &= Drag("brick", d.Item1, d.Item2, d.Item3, d.Item4, d.Item5);
                    steps.Add(Picture(hand.Map));
                }
                string last = hand.Status;
                bool undone = true;
                for (int i = steps.Count - 2; i >= 0; i--) { hand.Undo(); undone &= Picture(hand.Map) == steps[i]; }
                Check(all && undone && last.Contains("shares a wall"), "A house, an inner wall, a room and a house next door take one Undo each: " + last);

                Drag("adobe", "Building", 81, 81, 101, 101);
                hand.Set("dirty", false);
                bool changed = Drag("adobe", "Building", 101, 85, 115, 95);
                Check(!changed && !hand.Get<bool>("dirty") && hand.Status.Contains("Adobe"), "A house that cannot stand there changes nothing and says why: " + hand.Status);
            }
        }
    }
}
