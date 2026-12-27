using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What an encounter map is made of, cut whole from the encounter maps of the open game.</summary>
    public sealed partial class EncounterKit
    {
        /// <summary>The frame of a real map: exits, black covers, scroll blockers, cliffs and shore. All else is taken off.</summary>
        public sealed class Backdrop
        {
            public string Terrain = "", Map = "";
            public int Level, Start;
            public byte[] Bytes;
            /// <summary>Hexes the player sees and can use.</summary>
            public readonly HashSet<int> Open = new HashSet<int>();
            /// <summary>Squares with plain ground, also under the covers: new ground may be laid there.</summary>
            public readonly HashSet<int> Ground = new HashSet<int>();
            /// <summary>Squares with black floor, outside the play area.</summary>
            public readonly HashSet<int> Dark = new HashSet<int>();
            public readonly HashSet<int> Keep = new HashSet<int>();   // object numbers that stay
            public readonly HashSet<int> Solid = new HashSet<int>();  // hexes of cliffs and other things that stay
            public readonly HashSet<int> Exits = new HashSet<int>();
            /// <summary>Hexes where the original lets the player go.</summary>
            public int Room;
            /// <summary>Where the game may put the player on this map.</summary>
            public readonly List<int> Starts = new List<int>();
            /// <summary>Border hexes that get a hidden blocker, where taking off the old things opened a way out of the frame.</summary>
            public readonly List<int> Gaps = new List<int>();
            public (int x, int y) Sand;
        }

        /// <summary>A group that stood on an encounter map: a tent with its things, a farm house, a field, a wreck.</summary>
        public sealed class Lot
        {
            public string Label = "", Kind = "", Map = "";
            public int Count;
            public GroupClip Clip;
            /// <summary>For a ruin: the piece that Print ruin puts down.</summary>
            public RuinFragments.Fragment Ruin;
            /// <summary>Squares it covers, counted from its middle.</summary>
            /// <summary>The squares of the original map it was cut from.</summary>
            public HashSet<int> From = new HashSet<int>();
            public List<(int x, int y)> Shape = new List<(int, int)>();
            public HashSet<(int pid, int x, int y)> Marks = new HashSet<(int, int, int)>();
        }

        /// <summary>A block of forest: trees with what grows below them, counted from the first hex of the block.</summary>
        public sealed class Wood { public readonly List<(MapObject o, int x, int y)> Things = new List<(MapObject, int, int)>(); }

        public const int WoodSize = 10;
        public const int SmallLot = 12;
        public readonly List<Backdrop> Backdrops = new List<Backdrop>();
        /// <summary>Lots to choose from, and small things that lie around: bones, a cactus, a wreck.</summary>
        public readonly List<Lot> Lots = new List<Lot>(), Small = new List<Lot>(), Ruins = new List<Lot>();
        public readonly List<Wood> Woods = new List<Wood>();
        /// <summary>Grass and stones as they stand on each patch of rough ground, counted from the patch.</summary>
        public readonly Dictionary<GroundPatch, List<(MapObject o, int x, int y)>> Grass = new Dictionary<GroundPatch, List<(MapObject, int, int)>>();
        internal ProtoDatabase Db;
        internal GameArt Art;
        internal GroundLibrary Library;
        internal RuinFragments Pieces;
        internal StreetStyles Streets;

        private EncounterKit() { }

        public static EncounterKit Learn(GameFileSystem fs, ProtoDatabase db, GameArt art, GroundLibrary library, RuinFragments ruins = null, StreetStyles streets = null)
        {
            var kit = new EncounterKit { Db = db, Art = art, Library = library, Pieces = ruins, Streets = streets };
            if (ruins != null) kit.Ruins.AddRange(ruins.Fragments.Select(RuinLot));
            var read = new List<(string terrain, string name, byte[] bytes, FalloutMap map)>();
            foreach ((string terrain, string name) in EncounterMaps.Find(fs))
            {
                try
                {
                    byte[] bytes = fs.ReadMapForEdit(name + ".MAP");
                    FalloutMap map = FalloutMapIO.ReadBytes(bytes, db.SubtypeOf);
                    if (map.HasElevation(map.EnteringElevation) && map.EnteringTile >= 0) read.Add((terrain, name, bytes, map));
                }
                catch (Exception ex) { Debug.LogWarning(ex.Message); }
            }
            // The same thing on the same hex of three maps belongs to the land, not to the people who live there.
            var seen = new Dictionary<(int pid, int tile), int>();
            foreach (var r in read)
                foreach (var key in r.map.Objects[r.map.EnteringElevation].Where(o => o.Tile >= 0).Select(o => (o.Pid, o.Tile)).Distinct())
                    seen[key] = seen.TryGetValue(key, out int n) ? n + 1 : 1;
            MapMusic list = MapMusic.Load(fs);
            foreach (var r in read)
            {
                Backdrop back = kit.CutBackdrop(r.terrain, r.name, r.bytes, r.map, seen);
                if (back == null) continue;
                kit.Backdrops.Add(back);
                if (list != null) back.Starts.AddRange(list.Starts(r.name).Where(s => s.level == back.Level && back.Open.Contains(s.tile)).Select(s => s.tile));
                kit.CutLots(r.map, back);
                kit.CutWoods(r.map, back);
            }
            kit.Lots.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
            foreach (var same in kit.Lots.GroupBy(l => l.Label).Where(g => g.Count() > 1).ToList())
            {
                int n = 1;
                foreach (Lot lot in same.ToList()) lot.Label += " " + n++;
            }
            kit.LearnGrass(fs);
            return kit;
        }

        private static Lot RuinLot(RuinFragments.Fragment f)
        {
            int mx = BuildingGeometry.SquareOf((f.Hx0 + f.Hx1) / 2, f.Hy0) % 100, my = BuildingGeometry.SquareOf(f.Hx0, (f.Hy0 + f.Hy1) / 2) / 100;
            var lot = new Lot { Label = "Ruin, " + f.Label, Kind = "Ruin", Map = f.Source, Count = f.Objects.Count, Ruin = f };
            lot.Shape = f.Objects.Where(o => o.ObjectType == ObjectType.Wall).Select(o => HexShift.SquareOf(o.Tile)).Distinct().Select(s => (s % 100 - mx, s / 100 - my)).ToList();
            return lot;
        }

        /// <summary>What grows on a patch. Where the original was bare, it gets the grass of another patch.</summary>
        internal IEnumerable<(MapObject o, int x, int y)> GrassOn(GroundPatch patch, System.Random random)
        {
            Grass.TryGetValue(patch, out var own);
            if (own != null && own.Count * 3 >= patch.Count) return own;
            List<GroundPatch> green = Grass.Where(g => g.Value.Count * 2 >= g.Key.Count && g.Key.Count >= Math.Min(40, patch.Count)).Select(g => g.Key).ToList();
            if (green.Count == 0) return own ?? new List<(MapObject o, int x, int y)>();
            GroundPatch from = green[random.Next(green.Count)];
            var squares = new HashSet<(int, int)>(Enumerable.Range(0, patch.Count).Select(i => (patch.X[i], patch.Y[i])));
            int dx = patch.MinX + (patch.W - patch.MinX) / 2 - from.MinX - (from.W - from.MinX) / 2, dy = patch.MinY + (patch.H - patch.MinY) / 2 - from.MinY - (from.H - from.MinY) / 2;
            return Grass[from].Select(g => (g.o, g.x + dx, g.y + dy)).Where(g => squares.Contains((g.Item2, g.Item3))).ToList();
        }

        /// <summary>The name of an object's picture, in small letters, without number of the file ending.</summary>
        /// <summary>True when the game has a picture with this number.</summary>
        public bool HasPicture(int fid) { string path = Art.ResolveObjectArt(fid); return path != null && Art.GetFrame(path, 0, 0) != null; }

        public string NameOf(MapObject o) { return Path.GetFileNameWithoutExtension(Art.ResolveObjectArt(o.Fid) ?? "").ToLowerInvariant(); }

        private static bool StartsWith(string name, params string[] starts) { return starts.Any(s => name.StartsWith(s, StringComparison.Ordinal)); }
        internal static bool IsGrass(string name) { return StartsWith(name, "weed", "eggs", "bush", "roks", "grass"); }
        internal static bool IsTree(string name) { return StartsWith(name, "tree"); }
        private static bool IsPlant(string name) { return StartsWith(name, "corn", "cab", "maryj", "cac", "tre", "rock", "drock", "bone"); }
        private static bool IsCover(string name) { return StartsWith(name, "black"); }
        private static bool IsCliff(string name) { return StartsWith(name, "mount", "mnt"); }
        private static bool IsShore(string name) { return StartsWith(name, "shor"); }
        internal static bool IsFrame(MapObject o) { return PidUtil.IsExitGrid(o.Pid) || o.Pid == ScrollBlocker; }
        internal const int ScrollBlocker = 0x0500000C;

        /// <summary>Desert sand and the rough ground on it.</summary>
        private bool IsGround(int tile)
        {
            if (Library.Sand.IsSand(tile)) return true;
            string family = TileBlend.Family(Db.TileName(tile) ?? "");
            return family == "edg" || family == "edgs";
        }

        private bool IsDark(int tile) { return tile <= MapConstants.NoTile || TileBlend.Family(Db.TileName(tile) ?? "") == "bld"; }
    }
}
