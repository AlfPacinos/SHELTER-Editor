using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The program Test in Game starts. The user chooses it, once for each game folder: the editor does not guess.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefGameExe = "OFFalloutEditor.Play.GameExe.", ExeChoice = "gameexe", NoExe = "Choose...";
        private string[] exeNames = { NoExe };
        private string exeFolder, exeChosen;
        private float exeNext;
        /// <summary>A question with a button for each answer instead of OK.</summary>
        private string[] modalChoices, pendingModalChoices;
        private Action<string> modalPick, pendingModalPick;

        private void ShowChoices(string title, string text, string[] choices, Action<string> pick)
        {
            ShowConfirm(title, text, null);
            pendingModalChoices = choices;
            pendingModalPick = pick;
        }

        private static string ExeKey(string folder) { return PrefGameExe + Path.GetFullPath(folder).TrimEnd('\\', '/').ToLowerInvariant(); }

        /// <summary>The chosen program of a game folder, or null when none is chosen or it is gone.</summary>
        private static string ChosenExe(string folder)
        {
            string name = PlayerPrefs.GetString(ExeKey(folder), "");
            return name.Length > 0 && File.Exists(Path.Combine(folder, name)) ? name : null;
        }

        private static void ChooseExe(string folder, string name)
        {
            if (name == null) PlayerPrefs.DeleteKey(ExeKey(folder)); else PlayerPrefs.SetString(ExeKey(folder), name);
            PlayerPrefs.Save();
        }

        private static string[] ExesIn(string folder)
        {
            // Names that begin with "fallout" first: a game folder also holds setup and settings programs.
            return Directory.GetFiles(folder, "*.exe").Select(Path.GetFileName).OrderBy(n => n.StartsWith("fallout", StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private void DrawGameExe()
        {
            // Read the folder only before a frame is laid out, and not in every frame.
            if (Event.current.type == EventType.Layout && (exeFolder != gameFolder || Time.realtimeSinceStartup > exeNext)) RefreshExes();
            Section("Test in Game");
            if (exeNames.Length < 2) { Mini("Load a Fallout game folder first."); return; }
            GUILayout.Label("Program that starts your game", wrapStyle);
            int was = Mathf.Max(0, Array.IndexOf(exeNames, exeChosen)), now = Pick(ExeChoice, was, exeNames, 0);
            if (now == was) return;
            ChooseExe(gameFolder, now == 0 ? null : exeNames[now]);
            exeChosen = ChosenExe(gameFolder);
            statusMessage = now == 0 ? "No program is chosen for Test in Game." : "Test in Game starts " + exeNames[now] + ".";
            GUIUtility.ExitGUI();
        }

        private void RefreshExes()
        {
            exeFolder = gameFolder;
            exeNext = Time.realtimeSinceStartup + 3f;
            bool usable = !string.IsNullOrEmpty(gameFolder) && Directory.Exists(gameFolder);
            exeNames = usable ? new[] { NoExe }.Concat(ExesIn(gameFolder)).ToArray() : new[] { NoExe };
            exeChosen = usable ? ChosenExe(gameFolder) : null;
        }

        /// <summary>Asks for the program of a test, with a button for each, and goes on with the test.</summary>
        private void AskForExe()
        {
            ShowConfirm("Which program starts your game?", "Click it to start the test. The editor remembers it for this game folder; you can change it in the Check tab.", null);
            pendingModalChoices = ExesIn(gameFolder);
            pendingModalPick = name =>
            {
                ChooseExe(gameFolder, name);
                exeNext = 0f;
                RunMapInGame();
            };
        }
    }
}
