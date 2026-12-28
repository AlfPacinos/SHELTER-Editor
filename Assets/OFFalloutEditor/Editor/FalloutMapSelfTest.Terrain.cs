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
                TestWorldPaint(vfs, art);
                TileBlend blend = TileBlend.Learn(vfs, db);
                TestGameRules(vfs, db, blend);
                TestGround(vfs, db, art);
                TestRoads(vfs, db, art, blend);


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
