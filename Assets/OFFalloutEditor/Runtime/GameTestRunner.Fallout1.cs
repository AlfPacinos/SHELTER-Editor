using System;
using System.Collections.Generic;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>Fallout 1 has no StartingMap setting: a test replaces the first map (V13ENT.MAP) and the game starts there on New Game.</summary>
    public static partial class GameTestRunner
    {
        public const string Fallout1StartMap = "V13ENT.MAP";

        /// <summary>Writes the test map under its own name and as the first map of Fallout 1. Restore puts both back.</summary>
        public static string WriteFallout1TestMap(string gameFolder, FalloutMap map, byte[] mapBytes, byte[] edgeBytes, string data)
        {
            string written = WriteTestMap(gameFolder, map, mapBytes, edgeBytes, data);
            string mapsDir = Path.Combine(data ?? Path.Combine(gameFolder, "data"), "maps");
            WriteTestFile(gameFolder, Path.Combine(mapsDir, Fallout1StartMap), mapBytes);
            string edg = Path.Combine(mapsDir, Path.GetFileNameWithoutExtension(Fallout1StartMap) + ".edg");
            WriteTestFile(gameFolder, edg, edgeBytes);
            return written;
        }
    }
}
