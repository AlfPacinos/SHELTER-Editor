using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Save and Save As for the open map.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void SaveCurrent()
        {
            if (map == null) return;
            if (moduleEdit != null) { SaveModule(false); return; }
            RefreshValidation();
            var errors = lastIssues.Where(i => i.Severity == IssueSeverity.Error).ToList();
            if (errors.Count > 0)
            {
                pendingTab = SideTab.Check;
                hasPendingTab = true;
                string text = string.Join("\n", errors.Take(8).Select(e => "- " + e.Message).ToArray());
                if (errors.Count > 8) text += "\n... and " + (errors.Count - 8) + " more.";
                ShowMessage("Map has errors", "The map was not saved because it has " + errors.Count + " error(s):\n\n" + text);
                return;
            }
            if (string.IsNullOrEmpty(currentPath)) { SaveAs(); return; }
            string path = currentPath, name = map.Name;
            AskSaveReview(() => WriteCurrent(path, name), path, name);
        }

        private void SaveAs()
        {
            if (map == null) return;
            if (moduleEdit != null) { SaveModule(false); return; }
            if (HasValidationErrors())
            {
                pendingTab = SideTab.Check;
                hasPendingTab = true;
                ShowMessage("Map has errors", "Fix the errors shown in the Check tab before saving.");
                return;
            }
            StartSavePicker(PickerMode.SaveMap, "Save Fallout map", DefaultMapDir(), MapNaming.BaseName(map.Name).ToLowerInvariant() + ".map", path =>
            {
                if (!path.EndsWith(".map", StringComparison.OrdinalIgnoreCase)) path += ".map";
                string fileName = Path.GetFileName(path);
                string nameError;
                if (!MapNaming.IsValidMapName(fileName, out nameError))
                {
                    ShowMessage("Invalid map file name", nameError + "\n\nUse a DOS 8.3 name, for example NEWTOWN.MAP.");
                    return;
                }
                string target = path, normalized = MapNaming.Normalize(fileName);
                AskSaveReview(() => { if (WriteCurrent(target, normalized)) PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(target) ?? ""); }, target, normalized);
            });
        }

        /// <summary>Writes the map under this name. The map takes the new name and path only when that worked.</summary>
        private bool WriteCurrent(string path, string name)
        {
            if (StopsSourceSave(path)) return false;
            string oldName = map.Name;
            try
            {
                if (OpenMod != null && ModPackage.Inside(path, WriteFolder)) gameFs.NeedVisible("maps/" + Path.GetFileName(path));
                map.Name = name;
                MapEdgeFile.EnsureBlocks(edges, map);
                RefreshValidation();
                int errors = lastIssues.Count(i => i.Severity == IssueSeverity.Error);
                if (errors > 0)
                {
                    map.Name = oldName;
                    pendingTab = SideTab.Check;
                    hasPendingTab = true;
                    ShowMessage("Map has errors", "The map was not saved because it has " + errors + " error(s). Open the Check tab for details.");
                    return false;
                }
                byte[] data = FalloutMapIO.WriteBytes(map, SubtypeResolver);
                // Writing over another file (not the one this map came from) keeps its old copy as .bak, .bak.2 and so on (up to 5 copies).
                bool other = !string.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase);
                bool hiRes = (compat & CompatibilityOptions.HiResPatch) != 0;
                SafeFile.Write(path, data, other);
                KeepAfterTest(path);
                if (hiRes)
                {
                    SafeFile.Write(MapEdgeFile.GetEdgePath(path), MapEdgeFile.Write(edges, map), other);
                    KeepAfterTest(MapEdgeFile.GetEdgePath(path));
                }
                dirty = false;
                mapIndexLookup = null;
                mapNumbers = null;
                RememberMap(path);
                currentPath = path;
                ClearMapPreview();
                statusMessage = "Saved " + Path.GetFileName(path) + " (" + data.Length + " bytes)." + (hiRes ? " Also wrote the .edg file." : "");
                RefreshValidation();
                savedMap = map.Clone();
                savedEdges = MapHistory.CloneEdges(edges);
                StoreActiveTab();
                return true;
            }
            catch (Exception ex)
            {
                map.Name = oldName;
                ShowMessage("Could not save map", ex.Message);
                return false;
            }
        }

        /// <summary>A file the user saved is theirs: Restore game files must not put an older one back over it.</summary>
        private void KeepAfterTest(string path)
        {
            GameTestRunner.Forget(gameFolder, path);
            string root = GameFileSystem.FindGameRootOf(path);
            if (root != null && !GameFileSystem.SameFolder(root, gameFolder)) GameTestRunner.Forget(root, path);
        }

        /// <summary>Runs the action, but asks first when it would throw away unsaved work.</summary>
        private void ConfirmLose(bool unsaved, string what, Action action)
        {
            if (!unsaved) { action(); return; }
            ShowConfirm("Discard unsaved changes?", "The " + what + " unsaved changes. Discard them?", action);
        }
    }
}
