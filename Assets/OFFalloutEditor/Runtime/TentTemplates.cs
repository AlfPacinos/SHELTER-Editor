using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Finds the tents of the game's maps. Tents never change size (8 x 10 hexes), so each kind is copied whole. Only the pieces
    /// that most copies share are kept: walls, poles, blocking hexes and roof, not the furniture of one owner.
    /// </summary>
    public sealed class TentFinder
    {
        private const int MaxKinds = 4, MinWalls = 20, Reach = 3, RoofMargin = 6;
        private const double Share = 0.6;
        private static readonly string[] HideWalls = { "yar" }, RagWalls = { "ylf", "yrt" }, BackWalls = { "ybk" }, Roofs = { "arrf", "yrf" };

        private sealed class Copy
        {
            public string Map;
            public int X0, Y0, W, H, Elevation;
            public bool Hide;
            public readonly List<(int x, int y, TemplatePiece piece)> Pieces = new List<(int, int, TemplatePiece)>();
            public readonly List<(int x, int y, uint roof)> Roof = new List<(int, int, uint)>();
        }

        private readonly Dictionary<string, List<Copy>> kinds = new Dictionary<string, List<Copy>>();
        private readonly Dictionary<int, string> prefixes = new Dictionary<int, string>();

        public int Found { get { return kinds.Values.Sum(k => k.Count); } }

        public void Add(FalloutMap map, int e, string mapName, ProtoDatabase db, GameArt art)
        {
            var left = map.Objects[e].Where(o => o != null && o.Tile >= 0 && IsTentWall(BuildingTemplates.Prefix(o.Pid, db, art, prefixes))).ToList();
            while (left.Count >= MinWalls)
            {
                List<MapObject> walls = TakeGroup(left);
                if (walls.Count >= MinWalls) AddCopy(map, e, mapName, db, art, walls);
            }
        }

        private static bool IsTentWall(string prefix) { return HideWalls.Contains(prefix) || RagWalls.Contains(prefix) || BackWalls.Contains(prefix); }

        /// <summary>Takes one tent out of the list: walls that stand near each other.</summary>
        private static List<MapObject> TakeGroup(List<MapObject> left)
        {
            var group = new List<MapObject> { left[0] };
            left.RemoveAt(0);
            for (int i = 0; i < group.Count; i++)
            {
                int x = BuildingGeometry.Hx(group[i].Tile), y = BuildingGeometry.Hy(group[i].Tile);
                List<MapObject> near = left.Where(o => Math.Abs(BuildingGeometry.Hx(o.Tile) - x) <= Reach && Math.Abs(BuildingGeometry.Hy(o.Tile) - y) <= Reach).ToList();
                group.AddRange(near);
                left.RemoveAll(near.Contains);
            }
            return group;
        }

        private void AddCopy(FalloutMap map, int e, string mapName, ProtoDatabase db, GameArt art, List<MapObject> walls)
        {
            int x0 = walls.Min(o => BuildingGeometry.Hx(o.Tile)), y0 = walls.Min(o => BuildingGeometry.Hy(o.Tile));
            var copy = new Copy
            {
                Map = mapName, X0 = x0, Y0 = y0, Elevation = e,
                W = walls.Max(o => BuildingGeometry.Hx(o.Tile)) - x0 + 1, H = walls.Max(o => BuildingGeometry.Hy(o.Tile)) - y0 + 1,
                Hide = walls.Any(o => HideWalls.Contains(BuildingTemplates.Prefix(o.Pid, db, art, prefixes)))
            };
            foreach (MapObject o in map.Objects[e])
            {
                if (o == null || o.Tile < 0 || (o.ObjectType != ObjectType.Wall && o.ObjectType != ObjectType.Scenery)) continue;
                int x = BuildingGeometry.Hx(o.Tile) - x0, y = BuildingGeometry.Hy(o.Tile) - y0;
                if (x < -1 || y < -1 || x > copy.W || y > copy.H) continue;
                copy.Pieces.Add((x, y, new TemplatePiece { Pid = o.Pid, Rotation = o.Rotation, Flags = o.Flags }));
            }
            for (int y = -RoofMargin; y < copy.H + RoofMargin; y++)
                for (int x = -RoofMargin; x < copy.W + RoofMargin; x++)
                {
                    int hx = x0 + x, hy = y0 + y;
                    if ((hx & 1) != 0 || (hy & 1) != 0 || !BuildingGeometry.Inside(hx, hy)) continue;
                    uint roof = map.Tiles[e][BuildingGeometry.SquareOf(hx, hy)] >> 16;
                    int id = (int)(roof & 0x0FFF);
                    if (id > 1 && id < db.TileNames.Length && Roofs.Contains(BuildingGeometry.StylePrefix((db.TileNames[id] ?? "").ToLowerInvariant()))) copy.Roof.Add((x, y, roof));
                }
            string key = (x0 & 1) + "" + (y0 & 1) + ":" + string.Join(" ", walls.Select(o => (BuildingGeometry.Hx(o.Tile) - x0) + "." + (BuildingGeometry.Hy(o.Tile) - y0) + "." + o.Pid).OrderBy(s => s));
            if (!kinds.TryGetValue(key, out List<Copy> same)) kinds[key] = same = new List<Copy>();
            same.Add(copy);
        }

        /// <summary>The most common tents, hide tents first.</summary>
        public List<BuildingTemplate> Styles()
        {
            var result = new List<BuildingTemplate>();
            int hide = 0, rag = 0;
            foreach (List<Copy> copies in kinds.Values.Where(k => k.Count >= 2).OrderByDescending(k => k.Count).Take(MaxKinds).OrderByDescending(k => k[0].Hide))
            {
                Copy first = copies[0];
                var t = new BuildingTemplate
                {
                    IsTent = true, Family = "tent", SourceMap = first.Map, Uses = copies.Count, Elevation = first.Elevation,
                    X0 = first.X0, Y0 = first.Y0, W = first.W, H = first.H,
                    Label = first.Hide ? "Hide tent " + ++hide : "Rag tent " + ++rag
                };
                int need = (int)Math.Ceiling(copies.Count * Share);
                foreach (var g in copies.SelectMany(c => c.Pieces.GroupBy(p => (p.x, p.y, p.piece.Pid, p.piece.Rotation)).Select(p => p.First())).GroupBy(p => (p.x, p.y, p.piece.Pid, p.piece.Rotation)))
                {
                    if (g.Count() < need) continue;
                    if (!t.Cells.TryGetValue((g.Key.x, g.Key.y), out List<TemplatePiece> cell)) t.Cells[(g.Key.x, g.Key.y)] = cell = new List<TemplatePiece>();
                    cell.Add(g.First().piece);
                }
                foreach (var g in copies.SelectMany(c => c.Roof).GroupBy(r => (r.x, r.y, r.roof)))
                    if (g.Count() >= need) t.TentRoof[(g.Key.x, g.Key.y)] = g.Key.roof;
                result.Add(t);
            }
            return result;
        }
    }

    public sealed partial class BuildingTemplate
    {
        /// <summary>A tent is copied whole, at its one size.</summary>
        public bool IsTent;
        /// <summary>Roof tiles of a tent, by hex offset from its corner.</summary>
        public readonly Dictionary<(int, int), uint> TentRoof = new Dictionary<(int, int), uint>();

        private BuildingEdit StampTent(FalloutMap map, int elevation, ProtoDatabase db, int ax, int ay, int bx, int by)
        {
            var result = new BuildingEdit();
            Snap(ax, ay, bx, by, out int x0, out int y0, out int w, out int h);
            result.X0 = x0; result.Y0 = y0; result.W = w; result.H = h;
            map.EnsureElevation(elevation);
            var cells = Cells.Where(c => BuildingGeometry.Inside(x0 + c.Key.Item1, y0 + c.Key.Item2)).ToList();
            var clear = new HashSet<int>(cells.Select(c => BuildingGeometry.Tile(x0 + c.Key.Item1, y0 + c.Key.Item2)));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) clear.Add(BuildingGeometry.Tile(x0 + x, y0 + y));
            ClearCells(map, elevation, clear, db);
            foreach (var c in cells) result.Objects += Place(map, elevation, db, c.Value, BuildingGeometry.Tile(x0 + c.Key.Item1, y0 + c.Key.Item2));
            foreach (var r in TentRoof)
            {
                int hx = x0 + r.Key.Item1, hy = y0 + r.Key.Item2;
                if (!BuildingGeometry.Inside(hx, hy)) continue;
                int sq = BuildingGeometry.SquareOf(hx, hy);
                map.Tiles[elevation][sq] = (r.Value << 16) | (map.Tiles[elevation][sq] & 0xFFFFu);
                result.Squares++;
            }
            result.Done = true;
            result.Message = "Put up " + Label + " (test): " + result.Objects + " pieces, roof on " + result.Squares + " squares. The ground stays as it was.";
            return result;
        }
    }
}
