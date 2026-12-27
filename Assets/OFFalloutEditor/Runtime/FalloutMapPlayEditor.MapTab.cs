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
        private void DrawMapTab()
        {
            if (Section("map.header", "Map header"))
            {
                string newName = TextField("Map name (8.3)", map.Name);
                if (newName != map.Name) { map.Name = newName; MarkDirtyAs("Map setting"); }
                string nameError;
                if (!MapNaming.IsValidMapName(map.Name, out nameError)) Box(nameError);
                else Mini("Header file name: " + MapNaming.Normalize(map.Name));

                int mapGameIndex = map.Game == FalloutGame.Fallout2 ? 1 : 0;
                int newGameIndex = EnumChoice<FalloutGame>("mapgame", "Game format", mapGameIndex);
                if (newGameIndex != mapGameIndex)
                {
                    FalloutGame newGame = newGameIndex == 0 ? FalloutGame.Fallout1 : FalloutGame.Fallout2;
                    if (!dirty) ChangeMapVersion(newGame);
                    else ShowConfirm("Change map format?", "Change between Fallout 1 (version 19) and Fallout 2 (version 20)? Object data for ladders and stairs is converted. Check the map afterwards.", () => ChangeMapVersion(newGame));
                }
                Box(map.Version == 19 ? "Fallout 1 format: version 19." : "Fallout 2 format: version 20. Use this format with Sfall and the Hi-Res Patch.");

                int entering = IntField("Entering tile", map.EnteringTile);
                if (entering != map.EnteringTile) { map.EnteringTile = entering; MarkDirtyAs("Map setting"); }
                int enteringElev = Choice("entelev", "Entering elevation", Mathf.Clamp(map.EnteringElevation, 0, 2), MapConstants.ElevationNames);
                if (enteringElev != map.EnteringElevation) { map.EnteringElevation = enteringElev; MarkDirtyAs("Map setting"); }
                int enteringRot = Choice("entrot", "Entering rotation", Mathf.Clamp(map.EnteringRotation, 0, 5), MapConstants.RotationNames);
                if (enteringRot != map.EnteringRotation) { map.EnteringRotation = enteringRot; MarkDirtyAs("Map setting"); }
                Mini("Entering tile XY: " + (map.EnteringTile % MapConstants.HexWidth) + ", " + (map.EnteringTile / MapConstants.HexWidth) + "  (tile = y * 200 + x)");

                int scriptIndex = IntField("Map script index", map.ScriptIndex);
                if (scriptIndex != map.ScriptIndex) { map.ScriptIndex = scriptIndex; MarkDirtyAs("Map setting"); }
                if (protos != null && map.ScriptIndex > 0 && protos.ScriptName(map.ScriptIndex - 1) != null)
                    Mini("Map script: " + protos.ScriptName(map.ScriptIndex - 1) + ".int");
                int mapIndex = IntField("Map index (maps.txt)", map.MapIndex);
                if (mapIndex != map.MapIndex) { map.MapIndex = mapIndex; MarkDirtyAs("Map setting"); }
                int darkness = IntField("Darkness", map.Darkness);
                if (darkness != map.Darkness) { map.Darkness = darkness; MarkDirtyAs("Map setting"); }

                DrawMapMusic();
                DrawEncounterJoin();
                DrawModButtons();
                GUILayout.Space(6);
                int absent = map.Flags & MapConstants.ElevationAbsentMask;
                if (GUILayout.Button(Tip("Fit map to view"))) canvas.RequestFit();
                Mini("Header flags: 0x" + ((uint)(map.Flags & ~MapConstants.FlagSaved)).ToString("X2") + " (absent elevations: " + absent + "). Saved bit is cleared on save.");
            }

            if (Section("map.elevations", "Elevations"))
            {
                for (int e = 0; e < MapConstants.ElevationCount; e++)
                {
                    bool present = map.HasElevation(e);
                    bool newPresent = GUILayout.Toggle(present, Tip("Elevation " + e + " present", "Elevation present"));
                    if (newPresent == present) continue;
                    int elev = e;
                    if (newPresent)
                    {
                        map.EnsureElevation(elev);
                        MapEdgeFile.EnsureBlocks(edges, map);
                        statusMessage = "Elevation " + elev + " added with 10000 empty tiles.";
                        MarkDirtyAs("Map setting");
                        GUIUtility.ExitGUI();
                    }
                    else if (map.Objects[elev].Count == 0)
                    {
                        RemoveElevation(elev);
                    }
                    else
                    {
                        ShowConfirm("Remove elevation?", "Elevation " + elev + " has " + map.Objects[elev].Count + " object(s). Removing the elevation also removes those objects from the map.", () => RemoveElevation(elev));
                    }
                }
                Box("Each present elevation stores 10000 floor/roof squares (100 x 100) and up to 40000 object hexes.");
            }

            if (Section("map.view", "View"))
            {
                bool newHex = GUILayout.Toggle(canvas.ShowHex, Tip(" Show hex dots at close zoom"));
                if (newHex != canvas.ShowHex) { canvas.ShowHex = newHex; canvasDirty = true; }
                bool newGrid = GUILayout.Toggle(canvas.ShowGrid, Tip(" Show tile grid"));
                if (newGrid != canvas.ShowGrid) { canvas.ShowGrid = newGrid; canvasDirty = true; }
                if (canvas.ShowGrid)
                {
                    canvas.GridOpacity = OpacitySlider("Tile grid opacity", canvas.GridOpacity);
                }
                canvas.ShowHexGrid = ViewCheck(canvas.ShowHexGrid, " Show hex grid", true);
                if (canvas.ShowHexGrid) canvas.HexGridOpacity = OpacitySlider("Hex grid opacity", canvas.HexGridOpacity);
                // The same switches as on the map bar.
                canvas.ShowRoofs = ViewCheck(canvas.ShowRoofs, " Show roofs", true);
                canvas.ShowWalls = ViewCheck(canvas.ShowWalls, " Show walls", true);
                canvas.ShowObjects = ViewCheck(canvas.ShowObjects, " Show objects", true);
                canvas.ShowCritters = ViewCheck(canvas.ShowCritters, " Show critters", true);
                canvas.ShowScrollBlockers = ViewCheck(canvas.ShowScrollBlockers, " Show scroll blockers", false);
                canvas.ShowWallBlockers = ViewCheck(canvas.ShowWallBlockers, " Show wall blockers", false);
                canvas.ShowExitGrids = ViewCheck(canvas.ShowExitGrids, " Show exit grids", false);
                canvas.ShowLights = ViewCheck(canvas.ShowLights, " Show lights", false);
                SetIdle(ViewCheck(canvas.ShowIdle, " Show idle animation", false));
            }

            if ((compat & CompatibilityOptions.HiResPatch) != 0)
            {
                if (Section("map.edg", "Hi-Res Patch map edges (.edg)"))
                {
                    Box("The high resolution patch uses these four hex positions per elevation for scrolling and edge clipping. Saving writes them to a .edg file next to the map.");
                    MapEdgeFile.EnsureBlocks(edges, map);
                    foreach (EdgeBlock b in edges)
                    {
                        Bold("Elevation " + b.Elevation);
                        int left = IntField("West (left)", b.Left);
                        int top = IntField("North (top)", b.Top);
                        int right = IntField("East (right)", b.Right);
                        int bottom = IntField("South (bottom)", b.Bottom);
                        if (left != b.Left || top != b.Top || right != b.Right || bottom != b.Bottom)
                        {
                            b.Left = left; b.Top = top; b.Right = right; b.Bottom = bottom;
                            MarkDirtyAs("Map setting");
                        }
                    }
                    if (GUILayout.Button(Tip("Reset edges to full map"))) { edges = MapEdgeFile.CreateDefault(map); MarkDirtyAs("Map setting"); }
                }
            }
            else if ((compat & CompatibilityOptions.Sfall) != 0)
            {
                GUILayout.Space(6);
                Box("Sfall mode: Sfall reads the standard MAP format and needs no extra map flags. This profile adds Sfall checks and a reminder in the Check tab.");
            }
        }

        private void RemoveElevation(int e)
        {
            map.RemoveElevation(e);
            if (selectedObject != null && !map.AllTopLevelObjects().Contains(selectedObject)) selectedObject = null;
            if (transferTarget != null && !map.AllTopLevelObjects().Contains(transferTarget)) transferTarget = null;
            MapEdgeFile.EnsureBlocks(edges, map);
            if (activeElevation == e) activeElevation = map.PresentElevations().FirstOrDefault();
            if (map.EnteringElevation == e && map.PresentElevations().Length > 0) map.EnteringElevation = map.PresentElevations()[0];
            MarkDirtyAs("Map setting");
        }

        // ---------- Build tab ----------


        private float OpacitySlider(string label, float value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(125));
            float now = GUILayout.HorizontalSlider(value, 0.05f, 1f, GUILayout.ExpandWidth(true));
            GUILayout.Label(Mathf.RoundToInt(now * 100f) + "%", GUILayout.Width(44));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(now - value) <= 0.001f) return value;
            canvasDirty = true;
            return now;
        }

        private bool ViewCheck(bool value, string label, bool redraw)
        {
            bool now = GUILayout.Toggle(value, Tip(label));
            if (now != value && redraw) canvasDirty = true;
            return now;
        }
    }
}
