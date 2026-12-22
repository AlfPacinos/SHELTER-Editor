using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class CaveBrush
    {
        /// <summary>Squares within the margin of the open squares: the ones a cave changes.</summary>
        public static HashSet<int> Around(IEnumerable<int> open, int margin)
        {
            var set = new HashSet<int>();
            foreach (int s in open)
                for (int dy = -margin; dy <= margin; dy++)
                    for (int dx = -margin; dx <= margin; dx++)
                    {
                        int x = s % 100 + dx, y = s / 100 + dy;
                        if (x >= 0 && y >= 0 && x < 100 && y < 100) set.Add(y * 100 + x);
                    }
            return set;
        }

        /// <summary>
        /// The squares a critter can really walk on in an original cave: hexes reached from the start, the exit grids and
        /// the critters, around boulders and cliffs. A square counts when at least two of its four hexes are reached.
        /// </summary>
        internal static HashSet<int> WalkableSquares(FalloutMap map, int elevation, ProtoDatabase db)
        {
            HashSet<int> blocked = CaveCheck.Blocked(map, elevation, db);
            var seeds = new List<int>();
            if (elevation == map.EnteringElevation && map.EnteringTile >= 0) seeds.Add(map.EnteringTile);
            foreach (MapObject o in map.Objects[elevation].Where(o => o.Tile >= 0 && (PidUtil.IsExitGrid(o.Pid) || o.ObjectType == ObjectType.Critter)))
            {
                seeds.Add(o.Tile);
                seeds.AddRange(HexLattice.Ring1(o.Tile));
            }
            var walk = new HashSet<int>();
            var queue = new Queue<int>();
            foreach (int s in seeds)
                if (s >= 0 && s < MapConstants.HexCount && !blocked.Contains(s) && walk.Add(s)) queue.Enqueue(s);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Ring1(queue.Dequeue()))
                    if (n >= 0 && n < MapConstants.HexCount && !blocked.Contains(n) && walk.Add(n)) queue.Enqueue(n);
            // A cave that leaks out to the whole map (no edge blockers) tells nothing: the caller falls back to the floor tiles.
            if (walk.Count > MapConstants.HexCount / 2) return new HashSet<int>();
            var count = new Dictionary<int, int>();
            foreach (int h in walk) { int s = SquareOf(h); count[s] = count.TryGetValue(s, out int c) ? c + 1 : 1; }
            return new HashSet<int>(count.Where(kv => kv.Value >= 2).Select(kv => kv.Key));
        }
    }
}
