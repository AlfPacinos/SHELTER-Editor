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
            if (Section("vars.global", "Global map variables"))
            {
                Box("These are the map_var values in the MAP header. Fallout 2 also loads initial values from the matching .GAM file when it loads a clean map.");
                varsScroll = GUILayout.BeginScrollView(varsScroll, GUILayout.Height(Mathf.Clamp(map.GlobalVars.Count * 24f + 8f, 28f, 190f)));
                for (int i = 0; i < map.GlobalVars.Count; i++)
                {
                    int v = IntField("Global var " + i, map.GlobalVars[i]);
                    if (v != map.GlobalVars[i]) { map.GlobalVars[i] = v; MarkDirtyAs("Variables"); }
                }
                GUILayout.EndScrollView();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Add global var"))) { map.GlobalVars.Add(0); MarkDirtyAs("Variables"); }
                if (GUILayout.Button(Tip("Remove last")) && map.GlobalVars.Count > 0)
                {
                    map.GlobalVars.RemoveAt(map.GlobalVars.Count - 1);
                    MarkDirtyAs("Variables");
                    GUIUtility.ExitGUI();
                }
                GUILayout.EndHorizontal();
            }

            if (Section("vars.local", "Local map variables"))
            {
                Box("Local variables back script local vars. Clean maps usually store zero-filled arrays. The engine clears script local var counts when the saved-map flag is clear.");
                localVarsScroll = GUILayout.BeginScrollView(localVarsScroll, GUILayout.Height(Mathf.Clamp(map.LocalVars.Count * 24f + 8f, 28f, 190f)));
                for (int i = 0; i < map.LocalVars.Count; i++)
                {
                    int v = IntField("Local var " + i, map.LocalVars[i]);
                    if (v != map.LocalVars[i]) { map.LocalVars[i] = v; MarkDirtyAs("Variables"); }
                }
                GUILayout.EndScrollView();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Add local var"))) { map.LocalVars.Add(0); MarkDirtyAs("Variables"); }
                if (GUILayout.Button(Tip("Remove last")) && map.LocalVars.Count > 0)
                {
                    map.LocalVars.RemoveAt(map.LocalVars.Count - 1);
                    MarkDirtyAs("Variables");
                    GUIUtility.ExitGUI();
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            if (GUILayout.Button(Tip((showReserved ? "v " : "> ") + "Reserved header words (44)", "Reserved header words"))) showReserved = !showReserved;
            if (showReserved)
            {
                for (int i = 0; i < 44; i++)
                {
                    int v = IntField("Reserved " + i, map.Reserved[i]);
                    if (v != map.Reserved[i]) { map.Reserved[i] = v; MarkDirtyAs("Variables"); }
                }
            }

            if (Section("vars.scripts", "Script lists"))
            {
                for (int i = 0; i < 5; i++)
                    Mini(((ScriptType)i) + ": " + map.Scripts[i].Count + " record(s)");
                Wrap("Script lists are preserved from loaded maps. New object scripts are added when you place a prototype or set one by hand.");
            }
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

        // ---------- Story tab ----------

    }
}
