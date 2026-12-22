using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A floor or roof pattern ready to paint: the block repeats over the whole map, so strokes always line up.</summary>
    public sealed class FloorPattern
    {
        public string Name = "";
        public bool OnRoof;
        /// <summary>A ready-made floor of the game, not a tileset of the user.</summary>
        public bool Game;
        /// <summary>It belongs to the desert picture, so it moves with the desert of the map.</summary>
        public bool OnDesert;
        public (int x, int y) Move;
        public int W, H;
        public int[] Tiles;
        /// <summary>The first real tile, used as the brush tile while the pattern is picked.</summary>
        public int First { get { return Tiles.FirstOrDefault(t => t > MapConstants.NoTile); } }
        public int At(int square) { return Tiles[(square / MapConstants.SquareWidth + Move.y) % H * W + (square % MapConstants.SquareWidth + Move.x) % W]; }
        public bool Has(int tile) { return Array.IndexOf(Tiles, tile) >= 0; }
    }

    /// <summary>Floor and road tilesets.</summary>
    public sealed partial class Tileset
    {
        public FloorPattern ToPattern(ArtNames names, List<string> problems)
        {
            if (Pattern.Names.All(n => n.Length == 0)) problems.Add("The pattern has no tile yet.");
            Missing(Pattern.Names.Where(n => n.Length > 0 && !names.Tiles.ContainsKey(n)), "tiles", problems);
            return problems.Count > 0 ? null : new FloorPattern { Name = Name, OnRoof = OnRoof, W = Pattern.W, H = Pattern.H, Tiles = Pattern.Names.Select(names.Tile).ToArray() };
        }

        /// <summary>Copies a street of the game: its usual tile for every place across.</summary>
        public static Tileset FromStreet(StreetStyles streets, string kind, ArtNames names, string name)
        {
            var t = new Tileset { Kind = TilesetKind.Road, Name = name };
            for (int dir = 0; dir < 2; dir++)
            {
                StreetStyles.Profile p = streets.Best(kind, dir);
                TilesetRoad r = dir == 0 ? t.RoadA : t.RoadB;
                if (p == null) continue;
                r.Tiles = new TileGrid(p.Span, 2);
                r.Left = p.Left; r.Right = p.Right;
                for (int i = 0; i < p.Span; i++) for (int a = 0; a < 2; a++) r.Tiles.Set(i, a, names.OfTile(p.Usual(i, a)));
            }
            return t;
        }

        /// <summary>An empty road: one curb, "width" squares of road, one curb.</summary>
        public static Tileset NewRoad(string name, int width)
        {
            var t = new Tileset { Kind = TilesetKind.Road, Name = name };
            foreach (TilesetRoad r in new[] { t.RoadA, t.RoadB }) { r.Tiles = new TileGrid(width + 2, 1); r.Left = r.Right = 1; }
            return t;
        }

        /// <summary>Both cross-sections, ready to draw with.</summary>
        public StreetStyles.Profile[] ToRoad(ArtNames names, List<string> problems)
        {
            var result = new StreetStyles.Profile[2];
            for (int dir = 0; dir < 2; dir++)
            {
                TilesetRoad r = dir == 0 ? RoadA : RoadB;
                if (r.Tiles.Names.Any(n => n.Length == 0)) problems.Add("The " + (dir == 0 ? "first" : "second") + " direction has an empty slot.");
                if (r.Tiles.W - r.Left - r.Right < 1) problems.Add("The " + (dir == 0 ? "first" : "second") + " direction has no road between its curbs.");
                Missing(r.Tiles.Names.Where(n => n.Length > 0 && !names.Tiles.ContainsKey(n)), "tiles", problems);
                var p = new StreetStyles.Profile { Road = "own", Side = Name, Dir = dir, Left = r.Left, Right = r.Right, Width = r.Tiles.W - r.Left - r.Right, Count = 1, Repeat = r.Tiles.H, Fixed = r.Tiles.Names.Select(names.Tile).ToArray() };
                for (int a = 0; a < r.Tiles.H; a++) for (int i = r.Left; i < r.Left + p.Width; i++) p.RoadTiles.Add(p.Fixed[a * r.Tiles.W + i]);
                // A tile used for both curb and road cannot tell a crossing.
                for (int a = 0; a < r.Tiles.H; a++) for (int i = 0; i < r.Tiles.W; i++) if (i < r.Left || i >= r.Left + p.Width) p.RoadTiles.Remove(p.Fixed[a * r.Tiles.W + i]);
                result[dir] = p;
            }
            // Streets of both directions cross: each must know the road tiles of the other.
            result[0].RoadTiles.UnionWith(result[1].RoadTiles);
            result[1].RoadTiles.UnionWith(result[0].RoadTiles);
            return problems.Count > 0 ? null : result;
        }
    }
}
