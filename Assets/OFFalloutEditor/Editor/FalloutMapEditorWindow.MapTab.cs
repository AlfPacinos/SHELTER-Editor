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
        private void DrawMapTab()
        {
            EditorGUILayout.LabelField("Map header", EditorStyles.boldLabel);
            string newName = EditorGUILayout.TextField("Map name (8.3)", map.Name);
            if (newName != map.Name) { map.Name = newName; MarkDirty(); }
            if (!MapNaming.IsValidMapName(map.Name, out string nameError))
                EditorGUILayout.HelpBox(nameError, MessageType.Error);
            else
                GUILayout.Label("Header file name: " + MapNaming.Normalize(map.Name), EditorStyles.miniLabel);

            var newGame = (FalloutGame)EditorGUILayout.EnumPopup("Game format", map.Game);
            if (newGame != map.Game)
            {
                if (!dirty || EditorUtility.DisplayDialog("Change map format?", "Change between Fallout 1 (version 19) and Fallout 2 (version 20)? Object data for ladders is converted. Check the map afterwards.", "Change", "Cancel"))
                    ChangeMapVersion(newGame);
            }
            EditorGUILayout.HelpBox(map.Version == 19 ? "Fallout 1 format: version 19." : "Fallout 2 format: version 20. Use this format with Sfall and the Hi-Res Patch.", MessageType.None);

            int entering = EditorGUILayout.IntField("Entering tile", map.EnteringTile);
            if (entering != map.EnteringTile) { map.EnteringTile = entering; MarkDirty(); }
            int enteringElev = EditorGUILayout.Popup("Entering elevation", Mathf.Clamp(map.EnteringElevation, 0, 2), MapConstants.ElevationNames);
            if (enteringElev != map.EnteringElevation) { map.EnteringElevation = enteringElev; MarkDirty(); }
            int enteringRot = EditorGUILayout.Popup("Entering rotation", Mathf.Clamp(map.EnteringRotation, 0, 5), MapConstants.RotationNames);
            if (enteringRot != map.EnteringRotation) { map.EnteringRotation = enteringRot; MarkDirty(); }
            GUILayout.Label("Entering tile XY: " + (map.EnteringTile % MapConstants.HexWidth) + ", " + (map.EnteringTile / MapConstants.HexWidth) + "  (tile = y * 200 + x)", EditorStyles.miniLabel);

            int scriptIndex = EditorGUILayout.IntField(new GUIContent("Map script index", "1-based scripts.lst line. 0 means no map script."), map.ScriptIndex);
            if (scriptIndex != map.ScriptIndex) { map.ScriptIndex = scriptIndex; MarkDirty(); }
            if (protos != null && map.ScriptIndex > 0 && protos.ScriptName(map.ScriptIndex - 1) != null)
                GUILayout.Label("Map script: " + protos.ScriptName(map.ScriptIndex - 1) + ".int", EditorStyles.miniLabel);
            int mapIndex = EditorGUILayout.IntField("Map index (maps.txt)", map.MapIndex);
            if (mapIndex != map.MapIndex) { map.MapIndex = mapIndex; MarkDirty(); }
            int darkness = EditorGUILayout.IntField("Darkness", map.Darkness);
            if (darkness != map.Darkness) { map.Darkness = darkness; MarkDirty(); }

            int absent = map.Flags & MapConstants.ElevationAbsentMask;
            if (GUILayout.Button("Fit map to view")) canvas.RequestFit();
            GUILayout.Label("Header flags: 0x" + ((uint)(map.Flags & ~MapConstants.FlagSaved)).ToString("X2") + " (absent elevations: " + absent + "). Saved bit is cleared on save.", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Elevations", EditorStyles.boldLabel);
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                bool present = map.HasElevation(e);
                bool newPresent = EditorGUILayout.Toggle("Elevation " + e + " present", present);
                if (newPresent == present) continue;
                if (newPresent)
                {
                    map.EnsureElevation(e);
                    MapEdgeFile.EnsureBlocks(edges, map);
                    statusMessage = "Elevation " + e + " added with 10000 empty tiles.";
                }
                else
                {
                    bool ok = map.Objects[e].Count == 0 || EditorUtility.DisplayDialog("Remove elevation?", "Elevation " + e + " has " + map.Objects[e].Count + " object(s). Removing the elevation also removes those objects from the map.", "Remove", "Cancel");
                    if (!ok) continue;
                    map.RemoveElevation(e);
                    MapEdgeFile.EnsureBlocks(edges, map);
                    if (activeElevation == e) activeElevation = map.PresentElevations().FirstOrDefault();
                    if (map.EnteringElevation == e && map.PresentElevations().Length > 0) map.EnteringElevation = map.PresentElevations()[0];
                }
                MarkDirty();
            }
            EditorGUILayout.HelpBox("Each present elevation stores 10000 floor/roof squares (100 x 100) and up to 40000 object hexes.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("View", EditorStyles.boldLabel);
            bool newHex = GUILayout.Toggle(canvas.ShowHex, " Show hex dots at close zoom");
            if (newHex != canvas.ShowHex) { canvas.ShowHex = newHex; canvasDirty = true; }
            bool newGridSetting = GUILayout.Toggle(canvas.ShowGrid, " Show tile grid");
            if (newGridSetting != canvas.ShowGrid) { canvas.ShowGrid = newGridSetting; canvasDirty = true; }
            if (canvas.ShowGrid)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Grid opacity", GUILayout.Width(90));
                float opacity = GUILayout.HorizontalSlider(canvas.GridOpacity, 0.05f, 1f, GUILayout.ExpandWidth(true));
                GUILayout.Label(Mathf.RoundToInt(opacity * 100f) + "%", GUILayout.Width(40));
                GUILayout.EndHorizontal();
                if (Mathf.Abs(opacity - canvas.GridOpacity) > 0.001f) { canvas.GridOpacity = opacity; canvasDirty = true; }
            }
            bool newRoofSetting = GUILayout.Toggle(canvas.ShowRoofs, " Show roofs");
            if (newRoofSetting != canvas.ShowRoofs) { canvas.ShowRoofs = newRoofSetting; canvasDirty = true; }

            if ((compat & CompatibilityOptions.HiResPatch) != 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Hi-Res Patch map edges (.edg)", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("The high resolution patch uses these four hex positions per elevation for scrolling and edge clipping. Saving writes them to a .edg file next to the map.", MessageType.None);
                MapEdgeFile.EnsureBlocks(edges, map);
                foreach (EdgeBlock b in edges)
                {
                    EditorGUILayout.LabelField("Elevation " + b.Elevation, EditorStyles.miniBoldLabel);
                    EditorGUI.indentLevel++;
                    int left = EditorGUILayout.IntField("West (left)", b.Left);
                    int top = EditorGUILayout.IntField("North (top)", b.Top);
                    int right = EditorGUILayout.IntField("East (right)", b.Right);
                    int bottom = EditorGUILayout.IntField("South (bottom)", b.Bottom);
                    if (left != b.Left || top != b.Top || right != b.Right || bottom != b.Bottom) { b.Left = left; b.Top = top; b.Right = right; b.Bottom = bottom; MarkDirty(); }
                    EditorGUI.indentLevel--;
                }
                if (GUILayout.Button("Reset edges to full map")) { edges = MapEdgeFile.CreateDefault(map); MarkDirty(); }
            }
            else if ((compat & CompatibilityOptions.Sfall) != 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Sfall mode: Sfall reads the standard MAP format and needs no extra map flags. This profile adds Sfall checks and a reminder in the Check tab.", MessageType.None);
            }
        }

    }
}
