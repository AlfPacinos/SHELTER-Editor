using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self test for "Pick on the map...": exit grids, ladders and stairs connected through the editor's own code.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestConnect(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            TestLinkWords(vfs, db);
            TestLinkLadders(vfs, db, art);
            TestLinkExits(vfs, db, art);
            TestLinkFollow(vfs, db, art);
            TestLinkCare(vfs, db, art);
        }

        private static FalloutMap TwoLevels(string name, ProtoDatabase db)
        {
            var map = FalloutMap.CreateNew(name, FalloutGame.Fallout2);
            map.EnteringTile = BuildingGeometry.Tile(20, 20);
            map.EnsureElevation(1);
            int floor = Array.FindIndex(db.TileNames, n => n != null && n.StartsWith("edg5000", StringComparison.OrdinalIgnoreCase));
            for (int e = 0; e < 2; e++) for (int s = 0; s < MapConstants.SquareCount; s++) map.SetTileArtId(e, s, false, floor, 0, false);
            return map;
        }

        private static MapLink LinkOf(MapObject o, ProtoDatabase db, FalloutMap map)
        {
            Check(MapLink.TryRead(o, db, map.Version, out MapLink l), "A connection can be read from 0x" + o.Pid.ToString("X8"));
            return l;
        }

        private static void PickLink(EditorHand hand, MapObject from, string file, int level, int hex, int turn = 3)
        {
            hand.Call("OpenLinkPick", from);
            hand.Call("ShowLinkMap", file);
            hand.Call("SetLinkLevel", level);
            var l = hand.Get<MapLink>("linkPicked");
            l.Hex = hex; l.Turn = turn;
            hand.Set("linkPicked", l);
        }

        private static void TestLinkWords(GameFileSystem vfs, ProtoDatabase db)
        {
            bool ok = true;
            foreach (int version in new[] { 19, 20 })
                foreach (int pid in new[] { 0x0200015C, 0x0200008B, 0x02000248, 0x05000010 })
                {
                    string[] labels = ObjectLayouts.Labels(pid, db.SubtypeOf(pid), version);
                    var o = new MapObject { Pid = pid, Data = new int[labels.Length] };
                    o.Data[0] = 77;
                    if (!MapLink.TryRead(o, db, version, out MapLink l)) { ok = false; continue; }
                    l.Map = 5; l.Hex = 20100; l.Level = 2; l.Turn = 4;
                    l.Write(o, version);
                    int At(string label) { int i = Array.IndexOf(labels, label); return i < 0 ? -99 : o.Data[i]; }
                    bool exit = PidUtil.IsExitGrid(pid);
                    ok &= o.Data[0] == 77 && At("Destination map") == (labels.Contains("Destination map") ? 5 : -99)
                        && (exit ? At("Destination tile") == 20100 && At("Destination elevation") == 2 && At("Destination rotation") == 4 : At("Destination built tile") == PidUtil.PackBuiltTile(20100, 2, 4));
                    ok &= MapLink.TryRead(o, db, version, out MapLink back) && back.Hex == 20100 && back.Level == 2 && back.Turn == 4;
                }
            Check(ok, "Connections: ladders, stairs and exit grids of both games keep map, hex, level and direction in the right data words");
            MapNumbers numbers = MapNumbers.Build(vfs);
            MapMusic list = MapMusic.Load(vfs);
            string unlisted = vfs.ListMapNames().FirstOrDefault(n => list.IndexOf(n) < 0);
            Check(numbers.FileFor(numbers.NumberOf("KLATOXCV.MAP")) == "KLATOXCV.MAP" && numbers.NumberOf("KLATOXCV.MAP") == list.IndexOf("KLATOXCV.MAP") && numbers.WhyNot("KLATOXCV.MAP") == null
                && numbers.WhyNot(numbers.FileFor(0)).Contains("map 0") && (unlisted == null || numbers.WhyNot(unlisted).Contains("no number")), "Connections: map numbers come from data\\maps.txt; map 0 and maps without a number are refused with a reason");
        }

        private static void TestLinkLadders(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            int top = BuildingGeometry.Tile(100, 100), below = BuildingGeometry.Tile(60, 80);
            foreach (int pid in new[] { 0x02000248, 0x0200008B, 0x0200015C, 0x02000164 })
                using (var hand = new EditorHand(TwoLevels("LINKTEST.MAP", db), db, art))
                {
                    hand.Set("gameFs", vfs);
                    MapObject ladder = hand.Place(db.ByPid[pid], top);
                    int steps = hand.Get<MapHistory>("history").UndoCount, count = hand.Map.Objects[1].Count;
                    PickLink(hand, ladder, null, 1, below);
                    hand.Call("ApplyLinkPick");
                    MapLink l = LinkOf(ladder, db, hand.Map);
                    List<MapObject> made = hand.Map.Objects[1].Where(o => MapLink.KindOf(o.Pid, db) != MapLink.LinkKind.None).ToList();
                    MapLink back = made.Count == 1 ? LinkOf(made[0], db, hand.Map) : default;
                    bool opposite = made.Count == 1 && (l.Kind == MapLink.LinkKind.Stairs ? back.Kind == l.Kind : back.Kind != l.Kind && back.Kind != MapLink.LinkKind.Stairs);
                    HashSet<int> closedDown = LinkBack.Closed(hand.Map, 1, db), closedUp = LinkBack.Closed(hand.Map, 0, db);
                    Check(l.Map <= 0 && l.Hex == below && l.Level == 1 && opposite && back.Map <= 0 && back.Level == 0 && LinkBack.Steps(back.Hex, top) <= 6 && LinkBack.Steps(made[0].Tile, below) <= 4
                        && !closedUp.Contains(back.Hex) && !closedDown.Contains(below), "Connections: " + db.ByPid[pid].Name + " 0x" + pid.ToString("X") + " leads down and gets its way back. " + hand.Status);
                    bool one = hand.Get<MapHistory>("history").UndoCount == steps + 1;
                    PickLink(hand, ladder, null, 1, below);
                    hand.Call("ApplyLinkPick");
                    bool notTwice = hand.Map.Objects[1].Count(o => MapLink.KindOf(o.Pid, db) != MapLink.LinkKind.None) == 1 && hand.Status.Contains("already");
                    hand.Undo(); hand.Undo();
                    Check(one && notTwice && hand.Map.Objects[1].Count == count && LinkOf(hand.Map.Objects[0].First(o => o.Id == ladder.Id), db, hand.Map).Nowhere, "Connections: one Undo takes back the target and the way back; a second pick adds nothing");
                    hand.Set("gameFs", null);
                }
            using (var hand = new EditorHand(TwoLevels("LINKTEST.MAP", db), db, art))
            {
                hand.Set("gameFs", vfs);
                MapObject down = hand.Place(db.ByPid[0x020000C5], top);
                hand.Set("activeElevation", 1);
                MapObject up = hand.Place(db.ByPid[0x0200008B], HexLattice.Step(below, LinkBack.Turns[5]));
                hand.Set("activeElevation", 0);
                PickLink(hand, down, null, 1, below);
                hand.Call("ApplyLinkPick");
                MapLink back = LinkOf(up, db, hand.Map);
                Check(back.Hex >= 0 && back.Level == 0 && hand.Map.Objects[1].Count(o => o.Pid == up.Pid) == 1, "Connections: a ladder that stands there and leads nowhere becomes the way back. " + hand.Status);
                PickLink(hand, down, null, 1, below);
                hand.Set("linkBack", false);
                hand.Map.RemoveObject(up);
                hand.Call("ApplyLinkPick");
                Check(!hand.Map.Objects[1].Any(o => MapLink.KindOf(o.Pid, db) != MapLink.LinkKind.None), "Connections: without Make the way back nothing is added");
                hand.Set("gameFs", null);
            }
        }

        private static void TestLinkExits(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            MapNumbers numbers = MapNumbers.Build(vfs);
            int number = numbers.NumberOf("KLATOXCV.MAP"), other = numbers.NumberOf("DENBUS1.MAP");
            using (var hand = new EditorHand(TwoLevels("KLATOXCV.MAP", db), db, art))
            {
                hand.Set("gameFs", vfs);
                hand.Call("PlaceExitGrids", Enumerable.Range(0, 6).Select(i => BuildingGeometry.Tile(100, 90 + i)).ToList());
                hand.Call("PlaceExitGrids", new List<int> { BuildingGeometry.Tile(140, 90) });
                hand.Call("CommitPendingEdit");
                List<MapObject> grids = hand.Map.Objects[0].ToList();
                MapObject far = grids.Last();
                int goal = BuildingGeometry.Tile(60, 60), steps = hand.Get<MapHistory>("history").UndoCount;
                PickLink(hand, grids[2], null, 1, goal, 1);
                hand.Call("ApplyLinkPick");
                bool all = grids.Take(6).All(g => g.Data[1] == number && g.Data[2] == goal && g.Data[3] == 1 && g.Data[4] == 1) && far.Data[1] == -2;
                List<MapObject> made = hand.Map.Objects[1].Where(o => PidUtil.IsExitGrid(o.Pid)).ToList();
                bool back = made.Count == 5 && made.All(g => g.Data[1] == number && g.Data[3] == 0 && LinkBack.Steps(g.Tile, goal) >= 2 && LinkBack.Steps(g.Tile, goal) <= 8)
                    && made.Select(g => g.Data[2]).Distinct().Count() == 1 && grids.All(g => LinkBack.Steps(g.Tile, made[0].Data[2]) >= 3) && grids.Any(g => LinkBack.Steps(g.Tile, made[0].Data[2]) <= 8);
                Check(all && back && hand.Get<MapHistory>("history").UndoCount == steps + 1, "Connections: six touching exit grids get one target, a lone one keeps its own, and a line of grids leads back, in one Undo step. " + hand.Status);

                PickLink(hand, grids[0], "DENBUS1.MAP", 0, 20100, 2);
                hand.Set("linkGroup", false);
                hand.Call("ApplyLinkPick");
                Check(grids[0].Data[1] == other && grids[0].Data[2] == 20100 && grids[0].Data[4] == 2 && grids[1].Data[1] == number && hand.Status.Contains("Leads to DENBUS1.MAP, hex 20100, elevation 0.") && hand.Status.Contains("way back is set in DENBUS1.MAP"),
                    "Connections: one exit grid leads to another map, and the status says how to set the way back. " + hand.Status);
                hand.Call("OpenLinkPick", grids[0]);
                MapLink again = hand.Get<MapLink>("linkPicked");
                Check(hand.Get<string>("linkFile") == "DENBUS1.MAP" && again.Hex == 20100 && again.Turn == 2, "Connections: the pick view opens on the target the exit grid has now");
                hand.Call("ShowLinkMap", numbers.FileFor(0));
                Check(hand.Get<string>("linkNote").Contains("map 0") && hand.Get<string>("linkFile") == "DENBUS1.MAP", "Connections: a map that cannot be a target is refused and the choice stays");
                hand.Set("linkToWorld", true);
                hand.Call("ApplyLinkPick");
                Check(grids[0].Data[1] == -2 && grids[0].Data[2] == -1 && grids[1].Data[1] == number && hand.Status.Contains("world map"), "Connections: an exit grid can lead to the world map");

                // Warnings, and the settings of the tool.
                int wallHex = BuildingGeometry.Tile(70, 70);
                hand.Map.Objects[1].Add(MapObjectFactory.CreateFromProto(hand.Map, SceneryBlockers.SeeThroughProto(db), wallHex, 1, 0, false));
                PickLink(hand, null, null, 1, wallHex);
                bool blocked = ((List<string>)hand.Call("LinkWarnings")).Any(w => w.Contains("blocked"));
                PickLink(hand, null, null, 1, made[0].Tile);
                bool onGrid = ((List<string>)hand.Call("LinkWarnings")).Any(w => w.Contains("exit grid"));
                PickLink(hand, null, null, 1, goal);
                bool clean = ((List<string>)hand.Call("LinkWarnings")).Count == 0;
                hand.Call("ApplyLinkPick");
                Check(blocked && onGrid && clean, "Connections: a blocked hex and an exit grid under the arrival are warned about, a free hex is not");
                Check(hand.Get<int>("exitMap") == number && hand.Get<int>("exitTile") == goal && hand.Get<int>("exitElevation") == 1, "Connections: the Exit grids tool takes the picked place for new exit grids. " + hand.Status);
                hand.Map.Name = "NOTLIST.MAP";
                PickLink(hand, grids[1], null, 1, goal);
                string why = (string)hand.Call("LinkMissing");
                PickLink(hand, grids[1], null, 1, -1);
                Check(why != null && why.Contains("no number") && hand.Call("LinkMissing") != null, "Connections: exit grids cannot lead to an open map without a number, and Done says why");
                hand.Set("gameFs", null);
            }
        }

        private static void TestLinkFollow(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            using (var hand = new EditorHand(TwoLevels("KLATOXCV.MAP", db), db, art))
            {
                hand.Set("gameFs", vfs);
                int top = BuildingGeometry.Tile(100, 100), below = BuildingGeometry.Tile(60, 80);
                MapObject stairs = hand.Place(db.ByPid[0x0200015C], top);
                bool nowhere = (bool)hand.Call("FollowFrom", top) && hand.Status.Contains("nowhere") && hand.Get<int>("activeElevation") == 0;
                PickLink(hand, stairs, null, 1, below);
                hand.Call("ApplyLinkPick");
                bool here = (bool)hand.Call("FollowFrom", top) && hand.Get<int>("activeElevation") == 1;
                hand.Set("activeElevation", 0);
                bool empty = !(bool)hand.Call("FollowFrom", BuildingGeometry.Tile(30, 30));
                Check(nowhere && here && empty, "Connections: a double click follows stairs on this map; stairs without a target say so. " + hand.Status);
                PickLink(hand, stairs, "DENBUS1.MAP", 0, 20100);
                hand.Call("ApplyLinkPick");
                FalloutMap mine = hand.Map;
                hand.Call("AddActiveTab");
                hand.Call("FollowFrom", top);
                var tabs = hand.Get<List<MapTab>>("mapTabs");
                bool kept = tabs.Count == 2 && tabs[0].Map == mine && tabs[0].Dirty;
                foreach (MapTab t in tabs) t.Dirty = false;
                Check(kept && hand.Map != mine && hand.Map.Name.Equals("DENBUS1.MAP", StringComparison.OrdinalIgnoreCase) && hand.Status.Contains("hex 20100") && hand.Status.Contains("It comes from KLATOXCV.MAP"), "Connections: following to another map asks about unsaved work first, then opens it there. " + hand.Status);
                hand.Set("gameFs", null);
            }
        }
    }
}
