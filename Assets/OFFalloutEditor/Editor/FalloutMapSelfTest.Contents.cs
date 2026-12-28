using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Contents window, the map tabs with their recovery copies, stamps, Find text and the prototype cache.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestContentsAndTabs(string game)
        {
            if (!Directory.Exists(game)) { Lines.Add("SKIP: contents and tabs, no game"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game))
            {
                ProtoDatabase db = ProtoDatabase.Load(fs);
                TestProtoCache(fs, db);
                TestContents(db, new GameArt(fs));
                TestGameEdges(db, new GameArt(fs));
                TestStampFiles(fs, db, new GameArt(fs));
                TestPieces(fs, db, new GameArt(fs));
                TestTownLabel(fs, new GameArt(fs));
                TestSpray(db, new GameArt(fs));
                TestNewScenery(fs, db, new GameArt(fs));
                TestCritterExtras(fs, db, new GameArt(fs));
                TestOrigins();
                TestMenuArt(fs, db, new GameArt(fs));
                TestStripOrigin(fs, db, new GameArt(fs));
                TestTabRecovery(db, new GameArt(fs));
                TestTabMouse(db, new GameArt(fs));
                TestManyTabs(db, new GameArt(fs));
                TestFindInMaps(fs, db, new GameArt(fs));
                TestKeep(fs, db, new GameArt(fs));
                TestLearnCache(fs, db);
            }
        }

        /// <summary>What comes out of the cache is the same as what was read, field by field, so a new field cannot be forgotten.</summary>
        private static void TestProtoCache(GameFileSystem fs, ProtoDatabase db)
        {
            ProtoCache.Save(fs, db);
            bool read = ProtoCache.TryLoad(fs, out ProtoDatabase kept);
            var wrong = new List<string>();
            if (read)
                foreach (System.Reflection.FieldInfo f in typeof(ProtoInfo).GetFields())
                {
                    int n = db.Catalog.Count(p => !kept.ByPid.TryGetValue(p.Pid, out ProtoInfo k) || !Equals(f.GetValue(p) ?? "", f.GetValue(k) ?? ""));
                    if (n > 0) wrong.Add(f.Name + " " + n);
                }
            Check(read && wrong.Count == 0 && kept.Catalog.Count == db.Catalog.Count && db.Catalog.Any(p => p.WeaponLook > 0), "Prototype cache: all " + db.Catalog.Count + " prototypes come back with every field" + (wrong.Count > 0 ? " WRONG: " + string.Join(", ", wrong) : ""));
        }

        private static void TestContents(ProtoDatabase db, GameArt art)
        {
            FalloutMap map = FalloutMap.CreateNew("BOX.MAP", FalloutGame.Fallout2);
            ProtoInfo box = InventorySorter.PickDefaultContainer(db), stim = db.Catalog.First(p => p.Name == "Stimpak"), bag = InventorySorter.ContainerProtos(db).First(p => p.Name == "Bag");
            using (var hand = new EditorHand(map, db, art))
            {
                MapObject locker = hand.Place(box, BuildingGeometry.Tile(100, 100)), table = hand.Place(ByArt(db, art, "ltable1"), BuildingGeometry.Tile(110, 110));
                bool closed = !(bool)hand.Call("OpenContents", Vector2.zero) && !hand.Get<bool>("contentsOpen");
                MapObjectFactory.AddInventoryItem(map, locker, stim, 3);
                MapObjectFactory.AddInventoryItem(map, locker, bag, 1);
                MapObject inner = locker.Inventory[1].Item;
                MapObjectFactory.AddInventoryItem(map, inner, stim, 2);
                hand.Set("dirty", true); hand.Get<MapHistory>("history").Commit(map, hand.Get<List<EdgeBlock>>("edges"));
                hand.Set("selectedObject", locker);
                bool open = (bool)hand.Call("OpenContents", Vector2.zero) && hand.Call("ContentsOwner") == locker;
                hand.Get<List<MapObject>>("contentsInside").Add(inner);
                bool nested = hand.Call("ContentsOwner") == inner && inner.Inventory[0].Quantity == 2;
                locker.Inventory.RemoveAt(1);
                bool back = hand.Call("ContentsOwner") == locker;
                hand.Set("selectedObject", table);
                bool gone = hand.Call("ContentsOwner") == null;
                hand.Set("selectedObject", locker);
                hand.Undo();
                var after = hand.Call("ContentsOwner") as MapObject;
                Check(closed && open && nested && back && gone, "Contents: opens for a container, not for a table; a bag inside opens too; it closes when something else is selected");
                Check(after == null || hand.Map.AllTopLevelObjects().Contains(after), "Contents: after Undo it shows the object of the map that is open, not an old copy");
            }
        }

        /// <summary>Closing the editor keeps every unsaved tab, whichever tab is in front.</summary>
        private static void TestTabRecovery(ProtoDatabase db, GameArt art)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_tabs_test");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var wrong = new List<string>();
            // Which of three maps are unsaved, and which one is in front.
            foreach (var (unsaved, front) in new[] { ("B", 0), ("BC", 0), ("AC", 0), ("ABC", 2), ("A", 0), ("", 1) })
            {
                string found;
                using (var hand = new EditorHand(FalloutMap.CreateNew("X.MAP", FalloutGame.Fallout2), db, art))
                {
                    var tabs = hand.Get<List<MapTab>>("mapTabs");
                    tabs.Clear();
                    foreach (char c in "ABC")
                    {
                        FalloutMap m = FalloutMap.CreateNew(c + ".MAP", FalloutGame.Fallout2);
                        var tab = new MapTab { Map = m, Edges = MapEdgeFile.CreateDefault(m), Dirty = unsaved.Contains(c), Path = "C:/" + c + ".MAP" };
                        tab.History.Reset(m, tab.Edges);
                        if (tab.Dirty) { m.EnteringTile = 12000 + c; tab.History.Commit(m, tab.Edges); }
                        tabs.Add(tab);
                    }
                    hand.Call("LoadTab", front);
                    hand.Call("KeepUnsavedMap", dir);
                    if (hand.Get<bool>("dirty") || tabs.Any(t => t.Dirty)) wrong.Add(unsaved + " still unsaved");
                }
                using (var hand = new EditorHand(FalloutMap.CreateNew("X.MAP", FalloutGame.Fallout2), db, art))
                {
                    hand.Get<List<MapTab>>("mapTabs").Clear();
                    hand.Call("RecoverUnsavedMap", dir);
                    var tabs = hand.Get<List<MapTab>>("mapTabs");
                    found = string.Concat(tabs.Where(t => t.Map.EnteringTile == 12000 + t.Map.Name[0] && t.Path == "C:/" + t.Map.Name).Select(t => t.Map.Name[0]).OrderBy(c => c));
                    if (unsaved.Length > 0 && !tabs.All(t => t.History.CanUndo) || tabs.Select(t => t.History).Distinct().Count() != tabs.Count) wrong.Add(unsaved + " has no undo steps");
                    foreach (MapTab t in tabs) t.Dirty = false;
                }
                if (found != unsaved) wrong.Add(unsaved + " came back as " + found);
                if (Directory.Exists(dir) && Directory.GetFiles(dir).Length > 0) wrong.Add(unsaved + " leaves files");
            }
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Check(wrong.Count == 0, "Map tabs: every unsaved map comes back after closing, also from a tab behind, with its undo steps" + (wrong.Count > 0 ? " WRONG: " + string.Join("; ", wrong) : ""));
        }

        /// <summary>Drags and clicks on the tab bar, and the undo of a recovered map without kept undo steps.</summary>
        private static void TestTabMouse(ProtoDatabase db, GameArt art)
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("X.MAP", FalloutGame.Fallout2), db, art))
            {
                var tabs = hand.Get<List<MapTab>>("mapTabs");
                tabs.Clear();
                foreach (char c in "ABC") { FalloutMap m = FalloutMap.CreateNew(c + ".MAP", FalloutGame.Fallout2); tabs.Add(new MapTab { Map = m, Edges = MapEdgeFile.CreateDefault(m) }); }
                hand.Call("LoadTab", 1);
                Func<EventType, int, float, int> mouse = (type, button, x) =>
                {
                    hand.Set("tabRects", new[] { new Rect(0, 0, 90, 22), new Rect(100, 0, 90, 22), new Rect(200, 0, 90, 22) });
                    return (int)hand.Call("TabMouse", new Event { type = type, button = button, mousePosition = new Vector2(x, 10) }, type);
                };
                Func<string> order = () => string.Concat(tabs.Select(t => t.Map.Name[0])) + hand.Map.Name[0] + tabs[hand.Get<int>("activeTab")].Map.Name[0];
                mouse(EventType.MouseDown, 0, 40); mouse(EventType.MouseDrag, 0, 44); mouse(EventType.MouseUp, 0, 44);
                bool still = order() == "ABCBB";
                mouse(EventType.MouseDown, 0, 40); mouse(EventType.MouseDrag, 0, 160); mouse(EventType.MouseDrag, 0, 260); mouse(EventType.MouseUp, 0, 260);
                bool right = order() == "BCABB";
                mouse(EventType.MouseDrag, 0, 40);
                bool let = order() == "BCABB";
                bool close = mouse(EventType.MouseDown, 2, 140) == 1 && mouse(EventType.MouseDown, 2, 195) == -1;
                Check(still && right && let && close, "Map tabs: a drag moves the tab and keeps the open map open, a click moves nothing, a middle click closes the tab under it");
            }
            string dir = Path.Combine(Path.GetTempPath(), "of_tabs_plain");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            FalloutMap kept = FalloutMap.CreateNew("OLD.MAP", FalloutGame.Fallout2);
            MapRecovery.Save(dir, kept, MapEdgeFile.CreateDefault(kept), null, db.SubtypeOf, out _);
            using (var hand = new EditorHand(FalloutMap.CreateNew("X.MAP", FalloutGame.Fallout2), db, art))
            {
                hand.Get<List<MapTab>>("mapTabs").Clear();
                hand.Call("RecoverUnsavedMap", dir);
                var history = hand.Get<MapHistory>("history");
                hand.Map.EnteringTile = 12345;
                history.Commit(hand.Map);
                Check(hand.Map.Name == "OLD.MAP" && history.CanUndo, "Map tabs: the first edit on a recovered map can be undone, also when its copy has no undo steps");
                foreach (MapTab t in hand.Get<List<MapTab>>("mapTabs")) t.Dirty = false;
                hand.Set("dirty", false);
            }
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
