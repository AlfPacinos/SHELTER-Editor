using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Cave brush: which maps of the loaded game hold caves.</summary>
    public sealed partial class CaveBrush
    {
        private static readonly string[] RockTops = { "cav4009", "cav4010" };
        private const int MostFoundCaves = 24, FewCaves = 4;

        /// <summary>The caves of Fallout 2 by name. A game with other maps (Sonora, Nevada...) has its caves found by their floor.</summary>
        private static List<(string, FalloutMap)> CaveMapsOf(GameFileSystem vfs, ProtoDatabase db)
        {
            var known = new List<(string, FalloutMap)>();
            var found = new List<(string name, FalloutMap map, int floor)>();
            List<string> all = vfs.ListMapNames();
            List<string> named = all.Where(n => CaveMaps.Contains(NameOf(n))).ToList();
            foreach (string n in named) if (ReadCave(vfs, db, n) is FalloutMap map) known.Add((NameOf(n), map));
            if (known.Count(k => CaveFloor(k.Item2, db) > 0) >= FewCaves) return known;
            foreach (string n in all)
            {
                FalloutMap map = ReadCave(vfs, db, n);
                int floor = map == null ? 0 : CaveFloor(map, db);
                if (floor > 0) found.Add((NameOf(n), map, floor));
            }
            // The maps with most cliffs show the most ways a cave wall can run.
            return found.OrderByDescending(f => f.floor).ThenBy(f => f.name, StringComparer.Ordinal).Take(MostFoundCaves).Select(f => (f.name, f.map)).ToList();
        }

        /// <summary>In some games a critter stands on the rock somewhere. Then the name tells it, or that it covers much and carries almost nothing.</summary>
        private void AddRock(Dictionary<int, int> count, Dictionary<int, int> hosts, int total, ProtoDatabase db)
        {
            if (RockTiles.Count > 0) return;
            foreach (int t in count.Keys)
                if (t < db.TileNames.Length && RockTops.Contains(Path.GetFileNameWithoutExtension(db.TileNames[t] ?? "").ToLowerInvariant())) RockTiles.Add(t);
            if (RockTiles.Count > 0) return;
            foreach (var kv in count)
                if (kv.Value * 50 >= total && hosts[kv.Key] * 200 < kv.Value && IsCaveTile(db, kv.Key)) RockTiles.Add(kv.Key);
        }

        /// <summary>A vault or a bunker dug into the rock has cave floor round it, but its own walls: not a cave style, unless there is nothing else.</summary>
        private static List<Style> CavesOnly(ICollection<Style> styles)
        {
            List<Style> cliffs = styles.Where(s => s.Maps.Any(m => CaveMaps.Contains(m.Split(' ')[0])) || s.Family == "ca" || s.Family.StartsWith("cave", StringComparison.Ordinal)).ToList();
            return cliffs.Count > 0 ? cliffs : styles.ToList();
        }

        private static string NameOf(string map) { return Path.GetFileNameWithoutExtension(map).ToUpperInvariant(); }

        private static FalloutMap ReadCave(GameFileSystem vfs, ProtoDatabase db, string name)
        {
            try { return FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); }
            catch (Exception) { return null; }
        }

        /// <summary>Cliff pieces on the levels that are mostly cave floor. A vault or a cellar in the rock has other walls.</summary>
        private static int CaveFloor(FalloutMap map, ProtoDatabase db)
        {
            int walls = 0;
            for (int e = 0; e < MapConstants.ElevationCount; e++)
                if (map.HasElevation(e) && MostlyCave(map.Tiles[e], db)) walls += map.Objects[e].Count(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid));
            return walls;
        }

        private static bool IsCaveTile(ProtoDatabase db, int tile) { return tile < db.TileNames.Length && (db.TileNames[tile] ?? "").StartsWith("cav", StringComparison.OrdinalIgnoreCase); }

        private static bool MostlyCave(uint[] tiles, ProtoDatabase db)
        {
            int used = 0, cave = 0;
            for (int s = 0; s < tiles.Length; s++)
            {
                int t = (int)(tiles[s] & 0x0FFF);
                if (t <= 1 || t >= db.TileNames.Length) continue;
                used++;
                if (IsCaveTile(db, t)) cave++;
            }
            return used > 0 && cave * 2 >= used;
        }
    }
}
