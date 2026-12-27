using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestWorldLocations(GameFileSystem vfs, GameArt art)
        {
            WorldLocations w = WorldLocations.Load(vfs);
            WorldLocation arroyo = w.Locations.FirstOrDefault();
            Check(w.Locations.Count >= 50 && arroyo != null && arroyo.Name == "Arroyo" && arroyo.X == 184 && arroyo.Y == 133 && arroyo.Entrances.Count == 5,
                "World map: city.txt gives " + w.Locations.Count + " locations; Arroyo at " + arroyo?.X + "," + arroyo?.Y + " with " + arroyo?.Entrances.Count + " entrances");
            Check(w.Maps.Count > 100 && w.MapByName("Arroyo Bridge")?.File == "ARBRIDGE.MAP", "World map: entrance map names find their files (" + w.Maps.Count + " maps; Arroyo Bridge -> " + w.MapByName("Arroyo Bridge")?.File + ")");
            Check(w.Validate().Count == 0, "World map: the game's own locations pass the checks (" + string.Join(" | ", w.Validate().Take(3)) + ")");
            WorldMapPick pick = WorldMapOpen.Target(w, arroyo);
            Check(pick != null && !string.IsNullOrEmpty(pick.File) && pick.Entrance != null, "World map: double click opens the first entrance map of a location (" + (pick == null ? "none" : pick.File) + ")");
            var probe = new WorldLocation { Name = "Probe" };
            probe.Entrances.Add(new WorldEntrance { On = false, Map = "Arroyo Bridge", Tile = 1 });
            probe.Entrances.Add(new WorldEntrance { On = true, Map = "Arroyo Bridge", Tile = 2 });
            WorldMapPick skipped = WorldMapOpen.Target(w, probe);
            Check(skipped != null && skipped.Entrance != null && skipped.Entrance.Tile == 2, "World map: double click skips off entrances and picks an on one");
            Check(WorldMapOpen.Target(w, new WorldLocation()) == null, "World map: a location with no map has no double click target");

            // Write, read back, compare.
            w.Locations.Add(new WorldLocation { Name = "Test Place", X = 700, Y = 800, StartOn = false, Size = "Large", LockState = "On" });
            w.Locations.Last().Entrances.Add(new WorldEntrance { Map = "Arroyo Bridge", Tile = 20100, Elevation = 0, Rotation = 2 });
            string text = w.Write();
            var again = new WorldLocations();
            typeof(WorldLocations).GetMethod("ReadCities", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(again, new object[] { text });
            bool same = again.Locations.Count == w.Locations.Count && again.Locations.Zip(w.Locations, (a, b) =>
                a.Name == b.Name && a.X == b.X && a.Y == b.Y && a.StartOn == b.StartOn && a.Size == b.Size && a.LockState == b.LockState && a.TownmapArt == b.TownmapArt
                && a.Entrances.Count == b.Entrances.Count && a.Entrances.Zip(b.Entrances, (p, q) => p.On == q.On && p.Map == q.Map && p.Tile == q.Tile && p.TownX == q.TownX && p.Rotation == q.Rotation).All(s => s)).All(s => s);
            Check(same, "World map: city.txt written by the editor reads back the same (" + again.Locations.Count + " locations, new one: " + again.Locations.Last().Name + ")");

            Texture2D tex = FalloutMapPlayEditor.BuildWorldMapTexture(vfs, art);
            Check(tex != null && tex.width >= 1000 && tex.height >= 1000, "World map: the picture is built from the wrldmp tiles (" + (tex == null ? "none" : tex.width + " x " + tex.height) + ")");
            if (tex != null)
            {
                Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "of_buildings"));
                File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "of_buildings", "worldmap.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }
    }
}
