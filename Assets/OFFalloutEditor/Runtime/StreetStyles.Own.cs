using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Roads the user made as tilesets, listed before the streets of the game.</summary>
    public sealed partial class StreetStyles
    {
        private readonly Dictionary<string, Profile[]> own = new Dictionary<string, Profile[]>();
        private IEnumerable<string> OwnKinds { get { return own.Keys.OrderBy(k => k); } }

        public void ClearOwn() { own.Clear(); }

        /// <summary>Adds a road; returns the name the street list knows it by.</summary>
        public string AddOwn(Profile[] road)
        {
            string kind = "own|" + road[0].Side;
            own[kind] = road;
            return kind;
        }

        public static bool IsOwn(string kind) { return kind != null && kind.StartsWith("own|"); }

        /// <summary>Lays the tiles of the user's road. On another of its kind the road goes on and the curb is left out.</summary>
        private static int DrawOwn(uint[] tiles, Profile p, int a0, int a1, int cross)
        {
            int start = cross - p.Left - p.Width / 2, changed = 0;
            for (int a = a0; a <= a1; a++)
                for (int i = 0; i < p.Span; i++)
                {
                    int c = start + i;
                    if (c < 0 || c >= 100) continue;
                    int s = Sq(p.Dir, a, c), tile = p.Usual(i, a);
                    bool road = i >= p.Left && i < p.Left + p.Width;
                    if (tile <= MapConstants.NoTile || !road && p.RoadTiles.Contains((int)(tiles[s] & 0x0FFF))) continue;
                    tiles[s] = tiles[s] & 0xFFFFF000u | (uint)tile;
                    changed++;
                }
            return changed;
        }
    }
}
