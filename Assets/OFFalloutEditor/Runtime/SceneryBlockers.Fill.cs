using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// "Block all scenery here": the blockers a whole level still needs, without cutting anything off. The original maps
    /// leave some furniture open on purpose, so blocking all of it can shut a room.
    /// </summary>
    public sealed class SceneryFill
    {
        /// <summary>A free area this big that gets cut off is a room or a way round, not the gap behind a cupboard.</summary>
        public const int RoomSize = 30;

        /// <summary>Object -> the hexes it gets blocked.</summary>
        public readonly Dictionary<MapObject, List<int>> Hexes = new Dictionary<MapObject, List<int>>();
        /// <summary>Objects left as they are, because their blockers would cut something off.</summary>
        public readonly List<MapObject> LeftOpen = new List<MapObject>();
        public int Count { get { return Hexes.Values.Sum(h => h.Count); } }

        public static SceneryFill Plan(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, bool guard = true)
        {
            var fill = new SceneryFill();
            if (map == null || db == null || !map.HasElevation(elevation)) return fill;
            var solid = map.Objects[elevation].Where(o => o.Tile >= 0 && o.ObjectType != ObjectType.Wall && SolidShapes.For(db, art, o).Offsets.Count > 0).ToList();
            var now = new BlockerGround(map, elevation, db);
            var before = new HexAreas(now.Blocked);
            var targets = now.Targets.Concat(now.Containers).Distinct().ToList();
            var open = new HashSet<MapObject>();
            // An object left open gives its neighbours room for theirs, so plan again until nothing more is dropped.
            int dropped;
            do
            {
                fill.Hexes.Clear();
                var ground = new BlockerGround(map, elevation, db);
                foreach (MapObject o in solid)
                {
                    if (open.Contains(o)) continue;
                    List<int> hexes = SceneryBlockers.Plan(map, o, db, art, ground);
                    if (hexes.Count > 0) fill.Hexes[o] = hexes;
                }
                dropped = open.Count;
                while (guard && fill.Hexes.Count > 0)
                {
                    MapObject cutter = fill.Cutter(now.Blocked, before, targets);
                    if (cutter == null) break;
                    fill.Hexes.Remove(cutter);
                    open.Add(cutter);
                }
            } while (open.Count > dropped);
            fill.LeftOpen.AddRange(open);
            return fill;
        }

        /// <summary>An object of the plan whose blockers cut something off, or null when the plan is good.</summary>
        private MapObject Cutter(HashSet<int> blocked, HexAreas before, List<int> targets)
        {
            var with = new HashSet<int>(blocked);
            foreach (List<int> hexes in Hexes.Values) with.UnionWith(hexes);
            List<int> lost = Lost(before, new HexAreas(with), targets);
            if (lost.Count == 0) return null;
            // The object nearest to what was cut off; of those, the one that also touches ground still in reach.
            var beside = new HashSet<int>(lost.SelectMany(HexLattice.Ring1));
            KeyValuePair<MapObject, List<int>> best = Hexes.OrderByDescending(h => h.Value.Count(beside.Contains)).First();
            if (best.Value.Any(beside.Contains)) return best.Key;
            return Hexes.OrderBy(h => h.Value.Min(x => lost.Min(l => Distance(x, l)))).First().Key;
        }

        private static float Distance(int a, int b)
        {
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            return Math.Abs(ax - bx) + Math.Abs(ay - by);
        }

        /// <summary>
        /// Hexes that were in one area with the rest and no longer are. It looks at areas, not at the way from the player start,
        /// so it also works on levels entered by stairs. In each old area the new part with the most targets is the one that counts.
        /// </summary>
        public static List<int> Lost(HexAreas before, HexAreas after, List<int> targets)
        {
            var lost = new List<int>();
            var weight = new Dictionary<int, int>();
            var parent = new Dictionary<int, int>();
            for (int t = 0; t < after.At.Length; t++) if (after.At[t] >= 0) parent[after.At[t]] = before.At[t];
            foreach (int t in targets)
                foreach (int area in after.Touching(t)) weight[area] = weight.TryGetValue(area, out int n) ? n + 1 : 1;
            var main = new Dictionary<int, int>();
            foreach (var p in parent)
            {
                long Weight(int a) { return (weight.TryGetValue(a, out int n) ? n : 0) * 100000L + after.Sizes[a]; }
                if (!main.TryGetValue(p.Value, out int best) || Weight(p.Key) > Weight(best)) main[p.Value] = p.Key;
            }
            var cutTargets = new HashSet<int>();
            foreach (int t in targets)
            {
                HashSet<int> now = after.Touching(t);
                foreach (int old in before.Touching(t)) if (!main.TryGetValue(old, out int m) || !now.Contains(m)) cutTargets.Add(t);
            }
            lost.AddRange(cutTargets);
            var cutAreas = new HashSet<int>(cutTargets.SelectMany(after.Touching));
            for (int t = 0; t < after.At.Length; t++)
            {
                int a = after.At[t];
                if (a < 0 || main[parent[a]] == a) continue;
                if (after.Sizes[a] >= RoomSize || cutAreas.Contains(a)) lost.Add(t);
            }
            return lost;
        }

        /// <summary>Puts the planned blockers on the map. Returns how many.</summary>
        public int Apply(FalloutMap map, ProtoDatabase db)
        {
            ProtoInfo blocker = SceneryBlockers.SeeThroughProto(db);
            return Hexes.Sum(h => SceneryBlockers.Put(map, h.Key, h.Value, blocker).Count);
        }

        /// <summary>Object numbers a map still has for new objects.</summary>
        public static int FreeIds(FalloutMap map)
        {
            var used = new HashSet<int>(map.AllObjectsRecursive().Select(o => o.Id).Where(id => id > 0 && id < MapConstants.PlayerObjectId));
            return MapConstants.PlayerObjectId - 1 - used.Count;
        }
    }
}
