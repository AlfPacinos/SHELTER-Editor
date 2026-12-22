using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Test in Game starts only what the user chose, and asks when nothing is chosen.</summary>
        private static void TestGameExe()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_exe_test_" + Guid.NewGuid().ToString("N")), a = Path.Combine(temp, "a"), b = Path.Combine(temp, "b");
            object Ask(string name, params object[] args) { return typeof(FalloutMapPlayEditor).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args); }
            try
            {
                foreach (string dir in new[] { a, b })
                {
                    Directory.CreateDirectory(dir);
                    foreach (string exe in new[] { "fallout2.exe", "fallout2HR.exe", "my engine.exe" }) File.WriteAllText(Path.Combine(dir, exe), "");
                    File.WriteAllText(Path.Combine(dir, "ddraw.ini"), "[Misc]\r\n");
                }
                Check(((string[])Ask("ExesIn", a)).Length == 3 && Ask("ChosenExe", a) == null, "Test in Game: all programs of the folder are offered, and none is chosen for you");
                using (var hand = new EditorHand(FalloutMap.CreateNew("EXE.MAP", FalloutGame.Fallout2), null, null))
                {
                    hand.Set("gameFolder", a);
                    hand.Call("RunMapInGame");
                    Check(hand.Get<string>("pendingModalTitle").Contains("Which program") && hand.Get<string[]>("pendingModalChoices").Length == 3 && !Directory.Exists(Path.Combine(a, "data")) && !GameTestRunner.HasSavedConfig(a), "Test in Game asks for the program first, with a button for each, and changes nothing until it is chosen");
                }
                Ask("ChooseExe", a, "fallout2HR.exe");
                Ask("ChooseExe", b, "my engine.exe");
                bool kept = (string)Ask("ChosenExe", a) == "fallout2HR.exe" && (string)Ask("ChosenExe", a.ToUpperInvariant() + "\\") == "fallout2HR.exe" && (string)Ask("ChosenExe", b) == "my engine.exe";
                File.Delete(Path.Combine(a, "fallout2HR.exe"));
                Check(kept && Ask("ChosenExe", a) == null, "Test in Game: the program is remembered for each game folder, and asked again when it is gone");
            }
            finally
            {
                Ask("ChooseExe", a, null); Ask("ChooseExe", b, null);
                try { Directory.Delete(temp, true); } catch (IOException) { }
            }
        }
    }
}
