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
        private readonly PieceMapParameters pieceParams = new PieceMapParameters();
        private PieceKit pieceKit;
        private static readonly string[] PieceKindNames = { "Desert encounter", "Town", "Ruined city" };
        private static readonly string[] PieceSizeNames = { "Small", "Medium", "Large" };

        private void DrawGenerateTab()
        {
            Bold("Map generator");
            Box("Makes a new map from pieces of the game's own maps: ground with its edge tiles, roads, streets, houses and ruins. The map is ready to play: a start hex, exit grids to the world map on every side and scroll blockers around it. The result replaces the current map; Undo brings the old one back. Use Save As... to keep it.");
            if (gameFs == null || protos == null || canvas.Art == null) { Box("Load the game folder first: the generator copies the game's maps."); return; }
            pieceParams.Name = TextField("Map name (8.3)", pieceParams.Name);
            if (!MapNaming.IsValidMapName(pieceParams.Name, out string nameError)) Box(nameError);
            GUILayout.BeginHorizontal();
            pieceParams.Seed = IntField("Seed", pieceParams.Seed);
            if (GUILayout.Button(Tip("New seed"), GUILayout.Width(76))) pieceParams.Seed = new System.Random().Next(1, 999999);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Kind", GUILayout.Width(fieldLabelWidth));
            pieceParams.Kind = (PieceMapKind)GUILayout.Toolbar((int)pieceParams.Kind, UiTips.Tips(PieceKindNames, "Kind:"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Size", GUILayout.Width(fieldLabelWidth));
            pieceParams.Size = GUILayout.Toolbar(pieceParams.Size, UiTips.Tips(PieceSizeNames, "Gen:"));
            GUILayout.EndHorizontal();
            pieceParams.Density = IntSlider(pieceParams.Kind == PieceMapKind.Town ? "Houses and scenery (%)" : pieceParams.Kind == PieceMapKind.RuinedCity ? "Ruins and scenery (%)" : "Rocks, plants and ruins (%)", pieceParams.Density, 0, 100);
            if (pieceParams.Kind == PieceMapKind.Town)
            {
                if (buildingStyles == null) { if (GUILayout.Button(Tip("Read house styles from the game maps"))) { stylesRequested = true; EnsureBuildingStyles(); } }
                else if (buildingStyles.Count > 0)
                {
                    string[] labels = buildingStyles.Select(b => b.Label).ToArray();
                    int at = Mathf.Max(0, Array.IndexOf(labels, pieceParams.BuildingStyle));
                    GUILayout.Label("House style", GUILayout.Width(fieldLabelWidth));
                    pieceParams.BuildingStyle = labels[Pick("genhouse", at, labels, 0)];
                }
            }
            if (pieceKit == null) Mini("The first map takes a few seconds: the generator reads the game's maps once.");
            GUILayout.Space(6);
            if (GUILayout.Button(Tip("Generate map"), accentStyleButton, GUILayout.Height(30))) GeneratePieceMap();
        }

        private void GeneratePieceMap()
        {
            if (!MapNaming.IsValidMapName(pieceParams.Name, out string error)) { ShowMessage("Invalid map name", error); return; }
            ConfirmDiscardThen(() =>
            {
                FalloutMap generated = FalloutMap.CreateNew(pieceParams.Name, FalloutGame.Fallout2);
                string summary;
                try
                {
                    if (pieceKit == null)
                    {
                        EnsureTileBlend();
                        EnsureRuins();
                        if (buildingStyles == null) { stylesRequested = true; EnsureBuildingStyles(); }
                        pieceKit = new PieceKit { Db = protos, Blend = tileBlend, Ruins = ruins, Buildings = buildingStyles ?? new List<BuildingTemplate>() };
                        pieceKit.LearnGroups(gameFs, canvas.Art);
                    }
                    pieceKit.Buildings = buildingStyles ?? pieceKit.Buildings;
                    summary = PieceGenerator.Generate(generated, pieceParams, pieceKit);
                }
                catch (Exception ex) { ShowMessage("Could not generate map", ex.Message); return; }
                map = generated;
                currentPath = null;
                newMapGame = FalloutGame.Fallout2;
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
