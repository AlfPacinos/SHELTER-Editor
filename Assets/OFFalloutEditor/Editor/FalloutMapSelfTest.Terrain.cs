using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for the road brush: edge tiles learned from the game maps.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestRoadBrush(string root)
        {
            if (!Directory.Exists(root)) return;
            using (GameFileSystem vfs = GameFileSystem.Open(root))
            {
                var art = new GameArt(vfs);
                ProtoDatabase db = ProtoDatabase.Load(vfs);
                var lookup = MapIndexLookup.Build(vfs);
                var artemple = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("ARTEMPLE.MAP"), db.SubtypeOf);
                Check(lookup.Count > 50 && lookup.FileFor(artemple.MapIndex) == "ARTEMPLE.MAP", "Exit grid map numbers find their map files (" + lookup.Count + " maps; " + artemple.MapIndex + " -> " + lookup.FileFor(artemple.MapIndex) + ")");
                TestWorldLocations(vfs, art);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                TileBlend blend = TileBlend.Learn(vfs, db);
                TestGameRules(vfs, db, blend);
                TestGround(vfs, db, art);
                var families = blend.BrushFamilies();
                Check(blend.MapsRead > 100 && families.Count > 5, "Tile families with edges are learned from " + blend.MapsRead + " maps in " + watch.ElapsedMilliseconds + " ms: " + string.Join(", ", families.Take(12)));

                // The pairs the maps use most, then a diagonal road of the top pair across its ground.
                List<string> pairs = blend.TopPairs(10);
                Lines.Add("INFO road and ground pairs: " + string.Join(", ", pairs));
                string top = pairs.FirstOrDefault(p => !string.IsNullOrEmpty(p.Split('|')[1])) ?? "road|";
                string road = top.Split('|')[0], ground = top.Split('|')[1];
                var map = FalloutMap.CreateNew("ROAD.MAP", FalloutGame.Fallout2);
                var random = new Random(3);
                for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, blend.InnerTile(ground, random, 2), 0, true);
                var stroke = Enumerable.Range(0, 14).SelectMany(i => new[] { (40 + i) * 100 + 40 + i, (40 + i) * 100 + 41 + i }).ToList();
                int changed = blend.Paint(map, 0, stroke, road, 2, random);
                int edgeTiles = Enumerable.Range(0, 10000).Count(s => blend.IsEdgeOf((int)(map.Tiles[0][s] & 0x0FFF), road));
                Check(changed > stroke.Count && edgeTiles > 0, "The road brush paints " + road + " on " + ground + " and adds " + edgeTiles + " learned edge tiles (" + changed + " squares changed)");
                SaveBuildingShot(map, art, "road_" + road + "_on_" + ground, 104, 94, 0.8f, false);

                // Map browser preview of a real map.
                string name = vfs.ListMapNames().FirstOrDefault(n => n.ToUpperInvariant().StartsWith("ARTEMPLE")) ?? vfs.ListMapNames().First();
                FalloutMap real = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf);
                UnityEngine.Texture2D tex = MapPreview.Render(real, art, 320, 200);
                int lit = tex == null ? 0 : tex.GetPixels32().Count(c => c.r + c.g + c.b > 30);
                if (tex != null) { Directory.CreateDirectory(BuildingShotDir); File.WriteAllBytes(Path.Combine(BuildingShotDir, "preview_" + Path.GetFileNameWithoutExtension(name) + ".png"), UnityEngine.ImageConversion.EncodeToPNG(tex)); UnityEngine.Object.DestroyImmediate(tex); }
                Check(lit > 320 * 200 / 5, "The map browser preview draws " + name + " (" + lit + " lit pixels of " + 320 * 200 + ")");
            }
        }
    }
}
