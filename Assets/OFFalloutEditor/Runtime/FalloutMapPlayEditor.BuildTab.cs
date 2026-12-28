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
            if (!map.HasElevation(activeElevation))
                Box("Elevation " + activeElevation + " is not present. Paint or place an object to add it, or enable it in the Map tab.");

            if (GroundShown) DrawGroundPanel(); else DrawActiveTool();
        }

        /// <summary>The active tool: what it does and its settings.</summary>
        private void DrawActiveTool()
        {
            GUILayout.Space(6);
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label(ToolNames[(int)tool], accentStyle);
            Wrap(ToolHint());
            DrawMapToolsSection();

            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                GUILayout.Space(6);
                Bold((tool == ToolMode.Floor ? "Floor" : "Roof") + " brush");
                DrawSandSwitch();
                string tileName = protos == null ? null : protos.TileName(brushArtId);
                Mini("tiles.lst: " + (tileName ?? "unknown (load game folder for names)") + ". ID 1 means no tile.");
                if (GUILayout.Button(Tip("No tile (1)"))) brushArtId = MapConstants.NoTile;
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Fill floor"))) ShowConfirm("Fill floor?", "Set every floor square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", () => FillLayer(false));
                if (GUILayout.Button(Tip("Fill roof"))) ShowConfirm("Fill roof?", "Set every roof square on elevation " + activeElevation + " to tile " + brushArtId + "? You can undo this with Undo.", () => FillLayer(true));
                GUILayout.EndHorizontal();
                if (MoreSettings())
                {
                    brushArtId = Mathf.Clamp(IntField("Tile art ID (0-4095)", brushArtId), 0, 4095);
                    brushFlags = Mathf.Clamp(IntField("Tile flags (0-15)", brushFlags), 0, 15);
                    keepTileFlags = GUILayout.Toggle(keepTileFlags, Tip("Keep existing flags"));
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(Tip("ID - 1"))) brushArtId = Mathf.Max(0, brushArtId - 1);
                    if (GUILayout.Button(Tip("ID + 1"))) brushArtId = Mathf.Min(4095, brushArtId + 1);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(Tip("Clear tiles")) && map.HasElevation(activeElevation)) ShowConfirm("Clear tiles?", "Reset all floor and roof squares on elevation " + activeElevation + " to empty?", ClearTilesNow);
                    if (GUILayout.Button(Tip("Clear objects"))) ShowConfirm("Clear objects?", "Delete all " + map.Objects[activeElevation].Count + " object(s) on elevation " + activeElevation + "?", ClearObjectsNow);
                    GUILayout.EndHorizontal();
                }
            }
            else if (tool == ToolMode.Object)
            {
                GUILayout.Space(6);
                Bold("Object placement");
                if (selectedProto == null) Box("Pick an object in the Objects tab, then click the map.");
                else Box("Placing: " + selectedProto.DisplayLabel + "\nClick the map to place it on elevation " + activeElevation + ".");
            }
            else if (IsBuildingTool)
            {
                GUILayout.Space(6);
                Bold("Buildings");
                if (tool == ToolMode.Building) mergeBuildings = GUILayout.Toggle(mergeBuildings, Tip(" Merge overlapping buildings"));
                Box(selectedStyle == null ? "Pick a house style in the strip under the map (Buildings). Each style is a real house from the game's maps." : selectedStyle.IsTent ? "Style: " + selectedStyle.Label + ". Click the map to put it up whole. Tents have one size and no doors or windows to add." : "Style: " + selectedStyle.Label + " (" + selectedStyle.Doors.Count + " doors, " + selectedStyle.Windows.Count + " windows to copy)");
                if (MoreSettings("How it works")) Wrap("Draw building: drag a rectangle; the house is stretched to fit, with its corners, floor and roof. Draw wall: drag one wall at a time; when the walls close a box it becomes a whole house. Inside a house, Draw wall parts two rooms and Draw building makes a room; a house drawn against another one shares its wall. Add door and Add window: click a straight part of a wall. Undo removes the last step.");
            }
            else if (tool == ToolMode.Area) DrawGroupPanel();
            else if (tool == ToolMode.Entrance)
            {
                GUILayout.Space(6);
                Box("Click a hex to set the entering tile and elevation. The green marker shows the current start point.");
            }
            GUILayout.EndVertical();

            if (UsesTileBrush) DrawTilePalette();
        }

        private const string PrefMoreSettings = "OFFalloutEditor.Play.MoreSettings";
        private int moreSettings = -1;

        /// <summary>What a tool needs only now and then waits behind this line. The editor remembers if it is open.</summary>
        private bool MoreSettings(string title = "More settings")
        {
            if (moreSettings < 0) moreSettings = PlayerPrefs.GetInt(PrefMoreSettings, 0);
            GUILayout.Space(6);
            if (GUILayout.Button(Tip((moreSettings > 0 ? "\u25BC " : "\u25B6 ") + title, title), foldStyle))
            {
                moreSettings = moreSettings > 0 ? 0 : 1;
                PlayerPrefs.SetInt(PrefMoreSettings, moreSettings);
                GUIUtility.ExitGUI();
            }
            return moreSettings > 0;
        }

        private bool UsesTileBrush { get { return tool == ToolMode.Floor || tool == ToolMode.Roof || tool == ToolMode.Fill || tool == ToolMode.FillRect; } }

        private void DrawTilePalette()
        {
            GUILayout.Space(6);
            Section("Tile palette");
            if (protos == null || protos.TileNames.Length == 0)
            {
                Box("Load the Fallout game folder to see tile names from art/tiles/tiles.lst.");
            }
            else
            {
                tileSearch = TextField("Find tile", tileSearch);
                string search = (tileSearch ?? "").Trim().ToLowerInvariant();
                var matches = new List<int>();
                for (int i = 0; i < Mathf.Min(protos.TileNames.Length, MapConstants.ArtLimit) && matches.Count < 150; i++)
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
                case ToolMode.Area: return GroupHint();
                case ToolMode.Entrance: return "Click a hex to make it the entering tile and elevation.";
                case ToolMode.Building: return selectedStyle != null && selectedStyle.IsTent ? "Click the map to put up the tent. The click is one corner; the tent has one size." : "Drag from one corner to the other to draw a house in the chosen style. Pick styles in the strip (Buildings).";
                case ToolMode.WallLine: return "Drag to draw one straight wall. Walls that meet join into corners; a closed building gets a floor and roof.";
                case ToolMode.Door: return "Click a straight part of a building wall to open a doorway with a door.";
                case ToolMode.Window: return "Click a straight part of a building wall to put a window in it.";
                case ToolMode.Basement: return "Click a room of a house. It gets a basement of the same size, with stairs or a ladder in that room.";
                case ToolMode.Upstairs: return "Click a room of a house. It gets an upper floor of the same size, with stairs or a ladder in that room.";
                case ToolMode.Spray: case ToolMode.Fill: case ToolMode.FillRect: case ToolMode.Erase: case ToolMode.Road: case ToolMode.Blocker:
                    case ToolMode.ExitGrid: case ToolMode.Street: case ToolMode.Ruin: case ToolMode.Cave: return ToolHelp();
                default: return "Click an object marker to select it. Middle or right mouse drag pans. Mouse wheel zooms.";
            }
        }

        private void FillLayer(bool roof)
        {
            if (!map.HasElevation(activeElevation)) map.EnsureElevation(activeElevation);
            LinesUpSand(roof);
            for (int i = 0; i < MapConstants.SquareCount; i++)
                map.SetTileArtId(activeElevation, i, roof, BrushTileAt(i, roof), brushFlags, keepTileFlags);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirtyAs("Fill");
            statusMessage = (roof ? "Roof" : "Floor") + " filled on elevation " + activeElevation + " with " + (ActivePattern != null ? "the pattern " + ActivePattern.Name + "." : sandPlace.HasValue ? "lined-up desert sand." : "tile " + brushArtId + ".");
        }

        private void ClearTilesNow()
        {
            if (!map.HasElevation(activeElevation)) return;
            map.Tiles[activeElevation] = FalloutMap.CreateEmptyTileBlock();
            MarkDirtyAs("Clear tiles");
            statusMessage = "Tiles cleared on elevation " + activeElevation + ".";
        }

        private void ClearObjectsNow()
        {
            foreach (var obj in map.Objects[activeElevation].ToList()) map.RemoveObject(obj);
            selectedObject = null;
            MarkDirtyAs("Clear objects");
            statusMessage = "Objects deleted on elevation " + activeElevation + ".";
        }

        // ---------- Objects tab ----------

    }
}
