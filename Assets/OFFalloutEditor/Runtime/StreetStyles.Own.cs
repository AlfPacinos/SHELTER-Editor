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
    }

    /// <summary>The tile a street of the game has most often at a place across it.</summary>
    internal static class StreetProfileTools
    {
        public static int Usual(this StreetStyles.Profile p, int across, int along)
        {
            if (p.Fixed != null) return p.Fixed[along % p.Repeat * p.Span + across];
            Dictionary<int, int> counts = p.Tiles[across, along & 1];
            return counts.Count == 0 ? MapConstants.NoTile : counts.OrderByDescending(kv => kv.Value).First().Key;
        }
    }
}
