using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Many map tabs, Save all, Reopen, Find text in maps, and the learned data kept on disk.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestManyTabs(ProtoDatabase db, GameArt art)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_saveall");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            using (var hand = new EditorHand(FalloutMap.CreateNew("X.MAP", FalloutGame.Fallout2), db, art))
            {
                var tabs = hand.Get<List<MapTab>>("mapTabs");
                tabs.Clear();
                foreach (char c in "ABCDEFGHIJ")
                {
                    FalloutMap m = FalloutMap.CreateNew(c + ".MAP", FalloutGame.Fallout2);
                    var tab = new MapTab { Map = m, Edges = MapEdgeFile.CreateDefault(m), Path = Path.Combine(dir, c + ".map") };
                    tab.History.Reset(m, tab.Edges);
                    tabs.Add(tab);
                }
                hand.Call("LoadTab", 0);
                float[] wide = Enumerable.Repeat(100f, 10).ToArray();
                Func<string> seen = () => { hand.Call("PlaceTabs", wide, 350f); return hand.Get<int>("tabFirst") + "-" + hand.Get<int>("tabLast"); };
                string start = seen();
                hand.Set("tabFirst", 4);
                string moved = seen(), stays = seen();
                hand.Set("tabFirst", 9);
                string end = seen();
                hand.Call("LoadTab", 5);
                string shown = seen();
                Check(start == "0-3" && moved == "4-7" && stays == "4-7" && end == "7-10" && shown == "5-8", "Map tabs: < and > move the bar away from the open tab, and a tab that is opened comes into view (" + string.Join(" ", start, moved, stays, end, shown) + ")");

                // The bar shows 5 to 7: the last one on screen has no neighbour to pass.
                var rects = new Rect[10];
                for (int i = 5; i < 8; i++) rects[i] = new Rect((i - 5) * 100, 0, 90, 22);
                foreach (var (type, x) in new[] { (EventType.MouseDown, 240f), (EventType.MouseDrag, 270f), (EventType.MouseUp, 270f) }) { hand.Set("tabRects", rects); hand.Call("TabMouse", new Event { type = type, mousePosition = new Vector2(x, 10) }, type); }
                string order = string.Concat(tabs.Select(t => t.Map.Name[0]));
                Check(order == "ABCDEFGHIJ", "Map tabs: a tab at the end of the bar does not jump to a place that is not on screen " + order);

                foreach (int i in new[] { 1, 5, 8 }) { tabs[i].Map.EnteringTile = 15000 + i; tabs[i].Dirty = true; if (i == 5) hand.Set("dirty", true); }
                hand.Call("RequestSaveAll");
                bool asks = !File.Exists(tabs[1].Path);
                hand.Get<Action>("pendingModalYes")();
                bool saved = new[] { 1, 5, 8 }.All(i => File.Exists(tabs[i].Path) && FalloutMapIO.ReadBytes(File.ReadAllBytes(tabs[i].Path), db.SubtypeOf).EnteringTile == 15000 + i), only = Directory.GetFiles(dir, "*.map").Length == 3;
                Check(asks && saved && only && tabs.All(t => !t.Dirty) && hand.Get<int>("activeTab") == 5, "Map tabs: Save all asks, then writes only the changed maps, and the same map stays open");

                hand.Map.EnteringTile = 16000;
                hand.Get<MapHistory>("history").Commit(hand.Map);
                hand.Call("CloseTab", 5);
                bool gone = tabs.Count == 9 && hand.Map.Name != "F.MAP";
                hand.Call("ReopenClosedTab");
                Check(gone && tabs.Count == 10 && hand.Map.Name == "F.MAP" && hand.Get<int>("activeTab") == 5 && hand.Get<MapHistory>("history").CanUndo, "Map tabs: Reopen brings the closed map back to its place with its undo steps");
                foreach (MapTab t in tabs) t.Dirty = false;
            }
            Directory.Delete(dir, true);
        }

        private static void TestFindInMaps(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("X.MAP", FalloutGame.Fallout2), db, art))
            {
                hand.Set("gameFs", fs); hand.Set("findKind", 3); hand.Set("findText", "Locker");
                hand.Call("RunFind");
                var hits = hand.Get<List<(string where, string line, int tile, int elevation, int pid)>>("findHits");
                // The hardest one: something else stands on the same hex.
                var pick = hits.Where(h => h.tile >= 0).Take(60).Select(h => (h, m: FalloutMapIO.ReadBytes(fs.ReadMapForEdit(h.where), db.SubtypeOf))).OrderByDescending(x => x.m.AllTopLevelObjects().Count(o => o.Tile == x.h.tile)).FirstOrDefault();
                if (pick.m != null) hand.Call("ShowFound", pick.h.where, pick.h.tile, pick.h.elevation, pick.h.pid);
                MapObject o1 = hand.Get<MapObject>("selectedObject");
                Check(hits.Count > 20 && o1 != null && o1.Tile == pick.h.tile && o1.Pid == pick.h.pid && hand.Get<int>("activeElevation") == pick.h.elevation, "Find text: looks in the maps right after the start, and a click selects the object that was found (" + hits.Count + " lines)");
                hand.Set("dirty", false);
            }
        }

        /// <summary>What was learned comes back the same, and old files go away.</summary>
        private static void TestLearnCache(GameFileSystem fs, ProtoDatabase db)
        {
            string dir = Path.Combine(Application.persistentDataPath, "Cache");
            TileBlend learned = TileBlend.Learn(fs, db);
            LearnCache.Save("selftest", fs, learned);
            string file = Directory.GetFiles(dir, "learn_selftest_*.bin").OrderByDescending(File.GetLastWriteTimeUtc).First();
            byte[] first = File.ReadAllBytes(file);
            bool loaded = LearnCache.TryLoad("selftest", fs, out TileBlend back) && back.BrushKinds().SequenceEqual(learned.BrushKinds());
            for (int i = 0; i < 4; i++) { string old = Path.Combine(dir, "learn_selftest_old" + i + ".bin"); File.WriteAllBytes(old, new byte[1]); File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-1 - i)); }
            LearnCache.Save("selftest", fs, back);
            bool same = first.SequenceEqual(File.ReadAllBytes(file));
            int left = Directory.GetFiles(dir, "learn_selftest_*.bin").Length;
            foreach (string f in Directory.GetFiles(dir, "learn_selftest_*.bin")) File.Delete(f);
            Check(loaded && same && left == 2, "Learned data: comes back from the disk the same, and only the newest files are kept (" + loaded + " " + same + " " + left + ")");
        }
    }
}
