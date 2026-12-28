using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What the file picker lists: drives, recent folders, the folder itself, and moving through it with the keys.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string[] pickerDrives;

        private float pickerDrivesUntil;

        /// <summary>The drives that are ready. An empty card reader or a sleeping disk answers slowly, so they are asked every few seconds only.</summary>
        private string[] PickerDrives()
        {
            if (pickerDrives != null && Time.realtimeSinceStartup < pickerDrivesUntil || Event.current.type != EventType.Layout && pickerDrives != null) return pickerDrives;
            pickerDrivesUntil = Time.realtimeSinceStartup + 10f;
            try { pickerDrives = DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => d.RootDirectory.FullName).ToArray(); }
            catch (Exception ex) { pickerDrives = new string[0]; Debug.LogWarning(ex.Message); }
            return pickerDrives;
        }

        private void LoadPickerRecent()
        {
            if (pickerRecent.Count > 0) return;
            string raw = PlayerPrefs.GetString("PickerRecent", "");
            if (string.IsNullOrEmpty(raw)) return;
            foreach (string part in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string dir = part.Trim();
                if (Directory.Exists(dir) && !pickerRecent.Contains(dir, StringComparer.OrdinalIgnoreCase)) pickerRecent.Add(dir);
            }
        }

        private void SavePickerRecent()
        {
            PlayerPrefs.SetString("PickerRecent", string.Join("\n", pickerRecent.ToArray()));
            PlayerPrefs.Save();
        }

        private void AddPickerRecent(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            pickerRecent.RemoveAll(d => string.Equals(d, dir, StringComparison.OrdinalIgnoreCase));
            pickerRecent.Insert(0, dir);
            while (pickerRecent.Count > 6) pickerRecent.RemoveAt(pickerRecent.Count - 1);
            SavePickerRecent();
        }

        private void BuildPickerEntries()
        {
            pickerEntryPaths.Clear();
            pickerEntryIsDir.Clear();
            if (!Directory.Exists(pickerDir)) return;
            string[] dirs = null, files = null;
            try
            {
                dirs = Directory.GetDirectories(pickerDir);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                files = Directory.GetFiles(pickerDir);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex) { pickerError = ex.Message; return; }
            int shown = 0;
            if (dirs != null)
            {
                foreach (string d in dirs)
                {
                    if (shown++ >= 150) break;
                    pickerEntryPaths.Add(d);
                    pickerEntryIsDir.Add(true);
                }
            }
            if (files != null && pickerMode != PickerMode.GameFolder)
            {
                foreach (string f in files)
                {
                    string ext = Path.GetExtension(f).ToUpperInvariant();
                    bool wanted = pickerExt.Length == 0 || pickerExt.Split('|').Contains(ext);
                    bool show = pickerMode == PickerMode.OpenFile || pickerMode == PickerMode.SaveFile ? wanted : pickerMode == PickerMode.OpenMap ? (ext == ".MAP" || ext == ".SAV") : pickerMode == PickerMode.SaveDialogue ? (ext == ".MSG") : (ext == ".MAP" || ext == ".EDG" || pickerFile.Length == 0);
                    if (!show) continue;
                    if (shown++ >= 250) break;
                    pickerEntryPaths.Add(f);
                    pickerEntryIsDir.Add(false);
                }
            }
        }

        private void GoPickerParent()
        {
            string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
            {
                pickerDir = parent;
                pickerError = "";
                pickerScroll = Vector2.zero;
                pickerSelected = -1;
                GUIUtility.ExitGUI();
            }
        }

        private void HandlePickerKeys()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;
            if (GUIUtility.keyboardControl != 0) return;
            if (e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.UpArrow && pickerSelected < 0)
            {
                GoPickerParent();
                e.Use();
                return;
            }
            if (pickerEntryPaths.Count == 0) return;
            if (e.keyCode == KeyCode.DownArrow)
            {
                pickerSelected = pickerSelected < 0 ? 0 : Mathf.Min(pickerSelected + 1, pickerEntryPaths.Count - 1);
                e.Use();
            }
            else if (e.keyCode == KeyCode.UpArrow)
            {
                if (pickerSelected <= 0) pickerSelected = 0;
                else pickerSelected--;
                e.Use();
            }
            else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                if (pickerSelected < 0 && pickerEntryPaths.Count > 0) pickerSelected = 0;
                if (pickerSelected < 0 || pickerSelected >= pickerEntryPaths.Count) return;
                string path = pickerEntryPaths[pickerSelected];
                bool isDir = pickerEntryIsDir[pickerSelected];
                if (isDir)
                {
                    pickerDir = path;
                    pickerError = "";
                    pickerScroll = Vector2.zero;
                    pickerSelected = -1;
                    GUIUtility.ExitGUI();
                }
                else if (pickerMode == PickerMode.OpenFile || pickerMode == PickerMode.OpenMap)
                {
                    Action<string> accept = pickerAccept;
                    AddPickerRecent(pickerDir);
                    pendingClosePicker = true;
                    if (accept != null) accept(path);
                    GUIUtility.ExitGUI();
                }
                else
                {
                    pickerFile = Path.GetFileName(path);
                    GUIUtility.ExitGUI();
                }
                e.Use();
            }
        }

    }
}
