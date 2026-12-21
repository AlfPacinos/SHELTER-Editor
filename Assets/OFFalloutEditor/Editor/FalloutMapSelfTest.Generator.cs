using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestPieceGenerator(GameFileSystem vfs, ProtoDatabase db, GameArt art, TileBlend blend, RuinFragments ruins)
        {
            var kit = new PieceKit { Db = db, Blend = blend, Ruins = ruins, Buildings = BuildingTemplates.Learn(vfs, db, art) };
            kit.LearnGroups(vfs, art);
            Lines.Add("INFO generator ground: " + string.Join(", ", kit.Ground.Select(kv => kv.Key + "=" + kv.Value + " (" + string.Join(" ", kit.Families[kv.Key]) + ")")) + "; scenery kinds: " + string.Join(", ", kit.Scenery.Select(kv => kv.Key + " " + kv.Value.Count)));
            foreach (PieceMapKind kind in new[] { PieceMapKind.DesertEncounter, PieceMapKind.Town, PieceMapKind.RuinedCity })
            {
                FalloutMap map = FalloutMap.CreateNew("GENTEST.MAP", FalloutGame.Fallout2);
                string summary = PieceGenerator.Generate(map, new PieceMapParameters { Kind = kind, Seed = 7, Size = 1, Density = 60 }, kit);
                var objects = map.Objects[0];
                var blocked = objects.Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery) && !PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile).ToHashSet();
                int exits = objects.Count(o => PidUtil.IsExitGrid(o.Pid)), scroll = objects.Count(o => o.Pid == PieceGenerator.ScrollBlockerPid);
                var errors = MapValidator.Validate(map, CompatibilityOptions.Sfall, db).Where(i => i.Severity == IssueSeverity.Error).ToList();
                bool roundTrip = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf).Objects[0].Count == objects.Count;
                bool content = kind == PieceMapKind.Town ? objects.Count(o => o.ObjectType == ObjectType.Wall) > 100 : kind == PieceMapKind.RuinedCity ? objects.Count(o => o.ObjectType == ObjectType.Wall) > 20 : objects.Count(o => o.ObjectType == ObjectType.Scenery) > 20;
                Check(exits > 50 && scroll > 50 && map.EnteringTile > 0 && !blocked.Contains(map.EnteringTile) && errors.Count == 0 && roundTrip && content,
                    "Generate map (" + kind + ") makes a playable map: " + summary + (errors.Count > 0 ? " ERRORS: " + string.Join(" | ", errors.Take(3).Select(i => i.Message)) : ""));
                SaveBuildingShot(map, art, "gen_" + kind, 100, 100, 0.32f, false);
            }
        }
    }
}
