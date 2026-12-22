using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the Wall blocker tool with the mouse, and for the blockers of walls that are placed or drawn.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestBlockerMouse(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("DRAG.MAP", FalloutGame.Fallout2);
            map.EnsureElevation(0);
            using (var hand = new EditorHand(map, db, art))
            {
                var rect = new Rect(0, 0, 1000, 700);
                var canvas = hand.Get<MapCanvasView>("canvas");
                canvas.Redraw(rect, map, 0, -1, null, true);
                canvas.Zoom = 1f; canvas.Pan = Vector2.zero;
                var field = typeof(FalloutMapPlayEditor).GetField("tool", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                hand.Set("tool", Enum.Parse(field.FieldType, "Blocker"));
                Vector2 a = new Vector2(250, 250), b = new Vector2(750, 480);
                canvas.ScreenToHex(rect, a, out int from, out _, out _);
                canvas.ScreenToHex(rect, b, out int to, out _, out _);
                void Drag()
                {
                    hand.Get<MapHistory>("history").BreakGroup();
                    hand.Call("HandleCanvasClick", rect, a);
                    // Two mouse moves for the whole way, as with a quick hand.
                    hand.Call("MapToolDrag", rect, new Vector2(520, 300)); hand.Call("MapToolDrag", rect, b);
                    hand.Call("MapToolUp"); hand.Call("CommitPendingEdit");
                }
                Drag();
                HashSet<int> hexes = BlockerHexes(hand.Map, db);
                bool joined = hexes.Contains(from) && hexes.Contains(to) && CaveCheck.Walk(from, new HashSet<int>(Enumerable.Range(0, MapConstants.HexCount).Where(h => !hexes.Contains(h)))).Count == hexes.Count;
                string said = hand.Status;
                int count = hand.Map.Objects[0].Count;
                Drag();
                bool same = hand.Map.Objects[0].Count == count && hand.Status.Contains("blocked already");
                Check(joined && hexes.Count > 15 && same, "A quick drag with the Wall blocker tool leaves no gap (" + hexes.Count + " hexes in one line); a second drag adds nothing and says so: " + said + " / " + hand.Status);
                hand.Set("blockerRemove", true);
                Drag();
                bool gone = hand.Map.Objects[0].Count == 0;
                hand.Undo();
                Check(gone && BlockerHexes(hand.Map, db).SetEquals(hexes), "Remove takes the same line away, and one Undo brings it back");
            }
        }

        /// <summary>What must stay open between two walls, and whose blocker is whose when a wall goes.</summary>
        private static void TestWallGapCare(ProtoDatabase db, GameArt art)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db), byHand = SceneryBlockers.SeeThroughProto(db);
            ProtoInfo door = db.Catalog.First(p => BuildingTemplate.IsDoor(db, p.Pid)), person = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter), box = ByArt(db, art, "ltable1");
            int a = BuildingGeometry.Tile(80, 80), gap = BuildingGeometry.Tile(81, 80), b = BuildingGeometry.Tile(82, 80);
            EditorHand New() { var m = FalloutMap.CreateNew("CARE.MAP", FalloutGame.Fallout2); m.EnsureElevation(0); m.EnteringTile = BuildingGeometry.Tile(20, 20); return new EditorHand(m, db, art); }
            bool Closed(EditorHand h) { return h.Map.Objects[0].Any(o => o.Tile == gap && BuildingTemplate.IsBlocker(db, o.Pid)); }
            // A wall whose picture closes the gap but does not cover that hex.
            ProtoInfo wall = null;
            foreach (ProtoInfo p in db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall && WallBlockers.WantsBlockers(p)))
            {
                FrmFrame f = art.GetObjectFrame(p.Fid, 0, 0);
                if (f == null || WallBlockers.CoveredHexes(f, a).Contains(gap) || WallBlockers.CoveredHexes(f, b).Contains(gap)) continue;
                using (EditorHand h = New()) { h.Place(p, a); h.Place(p, b); if (!Closed(h)) continue; }
                wall = p;
                break;
            }
            Check(wall != null, "Wall gaps: there is a wall to test with");
            if (wall == null) return;
            var bad = new List<string>();
            using (EditorHand h = New()) { h.Place(wall, a); h.Place(person, gap); h.Place(wall, b); if (Closed(h)) bad.Add("a person is shut in"); }
            using (EditorHand h = New()) { h.Map.EnteringTile = gap; h.Place(wall, a); h.Place(wall, b); if (Closed(h)) bad.Add("the start is blocked"); }
            using (EditorHand h = New()) { h.Place(wall, a); h.Place(wall, b); h.Place(door, gap); if (Closed(h)) bad.Add("a door has a blocker under it"); h.Undo(); if (!Closed(h)) bad.Add("Undo of the door does not bring the blocker back"); }
            using (EditorHand h = New())
            {
                h.Place(wall, a);
                for (int i = 0; i < 15; i++) h.Place(box, BuildingGeometry.Tile(120, 100 + 4 * i));
                h.Place(wall, b);
                h.Delete(h.Map.Objects[0].First(o => o.Tile == a));
                if (Closed(h)) bad.Add("the blocker stays when the first wall goes");
            }
            using (EditorHand h = New())
            {
                MapObject first = h.Place(wall, a);
                h.Map.Objects[0].Add(MapObjectFactory.CreateFromProto(h.Map, byHand, gap, 0, 0, false));
                h.Delete(first);
                if (byHand.Pid != blocker.Pid && !Closed(h)) bad.Add("a blocker placed by hand goes with the wall");
            }
            Check(bad.Count == 0, "Wall gaps: people, the start and doors stay free, and a wall takes only its own blockers along " + string.Join(", ", bad));
        }

        /// <summary>Two walls with one free hex between them: the second one closes the gap, and takes that blocker along when it goes.</summary>
        private static void TestWallGaps(ProtoDatabase db, GameArt art)
        {
            int closed = 0, tried = 0, wrong = 0;
            var open = new List<string>();
            foreach (ProtoInfo wall in db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall && WallBlockers.WantsBlockers(p)))
            {
                FrmFrame frame = art.GetObjectFrame(wall.Fid, 0, 0);
                // A statue stands alone: its picture does not reach the next hex.
                if (frame == null || frame.Width < 60 || System.IO.Path.GetFileName(art.ResolveObjectArt(wall.Fid) ?? "").StartsWith("stat")) continue;
                bool any = false;
                // A wall picture runs along a row or along a column of hexes.
                foreach (var (x, y) in new[] { (1, 0), (0, 1) })
                {
                    var map = FalloutMap.CreateNew("GAP.MAP", FalloutGame.Fallout2);
                    map.EnsureElevation(0);
                    using (var hand = new EditorHand(map, db, art))
                    {
                        hand.Place(wall, BuildingGeometry.Tile(80, 80));
                        string one = Picture(hand.Map);
                        MapObject second = hand.Place(wall, BuildingGeometry.Tile(80 + 2 * x, 80 + 2 * y));
                        any |= WallBlockers.IsBlocked(hand.Map, 0, BuildingGeometry.Tile(80 + x, 80 + y));
                        hand.Delete(second);
                        if (Picture(hand.Map) != one) wrong++;
                    }
                }
                tried++;
                if (any) closed++; else open.Add(System.IO.Path.GetFileNameWithoutExtension(art.ResolveObjectArt(wall.Fid)) + " " + frame.Width + "x" + frame.Height);
                if (tried >= 25) break;
            }
            Check(tried > 10 && closed == tried && wrong == 0, "A wide wall placed near another one closes the hex between them (" + closed + " of " + tried + "), and deleting it takes its blockers along (" + wrong + " wrong) " + string.Join(", ", open));
        }
    }
}
