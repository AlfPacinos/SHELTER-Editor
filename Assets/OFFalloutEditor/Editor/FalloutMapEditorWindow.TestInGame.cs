using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Test in Game: writes the map into the game folder and starts the engine on it.</summary>
    public sealed partial class FalloutMapEditorWindow : EditorWindow
    {
        private void RunMapInGame()
        {
            if (map == null) return;
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                EditorUtility.DisplayDialog("No game folder", "Set the Fallout game folder first with Game Folder...", "OK");
                return;
            }
            string engine = GameTestRunner.FindEngine(gameFolder);
            if (engine == null)
            {
                EditorUtility.DisplayDialog("No game engine", "No Fallout engine .exe was found in:\n" + gameFolder, "OK");
                return;
            }
            if (!GameTestRunner.IsFallout2Engine(engine))
            {
                EditorUtility.DisplayDialog("Test in Game needs Fallout 2", "Test in Game writes StartingMap in ddraw.ini and starts the engine with sfall. Fallout 1 has no sfall StartingMap setting, so the editor cannot start the Fallout 1 engine on a test map. Fallout 1 game data, map editing and validation work in the other tabs.", "OK");
                return;
            }
            if (map.Version != 20)
            {
                EditorUtility.DisplayDialog("Wrong map format", "The Fallout 2 engine needs a Fallout 2 map (version 20). Change Game format to Fallout 2, or load a Fallout 1 game folder.", "OK");
                return;
            }
            RefreshValidation();
            if (HasValidationErrors())
            {
                tab = SideTab.Check;
                EditorUtility.DisplayDialog("Map has errors", "Fix the errors in the Check tab before testing the map in the game.", "OK");
                return;
            }
            try
            {
                byte[] mapBytes = FalloutMapIO.WriteBytes(map, SubtypeResolver);
                byte[] edgeBytes = (compat & CompatibilityOptions.HiResPatch) != 0 ? MapEdgeFile.Write(edges, map) : null;
                string written = GameTestRunner.WriteTestMap(gameFolder, map, mapBytes, edgeBytes);
                string iniError;
                if (!GameTestRunner.ApplyStartingMap(gameFolder, MapNaming.Normalize(map.Name), out iniError))
                {
                    EditorUtility.DisplayDialog("Could not set the starting map", iniError, "OK");
                    return;
                }
                GameTestRunner.StartEngine(gameFolder, engine);
                statusMessage = "Test map written to " + written + ". Started " + engine + ". Choose New Game in the game.";
                string modsNote = gameFs != null && gameFs.ModNames.Count > 0 ? "The engine loads " + gameFs.ModNames.Count + " mod entries from mods\\mods_order.txt (" + gameFs.ModSummary + ").\n\n" : "";
                EditorUtility.DisplayDialog("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\n" + modsNote + "In the game main menu choose New Game. sfall StartingMap loads this map instead of the first map.\n\nThe editor keeps backups of ddraw.ini and of any game map file it replaced. Use Tools > S.H.E.L.T.E.R. > Restore Game Config (or Restore game files in the Check tab) when you finish testing.", "OK");
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not start the game", ex.Message, "OK");
            }
        }
    }
}
