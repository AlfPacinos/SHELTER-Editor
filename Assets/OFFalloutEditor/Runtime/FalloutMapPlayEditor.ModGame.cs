using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Asks which game a mod without a master.dat belongs to, and remembers it for its folder.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefModGame = "OFFalloutEditor.Play.ModGame.", OtherGame = "Another folder...";

        private static readonly string[] UsualGameFolders =
        {
            "D:/Games/Fallout 2", "C:/GOG Games/Fallout 2",
            "C:/Program Files (x86)/GOG Galaxy/Games/Fallout 2",
            "C:/Program Files (x86)/Steam/steamapps/common/Fallout 2",
            "C:/Program Files (x86)/Steam/steamapps/common/Fallout"
        };

        private static string ModGameKey(string mod) { return PrefModGame + Path.GetFullPath(mod).TrimEnd('\\', '/').ToLowerInvariant(); }

        private static void UseModGames() { GameFolder.Chosen = mod => PlayerPrefs.GetString(ModGameKey(mod), ""); }

        private static void KeepModGame(string mod, string game) { PlayerPrefs.SetString(ModGameKey(mod), game); PlayerPrefs.Save(); }

        /// <summary>The games the editor knows of: the open one, the one chosen before, those beside the mod, and those used lately.</summary>
        private List<string> KnownGames(string mod)
        {
            var all = new List<string> { GameFolder.Chosen(mod) };
            if (gameFs != null && !gameFs.IsProject) { all.Add(gameFs.GameRoot); all.Add(gameFs.GameUnder); }
            LoadPickerRecent();
            all.AddRange(pickerRecent);
            string beside = Path.GetDirectoryName(mod);
            try { if (!string.IsNullOrEmpty(beside)) all.AddRange(Directory.GetDirectories(beside)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Debug.LogWarning(ex.Message); }
            all.AddRange(UsualGameFolders);
            return all.Where(GameFolder.Holds).Select(f => Path.GetFullPath(f).TrimEnd('\\', '/')).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();
        }

        /// <summary>True when the folder is a mod without a game: then the question is on the screen, and the answer goes to the action.</summary>
        private bool AskModGame(string folder, Action<string, string> then)
        {
            string mod = GameFolder.Meant(folder, false, out _);
            if (mod == null || GameFolder.Holds(mod) || !GameFolder.IsMod(mod)) return false;
            List<KeyValuePair<string, float>> fit = GameFolder.Fit(mod, KnownGames(mod));
            bool sure = fit.Count > 0 && fit[0].Value > 0f && (fit.Count == 1 || fit[0].Value > fit[1].Value);
            var choices = fit.Select((f, i) => f.Key + (i == 0 && sure ? "   (fits best)" : "")).ToList();
            choices.Add(OtherGame);
            ShowChoices("Which game is this mod for?", Path.GetFileName(mod) + " has no master.dat, so it needs the files of its game below it. Click that game."
                + " Both are only read together: nothing is installed, and the game stays as it is. The editor remembers your answer for this mod.", choices.ToArray(), pick =>
            {
                int at = choices.IndexOf(pick);
                if (at >= 0 && at < fit.Count) then(mod, fit[at].Key);
                else StartPicker(PickerMode.GameFolder, "Choose the game that " + Path.GetFileName(mod) + " is made for", Path.GetDirectoryName(mod) ?? "", "", game =>
                {
                    string root = GameFolder.Meant(game, false, out string problem);
                    if (GameFolder.Holds(root)) then(mod, root);
                    else ShowMessage("No game there", problem ?? "This folder has no master.dat either:\n" + root);
                });
            });
            return true;
        }

        /// <summary>Opens a folder the user picked. For a mod without a game it asks for the game first.</summary>
        private void OpenGameFolder(string folder, Action done = null)
        {
            bool asked = false;
            try { asked = AskModGame(folder, (mod, game) => { KeepModGame(mod, game); TryLoadGameFolder(mod, true); done?.Invoke(); }); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the folder", ex.Message); return; }
            if (asked) return;
            TryLoadGameFolder(folder, true);
            done?.Invoke();
        }

        private string NoProgramText()
        {
            return "There is no .exe file in:\n" + gameFolder + (gameFs == null || gameFs.GameUnder == null ? ""
                : "\n\nThis is a mod outside its game. To play it, install it into " + gameFs.GameUnder + " as its notes say, and open that folder here.");
        }
    }
}
