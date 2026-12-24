using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Check tab: what is wrong with the map and what is missing, in groups, each with Show and, where it is safe, Fix.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>Longest opened list; the buttons still reach all.</summary>
        private const int ListedSpots = 40;
        private List<IssueGroup> checkGroups = new List<IssueGroup>(), missingGroups = new List<IssueGroup>();
        private readonly HashSet<string> openGroups = new HashSet<string>();
        private readonly Dictionary<string, int> shownSpot = new Dictionary<string, int>();
        private int simpleProblems, checkErrors, checkWarnings;
        private object checkedFor;
        private bool batchFixOpen;
        private MapFix batchFix;

        private void DrawCheckTab()
        {
            // The lists change only before a frame is laid out, so all events of that frame see the same buttons.
            if (Event.current.type == EventType.Layout) RefreshCheckLists();
            Section("Check and export");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Validate now"))) checkedFor = null;
            if (GUILayout.Button(Tip("Fit map"))) canvas.RequestFit();
            bool narrow = sidePanelWidth < 290f;
            if (narrow) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            if (GUILayout.Button(Tip("User manual"))) OpenUserManual();
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Check my mod..."))) { OpenModCheck(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Find text..."))) { OpenFindText(); GUIUtility.ExitGUI(); }
            DrawGameExe();
            DrawTestStart();
            if (GameTestRunner.HasSavedConfig(gameFolder) && GUILayout.Button(Tip(narrow ? "Restore game files" : "Restore game files (undo Test in Game)", "Restore game files (undo Test in Game)")))
                RestoreGameConfig();

            Section("Problems");
            Bold(checkErrors + " error(s), " + checkWarnings + " warning(s)");
            if (checkErrors > 0) Box("Saving is blocked until all errors are fixed.");
            if (simpleProblems > 0 && GUILayout.Button(Tip("Fix all simple problems (" + simpleProblems + ")", "Check:fixall"), accentStyleButton)) { FixAllSimple(); GUIUtility.ExitGUI(); }
            GUILayout.Space(4);
            if (GUILayout.Button(Tip("Fix exit grids in all maps..."))) { batchFixOpen = true; batchFix = MapFix.ExitGrid; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix critter HP in all maps..."))) { batchFixOpen = true; batchFix = MapFix.CritterHp; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix edges in all maps..."))) { batchFixOpen = true; batchFix = MapFix.Edges; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix start direction in all maps..."))) { batchFixOpen = true; batchFix = MapFix.StartTurn; GUIUtility.ExitGUI(); }
            if (batchFixOpen)
            {
                GUILayout.Label("Fix " + batchFix + " in every map of the game folder.");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Preview all maps")))
                {
                    var counts = MapFixBatch.BatchCounts(gameFs, protos, batchFix);
                    if (counts.Count == 0) ShowMessage("Fix in all maps", "No map needs this fix.");
                    else
                    {
                        int total = counts.Sum(c => c.Item2);
                        string list = string.Join("\n", counts.Select(c => c.Item1 + ": " + c.Item2));
                        ShowMessage("Fix in all maps", counts.Count + " map(s), " + total + " value(s):\n\n" + list);
                    }
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(Tip("Fix all maps")))
                {
                    var counts = MapFixBatch.BatchCounts(gameFs, protos, batchFix);
                    if (counts.Count == 0) ShowMessage("Fix in all maps", "No map needs this fix.");
                    else
                    {
                        int total = counts.Sum(c => c.Item2);
                        var affected = new HashSet<string>(counts.Select(c => c.Item1), StringComparer.OrdinalIgnoreCase);
                        var openAffected = mapTabs
                            .Where(t => affected.Contains(t.Name) || (t.Path != null && affected.Contains(Path.GetFileNameWithoutExtension(t.Path))))
                            .Select(t => t.Name).Distinct().ToList();
                        string text = "Fix " + total + " value(s) in " + counts.Count + " map(s).\n\nWrites to the game folder. Old files are kept as .bak, .bak.2 and so on (up to 5 copies).";
                        if (openAffected.Count > 0) text += "\n\nOpen maps that use these files: "
                            + string.Join(", ", openAffected)
                            + ". They are not updated in memory; reopen them to see the changes.";
                        ShowConfirm("Fix in all maps?", text, () =>
                        {
                            int maps, values;
                            maps = MapFixBatch.BatchApply(gameFs, protos, batchFix, out values);
                            TryRefreshOpenMaps(affected);
                            ShowMessage("Fix in all maps", "Fixed " + values + " value(s) in " + maps + " map(s). Use backups to undo.");
                            batchFixOpen = false;
                        });
                    }
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(Tip("Cancel"))) { batchFixOpen = false; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            foreach (IssueGroup g in checkGroups) DrawIssueGroup(g);

            Section("What is missing");
            if (moduleEdit != null) Mini("Not checked for a cave module.");
            else if (missingGroups.Count == 0) Mini("Nothing: the map has all the editor looks for.");
            else Mini("Hints, not errors. The map also works without them.");
            foreach (IssueGroup g in missingGroups) DrawIssueGroup(g);
            DrawOutputFiles();
        }

        private void DrawOutputFiles()
        {
            Section("Output files");
            string mapOut = !string.IsNullOrEmpty(currentPath) ? currentPath : MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map";
            Box("- " + Path.GetFileName(mapOut) + " (MAP, " + map.Version + ")\n" + ((compat & CompatibilityOptions.HiResPatch) != 0 ? "- " + MapNaming.BaseName(MapNaming.Normalize(Path.GetFileName(mapOut))).ToLowerInvariant() + ".edg (Hi-Res Patch edges)\n" : "") + ((compat & CompatibilityOptions.Sfall) != 0 ? "- No extra file for Sfall; the standard MAP works.\n" : "") + "Copy these files into the game's data\\maps folder.");
            Box("To travel there from the world map, the map index must exist in data\\maps.txt (Fallout 2) or map.msg (Fallout 1). Prototypes, art and scripts must also exist in the game data. The editor does not install the map into your game automatically.");
        }

        private void DrawIssueGroup(IssueGroup g)
        {
            GUILayout.BeginVertical(boxStyle);
            string kind = g.Category == MapMissing.Category ? "" : g.Severity == IssueSeverity.Info ? "Note: " : g.Severity + ": ";
            GUILayout.Label(kind + g.Text, wrapStyle);
            bool list = g.Spots.Count > 1, open = list && openGroups.Contains(g.Key);
            if (g.Spots.Count > 0 || g.Fix != MapFix.None || g.Help != MapHelp.None)
            {
                GUILayout.BeginHorizontal();
                if (g.Spots.Count > 0 && GUILayout.Button(list ? Tip("Show next", "Check:next") : Tip("Show", "Check:show"))) { ShowNext(g); GUIUtility.ExitGUI(); }
                if (list && GUILayout.Button(open ? Tip("Close list", "Check:list") : Tip("List", "Check:list"))) { if (!openGroups.Remove(g.Key)) openGroups.Add(g.Key); GUIUtility.ExitGUI(); }
                // Three buttons do not fit in a narrow panel.
                if (list && g.Fix != MapFix.None && sidePanelWidth < 290f) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                if (g.Fix != MapFix.None && GUILayout.Button(Tip(g.Count > 1 ? "Fix all " + g.Count : "Fix", "Check:fix" + g.Fix))) { FixOne(g.Fix); GUIUtility.ExitGUI(); }
                if (g.Help != MapHelp.None && GUILayout.Button(HelpLabel(g.Help))) { OpenIssueHelp(g.Help); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            if (open)
            {
                for (int i = 0; i < g.Spots.Count && i < ListedSpots; i++)
                {
                    IssueGroup.Spot s = g.Spots[i];
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(s.Text ?? ObjectName(s.Object) + ", hex " + s.Tile + (s.Elevation > 0 ? ", elevation " + s.Elevation : ""), wrapStyle);
                    if (GUILayout.Button(Tip("Show", "Check:show"), GUILayout.Width(54))) { shownSpot[g.Key] = i; ShowSpot(s, i + 1, g.Spots.Count); GUIUtility.ExitGUI(); }
                    GUILayout.EndHorizontal();
                }
                if (g.Spots.Count > ListedSpots) Mini("... and " + (g.Spots.Count - ListedSpots) + " more. Show next goes through all.");
            }
            GUILayout.EndVertical();
        }

        private static GUIContent HelpLabel(MapHelp help)
        {
            switch (help)
            {
                case MapHelp.Music: return Tip("Open Map tab", "Check:music");
                case MapHelp.Entrance: return Tip("Set entrance", "Check:entrance");
                case MapHelp.Exits: return Tip("Exit grids", "Check:exits");
                case MapHelp.Floor: return Tip("Paint floor", "Check:floor");
                default: return Tip("World Map", "Check:world");
            }
        }

        private void OpenIssueHelp(MapHelp help)
        {
            if (help == MapHelp.WorldMap) { OpenWorldMapEditor(); return; }
            tab = help == MapHelp.Music ? SideTab.Map : SideTab.Build;
            sideScroll = Vector2.zero;
            if (help == MapHelp.Music) { statusMessage = "Pick the music further down in the Map tab."; return; }
            tool = help == MapHelp.Entrance ? ToolMode.Entrance : help == MapHelp.Exits ? ToolMode.ExitGrid : ToolMode.Floor;
            canvasDirty = true;
        }
    }
}
