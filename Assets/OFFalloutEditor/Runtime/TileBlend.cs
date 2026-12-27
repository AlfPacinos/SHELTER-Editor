using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What the road tools need from the game: its road tiles, its streets and the picture of the desert, read from every map.</summary>
    public sealed class TileBlend
    {
        public readonly string[] FamilyOf;
        /// <summary>Family -> tile -> count, for tiles surrounded by their own family.</summary>
        public readonly Dictionary<string, Dictionary<int, int>> Inner = new Dictionary<string, Dictionary<int, int>>();
        public int MapsRead;
        public readonly RoadTiles Roads;
        public readonly StreetStyles Streets;
        /// <summary>The 10 x 10 picture of the desert floor.</summary>
        public readonly SandBlock Sand;

        /// <summary>What the road brush paints: a name, and its letter in RoadTiles.</summary>
        private static readonly (string name, char kind)[] Kinds = { ("Asphalt road", 'R'), ("Sidewalk", 'C'), ("Dark earth", 'E'), ("Rough ground", 'D') };

        public TileBlend(string[] tileNames)
        {
            FamilyOf = tileNames.Select(Family).ToArray();
            Sand = new SandBlock(tileNames);
            Roads = new RoadTiles(tileNames);
            Streets = new StreetStyles(Roads, Sand);
        }

        /// <summary>The letters before the number, lower case: "ROAD12.FRM" is "road".</summary>
        public static string Family(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.ToLowerInvariant();
            int dot = s.IndexOf('.');
            if (dot >= 0) s = s.Substring(0, dot);
            int end = 0;
            while (end < s.Length && char.IsLetter(s[end])) end++;
            return s.Substring(0, end);
        }

        public string FamilyOfTile(int id) { return id >= 0 && id < FamilyOf.Length ? FamilyOf[id] : ""; }

        public static TileBlend Learn(GameFileSystem vfs, ProtoDatabase db, int maxMaps = 1000)
        {
            var blend = new TileBlend(db.TileNames);
            foreach (string name in vfs.ListMapNames().Take(maxMaps))
            {
                try
                {
                    byte[] data = vfs.ReadMapForEdit(name);
                    if (data == null) continue;
                    FalloutMap map = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                    for (int e = 0; e < MapConstants.ElevationCount; e++) if (map.HasElevation(e)) blend.Add(map.Tiles[e]);
                    blend.MapsRead++;
                }
                catch (Exception ex) { Debug.LogWarning(ex.Message); }
            }
            return blend;
        }

        public void Add(uint[] tiles)
        {
            Sand.Add(tiles);
            for (int s = 101; s < 9899; s++)
            {
                int t = (int)(tiles[s] & 0x0FFF);
                if (t <= 1 || s % 100 == 0 || s % 100 == 99) continue;
                string own = FamilyOfTile(t);
                bool inside = true;
                for (int k = 0; k < 9 && inside; k++) { int n = (int)(tiles[s + (k / 3 - 1) * 100 + k % 3 - 1] & 0x0FFF); inside = n <= 1 || FamilyOfTile(n) == own; }
                if (!inside) continue;
                if (!Inner.TryGetValue(own, out var inner)) Inner[own] = inner = new Dictionary<int, int>();
                inner[t] = inner.TryGetValue(t, out int c) ? c + 1 : 1;
            }
        }

        /// <summary>A tile of the family for the inside of an area, picked by how often the maps use it.</summary>
        public int InnerTile(string family, System.Random random, int fallback)
        {
            if (!Inner.TryGetValue(family, out var tiles) || tiles.Count == 0) return fallback;
            int sum = tiles.Values.Sum(), roll = random.Next(sum);
            foreach (var kv in tiles) { roll -= kv.Value; if (roll < 0) return kv.Key; }
            return fallback;
        }

        /// <summary>What the brush can paint with the tiles of this game.</summary>
        public List<string> BrushKinds() { return Kinds.Where(k => k.kind == 'D' ? Roads.Has("DDDD") && Roads.Has("DDSS") && Roads.Has("DSSS") : Roads.CanPaint(k.kind)).Select(k => k.name).ToList(); }

        /// <summary>Paints the squares and gives them and the squares beside them the tiles that fit. Returns the squares changed.</summary>
        public int Paint(FalloutMap map, int elevation, IEnumerable<int> squares, string kind, System.Random random)
        {
            char letter = Kinds.FirstOrDefault(k => k.name == kind).kind;
            if (letter == '\0') return 0;
            map.EnsureElevation(elevation);
            var painter = new RoadPainter(Roads, Sand, map.Tiles[elevation], random);
            foreach (int s in squares.Where(s => s >= 0 && s < MapConstants.SquareCount)) painter.Set(s, letter);
            painter.Lay();
            return painter.Finish().Count;
        }
    }
}
