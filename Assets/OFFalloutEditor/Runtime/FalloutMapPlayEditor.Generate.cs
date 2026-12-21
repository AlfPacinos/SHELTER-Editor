using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawGenerateTab()
        {
            Bold("Procedural map generator");
            Box("Makes a new map from the parameters below. The result replaces the current map in the editor. Use Save As... to keep it.");
            genParams.Name = TextField("Map name (8.3)", genParams.Name);
            string nameError;
            if (!MapNaming.IsValidMapName(genParams.Name, out nameError)) Box(nameError);
            int genGameIndex = genParams.Game == FalloutGame.Fallout2 ? 1 : 0;
            genGameIndex = EnumChoice<FalloutGame>("gengame", "Game format", genGameIndex);
            genParams.Game = genGameIndex == 0 ? FalloutGame.Fallout1 : FalloutGame.Fallout2;
            GUILayout.BeginHorizontal();
            genParams.Seed = IntField("Seed", genParams.Seed);
            if (GUILayout.Button("New seed", GUILayout.Width(76))) genParams.Seed = new System.Random().Next(1, 999999);
            GUILayout.EndHorizontal();
            genParams.Style = (GeneratedMapStyle)EnumChoice<GeneratedMapStyle>("genstyle", "Style", (int)genParams.Style);
            genParams.AreaPercent = IntSlider("Area size (%)", genParams.AreaPercent, 20, 96);
            genParams.ElevationCount = IntSlider("Elevations", genParams.ElevationCount, 1, 3);

            GUILayout.Space(6);
            Bold("Tiles (art IDs 0-4095)");
            genParams.GroundTile = Mathf.Clamp(IntField("Ground floor tile", genParams.GroundTile), 0, 4095);
            genParams.DetailTile = Mathf.Clamp(IntField("Detail floor tile", genParams.DetailTile), 0, 4095);
            genParams.RoofTile = Mathf.Clamp(IntField("Building roof tile", genParams.RoofTile), 0, 4095);
            if (protos != null)
            {
                string groundName = protos.TileName(genParams.GroundTile);
                if (groundName != null) Mini("Ground tile name: " + groundName);
            }
            Wrap("Detail tile: roads and cave edge (Town/Cave), ground patches (Wasteland).");

            GUILayout.Space(6);
            genParams.Buildings = IntSlider("Buildings (Town style)", genParams.Buildings, 0, 20);
            genParams.SceneryCount = IntSlider("Scenery objects", genParams.SceneryCount, 0, 150);
            genParams.CritterCount = IntSlider("Critters", genParams.CritterCount, 0, 60);
            genParams.ItemCount = IntSlider("Items on ground", genParams.ItemCount, 0, 80);
            if (protos == null) Box("Load the game folder to place prototypes. Without game data the map gets tiles only.");
            GUILayout.Space(6);
            if (GUILayout.Button("Generate map", GUILayout.Height(28))) GenerateProceduralMap();
        }

        private void GenerateProceduralMap()
        {
            string error;
            if (!MapNaming.IsValidMapName(genParams.Name, out error)) { ShowMessage("Invalid map name", error); return; }
            ConfirmDiscardThen(() =>
            {
                FalloutMap generated = FalloutMap.CreateNew(genParams.Name, genParams.Game);
                string summary;
                try { summary = MapGenerator.Generate(generated, genParams, protos); }
                catch (Exception ex) { ShowMessage("Could not generate map", ex.Message); return; }
                map = generated;
                currentPath = null;
                newMapGame = genParams.Game;
                activeElevation = 0;
                selectedObject = null;
                selectedProto = null;
                hoverTile = -1;
                hoverSqX = hoverSqY = -1;
                tool = ToolMode.Select;
                edges = MapEdgeFile.CreateDefault(map);
                lastIssues = new List<ValidationIssue>();
                canvas.RequestFit();
                MarkDirty();
                statusMessage = summary;
            });
        }

        private void RunMapInGame()
        {
            if (map == null) return;
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                ShowMessage("No game folder", "Set the Fallout game folder first with Game Folder...");
                return;
            }
            string engine = GameTestRunner.FindEngine(gameFolder);
            if (engine == null)
            {
                ShowMessage("No game engine", "No Fallout engine .exe was found in:\n" + gameFolder);
                return;
            }
            if (!GameTestRunner.IsFallout2Engine(engine))
            {
                ShowMessage("Test in Game needs Fallout 2", "Test in Game writes StartingMap in ddraw.ini and starts the engine with sfall. Fallout 1 has no sfall StartingMap setting, so the editor cannot start the Fallout 1 engine on a test map. Fallout 1 game data, map editing and validation work in the other tabs.");
                return;
            }
            if (map.Version != 20)
            {
                ShowMessage("Wrong map format", "The Fallout 2 engine needs a Fallout 2 map (version 20). Change Game format to Fallout 2, or load a Fallout 1 game folder.");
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
                string written = GameTestRunner.WriteTestMap(gameFolder, map, mapBytes, edgeBytes);
                string iniError;
                if (!GameTestRunner.ApplyStartingMap(gameFolder, MapNaming.Normalize(map.Name), out iniError))
                {
                    ShowMessage("Could not set the starting map", iniError);
                    return;
                }
                GameTestRunner.StartEngine(gameFolder, engine);
                statusMessage = "Test map written to " + written + ". Started " + engine + ". Choose New Game in the game.";
                string modsNote = gameFs != null && gameFs.ModNames.Count > 0 ? "The engine loads " + gameFs.ModNames.Count + " mod entries from mods\\mods_order.txt (" + gameFs.ModSummary + ").\n\n" : "";
                ShowMessage("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\n" + modsNote + "In the game main menu choose New Game. sfall StartingMap loads this map instead of the first map.\n\nThe editor keeps backups of ddraw.ini and of any game map file it replaced. Use Restore game files in the Check tab when you finish testing.");
            }
            catch (Exception ex)
            {
                ShowMessage("Could not start the game", ex.Message);
            }
        }

        // ---------- Canvas ----------

    }
}
