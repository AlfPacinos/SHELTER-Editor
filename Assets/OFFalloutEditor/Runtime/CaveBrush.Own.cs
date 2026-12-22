using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Caves from tilesets of the user, beside the caves of the game.</summary>
    public sealed partial class CaveBrush
    {
        /// <summary>Swapped copies of the other caves with the same art: they only lend modules, and are not in the list to pick from.</summary>
        public readonly List<Style> Relatives = new List<Style>();
        private HashSet<int> knownTiles;

        /// <summary>True when the game's caves use the tile.</summary>
        public bool KnowsTile(int tile)
        {
            if (knownTiles == null) knownTiles = new HashSet<int>(Styles.Where(s => !s.Mine).SelectMany(s => s.Samples).Select(s => s.Floor));
            return knownTiles.Contains(tile);
        }

        private readonly Dictionary<string, HashSet<int>> ownRock = new Dictionary<string, HashSet<int>>();

        /// <summary>Marks a tile as rock top for as long as the tileset is loaded.</summary>
        internal void AddOwnRock(string family, int tile)
        {
            if (!RockTiles.Add(tile)) return;
            if (!ownRock.TryGetValue(family, out HashSet<int> list)) ownRock[family] = list = new HashSet<int>();
            list.Add(tile);
        }

        public void RemoveOwn(string family)
        {
            if (ownRock.TryGetValue(family, out HashSet<int> rock)) RockTiles.ExceptWith(rock);
            ownRock.Remove(family);
            Styles.RemoveAll(s => s.Mine && s.Family == family);
            Relatives.RemoveAll(s => s.Family == family);
            FamilyCuts.Remove(family);
        }

        /// <summary>Learns a cave the user drew, the same way as the game's own. Null when the map holds no usable cave.</summary>
        internal Style LearnOwn(FalloutMap map, string family, string name, ProtoDatabase db, GameArt art, out string why)
        {
            why = "";
            // Rock tops nobody has seen before: common tiles that cannot be walked to.
            HashSet<int> walk = WalkableSquares(map, 0, db);
            if (walk.Count >= 50)
            {
                var all = Enumerable.Range(0, MapConstants.SquareCount).Select(s => (s, (int)(map.Tiles[0][s] & 0x0FFF))).Where(t => t.Item2 > MapConstants.NoTile).ToList();
                foreach (var g in all.GroupBy(t => t.Item2))
                    if (g.Count() * 50 >= all.Count && !KnowsTile(g.Key) && g.Count(t => walk.Contains(t.s)) * 20 <= g.Count()) AddOwnRock(family, g.Key);
            }
            var found = new Dictionary<string, Style>();
            if (!LearnMap(map, name, 0, db, art, found) || found.Count == 0)
            {
                why = "The map has no cave to learn: it needs at least 50 walkable floor squares closed in by cave walls, and the entrance on the cave floor.";
                return null;
            }
            Style style = found.Values.First();
            if (style.Samples.Any(s => (s.Key & 256) != 0)) return style;
            why = "The cave has no rock around its floor. Paint rock top tiles behind the cave walls.";
            return null;
        }
    }
}
