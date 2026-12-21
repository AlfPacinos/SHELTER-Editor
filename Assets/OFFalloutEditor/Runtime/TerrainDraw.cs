using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Draws caves (walls closing around an open area) and turns houses into ruins.</summary>
    public static class TerrainDraw
    {
        /// <summary>The 4 hexes on a floor square.</summary>
        public static IEnumerable<int> HexesOfSquare(int square)
        {
            int rx = square % 100, sy = square / 100;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++) yield return (2 * sy + j) * 200 + 2 * rx + i;
        }

        /// <summary>Hexes around the open area that touch it: where the cave walls stand.</summary>
        public static HashSet<int> Edge(HashSet<int> open)
        {
            var edge = new HashSet<int>();
            foreach (int t in open)
                foreach (int n in HexLattice.Ring1(t))
                    if (!open.Contains(n)) edge.Add(n);
            return edge;
        }

        /// <summary>
        /// Makes the open hexes a cave: cave floor under them, and on every hex around them the rock piece the original
        /// caves use for that shape of edge, or an invisible blocker. Walls and blockers already on those hexes are replaced.
        /// </summary>
        public static int DrawCave(FalloutMap map, int elevation, ProtoDatabase db, TerrainKits.CaveKit kit, HashSet<int> open, Random random)
        {
            map.EnsureElevation(elevation);
            HashSet<int> edge = Edge(open);
            // Rock: the hexes up to two steps from the open floor, as deep as the original caves place pieces.
            var rock = new HashSet<int>(edge);
            foreach (int t in edge) foreach (int n in HexLattice.Ring1(t)) if (!open.Contains(n)) rock.Add(n);
            var touched = new HashSet<int>(open);
            touched.UnionWith(rock);
            map.Objects[elevation].RemoveAll(o => touched.Contains(o.Tile) && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)));

            // Rock: squares near the cave with no open hex get the dark rock-top tiles, as in the original caves.
            // Floor and roof tiles follow the rock around each square, so slopes and roof edges line up.
            var openSquares = new HashSet<int>(open.Select(TerrainKits.SquareOf));
            var region = new HashSet<int>();
            foreach (int s in openSquares)
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int x = s % 100 + dx, y = s / 100 + dy;
                        if (x >= 0 && y >= 0 && x < 100 && y < 100) region.Add(y * 100 + x);
                    }
            Func<int, bool> isRock = q => !openSquares.Contains(q);
            foreach (int s in region)
            {
                int mask = TerrainKits.RockMask(s, isRock);
                int fallback = TerrainKits.Weighted(kit.Floor, random, 1);
                map.SetTileArtId(elevation, s, false, TerrainKits.ByMask(openSquares.Contains(s) ? kit.FloorByMask : kit.RockByMask, mask, random, fallback), 0, true);
            }

            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            int placed = 0;
            var chosen = new Dictionary<int, TerrainKits.Sample>();
            foreach (int t in WalkOrder(rock))
            {
                TerrainKits.Sample s = TerrainKits.Choose(kit, t, HexLattice.Signature(t, open.Contains), chosen, random);
                if (s != null) chosen[t] = s;
                int pid = s != null ? s.Pid : 0;
                ProtoInfo proto = pid != 0 && db.TryGet(pid, out ProtoInfo p) ? p : blocker;
                if (proto == null) continue;
                map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, proto, t, elevation, 0, false));
                if (pid != 0) placed++;
            }
            // A few loose rocks along the walls, as in the original caves.
            var nearWall = open.Where(t => HexLattice.Ring1(t).Any(edge.Contains)).ToList();
            for (int i = 0; i < nearWall.Count / 25 && kit.Rocks.Count > 0; i++)
            {
                int t = nearWall[random.Next(nearWall.Count)];
                if (map.Objects[elevation].Any(o => o.Tile == t)) continue;
                if (db.TryGet(TerrainKits.Weighted(kit.Rocks, random, 0), out ProtoInfo loose))
                    map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, loose, t, elevation, random.Next(6), false));
            }
            return placed;
        }

        /// <summary>The edge hexes in walking order, each next to the one before where it can be, so pieces follow on.</summary>
        private static List<int> WalkOrder(HashSet<int> edge)
        {
            var order = new List<int>();
            var left = new HashSet<int>(edge);
            while (left.Count > 0)
            {
                int current = left.Min();
                while (current >= 0)
                {
                    left.Remove(current);
                    order.Add(current);
                    int next = -1;
                    foreach (int n in HexLattice.Ring1(current)) if (left.Contains(n)) { next = n; break; }
                    current = next;
                }
            }
            return order;
        }

    }
}
