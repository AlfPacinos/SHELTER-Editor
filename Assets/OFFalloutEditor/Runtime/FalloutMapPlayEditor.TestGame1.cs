using System;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Test in Game for Fallout 1: writes the map as the first map (V13ENT.MAP) and starts Fallout 1.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void RunMapInGame1()
        {
            if (map.Version != 19)
            {
                ShowMessage("Wrong map format", "The Fallout 1 engine needs a Fallout 1 map (version 19). Change Game format to Fallout 1.");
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
                byte[] mapBytes = FalloutMapIO.WriteBytes(map, SubtypeResolver);
                byte[] edgeBytes = (compat & CompatibilityOptions.HiResPatch) != 0 ? MapEdgeFile.Write(edges, map) : null;
                if (gameFs != null) gameFs.NeedVisible("maps/" + MapNaming.Normalize(map.Name));
                string written = GameTestRunner.WriteFallout1TestMap(gameFolder, map, mapBytes, edgeBytes, WriteFolder);
                GameTestRunner.StartEngine(gameFolder, engine);
                testsStarted++;
                statusMessage = "Test map written to " + written + " as " + GameTestRunner.Fallout1StartMap + ". Started " + engine + ". Choose New Game in the game.";
                ShowMessage("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\nFallout 1 has no StartingMap setting, so the test map also replaces " + GameTestRunner.Fallout1StartMap + " (map 0).\n\nIn the game main menu choose New Game. The test starts at the map start.\n\nThe editor keeps backups of any map file it replaced. Use Restore game files in the Check tab when you finish testing.");
            }
            catch (Exception ex) { ShowMessage("Could not start the game", ex.Message); }
        }
    }
}
