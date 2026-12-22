using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Cave tilesets. Cave walls must fit on every side, so a tileset never starts from loose sprites: it takes a whole cave
    /// (one of the game, or a map the user drew) and swaps sprites one for one, so each piece keeps its place and shape.
    /// </summary>
    public sealed partial class Tileset
    {
        public const string Wall = "wall", Scenery = "scenery", Tile = "tile";

        /// <summary>Takes the cave on one elevation of a map into the tileset: floor, walls and rocks. People, items and scripts stay out.</summary>
        public void TakeCave(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, ArtNames names)
        {
            FalloutMap m = FalloutMap.CreateNew("CAVE.MAP", FalloutGame.Fallout2);
            var tiles = new HashSet<int>();
            for (int s = 0; s < MapConstants.SquareCount; s++)
            {
                int tile = (int)(map.Tiles[elevation][s] & 0x0FFF);
                m.Tiles[0][s] = ((uint)MapConstants.NoTile << 16) | (uint)tile;
                if (tile > MapConstants.NoTile) tiles.Add(tile);
            }
            foreach (MapObject o in map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && (CaveBrush.Copyable(db, art, o) || BuildingTemplate.IsBlocker(db, o.Pid))))
            {
                MapObject c = o.Clone();
                c.Elevation = 0; c.Sid = -1; c.ScriptIndex = -1;
                m.Objects[0].Add(c);
            }
            MapObject person = map.Objects[elevation].FirstOrDefault(o => o != null && o.Tile >= 0 && (PidUtil.IsExitGrid(o.Pid) || o.ObjectType == ObjectType.Critter));
            m.EnteringTile = elevation == map.EnteringElevation || person == null ? map.EnteringTile : person.Tile;
            m.EnteringElevation = 0;
            CaveMap = Convert.ToBase64String(FalloutMapIO.WriteBytes(m, db.SubtypeOf));
            BaseCave = "";
            Numbers = tiles.Select(t => new TilesetNumber { Tile = true, Number = t, Art = names.OfTile(t) })
                .Concat(m.Objects[0].Select(o => o.Pid).Distinct().Select(p => new TilesetNumber { Number = p, Art = names.OfPid(p) })).ToList();
        }

        /// <summary>The cave map kept in the file, with its numbers changed to those of the loaded game.</summary>
        public FalloutMap ReadCaveMap(ProtoDatabase db, ArtNames names, List<string> problems)
        {
            FalloutMap m;
            try { m = FalloutMapIO.ReadBytes(Convert.FromBase64String(CaveMap), db.SubtypeOf); }
            catch (Exception ex) { problems.Add("The cave map in this tileset cannot be read in this game: " + ex.Message); return null; }
            var tiles = new Dictionary<int, int>();
            var pids = new Dictionary<int, ProtoInfo>();
            var missing = new List<string>();
            foreach (TilesetNumber n in Numbers.Where(n => n.Art.Length > 0))
            {
                if (n.Tile)
                {
                    if (names.OfTile(n.Number) == n.Art) continue;
                    if (names.Tiles.TryGetValue(n.Art, out int t)) tiles[n.Number] = t; else missing.Add(n.Art);
                }
                else if (names.OfPid(n.Number) != n.Art)
                {
                    if ((PidUtil.TypeOf(n.Number) == (int)ObjectType.Wall ? names.Walls : names.Scenery).TryGetValue(n.Art, out ProtoInfo p)) pids[n.Number] = p; else missing.Add(n.Art);
                }
            }
            Missing(missing, "cave sprites", problems);
            if (tiles.Count > 0)
                for (int s = 0; s < MapConstants.SquareCount; s++)
                    if (tiles.TryGetValue((int)(m.Tiles[0][s] & 0x0FFF), out int t)) m.Tiles[0][s] = (m.Tiles[0][s] & 0xFFFF0000u) | (uint)t;
            foreach (MapObject o in m.Objects[0]) if (pids.TryGetValue(o.Pid, out ProtoInfo p)) { o.Pid = p.Pid; o.Fid = p.Fid; }
            return m;
        }

        /// <summary>
        /// Adds the cave to the brush and returns its style. Every cave of the same art is swapped too, because one cave alone
        /// has too few shapes for the cave planner. Null when something is missing.
        /// </summary>
        public CaveBrush.Style AddCave(CaveBrush brush, ProtoDatabase db, GameArt art, ArtNames names, List<string> problems)
        {
            string family = "own:" + Name;
            brush.RemoveOwn(family);
            CaveBrush.Style source;
            if (CaveMap.Length > 0)
            {
                FalloutMap m = ReadCaveMap(db, names, problems);
                if (m == null || problems.Count > 0) return null;
                source = brush.LearnOwn(m, family, Name, db, art, out string why);
                if (source == null) { problems.Add(why); return null; }
            }
            else
            {
                source = brush.Styles.FirstOrDefault(s => !s.Mine && s.Maps.Contains(BaseCave));
                if (source == null) { problems.Add(BaseCave.Length == 0 ? "Pick a cave to start from." : "This game has no cave " + BaseCave + "."); return null; }
            }
            var protos = new Dictionary<(string, string), ProtoInfo>();
            var tiles = new Dictionary<int, int>();
            var missing = new List<string>();
            foreach (TilesetSwap s in Swaps)
            {
                if (s.Kind == Tile) { if (names.Tiles.TryGetValue(s.To, out int to)) { if (names.Tiles.TryGetValue(s.From, out int from)) tiles[from] = to; } else missing.Add(s.To); }
                else if ((s.Kind == Wall ? names.Walls : names.Scenery).TryGetValue(s.To, out ProtoInfo p)) protos[(s.Kind, s.From)] = p;
                else missing.Add(s.To);
            }
            Missing(missing, "cave sprites", problems);
            // A tile cannot be floor and rock at once: the walls would stand in the wrong places.
            foreach (var t in tiles)
                if (brush.RockTiles.Contains(t.Value) != brush.RockTiles.Contains(t.Key) && brush.KnowsTile(t.Value))
                    problems.Add(names.OfTile(t.Value) + " is " + (brush.RockTiles.Contains(t.Value) ? "rock top" : "floor") + " in the game's caves, so it cannot stand in for " + names.OfTile(t.Key) + ", which is " + (brush.RockTiles.Contains(t.Key) ? "rock top" : "floor") + ".");
            if (problems.Count > 0) return null;
            foreach (var t in tiles) if (brush.RockTiles.Contains(t.Key)) brush.AddOwnRock(family, t.Value);
            List<CaveBrush.Style> all = CaveMap.Length > 0 ? new List<CaveBrush.Style> { source } : brush.Styles.Where(s => !s.Mine && s.Family == source.Family).ToList();
            CaveBrush.Style result = null;
            foreach (CaveBrush.Style s in all)
            {
                CaveBrush.Style copy = Swap(s, family, protos, tiles, names);
                if (s == source) { result = copy; brush.Styles.Insert(brush.Styles.Count(x => x.Mine), copy); }
                else brush.Relatives.Add(copy);
            }
            return result;
        }

        private CaveBrush.Style Swap(CaveBrush.Style from, string family, Dictionary<(string, string), ProtoInfo> protos, Dictionary<int, int> tiles, ArtNames names)
        {
            var style = new CaveBrush.Style { Family = family, Mine = true, Title = "* " + Name };
            foreach (string m in from.Maps) style.Maps.Add(Name + "/" + m);
            var pids = new Dictionary<int, ProtoInfo>();
            ProtoInfo New(int pid)
            {
                if (pids.TryGetValue(pid, out ProtoInfo p)) return p;
                protos.TryGetValue((PidUtil.TypeOf(pid) == (int)ObjectType.Wall ? Wall : Scenery, names.OfPid(pid)), out p);
                return pids[pid] = p;
            }
            foreach (int pid in from.DarkPids) style.DarkPids.Add(New(pid) == null ? pid : New(pid).Pid);
            foreach (int pid in from.CliffPids) style.CliffPids.Add(New(pid) == null ? pid : New(pid).Pid);
            foreach (CaveBrush.SquareSample s in from.Samples)
            {
                var c = new CaveBrush.SquareSample { Source = s.Source, Square = s.Square, Key = s.Key, Floor = tiles.TryGetValue(s.Floor, out int t) ? t : s.Floor };
                foreach (MapObject o in s.Objects)
                {
                    MapObject n = o.Clone();
                    ProtoInfo p = New(o.Pid);
                    if (p != null) { n.Pid = p.Pid; n.Fid = p.Fid; }
                    c.Objects.Add(n);
                }
                style.Add(c);
            }
            return style;
        }

        /// <summary>The sprites a cave is made of, most used first: kind, name and how often.</summary>
        public static List<(string kind, string name, int count)> SpritesOf(CaveBrush brush, CaveBrush.Style style, ProtoDatabase db, ArtNames names)
        {
            var count = new Dictionary<(string, string), int>();
            void Inc(string kind, string name) { if (name.Length > 0) count[(kind, name)] = count.TryGetValue((kind, name), out int c) ? c + 1 : 1; }
            foreach (CaveBrush.Style s in style.Mine ? new[] { style } : brush.Styles.Where(s => !s.Mine && s.Family == style.Family))
                foreach (CaveBrush.SquareSample q in s.Samples)
                {
                    Inc(Tile, names.OfTile(q.Floor));
                    foreach (MapObject o in q.Objects.Where(o => !BuildingTemplate.IsBlocker(db, o.Pid) && !BuildingTemplate.IsHiddenWall(o.Pid))) Inc(o.ObjectType == ObjectType.Wall ? Wall : Scenery, names.OfPid(o.Pid));
                }
            return count.OrderBy(c => c.Key.Item1 == Wall ? 0 : c.Key.Item1 == Tile ? 1 : 2).ThenByDescending(c => c.Value).Select(c => (c.Key.Item1, c.Key.Item2, c.Value)).ToList();
        }
    }
}
