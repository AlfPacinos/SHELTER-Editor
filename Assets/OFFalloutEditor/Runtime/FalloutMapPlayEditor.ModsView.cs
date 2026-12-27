using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The screen of the user's mods: a new mod on the left, the list on the right.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Vector2 modsFormScroll, modsListScroll;

        private void DrawMods()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { modsOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("Check my mod..."))) { modsOpen = false; OpenModCheck(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Export as a mod..."))) { modsOpen = false; OpenModExport(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            OneLine(OpenMod == null ? "No mod is open" : "Open: " + OpenMod, accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, formW = Mathf.Clamp(UiWidth * 0.38f, 340f, 560f);
            GUILayout.BeginArea(new Rect(0, top, formW, UiHeight - top));
            modsFormScroll = GUILayout.BeginScrollView(modsFormScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(formW - 34f));
            fieldLabelWidth = 90f;
            DrawNewModForm();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(formW + 4f, top, UiWidth - formW - 4f, UiHeight - top));
            modsListScroll = GUILayout.BeginScrollView(modsListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiWidth - formW - 38f));
            DrawModList();
            if (modWorks.Count >= 2 && GUILayout.Button(Tip("Report conflicts")))
            {
                var folders = modWorks.Select(m => ModWork.FolderOf(gameFolder, m.Name)).ToList();
                var lines = ModConflictReport.Conflicts(folders);
                if (lines.Count == 0) ShowMessage("Mod conflicts", "No file is changed by more than one mod.");
                else ShowMessage("Mod conflicts", lines.Count + " file(s) are changed by more than one mod:\n\n" + string.Join("\n", lines));
                GUIUtility.ExitGUI();
            }
            DrawModHidden();
            DrawModMoveButton();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawNewModForm()
        {
            Section("Start new mod");
            newModName = TextField("Mod name", newModName);
            string clean = ModPackage.CleanName(newModName);
            Mini(clean.Length == 0 ? "Small letters, digits, _ or -." : "Its folder: mods\\" + clean);
            newModAuthor = TextField("Mod author", newModAuthor);
            GUILayout.Label(Tip("About your mod"));
            newModAbout = TextBox("newmodabout", newModAbout, 72f);
            GUILayout.Space(4);
            if (GUILayout.Button(Tip("Start the mod"), accentStyleButton, GUILayout.Height(28))) { StartNewMod(); GUIUtility.ExitGUI(); }
            GUILayout.Space(8);
            Wrap("Maps, dialogues, quests, items and lists that you save go into the folder of the open mod. The game plays the mod at once, and your data folder stays as it is.");
            Mini("Needs sfall 4.4 or newer, or Fallout 2 CE. Music stays in sound\\music and script sources in scripts_src: Export as a mod adds them.");
        }

        private void DrawModList()
        {
            Section("Your mods");
            if (modWorks.Count == 0) Wrap("None yet. Give your first mod a name on the left.");
            foreach (ModWork mod in modWorks)
            {
                bool open = mod.Name == OpenMod;
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                OneLine(mod.Name + (open ? "  (open)" : ""), open ? accentStyle : wrapStyle);
                GUILayout.FlexibleSpace();
                bool on = GUILayout.Toggle(mod.On, Tip(" On in the game", "On in the game"));
                if (on != mod.On) { AskSwitchOn(mod, on); GUIUtility.ExitGUI(); }
                GUILayout.Space(8);
                if (GUILayout.Button(Tip(open ? "Close mod" : "Open mod"), GUILayout.Width(100))) { AskSwitchMod(open ? null : mod.Name); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                if (mod.Author.Length > 0) Mini("By " + mod.Author);
                if (mod.About.Length > 0) Mini(mod.About);
                GUILayout.EndVertical();
            }
        }

        private void DrawModHidden()
        {
            if (modHidden.Count > 0)
            {
                Section("Not used by the game");
                Wrap("The game reads another copy of these files of " + OpenMod + ":");
                foreach (KeyValuePair<string, string> h in modHidden.Take(12)) Mini(h.Key + "\nin the way: " + h.Value);
                if (modHidden.Count > 12) Mini("... and " + (modHidden.Count - 12) + " more.");
                if (modHidden.Any(h => ModPackage.Inside(h.Value, gameFs.DataFolder)) && GUILayout.Button(Tip("Set aside..."))) { AskSetAside(); GUIUtility.ExitGUI(); }
            }
            if (modAside.Count == 0) return;
            Section("Set aside");
            Mini(modAside.Count + " file(s) of your data folder are set aside for your mods.");
            if (GUILayout.Button(Tip("Put back"))) { MoveAside(modAside, ModWork.PutBack, "Put back"); GUIUtility.ExitGUI(); }
        }
    }
}
