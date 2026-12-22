using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for cave tilesets: swapped sprites in the game's caves, and a cave the user drew.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestCaveTilesets(GameFileSystem vfs, ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var names = new ArtNames(db, art);
            int styles = caves.Styles.Count, rocks = caves.RockTiles.Count;
            CaveBrush.Style source = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            var sprites = Tileset.SpritesOf(caves, source, db, names);
            Check(sprites.Count(s => s.kind == Tileset.Wall) > 20 && sprites.Any(s => s.kind == Tileset.Tile), "Cave tileset: lists the sprites of the caves it starts from (" + sprites.Count + ")");
            // Every walkable floor tile becomes one other tile, and the most used cliff another cliff.
            string to = names.Tiles.Keys.First(n => n.StartsWith("edg500")), cliff = sprites.First(s => s.kind == Tileset.Wall).name, other = sprites.Where(s => s.kind == Tileset.Wall).Skip(1).First().name;
            var t = new Tileset { Kind = TilesetKind.Cave, Name = "Sand cave", BaseCave = "CAVE6" };
            foreach (var s in sprites.Where(s => s.kind == Tileset.Tile && !caves.RockTiles.Contains(names.Tile(s.name)))) t.Swaps.Add(new TilesetSwap { Kind = Tileset.Tile, From = s.name, To = to });
            t.Swaps.Add(new TilesetSwap { Kind = Tileset.Wall, From = cliff, To = other });
            var problems = new List<string>();
            CaveBrush.Style own = SaveAndLoad(t).AddCave(caves, db, art, names, problems);
            Check(own != null && caves.Styles[0] == own && own.Label == "* Sand cave", "Cave tileset: the swapped cave is first in the list" + (problems.Count > 0 ? ": " + string.Join(" ", problems) : ""));
            if (own != null) TestOwnCave(db, art, caves, own, "tileset_cave_swap", map => map.Tiles[0].Count(q => (q & 0x0FFF) == names.Tile(to)) > 300 && map.Objects[0].Count(o => names.OfPid(o.Pid) == cliff) <= caves.Mouths.SelectMany(m => m.Squares).SelectMany(s => s.objects).Count(o => names.OfPid(o.Pid) == cliff));
            // A map drawn by the user: CAVE6 itself, taken into the file.
            FalloutMap drawn = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("CAVE6.MAP"), db.SubtypeOf);
            var mine = new Tileset { Kind = TilesetKind.Cave, Name = "My cave" };
            mine.TakeCave(drawn, drawn.EnteringElevation, db, art, names);
            Check(SaveAndLoad(mine).ReadCaveMap(db, names, problems).Objects[0].All(o => o.ObjectType != ObjectType.Critter && o.ObjectType != ObjectType.Item && o.Sid < 0), "Cave tileset from a map: people, items and scripts stay out");
            own = SaveAndLoad(mine).AddCave(caves, db, art, names, problems);
            Check(own != null, "Cave tileset: a cave map you drew becomes a cave style" + (problems.Count > 0 ? ": " + string.Join(" ", problems) : ""));
            if (own != null) TestOwnCave(db, art, caves, own, "tileset_cave_map", map => true);
            var none = new Tileset { Kind = TilesetKind.Cave, Name = "Empty" };
            none.TakeCave(FalloutMap.CreateNew("E.MAP", FalloutGame.Fallout2), 0, db, art, names);
            problems.Clear();
            Check(none.AddCave(caves, db, art, names, problems) == null && problems.Count == 1, "Cave tileset: a map without a cave is refused: " + string.Join(" ", problems));
            problems.Clear();
            string rock = sprites.First(s => s.kind == Tileset.Tile && caves.RockTiles.Contains(names.Tile(s.name))).name;
            var mixed = new Tileset { Kind = TilesetKind.Cave, Name = "Mixed", BaseCave = "CAVE6" };
            mixed.Swaps.Add(new TilesetSwap { Kind = Tileset.Tile, From = t.Swaps[0].From, To = rock });
            Check(mixed.AddCave(caves, db, art, names, problems) == null, "Cave tileset: a floor tile cannot become rock top: " + string.Join(" ", problems));
            foreach (string n in new[] { "own:Sand cave", "own:My cave", "own:Empty", "own:Mixed" }) caves.RemoveOwn(n);
            Check(caves.Styles.Count == styles && caves.RockTiles.Count == rocks && caves.Relatives.Count == 0, "Removing cave tilesets leaves the game's caves as they were");
        }


        private static void TestOwnCave(ProtoDatabase db, GameArt art, CaveBrush caves, CaveBrush.Style style, string shot, System.Func<FalloutMap, bool> looks)
        {
            var plan = new CavePlan();
            PaintBlock(plan, 3, 4, 2, CavePlan.Floor);
            PaintBlock(plan, 6, 5, 2, CavePlan.Floor);
            PaintBlock(plan, 5, 5, 1, CavePlan.Floor);
            for (int gy = 1; gy <= 3; gy++) PaintBlock(plan, 3, gy, 1, CavePlan.Floor);
            plan.PlaceEntrance(caves.Mouths.FirstOrDefault(m => m.Dir == 2) ?? caves.Mouths.First(), 33, 8);
            var map = FalloutMap.CreateNew("OWNCAVE.MAP", FalloutGame.Fallout2);
            string report = CaveGenerator.Generate(map, 0, db, CaveGenerator.PrepareModules(caves, style, db), plan, 7, null, out int start, art);
            CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
            int errors = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Count(i => i.Severity == IssueSeverity.Error);
            Check(start >= 0 && errors == 0 && c.RockLeaks == 0 && c.UnreachedCells == 0 && looks(map), "Cave planner with " + style.Label + ": the whole cave can be walked, no way into the rock (" + report + " " + c + ")");
            int mid = CaveBrush.HexesOfSquare(44 * 100 + 50).First();
            SaveBuildingShot(map, art, shot, BuildingGeometry.Hx(mid), BuildingGeometry.Hy(mid), 0.45f, false);
        }
    }
}
