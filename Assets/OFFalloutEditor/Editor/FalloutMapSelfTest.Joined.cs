using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tools that meet: a selection and the Check tab, the cave brush and a selection, Undo and objects that share an id.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestJoinedTools(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var fresh = new MapCanvasView();
            Check(fresh.ShowGrid && fresh.ShowHexGrid && fresh.GridOpacity == 0.25f && fresh.HexGridOpacity == 0.25f, "Both grids are on at 25% opacity by default");
            fresh.Dispose();
            TestSelectionGrows(db, art);
            TestSharedIds(db, art);
            if (caves != null && caves.Styles.Count > 0) TestCaveMoves(db, art, caves);
            Check(ModFile.KindOf("art/walls/notes.txt") == ModKind.Other && ModFile.KindOf("art/walls/wall.frm") == ModKind.Art && ModFile.KindOf("art/critters/man.fr3") == ModKind.Art && ModFile.Never("art/walls/thumbs.db"), "Mod: only pictures count as pictures");
        }

        private static void TestSelectionGrows(ProtoDatabase db, GameArt art)
        {
            ProtoInfo table = ByArt(db, art, "ltable1");
            var map = FalloutMap.CreateNew("GROWS.MAP", FalloutGame.Fallout2);
            int home = BuildingGeometry.Tile(100, 100), start = BuildingGeometry.Tile(104, 100);
            map.EnteringTile = start;
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                hand.Set("autoWallBlockers", false);
                MapObject t = hand.Place(table, home);
                foreach (MapObject b in hand.Map.Objects[0].Where(o => BuildingTemplate.IsBlocker(db, o.Pid)).ToList()) hand.Delete(b);
                int from = HexShift.SquareOf(BuildingGeometry.Tile(92, 92)), to = HexShift.SquareOf(BuildingGeometry.Tile(108, 108));
                hand.Call("SelectSquares", from, to, false, false);
                hand.Call("FixOne", MapFix.Blockers);
                hand.Call("CommitPendingEdit");
                int added = hand.Map.Objects[0].Count(o => BuildingTemplate.IsBlocker(db, o.Pid));
                hand.Set("groupMoveStart", true);
                hand.Map.EnteringTile = BuildingGeometry.Tile(30, 30);
                hand.Call("MarkDirty"); hand.Call("CommitPendingEdit");
                hand.Call("MoveGroup", HexShift.OfSquares(12, 4), false);
                MapObject moved = hand.Map.Objects[0].First(o => o.Pid == table.Pid);
                var shape = new HashSet<int>(SceneryBlockers.Hexes(moved, db, art, out _));
                var blocks = new HashSet<int>(hand.Map.Objects[0].Where(o => BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
                Check(added > 0 && moved.Tile != home && blocks.SetEquals(shape), "Select area: blockers added by a Fix move with the selection (" + added + " added)");
                Check(hand.Map.EnteringTile == BuildingGeometry.Tile(30, 30), "Select area: a player start that was put elsewhere stays there");
            }
        }

        private static void TestSharedIds(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("IDS.MAP", FalloutGame.Fallout2);
            ProtoInfo tree = ByArt(db, art, "tree7"), locker = ByArt(db, art, "locker1");
            using (var hand = new EditorHand(map, db, art))
            {
                MapObject a = hand.Place(locker, BuildingGeometry.Tile(40, 40)), b = hand.Place(tree, BuildingGeometry.Tile(60, 60)), c = hand.Place(tree, BuildingGeometry.Tile(80, 80));
                a.Id = b.Id = c.Id = 0;
                hand.Get<MapHistory>("history").Reset(map, hand.Get<List<EdgeBlock>>("edges"));
                hand.Set("selectedObject", c);
                hand.Type(c, (c.Tile + 1).ToString());
                hand.Set("selectedObject", c);
                c.Rotation = 2;
                hand.Get<MapHistory>("history").BreakGroup(); hand.Call("MarkDirty"); hand.Call("CommitPendingEdit");
                hand.Undo();
                MapObject now = hand.Get<MapObject>("selectedObject");
                Check(now != null && now.Pid == tree.Pid && now.Tile == c.Tile && hand.Map.Objects[0].Contains(now), "Undo keeps the right object selected when others share its id");
            }
        }

        private static void TestCaveMoves(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var map = FalloutMap.CreateNew("MOVED.MAP", FalloutGame.Fallout2);
            map.EnteringTile = -1;
            IEnumerable<int> Box(int x, int y) { return Enumerable.Range(0, 36).Select(i => (y + i / 6) * 100 + x + i % 6); }
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                hand.Set("caveBrushData", caves);
                void Paint(int x, int y) { hand.Get<HashSet<int>>("caveStroke").UnionWith(Box(x, y)); hand.Call("DrawCaveStroke"); hand.Call("CommitPendingEdit"); }
                int Things(int x0, int x1) { return hand.Map.Objects[0].Count(o => o.Tile % 200 / 2 >= x0 && o.Tile % 200 / 2 <= x1); }
                Paint(20, 20);
                int before = Things(8, 38);
                hand.Call("SelectSquares", 8 * 100 + 8, 38 * 100 + 38, false, false);
                hand.Call("MoveGroup", HexShift.OfSquares(0, 40), false);
                Paint(70, 20);
                int left = hand.Map.Objects[0].Count(o => o.Tile / 400 < 38 && o.Tile % 200 / 2 <= 38);
                Check(before > 10 && left == 0, "Draw cave: a cave moved with Select area is not drawn again at its old place (" + before + " objects, " + left + " came back)");
            }
        }
    }
}
