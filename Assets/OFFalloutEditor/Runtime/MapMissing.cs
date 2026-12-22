using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>"What is missing" in the Check tab: friendly hints about what a map still needs. The game accepts a map without them.</summary>
    public static class MapMissing
    {
        public const string Category = "Missing";

        /// <summary>music and world are the game's lists; null when they are not loaded or belong to another game.</summary>
        public static List<ValidationIssue> Find(FalloutMap map, ProtoDatabase db, MapMusic music, WorldLocations world)
        {
            var hints = new List<ValidationIssue>();
            if (map == null) return hints;
            ValidationIssue Hint(string text, MapHelp help = MapHelp.None, List<MapObject> places = null)
            {
                hints.Add(new ValidationIssue { Severity = IssueSeverity.Info, Category = Category, Message = text, Help = help, Places = places });
                return hints[hints.Count - 1];
            }
            int number = music == null ? -1 : music.IndexOf(map.Name);
            if (music != null && number < 0) Hint(map.Name + " is not in the game's list of maps yet (maps.txt). Pick a music for it in the Map tab: that adds it.", MapHelp.Music).Many = "{0} maps are not in the list of maps.";
            if (number >= 0 && music.Of(map.Name).Length == 0) Hint("The map has no music.", MapHelp.Music);
            if (number >= 0 && map.MapIndex != number) Hint("The map says it is map " + map.MapIndex + ", but in maps.txt it is map " + number + ".").Fix = MapFix.MapNumber;

            if (map.HasElevation(map.EnteringElevation) && map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount && !MapFixes.HasFloor(map, map.EnteringElevation, map.EnteringTile))
            {
                ValidationIssue floor = Hint("There is no floor under the player start.", MapHelp.Floor);
                floor.Tile = map.EnteringTile;
                floor.Elevation = map.EnteringElevation;
            }
            if (db == null) return hints;
            MapWays ways = MapWays.Find(map, db, music == null ? 0 : music.Count, number);
            if (ways.Nowhere.Count > 0) Hint(Count(ways.Nowhere.Count, "ladder, stairs or exit grid leads", "ladders, stairs and exit grids lead") + " nowhere. This is right only if a script takes over. Set where they lead in the Objects tab.", MapHelp.None, ways.Nowhere);
            if (ways.Out == 0) Hint("Nothing leads off this map: no exit grid, and no ladder or stairs to another map.", MapHelp.Exits);
            else if (ways.OutReached == 0)
            {
                ValidationIssue closed = Hint("The player cannot walk from the start to any way out, not even over ladders and stairs.", MapHelp.Entrance);
                closed.Tile = map.EnteringTile;
                closed.Elevation = map.EnteringElevation;
            }
            if (number >= 0 && world != null && !world.Locations.Any(l => l.Entrances.Any(e => IsMap(world.MapByName(e.Map), map.Name))))
                Hint("This map belongs to no place on the world map. Add it there as an entrance of a place.", MapHelp.WorldMap);

            List<MapObject> silent = map.AllTopLevelObjects().Where(o => o.ObjectType == ObjectType.Critter && o.Sid == -1).ToList();
            if (silent.Count > 0) Hint(Count(silent.Count, "critter has", "critters have") + " no script, so there is no talking. Animals and guards may not need one.", MapHelp.None, silent);
            List<MapObject> empty = map.AllTopLevelObjects().Where(o => InventorySorter.IsStorage(o, db) && o.Inventory.Count == 0).ToList();
            if (empty.Count > 0) Hint(Count(empty.Count, "container is", "containers are") + " empty. Many game maps have some.", MapHelp.None, empty);
            return hints;
        }

        private static bool IsMap(WorldMapEntry entry, string name)
        {
            return entry != null && MapNaming.Normalize(entry.File) == MapNaming.Normalize(name);
        }

        private static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
    }
}
