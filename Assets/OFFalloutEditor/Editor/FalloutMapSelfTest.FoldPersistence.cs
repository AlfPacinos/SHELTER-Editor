using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Checks that folded states for accordion sections, mod groups and the tutorial checklist are saved in PlayerPrefs and come back after a new editor instance.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const BindingFlags FoldAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static object FoldField(object o, string name) { return o.GetType().GetField(name, FoldAny).GetValue(o); }
        private static void SetFoldField(object o, string name, object value) { o.GetType().GetField(name, FoldAny).SetValue(o, value); }
        private static object FoldRun(object o, string method, params object[] args) { return o.GetType().GetMethod(method, FoldAny).Invoke(o, args); }

        private static void TestFoldPersistence()
        {
            string accKey = (string)typeof(FalloutMapPlayEditor).GetField("PrefFoldedSections", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            string modKey = (string)typeof(FalloutMapPlayEditor).GetField("PrefModFolded", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            string checkKey = (string)typeof(FalloutMapPlayEditor).GetField("PrefChecklistFolded", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

            bool hadAcc = PlayerPrefs.HasKey(accKey);
            string accOld = hadAcc ? PlayerPrefs.GetString(accKey) : null;
            bool hadMod = PlayerPrefs.HasKey(modKey);
            string modOld = hadMod ? PlayerPrefs.GetString(modKey) : null;
            bool hadCheck = PlayerPrefs.HasKey(checkKey);
            int checkOld = hadCheck ? PlayerPrefs.GetInt(checkKey) : 0;

            try
            {
                // First start: load saved choices.
                PlayerPrefs.DeleteKey(accKey);
                PlayerPrefs.SetString(accKey, "story.open\nstory.text");
                PlayerPrefs.SetString(modKey, "Map=1\nText=0");
                PlayerPrefs.SetInt(checkKey, 1);
                PlayerPrefs.Save();

                var go1 = new GameObject("fold test 1") { hideFlags = HideFlags.HideAndDontSave };
                go1.SetActive(false);
                FalloutMapPlayEditor ed1 = go1.AddComponent<FalloutMapPlayEditor>();
                FoldRun(ed1, "Awake");
                go1.SetActive(true);
                var folded = (HashSet<string>)FoldField(ed1, "foldedSections");
                Check(folded.Contains("story.open") && folded.Contains("story.text"), "Accordion fold choices load from PlayerPrefs");
                var modPersisted = (Dictionary<ModKind, bool>)FoldField(ed1, "modFoldedPersisted");
                Check(modPersisted.TryGetValue(ModKind.Map, out bool mapFolded) && mapFolded, "Mod group fold choices load from PlayerPrefs (Map)");
                Check(modPersisted.TryGetValue(ModKind.Text, out bool textFolded) && !textFolded, "Mod group fold choices load from PlayerPrefs (Text)");
                Check((bool)FoldField(ed1, "checklistFolded"), "Checklist fold choice loads from PlayerPrefs");

                // Save new choices, then a second start reads them back.
                var set = (HashSet<string>)FoldField(ed1, "foldedSections");
                set.Clear();
                set.Add("only.section");
                FoldRun(ed1, "SaveFoldedSections");

                var modDict = (Dictionary<ModKind, bool>)FoldField(ed1, "modFolded");
                modDict.Clear();
                modDict[ModKind.Map] = false;
                modDict[ModKind.Text] = true;
                FoldRun(ed1, "SaveModFolded");

                SetFoldField(ed1, "checklistFolded", false);
                PlayerPrefs.SetInt(checkKey, 0);
                PlayerPrefs.Save();

                UnityEngine.Object.DestroyImmediate(go1);

                var go2 = new GameObject("fold test 2") { hideFlags = HideFlags.HideAndDontSave };
                go2.SetActive(false);
                FalloutMapPlayEditor ed2 = go2.AddComponent<FalloutMapPlayEditor>();
                FoldRun(ed2, "Awake");
                go2.SetActive(true);
                var folded2 = (HashSet<string>)FoldField(ed2, "foldedSections");
                Check(folded2.Contains("only.section") && !folded2.Contains("story.open"), "Accordion fold choices are saved and restored");
                var modPersisted2 = (Dictionary<ModKind, bool>)FoldField(ed2, "modFoldedPersisted");
                Check(modPersisted2.TryGetValue(ModKind.Map, out bool mapFolded2) && !mapFolded2, "Mod group fold choices are saved and restored (Map)");
                Check(modPersisted2.TryGetValue(ModKind.Text, out bool textFolded2) && textFolded2, "Mod group fold choices are saved and restored (Text)");
                Check(!(bool)FoldField(ed2, "checklistFolded"), "Checklist fold choice is saved and restored");
                UnityEngine.Object.DestroyImmediate(go2);
            }
            finally
            {
                if (hadAcc) PlayerPrefs.SetString(accKey, accOld); else PlayerPrefs.DeleteKey(accKey);
                if (hadMod) PlayerPrefs.SetString(modKey, modOld); else PlayerPrefs.DeleteKey(modKey);
                if (hadCheck) PlayerPrefs.SetInt(checkKey, checkOld); else PlayerPrefs.DeleteKey(checkKey);
                PlayerPrefs.Save();
            }
        }
    }
}