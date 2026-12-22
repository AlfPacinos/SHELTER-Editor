using System;
using System.IO;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Newer engines read the start map from data/config/game#patch.cfg and no longer from ddraw.ini.</summary>
        private static void TestEngineStart()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_start_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                string file = GameTestRunner.EngineConfigPath(temp), ini = GameTestRunner.ConfigPath(temp);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(ini, "[Misc]\r\nStartingMap=OLD.MAP\r\n");
                GameTestRunner.ApplyStartingMap(temp, "A.MAP", out _);
                Check(!File.Exists(file), "Engine start: no settings file is made when the engine has none");
                GameTestRunner.RestoreConfig(temp, out _);

                int wrong = 0;
                foreach (string was in new[] { "[karma]\nmap=9\n\n[start]\nmap=old.map\n", "[karma]\nmap=9\n", "[start]\nyear=1\n\n[worldmap]\nx=1\n", "[start]\r\nmap = \r\n" })
                {
                    File.WriteAllText(file, was);
                    GameTestRunner.ApplyStartingMap(temp, "A.MAP", out _);
                    GameTestRunner.ApplyStartingMap(temp, "B.MAP", out _);
                    string set = File.ReadAllText(file).Replace("\r", "");
                    int section = set.IndexOf("[start]", StringComparison.Ordinal);
                    if (section < 0 || !set.Substring(section).Contains("\nmap=B.MAP\n") || set.Contains("A.MAP") || was.Contains("map=9") && !set.Contains("map=9")) wrong++;
                    if (!GameTestRunner.HasSavedConfig(temp)) wrong++;
                    GameTestRunner.RestoreConfig(temp, out string message);
                    if (File.ReadAllText(file).TrimEnd() != was.TrimEnd() || GameTestRunner.HasSavedConfig(temp) || !message.Contains("start map")) wrong++;
                }
                Check(wrong == 0, "Engine start: Test in Game sets the start map in game#patch.cfg too, and Restore puts it back (" + wrong + " wrong)");
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }
    }
}
