using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self test for connections: what must not go wrong around them.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestLinkCare(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            TestLinkArrivals(vfs, db, art);
            TestLinkModule(db, art);
            TestLinkFallout1(db, art);
            TestLinkUnchanged(vfs, db, art);
        }

        /// <summary>The way back must not stand where the player appears.</summary>
        private static void TestLinkArrivals(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            int top = BuildingGeometry.Tile(100, 100), below = BuildingGeometry.Tile(60, 80), gridStart = -1, gridOther = -1, gridTwo = -1;
            foreach (bool guarded in new[] { false, true })
                using (var hand = new EditorHand(TwoLevels("KLATOXCV.MAP", db), db, art))
                {
                    hand.Set("gameFs", vfs);
                    MapObject other = null;
                    if (guarded)
                    {
                        hand.Map.EnteringTile = gridStart; hand.Map.EnteringElevation = 1;
                        other = hand.Place(db.ByPid[0x02000248], BuildingGeometry.Tile(150, 150));
                        new MapLink { Kind = MapLink.LinkKind.LadderDown, HasMap = true, Map = 0, Hex = gridOther, Level = 1, Turn = 3 }.Write(other, hand.Map.Version);
                    }
                    hand.Call("PlaceExitGrids", Enumerable.Range(0, 6).Select(i => BuildingGeometry.Tile(100, 90 + i)).ToList());
                    hand.Call("CommitPendingEdit");
                    PickLink(hand, hand.Map.Objects[0].First(o => PidUtil.IsExitGrid(o.Pid)), null, 1, below);
                    hand.Call("ApplyLinkPick");
                    List<int> line = hand.Map.Objects[1].Where(o => PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile).ToList();
                    if (!guarded) { gridStart = line[2]; gridOther = line[1]; gridTwo = line.Count; }
                    else Check(gridTwo == 5 && line.Count > 0 && !line.Contains(gridStart) && !line.Contains(gridOther), "Connections: new exit grids do not lie on the player start or where another ladder arrives. " + hand.Status);
                    hand.Set("gameFs", null);
                }
            int spot = -1;
            foreach (bool guarded in new[] { false, true })
                using (var hand = new EditorHand(TwoLevels("LINKTEST.MAP", db), db, art))
                {
                    if (guarded) { hand.Map.EnteringTile = spot; hand.Map.EnteringElevation = 1; }
                    PickLink(hand, hand.Place(db.ByPid[0x02000248], top), null, 1, below);
                    hand.Call("ApplyLinkPick");
                    int now = hand.Map.Objects[1].First(o => MapLink.KindOf(o.Pid, db) == MapLink.LinkKind.LadderUp).Tile;
                    if (!guarded) spot = now;
                    else Check(now != spot && !LinkBack.Closed(hand.Map, 1, db).Contains(spot), "Connections: a new ladder does not stand on the player start, also without a game folder. " + hand.Status);
                }
        }

        private static void TestLinkModule(ProtoDatabase db, GameArt art)
        {
            int top = BuildingGeometry.Tile(100, 100);
            using (var hand = new EditorHand(TwoLevels("LINKTEST.MAP", db), db, art))
            {
                MapObject ladder = hand.Place(db.ByPid[0x02000248], top);
                new MapLink { Kind = MapLink.LinkKind.LadderDown, HasMap = true, Map = 5, Hex = 20100 }.Write(ladder, hand.Map.Version);
                FieldInfo module = typeof(FalloutMapPlayEditor).GetField("moduleEdit", BindingFlags.NonPublic | BindingFlags.Instance);
                hand.Set("moduleEdit", Activator.CreateInstance(module.FieldType, true));
                hand.Set("dirty", true);
                bool stays = !(bool)hand.Call("FollowFrom", top) && !hand.Get<bool>("hasPendingModal");
                hand.Set("moduleEdit", null);
                Check(stays && (bool)hand.Call("FollowFrom", top), "Connections: a double click in a cave module does not try to leave it");
            }
        }

        private static void TestLinkFallout1(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("OLD.MAP", FalloutGame.Fallout1);
            map.EnsureElevation(2);
            int top = BuildingGeometry.Tile(100, 100), below = BuildingGeometry.Tile(60, 80);
            using (var hand = new EditorHand(map, db, art))
            {
                MapObject ladder = hand.Place(db.ByPid[0x02000248], top);
                PickLink(hand, ladder, null, 2, below);
                bool refused = ((string)hand.Call("LinkMapProblem", "ANY.MAP")).Contains("Fallout 1");
                hand.Call("ApplyLinkPick");
                MapObject back = hand.Map.Objects[2].FirstOrDefault(o => MapLink.KindOf(o.Pid, db) == MapLink.LinkKind.LadderUp);
                Check(map.Version == 19 && refused && ladder.Data.Length == 2 && ladder.Data[1] == PidUtil.PackBuiltTile(below, 2, 3) && back != null && back.Data.Length == 2 && LinkOf(back, db, hand.Map).Level == 0 && !hand.Map.HasElevation(1),
                    "Connections: a Fallout 1 ladder leads to elevation 2 of a map without elevation 1, and back. " + hand.Status);
            }
        }

        /// <summary>Opening the view and clicking Done at once must not change where an original connection leads.</summary>
        private static void TestLinkUnchanged(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            int tried = 0;
            var wrong = new List<string>();
            foreach (string name in new[] { "KLATOXCV.MAP", "DENBUS1.MAP", "NAVARRO.MAP", "EPAX.MAP" }.Where(n => vfs.ListMapNames().Contains(n, StringComparer.OrdinalIgnoreCase)))
                using (var hand = new EditorHand(FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf), db, art))
                {
                    hand.Set("gameFs", vfs); hand.Set("linkBack", false); hand.Set("linkGroup", false);
                    int own = (int)hand.Call("OwnNumber");
                    var seen = new HashSet<string>();
                    foreach (MapObject o in hand.Map.AllTopLevelObjects().ToList())
                    {
                        if (!MapLink.TryRead(o, db, hand.Map.Version, out MapLink l) || !seen.Add(l.Kind + "," + l.Map + "," + l.Hex)) continue;
                        hand.Call("OpenLinkPick", o);
                        if (hand.Call("LinkMissing") != null) { hand.Call("CloseLinkPick"); continue; }
                        hand.Call("ApplyLinkPick");
                        tried++;
                        MapLink n = LinkOf(o, db, hand.Map);
                        bool same = l.ToWorld ? n.ToWorld : n.Hex == l.Hex && n.Level == l.Level && n.Turn == l.Turn && (n.Map == l.Map || (n.StaysOn(own) && l.StaysOn(own)));
                        if (!same) wrong.Add(name + " " + o.Tile);
                    }
                    hand.Set("gameFs", null);
                }
            Check(tried > 0 && wrong.Count == 0, "Connections: opening the view and clicking Done keeps the target of " + tried + " original connections. " + string.Join(", ", wrong));
        }
    }
}
