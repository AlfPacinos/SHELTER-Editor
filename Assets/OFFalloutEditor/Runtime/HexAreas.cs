using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>
    /// The areas a level falls apart into: from any hex of an area every other hex of it can be walked to.
    /// The neighbours are worked out once, so a whole level takes about a millisecond.
    /// </summary>
    public sealed class HexAreas
    {
        private static int[] next;

        /// <summary>Area number of each hex, or -1 where it is blocked.</summary>
        public readonly int[] At = new int[MapConstants.HexCount];
        /// <summary>Hexes in each area.</summary>
        public readonly List<int> Sizes = new List<int>();

        public HexAreas(ICollection<int> blocked)
        {
            const int Open = -2;
            for (int i = 0; i < At.Length; i++) At[i] = Open;
            foreach (int t in blocked) if (t >= 0 && t < At.Length) At[t] = -1;
            int[] near = Neighbours;
            var stack = new int[At.Length];
            for (int start = 0; start < At.Length; start++)
            {
                if (At[start] != Open) continue;
                int area = Sizes.Count, size = 0, top = 0;
                At[start] = area;
                stack[top++] = start;
                while (top > 0)
                {
                    int from = stack[--top] * 6;
                    size++;
                    for (int i = from; i < from + 6; i++)
                        if (near[i] >= 0 && At[near[i]] == Open) { At[near[i]] = area; stack[top++] = near[i]; }
                }
                Sizes.Add(size);
            }
        }

        /// <summary>The areas an object on a hex can be reached from: its own hex, or the ones beside it when it is blocked.</summary>
        public HashSet<int> Touching(int tile)
        {
            var areas = new HashSet<int>();
            if (At[tile] >= 0) { areas.Add(At[tile]); return areas; }
            foreach (int n in HexLattice.Ring1(tile)) if (At[n] >= 0) areas.Add(At[n]);
            return areas;
        }

        /// <summary>Six for each hex, in the order of HexLattice.Offsets; -1 is off the map.</summary>
        private static int[] Neighbours
        {
            get
            {
                if (next != null) return next;
                var all = new int[MapConstants.HexCount * 6];
                for (int t = 0; t < MapConstants.HexCount; t++)
                    for (int i = 0; i < 6; i++) all[t * 6 + i] = HexLattice.Step(t, HexLattice.Offsets[i]);
                return next = all;
            }
        }
    }
}
