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
        private void DrawBuildTab()
        {
            if (map == null) return;
            EditorGUILayout.LabelField("Build tools", EditorStyles.boldLabel);
            int newElev = EditorGUILayout.Popup("Active elevation", activeElevation, MapConstants.ElevationNames);
            if (newElev != activeElevation) { activeElevation = newElev; selectedObject = selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null; RefreshCanvas(); }
            if (!map.HasElevation(activeElevation))
            {
                EditorGUILayout.HelpBox("Elevation " + activeElevation + " is not present. Paint or place an object to add it, or enable it in the Map tab.", MessageType.Warning);
            }

            tool = (ToolMode)GUILayout.SelectionGrid((int)tool, ToolNames, 2);
            GUILayout.Label(ToolHint(), EditorStyles.wordWrappedMiniLabel);

            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField((tool == ToolMode.Floor ? "Floor" : "Roof") + " brush", EditorStyles.boldLabel);
                int newId = EditorGUILayout.IntField("Tile art ID (0-4095)", brushArtId);
                brushArtId = Mathf.Clamp(newId, 0, 4095);
                int newFlags = EditorGUILayout.IntField("Tile flags (0-15)", brushFlags);
                brushFlags = Mathf.Clamp(newFlags, 0, 15);
                keepTileFlags = EditorGUILayout.Toggle("Keep existing flags", keepTileFlags);
                string tileName = protos == null ? null : protos.TileName(brushArtId);
                GUILayout.Label("tiles.lst: " + (tileName ?? "unknown (load game folder for names)") + ". ID 1 means no tile.", EditorStyles.miniLabel);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ID - 1")) brushArtId = Mathf.Max(0, brushArtId - 1);
                if (GUILayout.Button("ID + 1")) brushArtId = Mathf.Min(4095, brushArtId + 1);
                if (GUILayout.Button("No tile (1)")) brushArtId = MapConstants.NoTile;
                GUILayout.EndHorizontal();
                EditorGUILayout.Space();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fill floor")) FillLayer(false);
                if (GUILayout.Button("Fill roof")) FillLayer(true);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Clear tiles")) ClearTiles();
                if (GUILayout.Button("Clear objects")) ClearObjects();
                GUILayout.EndHorizontal();
            }
            else if (tool == ToolMode.Object)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Object placement", EditorStyles.boldLabel);
                if (selectedProto == null)
                    EditorGUILayout.HelpBox("Pick an object in the Objects tab, then click the map.", MessageType.Info);
                else
                    EditorGUILayout.HelpBox("Placing: " + selectedProto.DisplayLabel + "\nClick the map to place it on elevation " + activeElevation + ".", MessageType.None);
            }
            else if (tool == ToolMode.Entrance)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Click a hex to set the entering tile and elevation. The green marker shows the current start point.", MessageType.None);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tile palette", EditorStyles.boldLabel);
            if (protos == null || protos.TileNames.Length == 0)
            {
                EditorGUILayout.HelpBox("Load the Fallout game folder to see tile names from art/tiles/tiles.lst.", MessageType.Info);
            }
            else
            {
                tileSearch = EditorGUILayout.TextField("Find tile", tileSearch);
                string search = (tileSearch ?? "").Trim().ToLowerInvariant();
                var matches = new List<int>();
                for (int i = 0; i < protos.TileNames.Length && matches.Count < 150; i++)
                {
                    string name = protos.TileNames[i] ?? "";
                    if (search.Length == 0 || name.ToLowerInvariant().Contains(search)) matches.Add(i);
                }
                GUILayout.Label(matches.Count + " shown. Click a name to make it the floor brush.", EditorStyles.miniLabel);
                tilePaletteScroll = GUILayout.BeginScrollView(tilePaletteScroll, GUILayout.Height(170));
                foreach (int id in matches)
                {
                    if (GUILayout.Button(id + "  " + protos.TileNames[id], EditorStyles.miniButton))
                    {
                        brushArtId = id;
                        tool = ToolMode.Floor;
                    }
                }
                GUILayout.EndScrollView();
            }
        }

        private string ToolHint()
        {
            switch (tool)
            {
                case ToolMode.Floor: return "Click or drag to paint the floor with the current tile art ID.";
                case ToolMode.Roof: return "Click or drag to paint the roof with the current tile art ID.";
                case ToolMode.Object: return "Click a hex to place the chosen object on the active elevation.";
                case ToolMode.Delete: return "Click an object marker to delete that object and its script record.";
                case ToolMode.Entrance: return "Click a hex to make it the entering tile and elevation.";
                default: return "Click an object marker to select it. Middle or right mouse drag pans. Mouse wheel zooms.";
            }
        }

        private void FillLayer(bool roof)
        {
            if (!EditorUtility.DisplayDialog("Fill " + (roof ? "roof" : "floor") + "?", "Set every " + (roof ? "roof" : "floor") + " square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", "Fill", "Cancel")) return;
            if (!map.HasElevation(activeElevation)) map.EnsureElevation(activeElevation);
            for (int i = 0; i < MapConstants.SquareCount; i++)
                map.SetTileArtId(activeElevation, i, roof, brushArtId, brushFlags, keepTileFlags);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirty();
            statusMessage = (roof ? "Roof" : "Floor") + " filled on elevation " + activeElevation + " with tile " + brushArtId + ".";
        }

        private void ClearTiles()
        {
            if (!map.HasElevation(activeElevation)) { statusMessage = "Elevation " + activeElevation + " is not present. There are no tiles to clear."; return; }
            if (!EditorUtility.DisplayDialog("Clear tiles?", "Reset all floor and roof squares on elevation " + activeElevation + " to empty?", "Clear", "Cancel")) return;
            map.Tiles[activeElevation] = FalloutMap.CreateEmptyTileBlock();
            MarkDirty();
            statusMessage = "Tiles cleared on elevation " + activeElevation + ".";
        }

        private void ClearObjects()
        {
            if (!EditorUtility.DisplayDialog("Clear objects?", "Delete all " + map.Objects[activeElevation].Count + " object(s) on elevation " + activeElevation + "?", "Delete", "Cancel")) return;
            foreach (var obj in map.Objects[activeElevation].ToList()) map.RemoveObject(obj);
            selectedObject = null;
            MarkDirty();
            statusMessage = "Objects deleted on elevation " + activeElevation + ".";
        }

    }
}
