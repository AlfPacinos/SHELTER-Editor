using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Select area: real houses moved, copied and deleted through the editor's own code.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGroups(GameFileSystem vfs, ProtoDatabase db, GameArt art, TileBlend blend)
        {
            FalloutMap Open(string name) { return FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); }
            // Two houses of the game: the box in squares, and how far they go. Both ways fit on their maps.
            TestMoveHouse(Open("KLAMALL.MAP"), db, art, blend, 15, 39, 26, 50, new Vector2Int(-9, 21));
            TestMoveHouse(Open("DENBUS1.MAP"), db, art, blend, 48, 38, 62, 49, new Vector2Int(33, -7));
            TestPasteHouse(Open("DENBUS1.MAP"), db, art, blend);
            TestGroupGround(db, art, blend);
            TestGroupHexes(db, art);
            TestGroupTurn(db, art);
            TestGroupKeys(db, art);
            TestToolGroups(db, art);
            TestGroupsOdd(vfs, db, art);
        }

        /// <summary>Everything the map file says about an object, without its place and, for copies, without its numbers.</summary>
        private static string Piece(MapObject o, bool numbers)
        {
            return string.Join(",", new[] { o.Pid, o.Fid, o.Flags, o.Frame, o.Rotation, o.X, o.Y, o.Sx, o.Sy, o.Cid, o.LightDistance, o.LightIntensity, o.Outline, o.InventoryCapacity, o.ScriptIndex, numbers ? o.Id : 0, numbers ? o.Sid : 0 })
                + "[" + string.Join(",", o.Data) + "]" + string.Join("", o.Inventory.Select(i => "(" + i.Quantity + "x" + Piece(i.Item, numbers) + ")"));
        }

        private static string Pieces(IEnumerable<MapObject> objects, Vector2Int back, bool numbers = true) { return string.Join("\n", objects.Select(o => HexShift.Hex(o.Tile, back) + ":" + Piece(o, numbers)).OrderBy(s => s, StringComparer.Ordinal)); }

        private static MapGroup GroupOf(EditorHand hand) { return (MapGroup)hand.Call("get_Group"); }
        private static byte[] Bytes(FalloutMap map, ProtoDatabase db) { return FalloutMapIO.WriteBytes(map, db.SubtypeOf); }

        private static void Ticks(EditorHand hand, bool objects = true, bool floor = true, bool roof = true, bool leave = false, bool ground = false)
        {
            hand.Set("groupOptions", new GroupOptions { Objects = objects, Floor = floor, Roof = roof, LeaveFloor = leave, TakeGround = ground });
        }

        private static void TestMoveHouse(FalloutMap map, ProtoDatabase db, GameArt art, TileBlend blend, int x0, int y0, int x1, int y1, Vector2Int squares)
        {
            byte[] first = Bytes(map, db);
            FalloutMap old = map.Clone();
            Vector2Int by = HexShift.OfSquares(squares.x, squares.y);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("tileBlend", blend);
                Ticks(hand, ground: true);
                hand.Call("SelectSquares", y0 * 100 + x0, y1 * 100 + x1, false, false);
                MapGroup g = GroupOf(hand);
                string name = map.Name + ": ", house = Pieces(g.Objects, Vector2Int.zero);
                int walls = g.Objects.Count(o => o.ObjectType == ObjectType.Wall);
                var mine = new HashSet<int>(g.Objects.Select(o => o.Id));
                string rest = Pieces(map.Objects[0].Where(o => !mine.Contains(o.Id)), Vector2Int.zero);
                hand.Call("MoveGroup", by, false);
                g = GroupOf(hand);
                bool tiles = true;
                int floor = 0, roof = 0;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        uint was = old.Tiles[0][y * 100 + x], now = map.Tiles[0][HexShift.Square(y * 100 + x, squares.x, squares.y)];
                        if ((was & 0xFFF) > 1) { floor++; tiles &= (was & 0xFFFF) == (now & 0xFFFF); }
                        if ((was >> 16 & 0xFFF) > 1) { roof++; tiles &= was >> 16 == now >> 16; }
                    }
                Check(walls > 20 && floor > 40 && roof > 40 && tiles && Pieces(g.Objects, -by) == house && g.Objects.All(map.Objects[0].Contains),
                    name + "a house moved by " + 2 * squares.x + ", " + 2 * squares.y + " hexes is the same piece by piece (" + walls + " walls, " + (g.Objects.Count - walls) + " other objects, floor " + floor + ", roof " + roof + ")");
                Check(Pieces(map.Objects[0].Where(o => !mine.Contains(o.Id)), Vector2Int.zero) == rest && map.Objects[0].Count == old.Objects[0].Count, name + "no object outside the selection moved or went away");
                List<int> hole = Enumerable.Range(0, 10000).Where(s => s % 100 >= x0 && s % 100 <= x1 && s / 100 >= y0 && s / 100 <= y1 && !g.Squares.Contains(s)).ToList();
                Check(hole.All(s => (map.Tiles[0][s] >> 16 & 0xFFF) <= 1) && !map.Objects[0].Any(o => mine.Contains(o.Id) && hole.Contains(HexShift.SquareOf(o.Tile))), name + "no wall and no roof stays at the old place");
                SaveBuildingShot(old, art, "group_" + map.Name.Substring(0, 4) + "_old", 2 * (99 - (x0 + x1) / 2), y0 + y1, 0.6f, true);
                SaveBuildingShot(map, art, "group_" + map.Name.Substring(0, 4) + "_hole", 2 * (99 - (x0 + x1) / 2), y0 + y1, 0.6f, false);
                SaveBuildingShot(map, art, "group_" + map.Name.Substring(0, 4) + "_new", 2 * (99 - (x0 + x1) / 2 + squares.x), y0 + y1 + 2 * squares.y, 0.6f, true);
                byte[] there = Bytes(map, db);
                hand.Call("MoveGroup", Vector2Int.zero, false);
                Check(Bytes(map, db).SequenceEqual(first), name + "moved there and back, the map file is the same byte for byte");
                hand.Undo();
                bool one = Bytes(hand.Map, db).SequenceEqual(there) && GroupOf(hand) != null && Pieces(GroupOf(hand).Objects, -by) == house;
                hand.Undo();
                bool two = Bytes(hand.Map, db).SequenceEqual(first) && !hand.Get<MapHistory>("history").CanUndo;
                hand.Call("UndoEdit", true);
                Check(one && two && Bytes(hand.Map, db).SequenceEqual(there), name + "each move is one Undo step, Redo brings it back, and the selection follows");
                // After Undo and Redo the selection still knows the ground it stands on.
                hand.Call("MoveGroup", Vector2Int.zero, false);
                Check(Bytes(hand.Map, db).SequenceEqual(first), name + "moving back works after Undo and Redo too");
            }
        }

        private static void TestPasteHouse(FalloutMap map, ProtoDatabase db, GameArt art, TileBlend blend)
        {
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("tileBlend", blend);
                Ticks(hand);
                // The whole of the big house with its people, and their scripts and inventories.
                hand.Call("SelectSquares", 38 * 100 + 27, 54 * 100 + 41, false, false);
                MapGroup g = GroupOf(hand);
                g.HoldsStart = true;
                byte[] before = Bytes(map, db);
                hand.Call("CopyGroup");
                string source = Pieces(g.Objects, Vector2Int.zero, false);
                int scripts = g.Objects.Sum(o => (o.Sid != -1 ? 1 : 0) + o.Inventory.Count(i => i.Item.Sid != -1)), carried = g.Objects.Sum(o => o.Inventory.Count);
                Check(Bytes(map, db).SequenceEqual(before) && hand.Status.Contains("player start is not copied"), "Copy changes nothing on the map, and says that the player start is not copied");

                // The same map, another elevation, and another map opened after it.
                FalloutMap other = FalloutMap.CreateNew("OTHER.MAP", FalloutGame.Fallout2);
                for (int round = 0; round < 3; round++)
                {
                    if (round == 1) hand.Set("activeElevation", 2);
                    if (round == 2) { hand.Set("activeElevation", 0); hand.Set("map", other); hand.Get<MapHistory>("history").Reset(other); }
                    FalloutMap now = hand.Map;
                    int level = hand.Get<int>("activeElevation"), start = now.EnteringTile, count = now.AllTopLevelObjects().Count();
                    if (round == 2) Check(GroupOf(hand) == null, "Another map starts with nothing selected");
                    byte[] was = Bytes(now, db);
                    hand.Call("StartPaste", hand.Get<GroupClip>("groupClip"));
                    hand.Call("PasteAt", BuildingGeometry.Tile(100, 40));
                    MapGroup p = GroupOf(hand);
                    Vector2Int by = p.Lift.By;
                    List<MapObject> all = now.AllObjectsRecursive().ToList();
                    // The maps of the game use some numbers twice, so only the copy is judged.
                    var fresh = new HashSet<MapObject>(p.Objects.Concat(p.Objects.SelectMany(o => o.Inventory).Select(i => i.Item)));
                    var taken = new HashSet<int>(all.Where(o => !fresh.Contains(o)).Select(o => o.Id));
                    List<int> sids = fresh.Where(o => o.Sid != -1).Select(o => o.Sid).ToList(), oldSids = all.Where(o => !fresh.Contains(o)).Select(o => o.Sid).ToList();
                    bool owned = p.Objects.All(o => o.Sid == -1 || now.FindScriptBySid(o.Sid)?.OwnerId == o.Id && now.FindScriptBySid(o.Sid).Index == o.ScriptIndex);
                    string where = round == 0 ? "same map" : round == 1 ? "another elevation" : "another map";
                    Check(scripts > 5 && carried > 5 && Pieces(p.Objects, -by, false) == source && p.Objects.All(o => o.Elevation == level) && now.EnteringTile == start && now.AllTopLevelObjects().Count() == count + p.Objects.Count,
                        "Paste, " + where + ": a clean copy of " + p.Objects.Count + " objects with " + carried + " carried stacks; the player start stays");
                    Check(fresh.Select(o => o.Id).Distinct().Count() == fresh.Count && !fresh.Any(o => taken.Contains(o.Id)) && sids.Count == scripts && sids.Distinct().Count() == sids.Count && !sids.Any(oldSids.Contains) && owned, "Paste, " + where + ": every object has its own number and every script its own record (" + scripts + " copied)");
                    FalloutMap again = FalloutMapIO.ReadBytes(Bytes(now, db), db.SubtypeOf);
                    Check(Pieces(again.Objects[level], Vector2Int.zero) == Pieces(now.Objects[level], Vector2Int.zero) && !MapValidator.Validate(now, CompatibilityOptions.Sfall, db).Any(i => i.Severity == IssueSeverity.Error), "Paste, " + where + ": the map saves, opens and passes the check");
                    if (round == 2)
                    {
                        SaveBuildingShot(now, art, "group_paste", 100, 40, 0.6f, true);
                        // Another go from the same place: the ground under the first try comes back.
                        hand.Call("DeleteGroup");
                        Check(now.Objects[0].Count == 0 && now.Scripts.All(l => l.Count == 0) && now.Tiles[0].All(v => v == MapConstants.EmptySquare), "Deleting a pasted house leaves an empty map, with no script behind");
                        hand.Undo();
                    }
                    hand.Undo();
                    if (round != 1) Check(Bytes(hand.Map, db).SequenceEqual(was), "Paste, " + where + ": one Undo takes it back");
                }
                hand.Set("map", FalloutMap.CreateNew("FO1.MAP", FalloutGame.Fallout1));
                hand.Call("StartPaste", hand.Get<GroupClip>("groupClip"));
                Check(hand.Get<GroupClip>("pasting") == null && hand.Get<string>("pendingModalMessage").Contains("two games"), "A copy from a Fallout 2 map is refused in a Fallout 1 map, with the reason");
                GroupGhost ghost = GroupGhost.Of(hand.Get<GroupClip>("groupClip"), art, true);
                Check(ghost.Picture != null && ghost.Picture.width > 300 && ghost.Picture.GetPixels32().Count(c => c.a > 0) > 20000, "The see-through picture of a copy is drawn");
                ghost.Dispose();
            }
        }

        private static void TestToolGroups(ProtoDatabase db, GameArt art)
        {
            const string pref = "OFFalloutEditor.Play.MoreTools";
            int kept = PlayerPrefs.GetInt(pref, 0);
            Type tools = typeof(FalloutMapPlayEditor).GetNestedType("ToolMode", BindingFlags.NonPublic);
            List<string> Names(string field)
            {
                var list = new List<string>();
                foreach (object g in (Array)typeof(FalloutMapPlayEditor).GetField(field, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))
                    foreach (object t in (Array)g.GetType().GetField("Item2").GetValue(g)) list.Add(t.ToString());
                return list;
            }
            List<string> front = Names("ToolGroups"), more = Names("MoreToolGroups");
            Check(front.Concat(more).OrderBy(s => s).SequenceEqual(Enum.GetNames(tools).Where(n => n != "Cave").OrderBy(s => s)) && front.Contains("Area") && front.Contains("Entrance") && front.Contains("ExitGrid"), "Build tab: every tool stands in one group, " + front.Count + " in front and " + more.Count + " under More tools");
            try
            {
                using (var hand = new EditorHand(FalloutMap.CreateNew("TOOLS.MAP", FalloutGame.Fallout2), db, art))
                {
                    void Tool(string name) { hand.Set("tool", Enum.Parse(tools, name)); }
                    bool Open() { return (bool)hand.Call("get_MoreToolsOpen"); }
                    hand.Call("SetMoreTools", false);
                    bool shut = !Open();
                    Tool("Roof");
                    bool itself = Open();
                    hand.Call("SetMoreTools", false);
                    bool put = !Open() && hand.Get<object>("tool").ToString() == "Select";
                    hand.Call("SetMoreTools", true);
                    hand.Set("moreTools", -1);
                    Check(shut && itself && put && Open(), "More tools opens by itself for a tool in it, closing it puts that tool away, and the choice is remembered");
                }
            }
            finally { PlayerPrefs.SetInt(pref, kept); }
        }
    }
}
