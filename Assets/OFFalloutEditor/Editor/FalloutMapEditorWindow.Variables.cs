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
        private void DrawVariablesTab()
        {
            EditorGUILayout.LabelField("Global map variables", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("These are the map_var values in the MAP header. Fallout 2 also loads initial values from the matching .GAM file when it loads a clean map.", MessageType.None);
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.GlobalVars.Count * 20f + 8f, 28f, 190f)));
            for (int i = 0; i < map.GlobalVars.Count; i++)
            {
                int v = EditorGUILayout.IntField("Global var " + i, map.GlobalVars[i]);
                if (v != map.GlobalVars[i]) { map.GlobalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add global var")) { map.GlobalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button("Remove last") && map.GlobalVars.Count > 0) { map.GlobalVars.RemoveAt(map.GlobalVars.Count - 1); MarkDirty(); }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Local map variables", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Local variables back script local vars. Clean maps usually store zero-filled arrays. The engine clears script local var counts when the saved-map flag is clear.", MessageType.None);
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.LocalVars.Count * 20f + 8f, 28f, 190f)));
            for (int i = 0; i < map.LocalVars.Count; i++)
            {
                int v = EditorGUILayout.IntField("Local var " + i, map.LocalVars[i]);
                if (v != map.LocalVars[i]) { map.LocalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add local var")) { map.LocalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button("Remove last") && map.LocalVars.Count > 0) { map.LocalVars.RemoveAt(map.LocalVars.Count - 1); MarkDirty(); }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            showReserved = EditorGUILayout.Foldout(showReserved, "Reserved header words (44)", true);
            if (showReserved)
            {
                for (int i = 0; i < 44; i++)
                {
                    int v = EditorGUILayout.IntField("Reserved " + i, map.Reserved[i]);
                    if (v != map.Reserved[i]) { map.Reserved[i] = v; MarkDirty(); }
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Script lists", EditorStyles.boldLabel);
            for (int i = 0; i < 5; i++)
                GUILayout.Label(((ScriptType)i) + ": " + map.Scripts[i].Count + " record(s)", EditorStyles.miniLabel);
            GUILayout.Label("Script lists are preserved from loaded maps. New object scripts are added when you place a prototype or set one by hand.", EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawCheckTab()
        {
            RefreshValidation();
            EditorGUILayout.LabelField("Check and export", EditorStyles.boldLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate now")) RefreshValidation();
            if (GUILayout.Button("Fit map")) canvas.RequestFit();
            if (GUILayout.Button("User manual")) OpenUserManual();
            GUILayout.EndHorizontal();
            if (GameTestRunner.HasSavedConfig(gameFolder) && GUILayout.Button(new GUIContent("Restore game files (undo Test in Game)", "Puts back the StartingMap line in ddraw.ini and the map files that Test in Game replaced or added."))) RestoreGameConfig();

            string mapOut = !string.IsNullOrEmpty(currentPath) ? currentPath : MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map";
            EditorGUILayout.HelpBox("Output files:\n- " + System.IO.Path.GetFileName(mapOut) + " (MAP, " + map.Version + ")\n" + ((compat & CompatibilityOptions.HiResPatch) != 0 ? "- " + MapNaming.BaseName(MapNaming.Normalize(System.IO.Path.GetFileName(mapOut))).ToLowerInvariant() + ".edg (Hi-Res Patch edges)\n" : "") + ((compat & CompatibilityOptions.Sfall) != 0 ? "- No extra file for Sfall; the standard MAP works.\n" : "") + "Copy these files into the game's data\\maps folder.", MessageType.None);

            EditorGUILayout.HelpBox("To travel there from the world map, the map index must exist in data\\maps.txt (Fallout 2) or map.msg (Fallout 1). Prototypes, art and scripts must also exist in the game data. The editor does not install the map into your game automatically.", MessageType.Info);

            int errors = lastIssues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = lastIssues.Count(i => i.Severity == IssueSeverity.Warning);
            EditorGUILayout.LabelField(errors + " error(s), " + warnings + " warning(s)", EditorStyles.boldLabel);
            if (errors > 0) EditorGUILayout.HelpBox("Saving is blocked until all errors are fixed.", MessageType.Error);

            issuesScroll = GUILayout.BeginScrollView(issuesScroll, GUILayout.ExpandHeight(true));
            foreach (var issue in lastIssues)
            {
                MessageType mt = issue.Severity == IssueSeverity.Error ? MessageType.Error : issue.Severity == IssueSeverity.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.HelpBox("[" + issue.Category + "] " + issue.Message, mt);
            }
            GUILayout.EndScrollView();
        }

    }
}
