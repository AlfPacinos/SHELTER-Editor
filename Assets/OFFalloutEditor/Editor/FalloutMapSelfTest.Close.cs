using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for closing the program and the settings a new user starts with.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestClose()
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
            var host = new GameObject("close test") { hideFlags = HideFlags.HideAndDontSave };
            host.SetActive(false);
            try
            {
                FalloutMapPlayEditor ed = host.AddComponent<FalloutMapPlayEditor>();
                FieldInfo F(string f) { return typeof(FalloutMapPlayEditor).GetField(f, any); }
                Check((CompatibilityOptions)F("compat").GetValue(ed) == (CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch), "Sfall and the Hi-Res Patch are on from the start");
                F("map").SetValue(ed, FalloutMap.CreateNew("MYMAP.MAP", FalloutGame.Fallout2));
                F("dirty").SetValue(ed, true);
                F("questsDirty").SetValue(ed, true);
                typeof(FalloutMapPlayEditor).GetMethod("AskClose", any).Invoke(ed, null);
                string text = (string)F("pendingModalMessage").GetValue(ed) ?? "";
                Check((bool)F("hasPendingModal").GetValue(ed) && text.Contains("the quests") && text.Contains("MYMAP.MAP is not saved"), "Quit asks first, and says what is not saved");
                F("dirty").SetValue(ed, false);
                var lost = typeof(FalloutMapPlayEditor).GetMethod("UnsavedWork", any);
                string Lost() { return string.Join(", ", (System.Collections.Generic.List<string>)lost.Invoke(ed, null)); }
                var plan = (CavePlan)F("cavePlan").GetValue(ed);
                plan.PaintCells(5, 5, 2, CavePlan.Floor);
                bool planned = Lost().Contains("the cave plan");
                F("generatedPlan").SetValue(ed, plan.Clone());
                bool made = !Lost().Contains("the cave plan");
                var doc = new DialogueDocument { Name = "TEST" };
                F("dialogueDoc").SetValue(ed, doc);
                F("textLinesSaved").SetValue(ed, "something else");
                Check(planned && made && Lost().Contains("the text lines"), "Quit also counts a cave plan that was not generated, and text lines: " + Lost());
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
