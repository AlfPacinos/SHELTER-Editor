using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>How a talking head acts: a personality from the list, the numbers behind it, and own ones to keep.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private HeadManners ownManners;
        private bool mannerOpen;
        private string mannerName = "";
        private static readonly string[] MannerMoods = { "Usual", "When good", "When bad" };

        private HeadManners OwnManners
        {
            get { return ownManners ?? (ownManners = new HeadManners(Path.Combine(Application.persistentDataPath, "Personalities"))); }
        }

        private static bool SameManner(HeadManner a, HeadManner b) { return a.Name == b.Name && a.Key() == b.Key(); }

        private void DrawHeadActing(HeadProject p)
        {
            GUILayout.Label(Tip("Personality"));
            HeadManner[] all = HeadManner.All.Concat(OwnManners.Items).ToArray();
            int now = Array.FindIndex(all, m => SameManner(m, p.Manner));
            GUIContent[] names = all.Select((m, i) => i < HeadManner.All.Length ? Tip(m.Name, "Personality:" + m.Name) : Tip("* " + m.Name, "Own personality")).ToArray();
            int at = GUILayout.SelectionGrid(now, names, 3);
            if (at != now && at >= 0) TakeManner(p, all[at]);
            if (now < 0) Mini(p.Manner.Name + ", changed by you.");
            if (GUILayout.Button(Tip(mannerOpen ? "Close the personality" : "Change this personality...", "Change this personality..."))) { mannerOpen = !mannerOpen; GUIUtility.ExitGUI(); }
            if (mannerOpen) DrawMannerNumbers(p, now >= HeadManner.All.Length ? all[now] : null);
            GUILayout.Space(6);
            p.Mood = IntSlider("Moods, %", p.Mood, 0, 130);
            p.Mouth = IntSlider("Mouth, %", p.Mouth, 20, 150);
            p.Moves = IntSlider("Head moves, %", p.Moves, 0, 200);
        }

        private void TakeManner(HeadProject p, HeadManner m)
        {
            p.Manner = m.Copy();
            p.Moves = m.Moves;
            p.Mouth = m.Mouth;
            mannerName = OwnManners.Items.Contains(m) ? m.Name : "";
        }

        private void DrawMannerNumbers(HeadProject p, HeadManner own)
        {
            HeadManner m = p.Manner;
            GUILayout.BeginVertical(boxStyle);
            // The head beside it shows the mood that is being changed.
            int mood = GUILayout.SelectionGrid(thdMood, UiTips.Tips(MannerMoods, "Personality mood:"), 3);
            if (mood != thdMood) { ChangeHeadMood(mood); GUIUtility.ExitGUI(); }
            Mini(mood == 0 ? "The face it always has." : "What this mood adds to the usual face.");
            int[] numbers = m.Of(mood);
            for (int i = 0; i < HeadManner.Parts; i++)
                numbers[i] = IntSlider(HeadManner.PartNames[i], numbers[i], mood == 0 && HeadManner.OneWay(i) ? 0 : -100, 100);
            GUILayout.Label(Tip("While it waits"));
            for (int k = 0; k < 2; k++) m.Waits[mood * 2 + k] = Pick("manner" + mood + k, m.Waits[mood * 2 + k], HeadManner.GestureNames, 0);
            m.Talk = IntSlider("Moves with the words", m.Talk, 0, 100);
            GUILayout.Space(4);
            mannerName = TextField("Name of my own", mannerName);
            GUI.enabled = mannerName.Trim().Length > 0;
            if (GUILayout.Button(Tip("Save as my own"), accentStyleButton)) { SaveManner(p); GUIUtility.ExitGUI(); }
            GUI.enabled = own != null;
            if (GUILayout.Button(Tip("Delete my own")))
                ShowConfirm("Delete this personality?", "Delete " + own.Name + " from your list? Heads that use it keep it.", () => OwnManners.Delete(own));
            GUI.enabled = true;
            GUILayout.EndVertical();
        }

        private void SaveManner(HeadProject p)
        {
            string name = mannerName.Trim();
            if (HeadManner.All.Any(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                ShowMessage("Take another name", name + " is one of the personalities of the editor. Give yours a name of its own.");
                return;
            }
            void Save()
            {
                p.Manner.Moves = p.Moves;
                p.Manner.Mouth = p.Mouth;
                try { p.Manner = OwnManners.Save(p.Manner, name).Copy(); thdSaid = "Saved the personality " + name + "."; }
                catch (Exception ex) { ShowMessage("Could not save the personality", ex.Message); }
            }
            HeadManner there = OwnManners.Items.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            if (there != null && p.Manner.Name != there.Name) ShowConfirm("Replace it?", "You already have a personality named " + there.Name + ". Replace it?", Save);
            else Save();
        }
    }
}
