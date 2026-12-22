using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Cuts doors and windows out of the walls of the original maps, whole and with nothing of another style.</summary>
    internal sealed partial class StyleSamples
    {
        private const int MaxOpening = 14;
        private readonly Dictionary<string, WallOpening> openings = new Dictionary<string, WallOpening>();

        /// <summary>One wall seen from a plain piece: hexes along it are counted from that piece.</summary>
        private sealed class WallRun
        {
            public BuildingKit Kit;
            public int Side, X, Y;
            public BuildingTemplates.WallMap Walls;
            public bool Row { get { return Side < BuildingKit.Left; } }
            public bool Stepped { get { return Kit.Adobe && Side == BuildingKit.Front; } }
            public (int, int) Cell(int k, int d) { return Row ? (X + k, Y + d) : (X + d, Y + k); }
            public bool Any(int k, int d, Func<int, bool> pid) { var c = Cell(k, d); return Walls.Any(c.Item1, c.Item2, pid); }

            /// <summary>A door or window piece on the wall line, or one row beside it when no crossing wall goes on from there.</summary>
            public bool Special(int k)
            {
                for (int d = -1; d <= 1; d++)
                    if (Any(k, d, p => Kit.IsOpening(p) || Kit.IsDoorOrWindow(p)) && (d == 0 || !Any(k, 2 * d, Kit.Owns))) return true;
                return false;
            }

            public bool Plain(int k) { return !Special(k) && (Any(k, 0, p => Kit.IsWall(Side, p)) || (Stepped && Any(k, 1, p => Kit.IsWall(Side, p)))); }

            /// <summary>The plain piece on a hex, or 0.</summary>
            public int PlainPid(int k)
            {
                foreach (int d in new[] { 0, 1 })
                    if ((d == 0 || Stepped) && Walls.At.TryGetValue(Cell(k, d), out List<MapObject> l)) foreach (MapObject o in l) if (Kit.IsWall(Side, o.Pid)) return o.Pid;
                return 0;
            }
        }

        /// <summary>
        /// Follows the wall from a plain piece: the door or window pieces up to the next plain piece are one opening. A window may
        /// also end at a corner or a crossing wall, because in military bases it often does.
        /// </summary>
        private void ReadOpening(BuildingKit kit, int side, int x, int y, string mapName, BuildingTemplates.WallMap walls)
        {
            // The narrow front pieces of adobe stand one row out; count from the wall line.
            if (kit.Adobe && side == BuildingKit.Front && (y & 1) == 0) y--;
            var run = new WallRun { Kit = kit, Side = side, X = x, Y = y, Walls = walls };
            if (!run.Plain(0)) return;
            foreach (int dir in new[] { 1, -1 })
            {
                if (run.Plain(dir)) continue;
                int end = 1;
                while (end <= MaxOpening && !run.Plain(end * dir)) end++;
                bool closed = end <= MaxOpening;
                if (closed && dir < 0) continue; // read from the other end already
                if (!closed)
                {
                    end = 1;
                    while (end <= MaxOpening && run.Special(end * dir)) end++;
                    if (end == 1 || end > MaxOpening) continue;
                }
                int from = dir > 0 ? 1 : 1 - end, length = end - 1;
                WallOpening o = Cut(run, from, length, mapName);
                if (o == null || (!closed && o.IsDoor)) continue;
                var ends = (!o.CutStart && (closed || dir > 0) ? run.PlainPid(from - 1) : 0, !o.CutEnd && (closed || dir < 0) ? run.PlainPid(from + length) : 0);
                string key = side + ":" + o.Parity + ":" + o.Length + ":" + string.Join(";", o.Cells.OrderBy(c => c.Key.Item1).ThenBy(c => c.Key.Item2)
                    .Select(c => (c.Key, string.Join(",", c.Value.Where(p => kit.Owns(p.Pid) && !kit.IsWall(side, p.Pid)).Select(p => p.Pid).OrderBy(p => p)))).Where(c => c.Item2.Length > 0).Select(c => c.Key + c.Item2));
                if (!openings.TryGetValue(key, out WallOpening same)) openings[key] = same = o;
                same.Count++;
                same.Ends.Add(ends);
            }
        }

        /// <summary>Copies the pieces of a stretch of wall. Null when it is not one clean door or window of the style.</summary>
        private static WallOpening Cut(WallRun run, int from, int length, string mapName)
        {
            BuildingKit kit = run.Kit;
            var o = new WallOpening { Side = run.Side, Length = length, Source = mapName, Parity = run.Row ? (run.X + from) & 1 : -1 };
            int empty = 0;
            for (int k = 0; k < length; k++)
            {
                for (int d = -1; d <= 1; d++)
                {
                    if (!run.Walls.At.TryGetValue(run.Cell(from + k, d), out List<MapObject> here)) continue;
                    foreach (MapObject w in here)
                    {
                        bool own = kit.Owns(w.Pid), hidden = BuildingTemplate.IsHiddenWall(w.Pid), special = kit.IsOpening(w.Pid) || kit.IsDoorOrWindow(w.Pid);
                        // Another style in the wall line spoils the opening; beside the line it is simply left out.
                        if (!own && !hidden) { if (d == 0) return null; continue; }
                        if (own && !special && d == 0 && !kit.IsWall(run.Side, w.Pid)) return null;
                        if (own && !special && d != 0 && !(run.Stepped && d == 1)) continue;
                        // A door or window set back from the wall only fits its own building.
                        bool scenery = kit.IsDoorOrWindow(w.Pid), window = kit.IsWindow(w.Pid);
                        if (d != 0 && !run.Stepped && (window ? !scenery : scenery)) return null;
                        if (!o.Cells.TryGetValue((k, d), out List<TemplatePiece> list)) o.Cells[(k, d)] = list = new List<TemplatePiece>();
                        if (scenery && !window && list.Any(p => p.IsDoor)) return null;
                        list.Add(new TemplatePiece { Pid = w.Pid, Rotation = w.Rotation, Flags = w.Flags, IsDoor = scenery && !window });
                    }
                }
                if (Enumerable.Range(-1, 3).All(d => !o.Cells.ContainsKey((k, d))))
                {
                    // Under a wide sprite the game blocks the way with scenery; an invisible wall does the same here.
                    if (++empty > 2) return null;
                    o.Cells[(k, 0)] = new List<TemplatePiece> { new TemplatePiece { Pid = BuildingTemplate.HiddenWallPid, Flags = BuildingTemplate.HiddenWallFlags } };
                }
            }
            List<TemplatePiece> all = o.Cells.Values.SelectMany(l => l).ToList();
            o.IsDoor = all.Any(p => p.IsDoor);
            if (o.IsDoor) DropWindows(kit, ref o);
            if (!o.IsDoor && (!all.Any(p => kit.IsWindow(p.Pid)) || all.Any(p => kit.IsDoorway(p.Pid)))) return null;
            return o;
        }

        /// <summary>Some doors have a window right beside them in the game. Whoever adds a door asked for the door only.</summary>
        private static void DropWindows(BuildingKit kit, ref WallOpening o)
        {
            WallOpening from = o;
            Func<int, bool> window = k =>
            {
                List<TemplatePiece> here = Enumerable.Range(-1, 3).Where(d => from.Cells.ContainsKey((k, d))).SelectMany(d => from.Cells[(k, d)]).ToList();
                return here.Any(p => kit.IsWindow(p.Pid)) && !here.Any(p => p.IsDoor || kit.IsDoorway(p.Pid));
            };
            int first = 0, last = o.Length - 1;
            while (window(first)) first++;
            while (window(last)) last--;
            if (first == 0 && last == o.Length - 1) return;
            var cut = new WallOpening { Side = o.Side, Length = last - first + 1, Source = o.Source, IsDoor = true, Parity = o.Parity < 0 ? -1 : (o.Parity + first) & 1 };
            foreach (var c in o.Cells)
                if (c.Key.Item1 >= first && c.Key.Item1 <= last) cut.Cells[(c.Key.Item1 - first, c.Key.Item2)] = c.Value;
            cut.CutStart = first > 0;
            cut.CutEnd = last < o.Length - 1;
            o = cut;
        }
    }
}
