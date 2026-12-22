using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the drawing order, and for doors and windows that must come alone and whole.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The game draws flat things first, then by hex, and things on one hex in the order of the map file.</summary>
        private static void TestDrawOrder()
        {
            var list = new List<MapObject>();
            for (int i = 0; i < 600; i++) list.Add(new MapObject { Tile = 20000 - i % 3, Flags = i % 5 == 0 ? 8 : 0, Frame = i });
            List<MapObject> order = MapScenePainter.DrawOrder(list);
            bool ok = order.Count == list.Count;
            for (int i = 1; i < order.Count && ok; i++)
            {
                MapObject a = order[i - 1], b = order[i];
                bool flatA = (a.Flags & 8) != 0, flatB = (b.Flags & 8) != 0;
                ok = flatA != flatB ? flatA : a.Tile != b.Tile ? a.Tile < b.Tile : a.Frame < b.Frame;
            }
            Check(ok, "Objects are drawn like in the game: flat ones first, then by hex, and a window after the wall it hangs on");
        }

        private static void TestOpeningsAlone(ProtoDatabase db, List<BuildingTemplate> styles)
        {
            var problems = new List<string>();
            foreach (BuildingTemplate t in styles)
            {
                foreach (WallOpening o in t.Doors.Concat(t.Windows))
                {
                    List<int> pids = o.Cells.Values.SelectMany(c => c).Select(p => p.Pid).ToList();
                    if (o.IsDoor && pids.Any(t.Kit.IsWindow)) problems.Add(t.Label + ": a door from " + o.Source + " brings a window");
                    foreach (string group in BuildingKits.WholeWindows)
                    {
                        List<int> parts = BuildingKit.Names(group).Where(t.Kit.Protos.ContainsKey).Select(n => t.Kit.Protos[n].Pid).ToList();
                        int have = parts.Count(pids.Contains);
                        if (have != 0 && have != parts.Count) problems.Add(t.Label + ": half a window from " + o.Source + " (" + group + ")");
                    }
                }
                foreach (string group in BuildingKits.WholeWindows)
                    if (BuildingKit.Names(group).Any(n => t.Kit.Protos.TryGetValue(n, out ProtoInfo p) && Enumerable.Range(0, 4).Any(side => t.Kit.IsWall(side, p.Pid)))) problems.Add(t.Label + ": counts a window as plain wall (" + group + ")");
                var map = FalloutMap.CreateNew("PLAIN.MAP", FalloutGame.Fallout2);
                t.Stamp(map, 0, db, 81, 81, 111, 107);
                if (map.Objects[0].Any(o => t.Kit.IsOpening(o.Pid) || t.Kit.IsDoorOrWindow(o.Pid))) problems.Add(t.Label + ": a new house already has a door or window");
            }
            Check(problems.Count == 0, "New houses have no door or window until you add one, doors come without a window, and windows are whole"
                + (problems.Count > 0 ? ": " + string.Join("; ", problems.Distinct().Take(8)) : ""));
        }
    }
}
