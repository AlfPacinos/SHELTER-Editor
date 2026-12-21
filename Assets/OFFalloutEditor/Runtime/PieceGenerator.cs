using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum PieceMapKind { DesertEncounter, Town, RuinedCity }

    public sealed class PieceMapParameters
    {
        public string Name = "GENMAP.MAP";
        public int Seed = 1;
        public PieceMapKind Kind = PieceMapKind.DesertEncounter;
        /// <summary>0 small, 1 medium, 2 large.</summary>
        public int Size = 1;
        /// <summary>How much scenery, ruins or buildings: 0 to 100.</summary>
        public int Density = 50;
        /// <summary>Label of the building style for towns (empty: the most used one).</summary>
        public string BuildingStyle = "";
    }

    /// <summary>What the generator copies from the game maps: learned once, reused for every map.</summary>
    public sealed class PieceKit
    {
        public ProtoDatabase Db;
        public TileBlend Blend;
        public List<BuildingTemplate> Buildings = new List<BuildingTemplate>();
        public RuinFragments Ruins;
        /// <summary>Ground family and scenery of a group of game maps (DESERT, CITY).</summary>
        public readonly Dictionary<string, string> Ground = new Dictionary<string, string>();
        /// <summary>Other ground families each group of maps uses near the start (at least 1 in 100 squares).</summary>
        public readonly Dictionary<string, HashSet<string>> Families = new Dictionary<string, HashSet<string>>();
        public readonly Dictionary<string, List<(int pid, int count)>> Scenery = new Dictionary<string, List<(int, int)>>();

        public static readonly string[] Groups = { "DESERT", "CITY" };

        /// <summary>Black squares the maps use to hide the void.</summary>
        private static bool IsFiller(GameArt art, MapObject o)
        {
            string path = art?.ResolveObjectArt(o.Fid) ?? "";
            return System.IO.Path.GetFileName(path).StartsWith("black", StringComparison.OrdinalIgnoreCase);
        }

        public void LearnGroups(GameFileSystem vfs, GameArt art)
        {
            foreach (string group in Groups)
            {
                var families = new Dictionary<string, int>();
                var scenery = new Dictionary<int, int>();
                foreach (string name in vfs.ListMapNames().Where(n => n.ToUpperInvariant().StartsWith(group)))
                {
                    FalloutMap m;
                    try { m = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), Db.SubtypeOf); } catch (Exception) { continue; }
                    int e = m.EnteringElevation;
                    if (!m.HasElevation(e)) continue;
                    // Only the ground around the start counts: outside the play area the maps are filled with black.
                    int es = CaveBrush.SquareOf(Math.Max(0, m.EnteringTile));
                    for (int s = 0; s < 10000; s++)
                    {
                        if (Math.Abs(s % 100 - es % 100) > 20 || Math.Abs(s / 100 - es / 100) > 20) continue;
                        int t = (int)(m.Tiles[e][s] & 0x0FFF);
                        string f = Blend.FamilyOfTile(t);
                        if (f.Length > 0 && t > 1) families[f] = families.TryGetValue(f, out int c) ? c + 1 : 1;
                    }
                    foreach (MapObject o in m.Objects[e].Where(o => o.Tile >= 0 && o.Sid < 0 && o.ObjectType == ObjectType.Scenery && !PidUtil.IsExitGrid(o.Pid)
                        && o.Pid != PieceGenerator.ScrollBlockerPid && !BuildingTemplate.IsBlocker(Db, o.Pid) && !BuildingTemplate.IsDoor(Db, o.Pid) && !IsFiller(art, o)))
                        scenery[o.Pid] = scenery.TryGetValue(o.Pid, out int c) ? c + 1 : 1;
                }
                if (families.Count > 0) Ground[group] = families.OrderByDescending(kv => kv.Value).First().Key;
                int total = families.Values.Sum();
                Families[group] = new HashSet<string>(families.Where(kv => kv.Value * 100 >= total).Select(kv => kv.Key));
                Scenery[group] = scenery.Where(kv => kv.Value >= 2).Select(kv => (kv.Key, kv.Value)).ToList();
            }
        }
    }

    /// <summary>
    /// Makes a map from pieces of the game's own maps: ground with learned edges, roads, streets, houses and ruins,
    /// then makes it playable (start hex, exit grids to the world map, scroll blockers).
    /// </summary>
    public static partial class PieceGenerator
    {
        public const int ScrollBlockerPid = 0x0500000C;
        private const int Mid = 50;

        public static string Generate(FalloutMap map, PieceMapParameters p, PieceKit kit)
        {
            var random = new Random(p.Seed);
            int r = 16 + p.Size * 8;
            int s0x = Mid - r, s1x = Mid + r, s0y = Mid - r, s1y = Mid + r;
            map.EnsureElevation(0);
            string group = p.Kind == PieceMapKind.RuinedCity ? "CITY" : "DESERT";
            string ground = kit.Ground.TryGetValue(group, out string g) ? g : kit.Blend.BrushFamilies().FirstOrDefault() ?? "";
            for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, kit.Blend.InnerTile(ground, random, 1), 0, false);

            var used = new HashSet<int>();   // hexes taken by houses, ruins and streets
            string detail;
            switch (p.Kind)
            {
                case PieceMapKind.Town: detail = MakeTown(map, p, kit, random, ground, s0x, s1x, s0y, s1y, used); break;
                case PieceMapKind.RuinedCity: detail = MakeRuins(map, p, kit, random, ground, s0x, s1x, s0y, s1y, used); break;
                default: detail = MakeDesert(map, p, kit, random, ground, s0x, s1x, s0y, s1y, used); break;
            }
            int scenery = Scatter(map, kit, kit.Scenery.TryGetValue(group, out var list) ? list : new List<(int, int)>(), random, s0x, s1x, s0y, s1y, used,
                (r * r * 4) * p.Density / (p.Kind == PieceMapKind.Town ? 2400 : 900));
            string playable = MakePlayable(map, kit.Db, s0x, s1x, s0y, s1y, used, random);
            return "Generated " + p.Kind + " (" + (2 * r + 1) + " x " + (2 * r + 1) + " squares, ground " + ground + "): " + detail + ", " + scenery + " scenery. " + playable;
        }

        /// <summary>Hex box of a square box (the two hexes of each square, both rows).</summary>
        private static void HexBox(int s0x, int s1x, int s0y, int s1y, out int hx0, out int hx1, out int hy0, out int hy1)
        {
            hx0 = 199 - (2 * s1x + 1); hx1 = 199 - 2 * s0x;
            hy0 = 2 * s0y; hy1 = 2 * s1y + 1;
        }

        private static int Scatter(FalloutMap map, PieceKit kit, List<(int pid, int count)> pool, Random random, int s0x, int s1x, int s0y, int s1y, HashSet<int> used, int count)
        {
            if (pool.Count == 0) return 0;
            HexBox(s0x + 2, s1x - 2, s0y + 2, s1y - 2, out int hx0, out int hx1, out int hy0, out int hy1);
            int sum = pool.Sum(t => t.count), placed = 0;
            for (int i = 0; i < count * 3 && placed < count; i++)
            {
                int tile = BuildingGeometry.Tile(random.Next(hx0, hx1 + 1), random.Next(hy0, hy1 + 1));
                if (HexLattice.Disc(tile, 2).Any(used.Contains)) continue;
                int roll = random.Next(sum), pid = pool[0].pid;
                foreach (var t in pool) { roll -= t.count; if (roll < 0) { pid = t.pid; break; } }
                if (!kit.Db.TryGet(pid, out ProtoInfo proto)) continue;
                map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, proto, tile, 0, random.Next(6), false));
                foreach (int h in HexLattice.Disc(tile, 1)) used.Add(h);
                placed++;
            }
            return placed;
        }

        /// <summary>Start hex on free ground near the middle, exit grids to the world map on the edges, scroll blockers just outside.</summary>
        private static string MakePlayable(FalloutMap map, ProtoDatabase db, int s0x, int s1x, int s0y, int s1y, HashSet<int> used, Random random)
        {
            var blocked = new HashSet<int>(map.Objects[0].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery)).Select(o => o.Tile));
            int middle = BuildingGeometry.Tile(100, 100), start = middle;
            for (int ring = 1; ring < 60 && (blocked.Contains(start) || used.Contains(start)); ring++)
            {
                var free = HexLattice.Disc(middle, ring).Where(t => !blocked.Contains(t) && !used.Contains(t)).ToList();
                if (free.Count > 0) start = free[0];
            }
            map.EnteringTile = start; map.EnteringElevation = 0; map.EnteringRotation = random.Next(6);

            HexBox(s0x, s1x, s0y, s1y, out int hx0, out int hx1, out int hy0, out int hy1);
            int exits = 0, blockers = 0;
            if (db.TryGet(MapConstants.ExitGridFirstPid, out ProtoInfo grid))
                foreach (int t in BoxLine(hx0 + 1, hx1 - 1, hy0 + 1, hy1 - 1))
                {
                    MapObject o = MapObjectFactory.CreateFromProto(map, grid, t, 0, 0, false);
                    if (o.Data.Length >= 5) { o.Data[1] = -2; o.Data[2] = -1; o.Data[3] = 0; o.Data[4] = 0; }
                    map.Objects[0].Add(o);
                    exits++;
                }
            if (db.TryGet(ScrollBlockerPid, out ProtoInfo scroll))
                foreach (int t in BoxLine(hx0 - 2, hx1 + 2, hy0 - 2, hy1 + 2)) { map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, scroll, t, 0, 0, false)); blockers++; }
            return "Start at hex " + start + ", " + exits + " exit grids to the world map, " + blockers + " scroll blockers.";
        }

        private static IEnumerable<int> BoxLine(int hx0, int hx1, int hy0, int hy1)
        {
            for (int x = hx0; x <= hx1; x++) { yield return BuildingGeometry.Tile(x, hy0); yield return BuildingGeometry.Tile(x, hy1); }
            for (int y = hy0 + 1; y < hy1; y++) { yield return BuildingGeometry.Tile(hx0, y); yield return BuildingGeometry.Tile(hx1, y); }
        }
    }
}
