using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapEditorWindow : EditorWindow
    {
        private void DrawGenerateTab()
        {
            EditorGUILayout.LabelField("Procedural map generator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Makes a new map from the parameters below. The result replaces the current map in the editor. Use Save As... to keep it.", MessageType.None);
            genParams.Name = EditorGUILayout.TextField("Map name (8.3)", genParams.Name);
            string nameError;
            if (!MapNaming.IsValidMapName(genParams.Name, out nameError)) EditorGUILayout.HelpBox(nameError, MessageType.Error);
            genParams.Game = (FalloutGame)EditorGUILayout.EnumPopup("Game format", genParams.Game);
            GUILayout.BeginHorizontal();
            genParams.Seed = EditorGUILayout.IntField("Seed", genParams.Seed);
            if (GUILayout.Button("New seed", GUILayout.Width(72))) genParams.Seed = new System.Random().Next(1, 999999);
            GUILayout.EndHorizontal();
            genParams.Style = (GeneratedMapStyle)EditorGUILayout.EnumPopup("Style", genParams.Style);
            genParams.AreaPercent = EditorGUILayout.IntSlider("Area size (%)", genParams.AreaPercent, 20, 96);
            genParams.ElevationCount = EditorGUILayout.IntSlider("Elevations", genParams.ElevationCount, 1, 3);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tiles (art IDs 0-4095)", EditorStyles.miniBoldLabel);
            genParams.GroundTile = Mathf.Clamp(EditorGUILayout.IntField("Ground floor tile", genParams.GroundTile), 0, 4095);
            genParams.DetailTile = Mathf.Clamp(EditorGUILayout.IntField("Detail floor tile", genParams.DetailTile), 0, 4095);
            genParams.RoofTile = Mathf.Clamp(EditorGUILayout.IntField("Building roof tile", genParams.RoofTile), 0, 4095);
            if (protos != null)
            {
                string groundName = protos.TileName(genParams.GroundTile);
                if (groundName != null) GUILayout.Label("Ground tile name: " + groundName, EditorStyles.miniLabel);
            }
            GUILayout.Label("Detail tile: roads and cave edge (Town/Cave), ground patches (Wasteland).", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space();
            genParams.Buildings = EditorGUILayout.IntSlider("Buildings (Town style)", genParams.Buildings, 0, 20);
            genParams.SceneryCount = EditorGUILayout.IntSlider("Scenery objects", genParams.SceneryCount, 0, 150);
            genParams.CritterCount = EditorGUILayout.IntSlider("Critters", genParams.CritterCount, 0, 60);
            genParams.ItemCount = EditorGUILayout.IntSlider("Items on ground", genParams.ItemCount, 0, 80);
            if (protos == null) EditorGUILayout.HelpBox("Load the game folder to place prototypes. Without game data the map gets tiles only.", MessageType.Info);
            EditorGUILayout.Space();
            if (GUILayout.Button("Generate map", GUILayout.Height(26))) GenerateProceduralMap();
        }

        private void GenerateProceduralMap()
        {
            string error;
            if (!MapNaming.IsValidMapName(genParams.Name, out error)) { EditorUtility.DisplayDialog("Invalid map name", error, "OK"); return; }
            if (!ConfirmDiscard()) return;
            FalloutMap generated = FalloutMap.CreateNew(genParams.Name, genParams.Game);
            string summary;
            try { summary = MapGenerator.Generate(generated, genParams, protos); }
            catch (Exception ex) { EditorUtility.DisplayDialog("Could not generate map", ex.Message, "OK"); return; }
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
        }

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
                EditorUtility.DisplayDialog("Map test started", "Wrote " + MapNaming.Normalize(map.Name) + " to the game folder and started " + engine + ".\n\n" + modsNote + "In the game main menu choose New Game. sfall StartingMap loads this map instead of the first map.\n\nThe editor keeps backups of ddraw.ini and of any game map file it replaced. Use Tools > Old Fallout Map Editor > Restore Game Config (or Restore game files in the Check tab) when you finish testing.", "OK");
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Could not start the game", ex.Message, "OK");
            }
        }

    }
}
