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
        private void DrawBuildTab()
        {
            if (map == null) return;
            Bold("Build tools");
            int newElev = Choice("activeelev", "Active elevation", activeElevation, MapConstants.ElevationNames);
            if (newElev != activeElevation) { activeElevation = newElev; selectedObject = selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null; RefreshCanvas(); }
            if (!map.HasElevation(activeElevation))
                Box("Elevation " + activeElevation + " is not present. Paint or place an object to add it, or enable it in the Map tab.");

            int toolIndex = GUILayout.SelectionGrid((int)tool, ToolNames, 2);
            if (toolIndex != (int)tool) { tool = (ToolMode)toolIndex; canvasDirty = true; }
            Wrap(ToolHint());

            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                GUILayout.Space(6);
                Bold((tool == ToolMode.Floor ? "Floor" : "Roof") + " brush");
                brushArtId = Mathf.Clamp(IntField("Tile art ID (0-4095)", brushArtId), 0, 4095);
                brushFlags = Mathf.Clamp(IntField("Tile flags (0-15)", brushFlags), 0, 15);
                keepTileFlags = GUILayout.Toggle(keepTileFlags, "Keep existing flags");
                string tileName = protos == null ? null : protos.TileName(brushArtId);
                Mini("tiles.lst: " + (tileName ?? "unknown (load game folder for names)") + ". ID 1 means no tile.");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("ID - 1")) brushArtId = Mathf.Max(0, brushArtId - 1);
                if (GUILayout.Button("ID + 1")) brushArtId = Mathf.Min(4095, brushArtId + 1);
                if (GUILayout.Button("No tile (1)")) brushArtId = MapConstants.NoTile;
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fill floor")) ShowConfirm("Fill floor?", "Set every floor square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", () => FillLayer(false));
                if (GUILayout.Button("Fill roof")) ShowConfirm("Fill roof?", "Set every roof square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", () => FillLayer(true));
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Clear tiles") && map.HasElevation(activeElevation)) ShowConfirm("Clear tiles?", "Reset all floor and roof squares on elevation " + activeElevation + " to empty?", ClearTilesNow);
                if (GUILayout.Button("Clear objects")) ShowConfirm("Clear objects?", "Delete all " + map.Objects[activeElevation].Count + " object(s) on elevation " + activeElevation + "?", ClearObjectsNow);
                GUILayout.EndHorizontal();
            }
            else if (tool == ToolMode.Object)
            {
                GUILayout.Space(6);
                Bold("Object placement");
                if (selectedProto == null) Box("Pick an object in the Objects tab, then click the map.");
                else Box("Placing: " + selectedProto.DisplayLabel + "\nClick the map to place it on elevation " + activeElevation + ".");
            }
            else if (tool == ToolMode.Entrance)
            {
                GUILayout.Space(6);
                Box("Click a hex to set the entering tile and elevation. The green marker shows the current start point.");
            }

            GUILayout.Space(6);
            Bold("Tile palette");
            if (protos == null || protos.TileNames.Length == 0)
            {
                Box("Load the Fallout game folder to see tile names from art/tiles/tiles.lst.");
            }
            else
            {
                tileSearch = TextField("Find tile", tileSearch);
                string search = (tileSearch ?? "").Trim().ToLowerInvariant();
                var matches = new List<int>();
                for (int i = 0; i < protos.TileNames.Length && matches.Count < 150; i++)
                {
                    string name = protos.TileNames[i] ?? "";
                    if (search.Length == 0 || name.ToLowerInvariant().Contains(search)) matches.Add(i);
                }
                Mini(matches.Count + " shown. Click a name to make it the floor brush.");
                tilePaletteScroll = GUILayout.BeginScrollView(tilePaletteScroll, GUILayout.Height(170));
                int clickedTile = -1;
                foreach (int id in matches)
                {
                    if (GUILayout.Button(id + "  " + protos.TileNames[id])) clickedTile = id;
                }
                GUILayout.EndScrollView();
                if (clickedTile >= 0) { brushArtId = clickedTile; tool = ToolMode.Floor; }
            }
        }

        private string ToolHint()
        {
            switch (tool)
            {
                case ToolMode.Floor: return "Click or drag to paint the floor with the current tile art ID.";
                case ToolMode.Roof: return "Click or drag to paint the roof with the current tile art ID.";
                case ToolMode.Object: return "Click a hex to place the chosen object. R rotates it. Pick sprites in the strip under the map.";
                case ToolMode.Delete: return "Click an object marker to delete that object and its script record.";
                case ToolMode.Entrance: return "Click a hex to make it the entering tile and elevation.";
                default: return "Click an object marker to select it. Middle or right mouse drag pans. Mouse wheel zooms.";
            }
        }

        private void FillLayer(bool roof)
        {
            if (!map.HasElevation(activeElevation)) map.EnsureElevation(activeElevation);
            for (int i = 0; i < MapConstants.SquareCount; i++)
                map.SetTileArtId(activeElevation, i, roof, brushArtId, brushFlags, keepTileFlags);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirty();
            statusMessage = (roof ? "Roof" : "Floor") + " filled on elevation " + activeElevation + " with tile " + brushArtId + ".";
        }

        private void ClearTilesNow()
        {
            if (!map.HasElevation(activeElevation)) return;
            map.Tiles[activeElevation] = FalloutMap.CreateEmptyTileBlock();
            MarkDirty();
            statusMessage = "Tiles cleared on elevation " + activeElevation + ".";
        }

        private void ClearObjectsNow()
        {
            foreach (var obj in map.Objects[activeElevation].ToList()) map.RemoveObject(obj);
            selectedObject = null;
            MarkDirty();
            statusMessage = "Objects deleted on elevation " + activeElevation + ".";
        }

        // ---------- Objects tab ----------

    }
}
