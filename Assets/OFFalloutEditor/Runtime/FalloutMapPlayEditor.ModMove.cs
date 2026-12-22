using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"Move old work into a mod": the list of Export as a mod, but the ticked files move into one of the user's mods.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>The mod the work goes to, or null when the screen exports.</summary>
        private string modMoveTo;

        private void DrawModMoveButton()
        {
            if (modWorks.Count == 0 || gameFs == null) return;
            Section("Work from before");
            Wrap("Maps, dialogues and lists that you saved before you started a mod are in the data folder.");
            string to = OpenMod ?? modWorks[0].Name;
            if (GUILayout.Button(Tip("Move old work into " + to + "...", "Move old work"))) { StartModMove(to); GUIUtility.ExitGUI(); }
            if (OpenMod == null && modWorks.Count > 1) Mini("Open another mod first to move it there.");
        }

        private void StartModMove(string to)
        {
            // The scan looks at the data folder only while no mod is open.
            WhenGameEditsMayGo(() =>
            {
                if (OpenMod != null && !SwitchMod(null)) return;
                modsOpen = false;
                OpenModExport();
                if (modExportOpen) modMoveTo = to;
            });
        }

        private void LeaveModExport()
        {
            modExportOpen = false;
            modScanRun = null;
            if (modMoveTo == null) return;
            string to = modMoveTo;
            modMoveTo = null;
            SwitchMod(to);
        }

        private void DrawModMoveForm()
        {
            Section("Move into " + modMoveTo);
            Wrap("Tick your own work on the right. Each ticked file moves from the data folder to mods\\" + modMoveTo + ".");
            Wrap("- The old files stay in the data folder with " + ModWork.AsideEnding + " after their name. Put back in the Mods screen returns them.");
            Wrap("- Without the mod, your game is then as it was before your work. If another mod's files are in the data folder, leave them without a tick.");
            Wrap("- Move the lists (scripts.lst, maps.txt and others) together with what they list.");
            Wrap("- Music and script sources stay where they are: they do not work in a mod's folder. Export as a mod adds them.");
            if (modScan == null || !modScan.Done) return;
            if (Event.current.type == EventType.Layout) modUnsaved = ModUnsaved();
            if (modUnsaved.Length > 0) Box(modUnsaved);
            GUILayout.Space(8);
            if (GUILayout.Button(Tip("Move the ticked files..."), accentStyleButton, GUILayout.Height(28))) { AskModMove(); GUIUtility.ExitGUI(); }
        }

        private void AskModMove()
        {
            List<ModFile> files = modScan.Files.Where(f => f.On && ModMove.CanMove(f, gameFs.DataFolder)).ToList();
            if (files.Count == 0) { ShowMessage("Nothing to move", "Tick at least one file of the data folder."); return; }
            List<ModFile> clash;
            try { clash = ModMove.Clashes(files, gameFs.GameRoot, modMoveTo); } catch (Exception ex) { ShowMessage("Could not read the files", ex.Message); return; }
            string text = files.Count - clash.Count + " file(s) go to mods\\" + modMoveTo + ". Close the game first."
                + (clash.Count > 0 ? "\n\nThe mod already has other versions of these, so they stay: " + string.Join(", ", clash.Take(10).Select(f => f.Rel)) + (clash.Count > 10 ? "..." : "") : "");
            ShowConfirm("Move your work into " + modMoveTo + "?", text, () =>
            {
                var stuck = new List<string>();
                string to = modMoveTo;
                int moved = ModMove.Run(files, gameFs.GameRoot, gameFs.DataFolder, to, stuck);
                bool open = currentPath != null && files.Any(f => string.Equals(f.Path, currentPath, StringComparison.OrdinalIgnoreCase));
                LeaveModExport();
                modsOpen = true;
                if (open) currentPath = null;
                RefreshMods();
                ShowMessage(moved + " file(s) moved", "They are in mods\\" + to + ", which is open now." + (stuck.Count > 0 ? "\n\nThese stayed:\n" + string.Join("\n", stuck.Take(15)) : "") + (open ? "\n\nThe map on screen moved too. Open it from the game again, or save it into the mod." : ""));
            });
        }
    }
}
