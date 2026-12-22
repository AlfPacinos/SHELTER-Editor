using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"Check my mod": everything the user changed, checked together; and the way of one quest through the scripts.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool modCheckOpen, modCheckAll;
        private ModCheck modCheck;
        private IEnumerator<string> modCheckRun, questPathsRun;
        private string modCheckStep = "", questPathsStep = "";
        private QuestPaths questPaths;
        private Vector2 modCheckScroll;
        private readonly HashSet<string> modCheckOpenGroups = new HashSet<string>();

        private void OpenModCheck()
        {
            if (gameFs == null) { ShowMessage("Check my mod", "Load the game folder first: your files are checked against those of the game."); return; }
            if (moduleEdit != null) { ShowMessage("Check my mod", "Close the cave module first."); return; }
            modCheckOpen = true;
            StartModCheck();
        }

        private void StartModCheck()
        {
            modCheck = new ModCheck(gameFs, compat, currentPath, questPaths);
            modCheckRun = modCheck.Run(modCheckAll);
            modCheckStep = "Starting";
        }

        /// <summary>The scripts changed, so what was read of them is old.</summary>
        private void ForgetQuestPaths() { questPaths = null; questPathsRun = null; }

        private void StepRun(ref IEnumerator<string> run, ref string step)
        {
            if (run == null || Event.current.type != EventType.Layout) return;
            float until = Time.realtimeSinceStartup + 0.03f;
            try { do { if (!run.MoveNext()) { run = null; return; } step = run.Current; } while (Time.realtimeSinceStartup < until); }
            catch (Exception ex) { run = null; step = "It stopped: " + ex.Message; }
        }

        private void DrawModCheck()
        {
            StepRun(ref modCheckRun, ref modCheckStep);
            if (modCheck.Done && modCheck.Paths != null) questPaths = modCheck.Paths;
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { modCheckOpen = false; modCheckRun = null; GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("Check again"))) { ForgetQuestPaths(); StartModCheck(); GUIUtility.ExitGUI(); }
            bool all = GUILayout.Toggle(modCheckAll, Tip(" The whole game, not only my files", "Check whole game"));
            if (all != modCheckAll) { modCheckAll = all; StartModCheck(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            if (modCheck.Done) OneLine(modCheck.Maps + " maps, " + modCheck.Scripts + " scripts and " + modCheck.Quests + " quests checked", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top));
            modCheckScroll = GUILayout.BeginScrollView(modCheckScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(Mathf.Min(UiWidth - 34f, 1000f)));
            if (!modCheck.Done) { Bold(modCheckRun == null ? "The check did not finish" : "Checking..."); GUILayout.Label(modCheckStep, wrapStyle); }
            else DrawModFindings();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawModFindings()
        {
            if (modCheck.Maps + modCheck.Scripts + modCheck.Quests == 0) { Box("You have not changed anything in this game yet, so there is nothing to check. Save a map or a dialogue first, or tick the box above to check the whole game."); return; }
            if (modCheck.Findings.Count == 0) { Bold("No problems found."); Mini("Everything your files use is there. This does not play the game: try your work with Test in Game too."); return; }
            foreach (bool error in new[] { true, false })
            {
                List<IGrouping<string, ModFinding>> groups = modCheck.Findings.Where(f => f.Error == error).GroupBy(f => f.Where).ToList();
                if (groups.Count == 0) continue;
                Section(error ? "Fix these" : "Look at these");
                if (!error) Mini("These can be meant this way. The original game has some too.");
                foreach (IGrouping<string, ModFinding> g in groups)
                {
                    GUILayout.BeginVertical(boxStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(g.Key, boldStyle);
                    GUILayout.FlexibleSpace();
                    ModFinding first = g.First();
                    if (first.IsMap && GUILayout.Button(Tip("Open map", "Open checked map"), GUILayout.Width(90))) { ShowFinding(first); GUIUtility.ExitGUI(); }
                    GUILayout.EndHorizontal();
                    string key = error + g.Key;
                    bool open = modCheckOpenGroups.Contains(key);
                    foreach (ModFinding f in g.Take(open ? 200 : 6))
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("- " + f.Text, wrapStyle);
                        if (f.Hex >= 0 && GUILayout.Button(Tip("Show", "Show finding"), GUILayout.Width(60))) { ShowFinding(f); GUIUtility.ExitGUI(); }
                        GUILayout.EndHorizontal();
                    }
                    if (g.Count() > 6 && GUILayout.Button(Tip(open ? "Show fewer" : "Show all " + g.Count(), "All findings"))) { if (!modCheckOpenGroups.Remove(key)) modCheckOpenGroups.Add(key); GUIUtility.ExitGUI(); }
                    GUILayout.EndVertical();
                }
            }
        }

        private void ShowFinding(ModFinding f)
        {
            void Go()
            {
                modCheckOpen = false;
                if (f.Hex < 0) return;
                JumpTo(f.Hex, f.Level);
                selectedObject = ObjectAt(f.Hex);
                statusMessage = f.Text;
            }
            if (map != null && string.Equals(MapNaming.Normalize(map.Name), f.Where, StringComparison.OrdinalIgnoreCase)) { Go(); return; }
            ConfirmDiscardThen(() => { FalloutMap before = map; OpenFromGame(f.Where); if (map != before) Go(); });
        }

        /// <summary>In the quest editor: who moves the quest forward, who asks for it, and what cannot happen.</summary>
        private void DrawQuestPath(Quest q)
        {
            GUILayout.Space(8);
            Bold("Who uses this quest");
            StepRun(ref questPathsRun, ref questPathsStep);
            if (questPaths == null || !questPaths.Done)
            {
                if (questPathsRun != null) { Mini(questPathsStep); return; }
                Mini("Reads every script of the game once, which takes a few seconds.");
                if (GUILayout.Button(Tip("Find who uses it"))) { questPaths = new QuestPaths(gameFs); questPathsRun = questPaths.Run(); GUIUtility.ExitGUI(); }
                return;
            }
            QuestPaths.Report r = questPaths.Of(q, q.Gvar >= 0 && q.Gvar < gameNames.GlobalStarts.Count ? gameNames.GlobalStarts[q.Gvar] : 0);
            foreach (string p in r.Problems) Warn(p);
            foreach (var s in r.SetBy)
            {
                string stage = s.stage == null ? "Worked out while it runs" : "Stage " + s.stage + (s.stage == q.Completed ? " (done)" : s.stage == q.Display ? " (shown)" : "");
                GUILayout.Label(stage + ": set by " + s.scripts, wrapStyle);
            }
            if (r.AskedBy.Length > 0) GUILayout.Label("Looked at by " + r.AskedBy, wrapStyle);
            Mini("To open one of these, use Open from game... in the dialogue designer. Changes that are not exported yet are not in here.");
        }
    }
}
