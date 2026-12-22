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
            return Directory.GetFiles(folder, "*.exe").Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private void DrawGameExe()
        {
            // Read the folder only before a frame is laid out, and not in every frame.
            if (Event.current.type == EventType.Layout && (exeFolder != gameFolder || Time.realtimeSinceStartup > exeNext)) RefreshExes();
            Section("Test in Game");
            if (exeNames.Length < 2) { Mini("Load a Fallout 2 folder first."); return; }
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
            bool usable = !string.IsNullOrEmpty(gameFolder) && Directory.Exists(gameFolder) && (gameFs == null || !gameFs.IsFallout1);
            exeNames = usable ? new[] { NoExe }.Concat(ExesIn(gameFolder)).ToArray() : new[] { NoExe };
            exeChosen = usable ? ChosenExe(gameFolder) : null;
        }

        /// <summary>Opens the list in the Check tab, for a test without a chosen program.</summary>
        private void AskForExe()
        {
            pendingTab = SideTab.Check;
            hasPendingTab = true;
            sideScroll = Vector2.zero;
            openChoiceKey = ExeChoice;
            ShowMessage("Which program starts your game?", "Choose it in the Check tab, under Test in Game, and click Test in Game again.\n\nThe editor remembers it for this game folder. You can change it there at any time.");
        }
    }
}
