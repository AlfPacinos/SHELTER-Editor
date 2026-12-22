using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Select area: the odd cases. Missing elevations, Fallout 1, script areas, links, switched-off parts, whole maps.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void AreaTool(EditorHand hand) { hand.Set("tool", Enum.Parse(typeof(FalloutMapPlayEditor).GetNestedType("ToolMode", BindingFlags.NonPublic), "Area")); }

        private static int ZoneHex(MapScriptRecord zone) { return zone.BuiltTile & 0x03FFFFFF; }
        private static int ZoneLevel(MapScriptRecord zone) { return (int)((uint)zone.BuiltTile >> 29); }

        private static MapScriptRecord Zone(FalloutMap map, int tile, int level, int line)
        {
            List<MapScriptRecord> list = map.Scripts[(int)ScriptType.Spatial];
            var zone = new MapScriptRecord { Sid = (int)ScriptType.Spatial << 24 | list.Count, BuiltTile = PidUtil.PackBuiltTile(tile, level, 0), Radius = 3, Index = line };
            list.Add(zone);
            return zone;
        }

        private static void TestGroupsOdd(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            TestGroupNoLevel(db, art);
            TestGroupBox(db, art);
            TestGroupZonesAndLinks(db, art);
            TestGroupParts(db, art);
            foreach (FalloutGame game in new[] { FalloutGame.Fallout1, FalloutGame.Fallout2 }) TestGroupOtherGame(game, db, art);
            TestGroupWholeMap(vfs, db, art);
            foreach (string name in new[] { "KLAMALL.MAP", "ARTEMPLE.MAP" }) TestGroupMix(FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf), db, art);
        }

        private static void TestGroupNoLevel(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("LEVEL.MAP", FalloutGame.Fallout2);
            map.RemoveElevation(1);
            using (var hand = new EditorHand(map, db, art))
            {
                AreaTool(hand);
                hand.Set("activeElevation", 1);
                byte[] before = Bytes(map, db);
                string error = "";
                try
                {
                    hand.Call("GroupDown", 4040, BuildingGeometry.HexesOf(4040)[0], false, false); hand.Set("groupEnd", 4545); hand.Call("GroupUp");
                    hand.Call("GroupDown", 4242, BuildingGeometry.HexesOf(4242)[0], false, false); hand.Set("groupEnd", 4343); hand.Call("GroupUp");
                    foreach (string act in new[] { "CopyGroup", "TurnGroup", "DeleteGroup" }) hand.Call(act);
                    hand.Call("GroupKey", KeyCode.LeftArrow, false);
                }
                catch (TargetInvocationException e) { error = e.InnerException.GetType().Name; }
                Check(error == "" && !hand.Get<MapHistory>("history").CanUndo && Bytes(hand.Map, db).SequenceEqual(before), "Select area on an elevation that is not there does nothing " + error);
            }
        }

        private static void TestGroupBox(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("BOX.MAP", FalloutGame.Fallout2);
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                int home = BuildingGeometry.Tile(100, 60);
                // A container whose blockers are known only by their numbers.
                ProtoInfo box = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 1 && SceneryBlockers.Hexes(MapObjectFactory.CreateFromProto(map, p, home, 0, 0, false), db, art, out bool learned).Count > 1 && !learned);
                MapObject o = hand.Place(box, home);
                int own = SceneryBlockers.Of(map, o, db, art, out _).Count;
                for (int i = 0; i < 6; i++) o.Inventory.Add(new InventoryEntry { Quantity = 1, Item = MapObjectFactory.CreateFromProto(map, db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 3), 0, 0, 0, false) });
                hand.Call("MarkDirty"); hand.Call("CommitPendingEdit");
                hand.Call("SelectSquares", 25 * 100 + 40, 35 * 100 + 55, false, false);
                hand.Call("CopyGroup");
                hand.Call("StartPaste", hand.Get<GroupClip>("groupClip"));
                hand.Call("PasteAt", BuildingGeometry.Tile(60, 120));
                MapObject copy = GroupOf(hand).Objects.Single(x => x.Pid == box.Pid);
                Check(own > 1 && copy.Inventory.Count == 6 && SceneryBlockers.Of(map, copy, db, art, out _).Count == own, "A pasted full container still knows its " + own + " blockers (" + box.Name + ")");
            }
        }

        private static void TestGroupZonesAndLinks(ProtoDatabase db, GameArt art)
        {
            foreach (FalloutGame game in new[] { FalloutGame.Fallout2, FalloutGame.Fallout1 })
            {
                var map = FalloutMap.CreateNew("ZONES.MAP", game);
                map.MapIndex = 7;
                int old = BuildingGeometry.Tile(100, 60), away = BuildingGeometry.Tile(20, 150);
                MapScriptRecord zone = Zone(map, old, 0, 11), other = Zone(map, away, 0, 12);
                using (var hand = new EditorHand(map, db, art))
                {
                    Ticks(hand);
                    hand.Place(ByArt(db, art, "tree7"), old);
                    // Two links to the old place, one to the world map and one to nowhere.
                    MapObject Link(ProtoInfo p, int hex, int toMap, int to)
                    {
                        MapObject o = MapObjectFactory.CreateFromProto(map, p, hex, 0, 0, false);
                        string[] labels = ObjectLayouts.Labels(p.Pid, p.Subtype, map.Version);
                        int m = Array.IndexOf(labels, "Destination map"), t = Array.IndexOf(labels, "Destination built tile");
                        if (m >= 0) o.Data[m] = toMap;
                        o.Data[t >= 0 ? t : 2] = t >= 0 && to >= 0 ? PidUtil.PackBuiltTile(to, 0, 0) : to;
                        if (t < 0) o.Data[3] = 0;
                        map.Objects[0].Add(o);
                        return o;
                    }
                    ProtoInfo stairs = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 2 && p.Subtype == 1), ladder = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 2 && p.Subtype == 3), exit = db.Catalog.First(p => PidUtil.IsExitGrid(p.Pid));
                    Link(stairs, away + 5, 7, old); Link(stairs, away + 7, -1, old); Link(ladder, away + 10, 7, old); Link(exit, away + 15, 7, old);
                    Link(exit, away + 16, 8, old); Link(stairs, away + 6, 7, -1); Link(ladder, away + 11, 7, away);
                    hand.Call("MarkDirty"); hand.Call("CommitPendingEdit");
                    int square = HexShift.SquareOf(old);
                    hand.Call("SelectSquares", square, square, false, false);
                    string text = hand.Status;
                    Vector2Int by = HexShift.OfSquares(3, 5);
                    hand.Call("MoveGroup", by, false);
                    bool moved = ZoneHex(zone) == HexShift.Hex(old, by) && ZoneHex(other) == away;
                    Check(text.Contains("1 script area") && moved && hand.Status.Contains("4 exits, ladders or stairs still lead"), game + ": a script area moves with the objects in it, and exits, ladders and stairs to the old place are counted");
                    hand.Call("CopyGroup");
                    hand.Set("activeElevation", 1);
                    hand.Call("StartPaste", hand.Get<GroupClip>("groupClip"));
                    hand.Call("PasteAt", old);
                    List<MapScriptRecord> all = map.Scripts[(int)ScriptType.Spatial];
                    bool pasted = all.Count == 3 && all.Select(z => z.Sid).Distinct().Count() == 3 && all[2].Index == 11 && all[2].Radius == 3 && ZoneLevel(all[2]) == 1;
                    bool stays = ZoneHex(zone) == HexShift.Hex(old, by) && ZoneLevel(zone) == 0;
                    hand.Call("DeleteGroup");
                    Check(pasted && stays && all.Count == 2 && all.Contains(zone) && all.Contains(other), game + ": a pasted script area is one of its own, and Delete takes only that one");
                }
            }
        }

        private static void TestGroupParts(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("PARTS.MAP", FalloutGame.Fallout2);
            ProtoInfo wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3), tree = ByArt(db, art, "tree7");
            int square = 50 * 100 + 50, hex = BuildingGeometry.HexesOf(square)[0];
            map.SetTileArtId(0, square, false, 200, 0, false);
            map.SetTileArtId(0, square, true, 201, 0, false);
            using (var hand = new EditorHand(map, db, art))
            {
                AreaTool(hand);
                hand.Set("autoWallBlockers", false);
                MapObject w = hand.Place(wall, hex);
                byte[] before = Bytes(map, db);
                Ticks(hand, objects: false, roof: false);
                hand.Call("SelectSquares", square, square, false, false);
                hand.Call("CopyGroup");
                Check(hand.Status.Contains("floor on 1 square") && !hand.Status.Contains("wall") && !hand.Status.Contains("roof"), "Copy names only what is switched on: " + hand.Status);
                hand.Call("DeleteGroup");
                Check(!hand.Status.Contains("wall") && !hand.Status.Contains("roof") && map.Objects[0].Contains(w) && (map.Tiles[0][square] >> 16) == 201 && (map.Tiles[0][square] & 0xFFF) == 1, "Delete with only Floor on takes the floor and says so");
                hand.Undo();
                Ticks(hand, false, false, false);
                int steps = hand.Get<MapHistory>("history").UndoCount;
                hand.Call("SelectSquares", square, square, false, false);
                hand.Call("DeleteGroup");
                Check(Bytes(hand.Map, db).SequenceEqual(before) && hand.Get<MapHistory>("history").UndoCount == steps, "With nothing switched on Delete does nothing and makes no Undo step");

                // A turn onto a tree is told and shown; the start turns only with its tick.
                Ticks(hand, floor: false, roof: false);
                int man = BuildingGeometry.Tile(60, 60), next = HexShift.Hex(man, new Vector2Int(32 * 6, 0));
                MapObject a = hand.Place(tree, man), b = hand.Place(tree, next);
                hand.Call("SelectSquares", HexShift.SquareOf(man), HexShift.SquareOf(man), false, false);
                hand.Call("SelectSquares", HexShift.SquareOf(next), HexShift.SquareOf(next), true, false);
                int middle = GroupOf(hand).Pivot, goal = HexShift.Turn(a.Tile, middle);
                hand.Map.EnteringTile = man;
                GroupOf(hand).HoldsStart = true;
                MapObject inWay = hand.Place(tree, goal);
                hand.Set("groupMoveStart", false);
                hand.Call("TurnGroup");
                bool told = a.Tile == goal && hand.Status.Contains("It stands on 1 other object") && hand.Map.EnteringTile == man && !GroupOf(hand).HoldsStart && hand.Map.Objects[0].Contains(inWay);
                hand.Undo();
                hand.Set("groupMoveStart", true);
                hand.Call("TurnGroup");
                Check(told && hand.Map.EnteringTile == goal, "A turn onto another object says so and deletes nothing, and the player start turns only with its tick");

                // Delete must not reach an object picked before with another tool.
                hand.Call("SetGroup", new object[] { null });
                hand.Set("selectedObject", hand.Map.Objects[0][0]);
                Check((bool)hand.Call("GroupKey", KeyCode.Delete, false), "Delete with nothing selected stops at Select area");
            }
        }

        /// <summary>A yard with a table, a man with a gun, a wall and floor, copied inside maps of one game; then the other game's map is opened while a paste waits.</summary>
        private static void TestGroupOtherGame(FalloutGame game, ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("YARD.MAP", game);
            ProtoInfo man = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 1), gun = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 3), wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3);
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                for (int i = 0; i < 9; i++) map.SetTileArtId(0, (30 + i / 3) * 100 + 48 + i % 3, false, 200, 0, false);
                hand.Place(ByArt(db, art, "ltable1"), BuildingGeometry.Tile(100, 60));
                MapObject guard = hand.Place(man, BuildingGeometry.Tile(102, 64));
                guard.Inventory.Add(new InventoryEntry { Quantity = 1, Item = MapObjectFactory.CreateFromProto(map, gun, 0, 0, 0, false) });
                map.AttachObjectScript(guard, 5);
                hand.Place(wall, BuildingGeometry.Tile(98, 62));
                hand.Call("MarkDirty"); hand.Call("CommitPendingEdit");
                hand.Call("SelectSquares", 25 * 100 + 40, 35 * 100 + 55, false, false);
                string source = Pieces(GroupOf(hand).Objects, Vector2Int.zero, false);
                byte[] before = Bytes(map, db);
                hand.Call("CopyGroup");
                hand.Call("StartPaste", hand.Get<GroupClip>("groupClip"));
                hand.Call("PasteAt", BuildingGeometry.Tile(60, 130));
                MapGroup g = GroupOf(hand);
                FalloutMap again = FalloutMapIO.ReadBytes(Bytes(map, db), db.SubtypeOf);
                bool same = Pieces(g.Objects, -g.Lift.By, false) == source && again.Version == (game == FalloutGame.Fallout1 ? 19 : 20) && Pieces(again.Objects[0], Vector2Int.zero) == Pieces(map.Objects[0], Vector2Int.zero) && again.Scripts.Sum(l => l.Count) == 2 && again.Tiles[0].SequenceEqual(map.Tiles[0]);
                hand.Undo();
                Check(same && Bytes(hand.Map, db).SequenceEqual(before), game + ": copy and paste inside its own maps, saved and opened again");
                hand.Call("StartPaste", hand.Get<GroupClip>("groupClip"));
                FalloutMap other = FalloutMap.CreateNew("OTHER.MAP", game == FalloutGame.Fallout1 ? FalloutGame.Fallout2 : FalloutGame.Fallout1);
                hand.Set("map", other); hand.Get<MapHistory>("history").Reset(other);
                hand.Call("PasteAt", BuildingGeometry.Tile(60, 130));
                Check(other.Objects[0].Count == 0 && hand.Get<GroupClip>("pasting") == null, game + ": a paste that waits is refused when a map of the other game is opened");
            }
        }
    }
}
