using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Select area: the ground of the hole, moves by one hex, turning, adding and taking away, keys.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGroupGround(ProtoDatabase db, GameArt art, TileBlend blend)
        {
            int wood = Array.FindIndex(db.TileNames, n => (n ?? "").StartsWith("brn1000")), road = Array.FindIndex(db.TileNames, n => (n ?? "").StartsWith("road02"));
            ProtoInfo wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3 && WallBlockers.WantsBlockers(p));
            // A floor of 6 x 5 squares with one wall on it, on: lined-up sand, a moved sand block, one tile, a mix, nothing.
            string[] grounds = { "sand", "moved sand", "one tile", "a mix", "nothing" };
            for (int k = 0; k < grounds.Length; k++)
            {
                var map = FalloutMap.CreateNew("GROUND.MAP", FalloutGame.Fallout2);
                int Ground(int s) { return k == 0 ? blend.Sand.TileAt(s, (0, 0)) : k == 1 ? blend.Sand.TileAt(s, (3, 7)) : k == 2 ? road : k == 3 ? (s % 2 == 0 ? road : wood) : MapConstants.NoTile; }
                for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, Ground(s), 0, false);
                uint[] plain = (uint[])map.Tiles[0].Clone();
                int[] house = Enumerable.Range(0, 30).Select(i => (40 + i / 6) * 100 + 40 + i % 6).ToArray();
                foreach (int s in house) map.SetTileArtId(0, s, false, k == 2 ? wood : k == 3 ? 200 : wood, 0, false);
                map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, wall, BuildingGeometry.HexesOf(house[8])[1], 0, 0, false));
                byte[] before = Bytes(map, db);
                using (var hand = new EditorHand(map, db, art))
                {
                    hand.Set("tileBlend", blend);
                    Ticks(hand);
                    // The box is two squares wider than the floor on every side.
                    hand.Call("SelectSquares", 38 * 100 + 38, 46 * 100 + 47, false, false);
                    hand.Call("MoveGroup", HexShift.OfSquares(13, 4), false);
                    bool there = house.All(s => (map.Tiles[0][HexShift.Square(s, 13, 4)] & 0xFFF) == (k == 3 ? 200 : wood));
                    var now = new HashSet<int>(house.Select(s => HexShift.Square(s, 13, 4)));
                    bool Same(int s) { return map.Tiles[0][s] == plain[s]; }
                    bool hole = k == 3 ? house.All(s => (map.Tiles[0][s] & 0xFFF) == MapConstants.NoTile) : house.All(Same);
                    // On a mix the ground in the box is not plain, so it goes along and leaves a hole.
                    bool rest = k == 3 || Enumerable.Range(0, 10000).Where(s => !now.Contains(s)).All(Same);
                    Check(there && hole && rest, "Moving a house on " + grounds[k] + ": " + (k == 3 ? "the hole stays empty" : k == 4 ? "the old place is empty" : "the hole gets that ground, and no seam shows around the new place"));
                    if (k == 1) SaveBuildingShot(map, art, "group_sand", 2 * (99 - 42) + 13, 88, 0.7f, false);
                    if (k != 0) continue;
                    hand.Undo();
                    Ticks(hand, leave: true);
                    hand.Call("MoveGroup", HexShift.OfSquares(13, 4), false);
                    bool both = house.All(s => (hand.Map.Tiles[0][s] & 0xFFF) == wood && (hand.Map.Tiles[0][HexShift.Square(s, 13, 4)] & 0xFFF) == wood);
                    hand.Undo();
                    Ticks(hand);
                    hand.Call("DeleteGroup");
                    bool gone = hand.Map.Objects[0].Count == 0 && hand.Map.Tiles[0].SequenceEqual(plain);
                    hand.Undo();
                    Check(both && gone && Bytes(hand.Map, db).SequenceEqual(before), "Leave floor behind keeps the floor at both places; Delete gives the ground back; Undo restores the map");
                    // Off the map: the house stops at the edge, whole.
                    hand.Call("MoveGroup", HexShift.OfSquares(500, -500), false);
                    MapGroup g = GroupOf(hand);
                    Check(house.All(s => (hand.Map.Tiles[0][s] & 0xFFF) != wood) && hand.Map.Tiles[0].Count(v => (v & 0xFFF) == wood) == 30 && g.Objects[0].Tile >= 0, "A move past the edge of the map stops at the edge, with nothing lost");
                }
            }
        }

        private static void TestGroupHexes(ProtoDatabase db, GameArt art)
        {
            ProtoInfo table = ByArt(db, art, "ltable1"), tree = ByArt(db, art, "tree7");
            var map = FalloutMap.CreateNew("HEXES.MAP", FalloutGame.Fallout2);
            map.EnteringTile = BuildingGeometry.Tile(100, 100);
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                MapObject t = hand.Place(table, BuildingGeometry.Tile(100, 60)), far = hand.Place(tree, BuildingGeometry.Tile(120, 60));
                HashSet<int> shape = BlockerHexes(map, db);
                byte[] before = Bytes(map, db);
                int square = HexShift.SquareOf(t.Tile);
                hand.Call("SelectSquares", square, square, false, false);
                MapGroup g = GroupOf(hand);
                Check(shape.Count >= 6 && g.Objects.Count == shape.Count + 1, "A box over the middle of a table takes all its " + shape.Count + " blockers along, also those outside the box");
                hand.Set("tool", Enum.Parse(typeof(FalloutMapPlayEditor).GetNestedType("ToolMode", System.Reflection.BindingFlags.NonPublic), "Area"));
                // One hex: the shape on screen must stay, on even and odd columns.
                hand.Call("GroupKey", KeyCode.RightArrow, false);
                var step = new Vector2Int(32, 0);
                bool right = t.Tile == HexShift.Hex(BuildingGeometry.Tile(100, 60), step) && BlockerHexes(map, db).SetEquals(shape.Select(h => HexShift.Hex(h, step))) && BlockerHexes(map, db).SetEquals(SceneryBlockers.Hexes(t, db, art, out _));
                foreach (KeyCode key in new[] { KeyCode.DownArrow, KeyCode.DownArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.UpArrow, KeyCode.UpArrow, KeyCode.UpArrow }) hand.Call("GroupKey", key, false);
                Check(right && Bytes(map, db).SequenceEqual(before), "Arrow keys move loose objects by one hex with their blockers in shape, and the way back ends at the start");
                hand.Undo();
                Check(Bytes(hand.Map, db).SequenceEqual(before) && GroupOf(hand) != null, "Quick arrow keys join into one Undo step");

                // Onto the tree: it is shown, and stays when the table goes on.
                g = GroupOf(hand);
                hand.Call("MoveGroup", HexShift.Between(BuildingGeometry.Tile(100, 60), BuildingGeometry.Tile(120, 60)), false);
                bool told = hand.Status.Contains("It stands on 1 other object");
                hand.Call("MoveGroup", HexShift.OfSquares(0, 20), false);
                Check(told && GroupOf(hand).Objects.All(o => o.Pid != tree.Pid) && hand.Map.Objects[0].Single(o => o.Pid == tree.Pid).Tile == far.Tile, "Landing on a tree says so, deletes nothing, and the tree does not come along later");

                // Shift adds, Ctrl takes away, a deleted object leaves the selection.
                int treeSquare = HexShift.SquareOf(far.Tile);
                hand.Call("SelectSquares", treeSquare, treeSquare, true, false);
                int with = GroupOf(hand).Objects.Count;
                hand.Call("SelectSquares", treeSquare, treeSquare, false, true);
                int without = GroupOf(hand).Objects.Count;
                hand.Call("SelectSquares", treeSquare, treeSquare, true, false);
                hand.Delete(hand.Map.Objects[0].Single(o => o.Pid == tree.Pid));
                Check(with == without + 1 && GroupOf(hand).Objects.Count == without, "Shift adds to the selection, Ctrl takes away, and a deleted object leaves it");

                // The start moves only with the tick.
                int start = hand.Map.EnteringTile, home = HexShift.SquareOf(start);
                hand.Set("groupMoveStart", false);
                hand.Call("SelectSquares", home, home, true, false);
                hand.Call("MoveGroup", new Vector2Int(32, 0), false);
                bool stays = hand.Map.EnteringTile == start && !GroupOf(hand).HoldsStart;
                hand.Undo();
                hand.Set("groupMoveStart", true);
                hand.Call("MoveGroup", new Vector2Int(32, 0), false);
                Check(stays && hand.Map.EnteringTile == HexShift.Hex(start, new Vector2Int(32, 0)), "The player start moves only when its tick is on");
            }
        }

        private static void TestGroupTurn(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("TURN.MAP", FalloutGame.Fallout2);
            ProtoInfo man = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 1), gun = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 3), wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3);
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                hand.Set("placeRotation", 1);
                MapObject a = hand.Place(man, BuildingGeometry.Tile(100, 60)), t = hand.Place(ByArt(db, art, "ltable1"), BuildingGeometry.Tile(107, 63));
                hand.Place(gun, BuildingGeometry.Tile(103, 58));
                string before = Pieces(map.Objects[0].Where(o => !BuildingTemplate.IsBlocker(db, o.Pid)), Vector2Int.zero);
                int blockers = BlockerHexes(map, db).Count;
                hand.Call("SelectSquares", 25 * 100 + 40, 35 * 100 + 55, false, false);
                int middle = GroupOf(hand).Pivot;
                Vector2Int was = HexShift.Between(middle, a.Tile);
                hand.Call("TurnGroup");
                hand.Call("CommitPendingEdit");
                Vector2Int now = HexShift.Between(middle, a.Tile);
                // 60 degrees on the hex grid, where a row is 12 high and a step 32 wide.
                float Angle(Vector2Int v) { return Mathf.Atan2(v.y / 12f * Mathf.Sqrt(3f) / 2f, v.x / 32f) * Mathf.Rad2Deg; }
                bool sixty = Mathf.Abs(Mathf.DeltaAngle(Angle(was), Angle(now)) - 60f) < 0.5f && a.Rotation == 2;
                bool fits = BlockerHexes(map, db).SetEquals(SceneryBlockers.Hexes(t, db, art, out _)) && BlockerHexes(map, db).Count == blockers;
                for (int i = 0; i < 5; i++) hand.Call("TurnGroup");
                Check(sixty && fits && Pieces(map.Objects[0].Where(o => !BuildingTemplate.IsBlocker(db, o.Pid)), Vector2Int.zero) == before && BlockerHexes(map, db).Count == blockers,
                    "Turn moves people, scenery and items by 60 degrees around the middle, tables keep blockers in their own shape, and six turns end at the start");
                hand.Place(wall, BuildingGeometry.Tile(101, 61));
                hand.Call("SelectSquares", 25 * 100 + 40, 35 * 100 + 55, false, false);
                byte[] same = Bytes(map, db);
                hand.Call("TurnGroup");
                bool walls = hand.Get<string>("pendingModalMessage").Contains("Walls have one fixed picture") && Bytes(map, db).SequenceEqual(same);
                hand.Undo();
                hand.Map.SetTileArtId(0, 30 * 100 + 48, false, 300, 0, false);
                hand.Call("SelectSquares", 25 * 100 + 40, 35 * 100 + 55, false, false);
                hand.Call("TurnGroup");
                Check(walls && hand.Get<string>("pendingModalMessage").Contains("Floors and roofs have fixed pictures"), "A selection with walls or floor does not turn, and the editor says why");
            }
        }

        private static void TestGroupKeys(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("KEYS.MAP", FalloutGame.Fallout2);
            Type tools = typeof(FalloutMapPlayEditor).GetNestedType("ToolMode", System.Reflection.BindingFlags.NonPublic);
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                bool Key(KeyCode k, bool ctrl = false) { return (bool)hand.Call("GroupKey", k, ctrl); }
                MapObject o = hand.Place(ByArt(db, art, "tree7"), BuildingGeometry.Tile(100, 60));
                int square = HexShift.SquareOf(o.Tile);
                bool idle = !Key(KeyCode.Delete) && !Key(KeyCode.V, true) && !Key(KeyCode.LeftArrow);
                hand.Set("tool", Enum.Parse(tools, "Area"));
                // The mouse: a box, then a drag inside it.
                hand.Call("GroupDown", square + 202, o.Tile, false, false);
                hand.Set("groupEnd", square - 202);
                hand.Call("GroupUp");
                bool picked = GroupOf(hand).Objects.Single() == o && GroupOf(hand).Squares.Count == 25;
                int goal = HexShift.Hex(o.Tile, new Vector2Int(-32 * 3, 0)), first = o.Tile;
                hand.Call("GroupDown", square, o.Tile, false, false);
                hand.Set("groupHexEnd", goal);
                hand.Call("GroupUp");
                bool dragged = o.Tile == goal;
                Check(idle && picked && dragged, "The mouse draws a box and drags what is in it; without the tool its keys do nothing");
                bool copied = Key(KeyCode.C, true) && Key(KeyCode.V, true) && hand.Get<GroupClip>("pasting") != null;
                bool stopped = Key(KeyCode.Escape) && hand.Get<GroupClip>("pasting") == null && map.Objects[0].Count == 1;
                bool twice = Key(KeyCode.D, true);
                hand.Call("GroupDown", square, first, false, false);
                twice &= map.Objects[0].Count == 2 && map.Objects[0].Select(x => x.Id).Distinct().Count() == 2 && GroupOf(hand).Objects.Single() == map.Objects[0][1];
                bool deleted = Key(KeyCode.Delete) && map.Objects[0].Single() == o && GroupOf(hand) == null;
                Check(copied && stopped && twice && deleted, "Ctrl+C, Ctrl+V, Esc, Ctrl+D and Delete work on the selection");
            }
            HelpBook book = HelpBook.Load(Path.Combine(Application.dataPath, "OFFalloutEditor", "Help", "HowToUse.md"));
            Check(book.Find("selectarea") != null, "Help: Select area has its own page for F1");
        }
    }
}
