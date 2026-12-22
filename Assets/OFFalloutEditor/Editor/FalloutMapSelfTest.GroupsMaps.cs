using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Select area on whole maps of the game: speed, and many actions one after the other.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGroupWholeMap(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            // The map with the most objects on one elevation.
            string[] names = { "NEWR1.MAP", "NCR1.MAP", "SFCHINA.MAP", "BROKEN1.MAP", "KLADWTWN.MAP", "VCTYCTYD.MAP" };
            FalloutMap map = null;
            foreach (string name in names)
            {
                FalloutMap m = null;
                try { m = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { }
                if (m != null && (map == null || m.Objects.Max(l => l.Count) > map.Objects.Max(l => l.Count))) map = m;
            }
            int level = Enumerable.Range(0, 3).OrderByDescending(e => map.Objects[e].Count).First();
            using (var hand = new EditorHand(map, db, art))
            {
                Ticks(hand);
                AreaTool(hand);
                hand.Set("activeElevation", level);
                byte[] first = Bytes(map, db);
                var log = new List<string>();
                var watch = new Stopwatch();
                double Time(string what, Action act, int times = 1) { watch.Restart(); for (int i = 0; i < times; i++) act(); double ms = watch.Elapsed.TotalMilliseconds / times; log.Add(what + " " + ms.ToString("0.0")); return ms; }
                double pick = Time("half", () => hand.Call("SelectSquares", 0, 9959, false, false));
                Time("all", () => hand.Call("SelectSquares", 0, 9999, false, false));
                MapGroup g = GroupOf(hand);
                double text = Time("panel", () => hand.Call("PanelText", g), 20);
                double move = Time("move", () => hand.Call("MoveGroup", new Vector2Int(0, 0), false));
                GroupLift lift = (GroupLift)hand.Call("PickUpGroup");
                hand.Set("groupStart", 4040); hand.Set("groupEnd", 4242);
                double step = Time("drag step", () => hand.Call("GroupDragStep", lift), 20);
                hand.Set("groupStart", -1);
                double way = Time("in the way", () => hand.Call("InTheWay", lift, HexShift.OfSquares(0, 0)), 5);
                double copy = Time("copy", () => hand.Call("CopyGroup"));
                double ghost = Time("ghost", () => GroupGhost.Of(hand.Get<GroupClip>("groupClip"), art, true).Dispose());
                double gone = Time("delete", () => hand.Call("DeleteGroup"));
                bool empty = hand.Map.Objects[level].Count == 0;
                hand.Undo();
                bool back = Bytes(hand.Map, db).SequenceEqual(first);
                Ticks(hand, floor: false, roof: false);
                hand.Call("SelectSquares", 1515, 8585, false, false);
                g = GroupOf(hand);
                g.Objects.RemoveAll(o => o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Misc);
                hand.Call("SetGroup", g);
                double turn = Time("turn " + g.Objects.Count, () => hand.Call("TurnGroup"));
                Check(empty && back && text < 1 && step < 4 && way < 30 && pick < 5000 && copy < 3000 && ghost < 3000 && gone < 5000 && turn < 10000, map.Name + " with " + hand.Map.Objects[level].Count + " objects selected whole, in ms: " + string.Join(", ", log));
            }
        }

        /// <summary>Many actions in a mixed order: what is not selected never changes, and Undo goes back through every state.</summary>
        private static void TestGroupMix(FalloutMap map, ProtoDatabase db, GameArt art)
        {
            var random = new System.Random(7);
            using (var hand = new EditorHand(map, db, art))
            {
                AreaTool(hand);
                var history = hand.Get<MapHistory>("history");
                var states = new List<byte[]> { Bytes(map, db) };
                var done = new List<string>();
                string wrong = "";
                int level = map.EnteringElevation;
                hand.Set("activeElevation", level);
                for (int i = 0; i < 60 && wrong == "" && history.UndoCount < MapHistory.MaxSteps - 2; i++)
                {
                    int R(int n) { return random.Next(n); }
                    FalloutMap now = hand.Map;
                    if (GroupOf(hand) == null || R(4) == 0)
                    {
                        int x = R(80) + 5, y = R(80) + 5;
                        hand.Call("SelectSquares", y * 100 + x, (y + R(14)) * 100 + x + R(14), R(3) == 0, false);
                        if (GroupOf(hand) == null) continue;
                    }
                    Ticks(hand, R(5) > 0, R(4) > 0, R(4) > 0, R(4) == 0, R(2) == 0);
                    MapGroup g = GroupOf(hand);
                    var mine = new HashSet<MapObject>(g.Objects);
                    List<MapObject> others = now.Objects[level].Where(o => !mine.Contains(o)).ToList();
                    string rest = Pieces(others, Vector2Int.zero);
                    int steps = history.UndoCount, act = R(6);
                    byte[] before = Bytes(now, db);
                    done.Add("mndtpp"[act].ToString());
                    if (act == 0) hand.Call("MoveGroup", HexShift.OfSquares(R(41) - 20, R(41) - 20), false);
                    else if (act == 1) { history.BreakGroup(); hand.Set("groupNudge", null); hand.Call("NudgeGroup", R(3) - 1, R(3) - 1); }
                    else if (act == 2) hand.Call("DeleteGroup");
                    else if (act == 3) hand.Call("TurnGroup");
                    else { hand.Call("CopyGroup"); hand.Set("pasting", hand.Get<GroupClip>("groupClip")); hand.Call("PasteAt", BuildingGeometry.Tile(20 + R(160), 20 + R(160))); }
                    byte[] after = Bytes(hand.Map, db);
                    if (Pieces(others, Vector2Int.zero) != rest || !others.All(new HashSet<MapObject>(hand.Map.Objects[level]).Contains)) wrong = "others changed";
                    if (hand.Map.Objects[level].Any(o => o.Tile < 0 || o.Tile >= 40000)) wrong = "off the map";
                    if (act != 2 && act < 4 && hand.Map.Objects[level].Count(o => !BuildingTemplate.IsBlocker(db, o.Pid)) != others.Concat(mine).Count(o => !BuildingTemplate.IsBlocker(db, o.Pid))) wrong = "objects lost";
                    if (history.UndoCount > steps + 1 || (!after.SequenceEqual(before) && history.UndoCount != steps + 1)) wrong = "not one step: " + steps + " to " + history.UndoCount;
                    if (history.UndoCount > steps) states.Add(after);
                }
                for (int i = states.Count - 2; i >= 0 && wrong == ""; i--) { hand.Undo(); GroupOf(hand); if (!Bytes(hand.Map, db).SequenceEqual(states[i])) wrong = "Undo " + i; }
                Check(wrong == "" && states.Count > 15, map.Name + ": " + (states.Count - 1) + " mixed actions change only the selection, one Undo step each, and Undo goes back through all of them (" + string.Join("", done) + ") " + wrong);
            }
        }
    }
}
