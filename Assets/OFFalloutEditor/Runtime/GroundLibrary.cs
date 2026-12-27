using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// A patch of rough ground from an original map, whole. Around it, corners included, lies desert that follows the desert
    /// picture, so it fits on any desert when it moves by steps of 10 squares.
    /// </summary>
    public sealed class GroundPatch
    {
        /// <summary>Places in the desert picture, counted on from one block of it: x from 0 to 9 at the least.</summary>
        public readonly int[] X, Y, Tiles;
        public readonly int W, H, MinX, MinY;
        /// <summary>The squares around it, corners included: desert.</summary>
        public readonly List<(int x, int y)> Ring;
        /// <summary>The map it comes from, for checks.</summary>
        public string Map = "";
        public int Level, FromX, FromY;
        /// <summary>Patches of nearly the same outline share a number: a mod's version of a map has the same patches, a few tiles apart.</summary>
        public int Shape;
        public int Count { get { return Tiles.Length; } }

        public GroundPatch(List<(int x, int y, int tile)> squares)
        {
            X = squares.Select(s => s.x).ToArray(); Y = squares.Select(s => s.y).ToArray(); Tiles = squares.Select(s => s.tile).ToArray();
            W = X.Max() + 1; H = Y.Max() + 1; MinX = X.Min(); MinY = Y.Min();
            var own = new HashSet<(int, int)>(squares.Select(s => (s.x, s.y)));
            Ring = squares.SelectMany(s => Enumerable.Range(0, 9).Select(k => (s.x + k % 3 - 1, s.y + k / 3 - 1))).Where(n => !own.Contains(n)).Distinct().ToList();
        }

        private bool LooksLike(GroundPatch other)
        {
            var own = new HashSet<(int, int)>(Enumerable.Range(0, Count).Select(i => (X[i] - MinX, Y[i] - MinY)));
            int both = Enumerable.Range(0, other.Count).Count(i => own.Contains((other.X[i] - other.MinX, other.Y[i] - other.MinY)));
            return both * 4 >= (Count + other.Count - both) * 3;
        }

        public static void NumberShapes(List<GroundPatch> patches)
        {
            for (int i = 0; i < patches.Count; i++)
            {
                int like = patches.FindIndex(0, i, p => p.LooksLike(patches[i]));
                patches[i].Shape = like < 0 ? i : patches[like].Shape;
            }
        }

        public string Key() { return string.Join(",", Enumerable.Range(0, Count).Select(i => X[i] + ":" + Y[i] + ":" + Tiles[i])); }
    }

    /// <summary>The desert picture and the patches of rough ground on it, learned once from the maps in the game's archives.</summary>
    public sealed class GroundLibrary
    {
        private const int Size = SandBlock.Size;
        public readonly SandBlock Sand;
        public readonly RoadTiles Roads;
        public readonly List<GroundPatch> Patches = new List<GroundPatch>();
        public int MapsRead, DesertLevels;

        private GroundLibrary(string[] tileNames) { Sand = new SandBlock(tileNames); Roads = new RoadTiles(tileNames); }

        public static GroundLibrary Learn(GameFileSystem vfs, ProtoDatabase db)
        {
            var lib = new GroundLibrary(db.TileNames);
            var levels = new List<(string map, int level, uint[] tiles)>();
            foreach ((string name, byte[] data) in vfs.EveryArchiveMap())
            {
                try
                {
                    FalloutMap map = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                    for (int e = 0; e < MapConstants.ElevationCount; e++)
                    {
                        if (!map.HasElevation(e)) continue;
                        lib.Sand.Add(map.Tiles[e]);
                        levels.Add((name, e, map.Tiles[e]));
                    }
                    lib.MapsRead++;
                }
                catch (Exception ex) { Debug.LogWarning(ex.Message); }
            }
            if (!lib.Sand.Ready) return lib;
            bool[] rough = db.TileNames.Select(n => TileBlend.Family(n)).Select(f => f == "edg" || f == "edgs").ToArray();
            var seen = new HashSet<string>();
            foreach (var level in levels) lib.AddPatches(level.map, level.level, level.tiles, rough, seen);
            lib.Patches.Sort((a, b) => a.Count != b.Count ? a.Count.CompareTo(b.Count) : string.CompareOrdinal(a.Key(), b.Key()));
            GroundPatch.NumberShapes(lib.Patches);
            return lib;
        }

        /// <summary>How many squares each sand tile has on each place of a 10 x 10 block, and from that where the desert picture lies.</summary>
        public static (int x, int y) PlaceOf(SandBlock sand, uint[] tiles, out float match, out int count)
        {
            match = 0f; count = 0;
            if (tiles == null || !sand.Ready) return (0, 0);
            var here = new Dictionary<int, int>[Size * Size];
            for (int s = 0; s < tiles.Length; s++)
            {
                int t = (int)(tiles[s] & 0x0FFF);
                if (!sand.IsSand(t)) continue;
                int at = s / 100 % Size * Size + s % 100 % Size;
                if (here[at] == null) here[at] = new Dictionary<int, int>();
                here[at][t] = here[at].TryGetValue(t, out int c) ? c + 1 : 1;
                count++;
            }
            if (count == 0) return (0, 0);
            int best = -1, second = -1;
            (int x, int y) place = (0, 0);
            for (int o = 0; o < Size * Size; o++)
            {
                int fit = 0;
                for (int at = 0; at < Size * Size; at++)
                    if (here[at] != null && here[at].TryGetValue(sand.TileAt(at / Size * 100 + at % Size, (o % Size, o / Size)), out int c)) fit += c;
                if (fit > best) { second = best; best = fit; place = (o % Size, o / Size); }
                else if (fit > second) second = fit;
            }
            match = best / (float)count;
            // A small piece of desert tells its place too, when nearly all of it fits there and nowhere else.
            bool sure = count >= 200 ? match > 0.5f : count >= 12 && match >= 0.95f && second < best;
            return sure ? place : (0, 0);
        }

        /// <summary>Takes every closed patch of a level: only rough ground and its edges, with lined-up desert on all sides.</summary>
        private void AddPatches(string map, int level, uint[] tiles, bool[] rough, HashSet<string> seen)
        {
            (int x, int y) place = PlaceOf(Sand, tiles, out float match, out int count);
            if (count < 1000 || match < 0.8f) return;
            DesertLevels++;
            int Tile(int s) { return (int)(tiles[s] & 0x0FFF); }
            var done = new bool[tiles.Length];
            for (int start = 0; start < tiles.Length; start++)
            {
                if (done[start] || Tile(start) == Sand.TileAt(start, place)) continue;
                var piece = new List<int> { start };
                bool good = true;
                done[start] = true;
                for (int i = 0; i < piece.Count; i++)
                {
                    int x = piece[i] % 100, y = piece[i] / 100, t = Tile(piece[i]);
                    good &= t < rough.Length && rough[t] && !Sand.IsSand(t) && x > 0 && y > 0 && x < 99 && y < 99;
                    for (int ny = Math.Max(0, y - 1); ny <= Math.Min(99, y + 1); ny++)
                        for (int nx = Math.Max(0, x - 1); nx <= Math.Min(99, x + 1); nx++)
                        {
                            int n = ny * 100 + nx;
                            if (done[n] || Tile(n) == Sand.TileAt(n, place)) continue;
                            done[n] = true;
                            piece.Add(n);
                        }
                }
                if (!good) continue;
                int x0 = piece.Min(s => s % 100 + place.x) / Size * Size, y0 = piece.Min(s => s / 100 + place.y) / Size * Size;
                piece.Sort();
                var patch = new GroundPatch(piece.Select(s => (s % 100 + place.x - x0, s / 100 + place.y - y0, Tile(s))).ToList()) { Map = map, Level = level, FromX = x0 - place.x, FromY = y0 - place.y };
                if (seen.Add(patch.Key())) Patches.Add(patch);
            }
        }
    }
}
