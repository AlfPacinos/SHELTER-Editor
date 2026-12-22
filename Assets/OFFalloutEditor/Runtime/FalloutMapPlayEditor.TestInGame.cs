using System;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Test in Game: writes the map into the game folder and starts the engine on it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void RunMapInGame()
        {
            if (map == null) return;
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                ShowMessage("No game folder", "Set the Fallout game folder first with Game Folder...");
                return;
            }
            if (gameFs != null && gameFs.IsFallout1)
            {
                ShowMessage("Test in Game needs Fallout 2", "Test in Game writes StartingMap in ddraw.ini and starts the engine with sfall. Fallout 1 has no sfall StartingMap setting, so the editor cannot start the Fallout 1 engine on a test map. Fallout 1 game data, map editing and validation work in the other tabs.");
                return;
            }
            if (map.Version != 20)
            {
                ShowMessage("Wrong map format", "The Fallout 2 engine needs a Fallout 2 map (version 20). Change Game format to Fallout 2, or load a Fallout 1 game folder.");
                return;
            }
            string engine = ChosenExe(gameFolder);
            if (engine == null)
            {
                if (ExesIn(gameFolder).Length == 0) ShowMessage("No game program", "There is no .exe file in:\n" + gameFolder);
                else AskForExe();
                return;
            }
            RefreshValidation();
            if (HasValidationErrors())
            {
                pendingTab = SideTab.Check;
                hasPendingTab = true;
                ShowMessage("Map has errors", "Fix the errors in the Check tab before testing the map in the game.");
                return;
            }
            try
            {
                string bad = TestSetupProblem();
                if (bad != null) { ShowMessage("The test is not set up yet", bad); return; }
                byte[] mapBytes = TestSetup.MapFor(map, SubtypeResolver), script = TestSetup.GivesThings ? TestSetup.Compile(compilerPath) : null;
                byte[] edgeBytes = (compat & CompatibilityOptions.HiResPatch) != 0 ? MapEdgeFile.Write(edges, map) : null;
                if (gameFs != null) gameFs.NeedVisible("maps/" + MapNaming.Normalize(map.Name));
                string written = GameTestRunner.WriteTestMap(gameFolder, map, mapBytes, edgeBytes, WriteFolder);
                GameTestRunner.WriteTestFile(gameFolder, Path.Combine(WriteFolder ?? Path.Combine(gameFolder, "data"), "scripts", TestStart.ScriptName + ".int"), script);
                string iniError;
                if (!GameTestRunner.ApplyStartingMap(gameFolder, MapNaming.Normalize(map.Name), out iniError))
                {
                    ShowMessage("Could not set the starting map", iniError);
                    return;
                }
                GameTestRunner.StartEngine(gameFolder, engine);
                guideTested = true;
                statusMessage = "Test map written to " + written + ". Started " + engine + ". Choose New Game in the game.";
                string modsNote = gameFs != null && gameFs.ModNames.Count > 0 ? "The engine loads " + gameFs.ModNames.Count + " mod entries from mods\\" + ModOrder.FileName(gameFs.GameRoot) + " (" + gameFs.ModSummary + ").\n\n" : "";
                ShowMessage("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\n" + modsNote + "In the game main menu choose New Game. sfall StartingMap loads this map instead of the first map.\n\nThe editor keeps backups of ddraw.ini and of any game map file it replaced. Use Restore game files in the Check tab when you finish testing.");
            }
            catch (Exception ex)
            {
                ShowMessage("Could not start the game", ex.Message);
            }
        }
    }
}
