using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The user's own mods: start a new one, choose which one is open, and switch them on and off in the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefOpenMod = "OFFalloutEditor.Play.OpenMod.";
        private bool modsOpen;
        private string newModName = "", newModAuthor = "", newModAbout = "";
        private List<ModWork> modWorks = new List<ModWork>();
        private List<KeyValuePair<string, string>> modHidden = new List<KeyValuePair<string, string>>();
        private List<string> modAside = new List<string>();

        private static string OpenModKey(string folder) { return PrefOpenMod + Path.GetFullPath(folder).TrimEnd('\\', '/').ToLowerInvariant(); }
        private string OpenMod { get { return gameFs == null ? null : gameFs.OpenModName; } }
        /// <summary>The folder the editor saves into, or null without a game folder.</summary>
        private string WriteFolder { get { return gameFs != null ? gameFs.WriteFolder : string.IsNullOrEmpty(gameFolder) ? null : Path.Combine(gameFolder, "data"); } }

        private void DrawModButtons()
        {
            Section("Your mod");
            Mini(OpenMod == null ? "No mod is open: your work is saved in the game's data folder." : "Open: " + OpenMod + ". Your work is saved in mods\\" + OpenMod + ".");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Start new mod..."), GUILayout.Height(26))) { OpenMods(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Mods..."), GUILayout.Height(26))) { OpenMods(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Check my mod..."), GUILayout.Height(26))) { OpenModCheck(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Export as a mod..."), GUILayout.Height(26))) { OpenModExport(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
        }

        private void OpenMods()
        {
            if (gameFs == null) { ShowMessage("Your mods", "Load the game folder first: a mod lives in the game's mods folder."); return; }
            if (gameFs.IsFallout1) { ShowMessage("Your mods", "Fallout 1 has no list of mods. Your work is saved in the data folder, and Export as a mod packs it."); return; }
            if (moduleEdit != null) { ShowMessage("Your mods", "Close the cave module first."); return; }
            introOpen = false;
            modsOpen = true;
            RefreshMods();
        }

        private void RefreshMods()
        {
            try
            {
                modWorks = ModWork.All(gameFs.GameRoot);
                modHidden = gameFs.HiddenFiles();
                modAside = ModWork.Aside(gameFs.DataFolder);
            }
            catch (Exception ex) { ShowMessage("Could not read the mods folder", ex.Message); }
        }

        private void StartNewMod()
        {
            string name = ModPackage.CleanName(newModName), wrong = ModWork.WrongName(gameFs.GameRoot, name);
            if (wrong != null) { ShowMessage("Choose another name", wrong); return; }
            WhenGameEditsMayGo(() =>
            {
                try { ModWork.Create(gameFs.GameRoot, name, newModAuthor, newModAbout); }
                catch (Exception ex) { ShowMessage("Could not start the mod", ex.Message); return; }
                newModName = newModAbout = "";
                if (SwitchMod(name)) ShowMessage(name + " is open", "Everything you save goes into:\n" + gameFs.WriteFolder + "\n\nIt is on in the game: its name is the last line of mods\\mods_order.txt. The game needs sfall 4.4 or newer, or Fallout 2 CE, to load it."
                    + (map == null ? "" : "\n\nThe map on screen is not in the mod yet. Save it to put it there."));
            });
        }

        /// <summary>Quests and the world map are read again from the other mod, so unsaved changes in them would be lost.</summary>
        private void WhenGameEditsMayGo(Action action) { ConfirmLose(questsDirty || worldDirty || encounterDirty || fixDirty || usesDirty, "quests, the world map, the recipes or the uses of an object have", action); }

        private void AskSwitchMod(string name) { WhenGameEditsMayGo(() => SwitchMod(name)); }

        /// <summary>Opens a mod, or none. The game's files are read again, because the editor sees what the game sees.</summary>
        private bool SwitchMod(string name)
        {
            string before = gameFs.WriteFolder;
            try { if (name != null) ModWork.SetOn(gameFs.GameRoot, name, true); }
            catch (Exception ex) { ShowMessage("Could not open the mod", ex.Message); return false; }
            KeepOpenMod(name);
            TryLoadGameFolder(gameFolder, false);
            if (gameDataLoadFailed || OpenMod != name) { ShowMessage("Could not open the mod", gameDataLoadFailed ? gameStatus : "The game does not load mods\\" + name + "."); RefreshMods(); return false; }
            // The map on screen belongs to where it came from: Save asks for its new place.
            if (currentPath != null && !GameFileSystem.SameFolder(before, gameFs.WriteFolder) && ModPackage.Inside(currentPath, before)) currentPath = null;
            statusMessage = name == null ? "No mod is open. Your work is saved in the data folder." : "Opened the mod " + name + ".";
            RefreshMods();
            return true;
        }

        private void KeepOpenMod(string name)
        {
            if (name == null) PlayerPrefs.DeleteKey(OpenModKey(gameFolder)); else PlayerPrefs.SetString(OpenModKey(gameFolder), name);
            PlayerPrefs.Save();
        }

        private void AskSwitchOn(ModWork mod, bool on)
        {
            WhenGameEditsMayGo(() =>
            {
                try { ModWork.SetOn(gameFs.GameRoot, mod.Name, on); }
                catch (Exception ex) { ShowMessage("Could not change " + ModOrder.FileName(gameFolder), ex.Message); return; }
                string open = !on && OpenMod == mod.Name ? null : OpenMod;
                if (SwitchMod(open)) statusMessage = mod.Name + (on ? " is on in the game." : " is off in the game.");
            });
        }

        private void AskSetAside()
        {
            List<string> paths = modHidden.Select(h => h.Value).Where(p => ModPackage.Inside(p, gameFs.DataFolder)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            ShowConfirm("Set " + paths.Count + " file(s) aside?", "They stay in the data folder with " + ModWork.AsideEnding + " after their name, so the game reads your mod's files instead. Your game without the mod does not have them until you click Put back.\n\n" + string.Join("\n", paths.Take(15)) + (paths.Count > 15 ? "\n..." : ""), () => MoveAside(paths, ModWork.SetAside, "Set aside"));
        }

        private void MoveAside(List<string> paths, Func<string, bool> move, string done)
        {
            var stuck = new List<string>();
            foreach (string path in paths)
                try { if (!move(path)) stuck.Add(path + ": there is already a file with that name"); }
                catch (Exception ex) { stuck.Add(path + ": " + ex.Message); }
            ReloadGameFolder();
            RefreshMods();
            statusMessage = done + ": " + (paths.Count - stuck.Count) + " file(s).";
            if (stuck.Count > 0) ShowMessage("Some files did not move", string.Join("\n", stuck.Take(15)));
        }
    }
}
