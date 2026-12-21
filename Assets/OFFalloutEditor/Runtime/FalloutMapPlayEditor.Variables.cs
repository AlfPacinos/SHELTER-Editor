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
        private void DrawVariablesTab()
        {
            Section("Global map variables");
            Box("These are the map_var values in the MAP header. Fallout 2 also loads initial values from the matching .GAM file when it loads a clean map.");
            varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.GlobalVars.Count * 22f + 8f, 28f, 190f)));
            for (int i = 0; i < map.GlobalVars.Count; i++)
            {
                int v = IntField("Global var " + i, map.GlobalVars[i]);
                if (v != map.GlobalVars[i]) { map.GlobalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Add global var"))) { map.GlobalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button(Tip("Remove last")) && map.GlobalVars.Count > 0) { map.GlobalVars.RemoveAt(map.GlobalVars.Count - 1); MarkDirty(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            Section("Local map variables");
            Box("Local variables back script local vars. Clean maps usually store zero-filled arrays. The engine clears script local var counts when the saved-map flag is clear.");
            localVarsScroll = GUILayout.BeginScrollView(localVarsScroll, GUILayout.Height(Mathf.Clamp(map.LocalVars.Count * 22f + 8f, 28f, 190f)));
            for (int i = 0; i < map.LocalVars.Count; i++)
            {
                int v = IntField("Local var " + i, map.LocalVars[i]);
                if (v != map.LocalVars[i]) { map.LocalVars[i] = v; MarkDirty(); }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Add local var"))) { map.LocalVars.Add(0); MarkDirty(); }
            if (GUILayout.Button(Tip("Remove last")) && map.LocalVars.Count > 0) { map.LocalVars.RemoveAt(map.LocalVars.Count - 1); MarkDirty(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            if (GUILayout.Button((showReserved ? "v " : "> ") + "Reserved header words (44)")) showReserved = !showReserved;
            if (showReserved)
            {
                for (int i = 0; i < 44; i++)
                {
                    int v = IntField("Reserved " + i, map.Reserved[i]);
                    if (v != map.Reserved[i]) { map.Reserved[i] = v; MarkDirty(); }
                }
            }

            GUILayout.Space(6);
            Section("Script lists");
            for (int i = 0; i < 5; i++)
                Mini(((ScriptType)i) + ": " + map.Scripts[i].Count + " record(s)");
            Wrap("Script lists are preserved from loaded maps. New object scripts are added when you place a prototype or set one by hand.");
        }

        // ---------- Check tab ----------

        private void DrawCheckTab()
        {
            // Checking a big map is slow, so it runs once per drawn frame, not on every mouse or key event.
            if (Event.current.type == EventType.Layout) RefreshValidation();
            Section("Check and export");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Validate now"))) RefreshValidation();
            if (GUILayout.Button(Tip("Fit map"))) canvas.RequestFit();
            if (GUILayout.Button(Tip("User manual"))) OpenUserManual();
            GUILayout.EndHorizontal();
            if (GameTestRunner.HasSavedConfig(gameFolder) && GUILayout.Button(Tip("Restore game files (undo Test in Game)")))
                RestoreGameConfig();

            string mapOut = !string.IsNullOrEmpty(currentPath) ? currentPath : MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map";
            Box("Output files:\n- " + Path.GetFileName(mapOut) + " (MAP, " + map.Version + ")\n" + ((compat & CompatibilityOptions.HiResPatch) != 0 ? "- " + MapNaming.BaseName(MapNaming.Normalize(Path.GetFileName(mapOut))).ToLowerInvariant() + ".edg (Hi-Res Patch edges)\n" : "") + ((compat & CompatibilityOptions.Sfall) != 0 ? "- No extra file for Sfall; the standard MAP works.\n" : "") + "Copy these files into the game's data\\maps folder.");

            Box("To travel there from the world map, the map index must exist in data\\maps.txt (Fallout 2) or map.msg (Fallout 1). Prototypes, art and scripts must also exist in the game data. The editor does not install the map into your game automatically.");

            int errors = lastIssues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = lastIssues.Count(i => i.Severity == IssueSeverity.Warning);
            Bold(errors + " error(s), " + warnings + " warning(s)");
            if (errors > 0) Box("Saving is blocked until all errors are fixed.");

            issuesScroll = GUILayout.BeginScrollView(issuesScroll, GUILayout.ExpandHeight(true));
            foreach (var issue in lastIssues) Box("[" + issue.Category + "] " + issue.Message);
            GUILayout.EndScrollView();
        }

        private void RestoreGameConfig()
        {
            string folder = PlayerPrefs.GetString(PrefGameFolder, gameFolder);
            if (string.IsNullOrEmpty(folder) || !GameTestRunner.HasSavedConfig(folder))
            {
                ShowMessage("Nothing to restore", "Test in Game has not changed this game folder. Test a map in the game first.");
                return;
            }
            string message;
            GameTestRunner.RestoreConfig(folder, out message);
            ShowMessage("Game config", message);
        }

        private void OpenUserManual()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string path = Path.Combine(projectRoot ?? "", "USER_MANUAL.md");
            if (!File.Exists(path))
            {
                ShowMessage("User manual not found", "USER_MANUAL.md was not found in the project folder:\n" + path);
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowMessage("User manual", "Open this file by hand:\n" + path + "\n\n" + ex.Message);
            }
        }

        // ---------- Dialogue tab ----------

    }
}
