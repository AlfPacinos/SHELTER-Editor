using System;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>Self test for finding the game folder of a map file from another install.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGameRootOfMap()
        {
            string root = Path.Combine(Path.GetTempPath(), "of_root_test");
            string maps = Path.Combine(root, "mods", "foc", "maps");
            try
            {
                Directory.CreateDirectory(maps);
                File.WriteAllBytes(Path.Combine(root, "master.dat"), new byte[0]);
                string found = GameFileSystem.FindGameRootOf(Path.Combine(maps, "CLCAMP.MAP"));
                Check(GameFileSystem.SameFolder(found, root), "A map inside a mod folder finds its own game folder (" + found + ")");
                Check(GameFileSystem.FindGameRootOf(Path.Combine(Path.GetTempPath(), "LOOSE.MAP")) == null || !GameFileSystem.SameFolder(GameFileSystem.FindGameRootOf(Path.Combine(Path.GetTempPath(), "LOOSE.MAP")), root), "A map outside any game folder does not switch the game data");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (Exception) { }
            }
        }
    }
}
