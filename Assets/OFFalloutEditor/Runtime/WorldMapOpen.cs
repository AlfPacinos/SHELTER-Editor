using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The map a world map location opens: a file and the entrance it starts on.</summary>
    public sealed class WorldMapPick
    {
        public string File = "";
        public WorldEntrance Entrance;
    }

    /// <summary>Finds the map behind a location: its first entrance that is on, then any entrance with a map.</summary>
    public static class WorldMapOpen
    {
        public static WorldMapPick Target(WorldLocations world, WorldLocation location)
        {
            if (world == null || location == null) return null;
            foreach (bool on in new[] { true, false })
            {
                foreach (WorldEntrance e in location.Entrances.Where(e => e != null && e.On == on))
                {
                    WorldMapEntry map = world.MapByName(e.Map);
                    if (map != null && !string.IsNullOrEmpty(map.File))
                        return new WorldMapPick { File = map.File, Entrance = e };
                }
            }
            return null;
        }
    }
}
