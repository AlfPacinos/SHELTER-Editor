using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"Test from here": T over the map starts the game on that hex; the Check tab holds what the player has.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefTestStart = "OFFalloutEditor.Play.TestStart";
        private TestStart testStart;
        private string testStartSaved;

        private TestStart TestSetup
        {
            get
            {
                if (testStart != null) return testStart;
                testStartSaved = PlayerPrefs.GetString(PrefTestStart, "");
                try { testStart = JsonUtility.FromJson<TestStart>(testStartSaved); } catch (ArgumentException) { }
                if (testStart == null) testStart = new TestStart();
                testStart.Hex = -1; // The place belongs to a map, not to the next session.
                return testStart;
            }
        }

        private void HandleTestKey()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.T || e.control || e.command || e.alt || GUIUtility.keyboardControl != 0 || map == null || moduleEdit != null) return;
            if (hoverTile < 0 || !lastCanvasRect.Contains(e.mousePosition - new Vector2(Mathf.Clamp(sidePanelWidth, MinSideWidth, Mathf.Max(MinSideWidth, UiWidth * 0.6f)) + 4f, TopBarHeight + (showGameDetails ? 64f : 0f) + (guide != null ? GuideHeight : 0f)))) return;
            e.Use();
            TestSetup.Hex = hoverTile;
            TestSetup.Level = activeElevation;
            RunMapInGame();
        }

        private void DrawTestStart()
        {
            if (map == null || moduleEdit != null) return;
            TestStart t = TestSetup;
            GUILayout.Label(t.HasPlace ? "The test starts on hex " + t.Hex + ", elevation " + t.Level + "." : "The test starts where the map starts.", wrapStyle);
            Mini("Point at a hex on the map and press T to start the game there.");
            if (t.HasPlace && GUILayout.Button(Tip("Start where the map starts"))) { t.Hex = -1; GUIUtility.ExitGUI(); }
            t.Equip = GUILayout.Toggle(t.Equip, Tip(" Give the player things for the test", "Test equip"));
            if (t.Equip && gameFs != null && !gameFs.IsFallout1)
            {
                EnsureRuleData();
                bool dialogue = graphDirty;
                Bold("Items");
                DrawTestRows(t.Items, CondKind.Item, "testitem", "Add item to the test", 1);
                Bold("Quests and variables");
                DrawTestRows(t.Globals, CondKind.GlobalVar, "testvar", "Add variable to the test", 1);
                Bold("Skills");
                DrawTestRows(t.Skills, CondKind.Skill, "testskill", "Add skill to the test", 100);
                Bold("SPECIAL");
                DrawTestRows(t.Special, CondKind.Stat, "teststat", "Add SPECIAL to the test", 8);
                t.Xp = Mathf.Max(0, IntField("Experience", t.Xp));
                graphDirty = dialogue;
                if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath))
                {
                    Warn("This needs sfall's script compiler, sslc.exe.");
                    if (GUILayout.Button(Tip("Find sslc.exe..."))) FindCompiler();
                }
                Mini("The player gets them when the new game has begun. What the map did while it opened, such as placing people by quest stage, was before that.");
            }
            string now = JsonUtility.ToJson(t);
            if (Event.current.type == EventType.Repaint && now != testStartSaved) PlayerPrefs.SetString(PrefTestStart, testStartSaved = now);
        }

        private void DrawTestRows(List<TestAmount> rows, CondKind kind, string key, string add, int start)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                TestAmount a = rows[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                string name = kind == CondKind.GlobalVar && a.Id >= 0 ? a.Id + " " + gameNames?.Global(a.Id) : a.Id < 0 ? "Type part of the name" : DialogueRules.RefName(kind, a.Id, gameNames, protos, questBook);
                GUILayout.Label(name, miniWrap);
                a.Value = IntBox(a.Value);
                if (GUILayout.Button(Tip("x", "Delete test row"), GUILayout.Width(24))) { rows.RemoveAt(i); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                a.Id = RefEditor(kind, a.Id, key + i);
                GUILayout.EndVertical();
            }
            if (GUILayout.Button(Tip(add))) { rows.Add(new TestAmount { Id = kind == CondKind.Skill || kind == CondKind.Stat ? 0 : -1, Value = start }); GUIUtility.ExitGUI(); }
        }

        /// <summary>Why the test cannot start as it is set up, or null.</summary>
        private string TestSetupProblem()
        {
            List<string> bad = TestSetup.Problems(map, gameNames == null ? 0 : gameNames.Globals.Count);
            if (TestSetup.GivesThings && (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath))) bad.Add("Giving the player things needs sfall's script compiler: click Find sslc.exe... in the Check tab, or turn it off there.");
            return bad.Count == 0 ? null : string.Join("\n", bad);
        }
    }
}
