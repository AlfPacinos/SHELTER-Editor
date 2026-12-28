using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Mods that lie outside their game, and the question which game is theirs.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestModsWithoutGame()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_modgame_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string right = Path.Combine(temp, "games", "Nevada"), wrong = Path.Combine(temp, "games", "Fallout 2");
            string mod = Path.Combine(temp, "down", "Patch mod"), one = Path.Combine(temp, "one", "Guns-1.2", "Guns");
            Func<string, string> before = GameFolder.Chosen;
            try
            {
                foreach (string g in new[] { right, wrong, mod, Path.Combine(one, "mods") }) Directory.CreateDirectory(g);
                WriteTestDat(Path.Combine(right, "master.dat"), "maps/vegas.map", "GAME");
                WriteTestText(Path.Combine(right, "data", "text", "only.txt"), "GAME");
                WriteTestDat(Path.Combine(wrong, "master.dat"), "maps/den.map", "GAME");
                WriteTestDat(Path.Combine(mod, "patch000.dat"), "maps/vegas.map", "MOD");
                WriteTestDat(Path.Combine(mod, "extra.dat"), "maps/extra.map", "MOD");
                WriteTestText(Path.Combine(mod, "unins000.dat"), "not a Fallout archive");
                WriteTestDat(Path.Combine(one, "mods", "guns.dat"), "maps/guns.map", "MOD");
                string TextOf(GameFileSystem fs, string file) { return Encoding.ASCII.GetString(fs.ReadFile(file) ?? new byte[0]); }

                GameFolder.Chosen = m => null;
                using (GameFileSystem fs = GameFileSystem.Open(mod)) Check(!fs.HasMaster && fs.GameUnder == null, "Mod without a game: without an answer no game is guessed");
                var fit = GameFolder.Fit(mod, new[] { wrong, right });
                Check(fit[0].Key == right && fit[0].Value > fit[1].Value, "Mod without a game: the game with the same maps fits best");
                GameFolder.Chosen = m => right;
                using (GameFileSystem fs = GameFileSystem.Open(mod))
                    Check(fs.HasMaster && fs.GameUnder == right && GameFileSystem.SameFolder(fs.GameRoot, mod) && TextOf(fs, "maps/vegas.map") == "MOD"
                        && fs.FileExists("maps/extra.map") && TextOf(fs, "text/only.txt") == "GAME" && GameFileSystem.SameFolder(fs.WriteFolder, Path.Combine(mod, "data")),
                        "Mod without a game: its files lie over the chosen game, and saves go into the mod");
                using (GameFileSystem fs = GameFileSystem.Open(Path.Combine(temp, "one")))
                    Check(GameFileSystem.SameFolder(fs.GameRoot, one) && fs.FileExists("maps/guns.map") && fs.FileExists("maps/vegas.map") && fs.ModNames.Count == 1,
                        "Mod without a game: found two folders down, and a mods folder without a list is read");
                using (GameFileSystem fs = GameFileSystem.Open(right)) Check(fs.GameUnder == null && TextOf(fs, "maps/vegas.map") == "GAME", "Mod without a game: a game itself gets none");
                GameFolder.Chosen = m => Path.Combine(temp, "gone");
                using (GameFileSystem fs = GameFileSystem.Open(mod)) Check(!fs.HasMaster, "Mod without a game: a chosen game that is gone is not used");
                GameFolder.Chosen = m => null;
                TestModQuestion(mod, wrong, right);
            }
            finally { GameFolder.Chosen = before; try { Directory.Delete(temp, true); } catch (IOException) { } }
        }

        private static void TestModQuestion(string mod, string wrong, string right)
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("ASK.MAP", FalloutGame.Fallout2), null, null))
            {
                hand.Get<List<string>>("pickerRecent").Clear();
                hand.Get<List<string>>("pickerRecent").AddRange(new[] { wrong, right });
                var list = new List<string>();
                hand.Call("AddSource", list, mod);
                string[] choices = hand.Get<string[]>("pendingModalChoices");
                Check(choices != null && choices[0].StartsWith(right) && choices[0].EndsWith("(fits best)") && choices.Any(c => c == wrong) && choices.Last() == "Another folder...",
                    "Mod without a game: the question lists the games, the best one first");
                hand.Get<Action<string>>("pendingModalPick")(choices[0]);
                Check(list.Count == 2 && list[1] == right, "Project: a mod as the only source gets its game below it");
                list.Remove(mod);
                hand.Set("pendingModalChoices", null);
                hand.Call("AddSource", list, mod);
                Check(list.Count == 2 && hand.Get<string[]>("pendingModalChoices") == null, "Project: no question when a game is in the list");
            }
        }
    }
}
