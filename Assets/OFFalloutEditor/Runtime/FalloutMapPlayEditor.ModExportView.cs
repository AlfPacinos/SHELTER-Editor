using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The screen of Export as a mod: the form on the left, the files with their ticks on the right.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int ModRowsShown = 100;
        private string modSearch = "";
        /// <summary>Groups the user opened or closed.</summary>
        private readonly Dictionary<ModKind, bool> modFolded = new Dictionary<ModKind, bool>();
        /// <summary>Saved open/closed state of mod groups, loaded from PlayerPrefs.</summary>
        private readonly Dictionary<ModKind, bool> modFoldedPersisted = new Dictionary<ModKind, bool>();

        private void LoadModFolded()
        {
            modFoldedPersisted.Clear();
            string saved = PlayerPrefs.GetString(PrefModFolded, "");
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string line in saved.Split('\n'))
            {
                string[] parts = line.Split('=');
                if (parts.Length != 2) continue;
                if (Enum.TryParse(parts[0], out ModKind k)) modFoldedPersisted[k] = parts[1] == "1";
            }
        }

        private void SaveModFolded()
        {
            var lines = new List<string>();
            foreach (var kv in modFolded) lines.Add(kv.Key + "=" + (kv.Value ? "1" : "0"));
            PlayerPrefs.SetString(PrefModFolded, string.Join("\n", lines));
            PlayerPrefs.Save();
        }

        private void DrawModExport()
        {
            // Only before a layout pass: the lists must not change between the two passes of one picture.
            if (Event.current.type == EventType.Layout) StepModScan(0.03f);
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { LeaveModExport(); GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("Look again"))) { StartModScan(); GUIUtility.ExitGUI(); }
            GUI.enabled = modScan != null && modScan.Done;
            if (modMoveTo == null && GUILayout.Button(Tip("Write the mod..."), accentStyleButton)) { AskWriteMod(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (modWritten.Length > 0 && GUILayout.Button(Tip("Show in Explorer"))) Application.OpenURL("file:///" + modWritten.Replace('\\', '/'));
            GUILayout.FlexibleSpace();
            if (modScan != null && modScan.Done)
            {
                List<ModFile> on = modScan.Files.Where(f => f.On).ToList();
                OneLine(on.Count + " of " + modScan.Files.Count + " files, " + ModFile.SizeText(on.Sum(f => Math.Max(0, f.Size))), accentStyle);
            }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, formW = Mathf.Clamp(UiWidth * 0.38f, 340f, 560f);
            GUILayout.BeginArea(new Rect(0, top, formW, UiHeight - top));
            modFormScroll = GUILayout.BeginScrollView(modFormScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(formW - 34f));
            fieldLabelWidth = 90f;
            if (modMoveTo != null) DrawModMoveForm(); else DrawModForm();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(formW + 4f, top, UiWidth - formW - 4f, UiHeight - top));
            modListScroll = GUILayout.BeginScrollView(modListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiWidth - formW - 38f));
            DrawModFiles();
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawModForm()
        {
            Section("Your mod");
            modName = TextField("Mod name", modName);
            string clean = ModPackage.CleanName(modName);
            if (clean != modName) Mini(clean.Length == 0 ? "Give it a name: small letters, digits, _ or -." : "It is written as " + clean + ".");
            modAuthor = TextField("Mod author", modAuthor);
            GUILayout.Label(Tip("About your mod"));
            modAbout = TextBox("modabout", modAbout, 54f);

            Section("What to write");
            if (gameFs.IsFallout1) Mini("Fallout 1 has no list of mods, so the files are for the data folder.");
            else
            {
                int picked = GUILayout.SelectionGrid((int)modLayout, UiTips.Tips(ModLayoutNames, "Mod layout:"), 2);
                if (picked != (int)modLayout) { modLayout = (ModLayout)picked; GUIUtility.ExitGUI(); }
                Mini(modLayout == ModLayout.Sfall ? "Best for most mods: nothing of the player is replaced, and it is easy to remove. Needs sfall 4.4 or newer, and one line in mods_order.txt: " + clean
                    : "For players without sfall's list of mods. The files go into the data folder and replace files with the same names.");
            }
            GUILayout.BeginHorizontal();
            modAsFolder = GUILayout.Toggle(modAsFolder, Tip(" Folder"));
            modAsZip = GUILayout.Toggle(modAsZip, Tip(" .zip file"));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (modScan == null || !modScan.Done) return;
            // Layout and drawing must see the same text.
            if (Event.current.type == EventType.Layout)
            {
                modUnsaved = ModUnsaved();
                if (modAdvice == null) modAdvice = ModAdvice.For(gameFs, modScan);
                string key = string.Join("\n", modName, modAuthor, modAbout, modLayout);
                if (modReadmeKey != key) { modReadme = ModReadme.Text(MakeModPackage()); modReadmeKey = key; }
            }
            Section("Good to know");
            if (modUnsaved.Length > 0) Box(modUnsaved);
            foreach (string a in modAdvice ?? new List<string>()) Wrap("- " + a);
            Wrap("- The editor cannot know who made a file. Look through the ticks, and share only your own work.");
            foreach (string p in modScan.Problems.Take(10)) Wrap("- Not read: " + p);

            Section("The readme in the mod");
            bool show = GUILayout.Toggle(modPreview, Tip(" Show the readme"));
            if (show != modPreview) { modPreview = show; GUIUtility.ExitGUI(); }
            if (modPreview) Box(modReadme);
        }

        private void DrawModFiles()
        {
            if (modScan == null) { Mini("Click Look again."); return; }
            if (!modScan.Done) { Bold("Looking through your game folder..."); Mini(modScanStep); return; }
            Mini(modScan.Same + " file(s) in the data folder are the same as the game's. " + modScan.Skipped + " backup, settings or saved game file(s) never go into a mod.");
            if (modScan.Files.Count == 0) { Bold("Nothing changed yet."); Wrap("Save a map in the game's data\\maps folder, or save a dialogue, quests or the world map to the game. Then click Look again."); return; }
            modSearch = TextField("Find file", modSearch);
            string s = (modSearch ?? "").Trim().ToLowerInvariant();
            foreach (var group in modScan.Files.GroupBy(f => f.Kind))
            {
                List<ModFile> all = group.ToList(), shown = all.Where(f => s.Length == 0 || f.Rel.Contains(s) || f.Mod.ToLowerInvariant().Contains(s)).ToList();
                if (shown.Count == 0) continue;
                if (!modFolded.TryGetValue(group.Key, out bool folded))
                {
                    if (modFoldedPersisted.TryGetValue(group.Key, out bool saved)) folded = saved;
                    else folded = group.Key == ModKind.OtherMod || group.Key == ModKind.Other && all.Count > 10;
                    modFolded[group.Key] = folded;
                }
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip(folded ? "▶ " : "▼ ", "Mod group"), GUILayout.Width(26))) { modFolded[group.Key] = !folded; SaveModFolded(); GUIUtility.ExitGUI(); }
                GUILayout.Label(ModFile.KindNames[(int)group.Key] + ": " + all.Count(f => f.On) + " of " + all.Count, accentStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("All", "Mod all"), GUILayout.Width(44))) { foreach (ModFile f in shown) TickModFile(f, true); GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("None", "Mod none"), GUILayout.Width(50))) { foreach (ModFile f in shown) TickModFile(f, false); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                if (group.Key == ModKind.OtherMod) Mini("Other people made these. Leave them out and tell players which mod they need, or ask the authors.");
                if (folded) continue;
                foreach (ModFile f in shown.Take(ModRowsShown)) DrawModFile(f);
                if (shown.Count > ModRowsShown) Mini("... and " + (shown.Count - ModRowsShown) + " more. Type a part of the name in Find file.");
            }
        }

        private void DrawModFile(ModFile f)
        {
            bool on = GUILayout.Toggle(f.On, Tip(" " + f.Rel + (f.Size >= 0 ? "   (" + ModFile.SizeText(f.Size) + ")" : ""), "Mod file"));
            if (on != f.On) { TickModFile(f, on); GUIUtility.ExitGUI(); }
            string used = f.UsedBy.Count == 0 ? "" : " Used by " + string.Join(", ", f.UsedBy.Take(4)) + (f.UsedBy.Count > 4 ? " and " + (f.UsedBy.Count - 4) + " more" : "") + ".";
            Mini("      " + f.Why + used);
            if (f.Warn.Length > 0) Mini("      " + f.Warn);
        }
    }
}
