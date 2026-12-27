using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void StartPicker(PickerMode mode, string title, string startDir, string startFile, Action<string> accept)
        {
            pendingPickerMode = mode;
            pendingPickerTitle = title;
            pendingPickerStartDir = startDir;
            pendingPickerStartFile = startFile;
            pendingPickerAccept = accept;
            hasPendingPicker = true;
        }

        private void StartSavePicker(PickerMode mode, string title, string startDir, string startFile, Action<string> accept)
        {
            StartPicker(mode, title, startDir, startFile, accept);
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

        private void RefreshPickerList()
        {
            if (!Directory.Exists(pickerDir))
            {
                string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
                pickerDir = !string.IsNullOrEmpty(parent) && Directory.Exists(parent) ? parent : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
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
                    bool show = pickerMode == PickerMode.OpenFile || pickerMode == PickerMode.SaveFile ? (pickerExt.Length == 0 || ext == pickerExt) : pickerMode == PickerMode.OpenMap ? (ext == ".MAP" || ext == ".SAV") : pickerMode == PickerMode.SaveDialogue ? (ext == ".MSG") : (ext == ".MAP" || ext == ".EDG" || pickerFile.Length == 0);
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
            else if (e.keyCode == KeyCode.Backspace)
            {
                GoPickerParent();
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

        private void DrawPickerModal()
        {
            if (UiWidth <= 0 || UiHeight <= 0) return;
            DrawRect(new Rect(0, 0, UiWidth, UiHeight), new Color(0, 0, 0, 0.75f));
            float w = Mathf.Max(1f, Mathf.Min(720f, UiWidth - 40f));
            float h = Mathf.Max(1f, Mathf.Min(560f, UiHeight - 40f));
            Rect r = new Rect((UiWidth - w) * 0.5f, (UiHeight - h) * 0.5f, w, h);
            GUILayout.BeginArea(r, boxStyle);
            Bold(pickerTitle);
            GUILayout.Space(4);
            if (pickerDir != pickerLastDir) { pickerSelected = -1; pickerLastDir = pickerDir; }
            BuildPickerEntries();
            HandlePickerKeys();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Drives", GUILayout.Width(51));
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady) continue;
                if (GUILayout.Button(Tip(drive.Name, "Drive"), GUILayout.Width(62)))
                {
                    pickerDir = drive.RootDirectory.FullName;
                    pickerError = "";
                    pickerScroll = Vector2.zero;
                    GUIUtility.ExitGUI();
                }
            }
            GUILayout.EndHorizontal();
            LoadPickerRecent();
            if (pickerRecent.Count > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Recent", GUILayout.Width(51));
                foreach (string recent in pickerRecent)
                {
                    string name = Path.GetFileName(recent.TrimEnd('\\', '/'));
                    if (string.IsNullOrEmpty(name)) name = recent;
                    if (GUILayout.Button(Tip(name, "Recent folder"), GUILayout.Width(110)))
                    {
                        pickerDir = recent;
                        pickerError = "";
                        pickerScroll = Vector2.zero;
                        GUIUtility.ExitGUI();
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Up", "Up:folder"), GUILayout.Width(51)))
            {
                string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) { pickerDir = parent; pickerError = ""; GUIUtility.ExitGUI(); }
            }
            string typedDir = GUILayout.TextField(pickerDir, GUILayout.ExpandWidth(true));
            if (typedDir != pickerDir) { pickerDir = typedDir; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Go"), GUILayout.Width(51)))
            {
                if (Directory.Exists(pickerDir)) pickerError = "";
                else pickerError = "Folder not found: " + pickerDir;
            }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(pickerError)) Wrap(pickerError);
            GUILayout.Space(4);
            if (pickerMode == PickerMode.SaveMap || pickerMode == PickerMode.SaveDialogue || pickerMode == PickerMode.SaveFile)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("File name", GUILayout.Width(88));
                pickerFile = GUILayout.TextField(pickerFile, GUILayout.ExpandWidth(true));
                GUILayout.EndHorizontal();
            }
            pickerScroll = GUILayout.BeginScrollView(pickerScroll, GUILayout.ExpandHeight(true));
            if (!Directory.Exists(pickerDir))
            {
                Mini("Folder not found: " + pickerDir);
            }
            else if (pickerEntryPaths.Count == 0)
            {
                Mini("No folders or matching files here. Try another folder or drive.");
            }
            else
            {
                for (int i = 0; i < pickerEntryPaths.Count; i++)
                {
                    string path = pickerEntryPaths[i];
                    bool isDir = pickerEntryIsDir[i];
                    bool picked = !isDir && Path.GetFileName(path) == pickerFile;
                    GUIStyle style = GUI.skin.button;
                    if (i == pickerSelected) style = accentStyleButton;
                    else if (isDir) style = GUI.skin.button;
                    else if (picked && pickerMode == PickerMode.OpenMap) style = accentStyleButton;
                    string label = isDir ? "[Folder] " + Path.GetFileName(path) : Path.GetFileName(path);
                    GUIContent content = isDir ? Tip(label, "[Folder]") : new GUIContent(label);
                    if (GUILayout.Button(content, style))
                    {
                        pickerSelected = i;
                        if (isDir)
                        {
                            pickerDir = path;
                            pickerError = "";
                            pickerScroll = Vector2.zero;
                            pickerSelected = -1;
                            GUILayout.EndScrollView();
                            KeepTip(); GUILayout.EndArea();
                            return;
                        }
                        pickerFile = Path.GetFileName(path);
                        // Maps: the first click shows the preview, the second opens.
                        if (pickerMode == PickerMode.OpenFile || (pickerMode == PickerMode.OpenMap && picked))
                        {
                            PickerMode mode = pickerMode;
                            Action<string> accept = pickerAccept;
                            GUILayout.EndScrollView();
                            KeepTip(); GUILayout.EndArea();
                            pendingClosePicker = true;
                            if (accept != null) accept(path);
                            return;
                        }
                        GUIUtility.ExitGUI();
                    }
                }
            }
            GUILayout.EndScrollView();
            if (pickerMode == PickerMode.OpenMap && !string.IsNullOrEmpty(pickerFile) && File.Exists(Path.Combine(pickerDir, pickerFile)))
            {
                string path = Path.Combine(pickerDir, pickerFile);
                float ph = Mathf.Clamp(UiHeight * 0.3f, 140f, 320f);
                DrawMapPreview("file:" + path, () => File.ReadAllBytes(path), ph * 1.6f, ph);
            }
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Cancel"), GUILayout.Width(99))) { pendingClosePicker = true; pickerAccept = null; GUILayout.EndHorizontal(); KeepTip(); GUILayout.EndArea(); return; }
            GUILayout.FlexibleSpace();
            if (pickerMode == PickerMode.GameFolder)
            {
                if (GUILayout.Button(Tip("Use this folder"), GUILayout.Width(165)))
                {
                    if (!Directory.Exists(pickerDir)) { pickerError = "Folder not found."; }
                    else
                    {
                        Action<string> accept = pickerAccept;
                        string dir = pickerDir;
                        AddPickerRecent(dir);
                        GUILayout.EndHorizontal();
                        KeepTip(); GUILayout.EndArea();
                        pendingClosePicker = true;
                        if (accept != null) accept(dir);
                        return;
                    }
                }
            }
            else
            {
                if (GUILayout.Button(pickerMode == PickerMode.OpenMap || pickerMode == PickerMode.OpenFile ? "Open" : "Save", GUILayout.Width(121)))
                {
                    if (string.IsNullOrEmpty(pickerFile)) pickerError = "Type a file name or click a file in the list.";
                    else
                    {
                        string path = Path.Combine(pickerDir, pickerFile);
                        Action<string> accept = pickerAccept;
                        AddPickerRecent(pickerDir);
                        GUILayout.EndHorizontal();
                        KeepTip(); GUILayout.EndArea();
                        pendingClosePicker = true;
                        bool saving = pickerMode != PickerMode.OpenMap && pickerMode != PickerMode.OpenFile;
                        if (accept != null && saving && File.Exists(path))
                            ShowConfirm("Replace file?", Path.GetFileName(path) + " already exists in this folder. Replace it? The old file is kept as " + Path.GetFileName(path) + ".bak, .bak.2 and so on (up to 5 copies).", () => accept(path));
                        else if (accept != null) accept(path);
                        return;
                    }
                }
            }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawMessageModal()
        {
            if (UiWidth <= 0 || UiHeight <= 0) return;
            DrawRect(new Rect(0, 0, UiWidth, UiHeight), new Color(0, 0, 0, 0.75f));
            float w = Mathf.Max(1f, Mathf.Min(620f, UiWidth - 40f));
            float h = Mathf.Max(1f, Mathf.Min(380f, UiHeight - 40f));
            Rect r = new Rect((UiWidth - w) * 0.5f, (UiHeight - h) * 0.5f, w, h);
            GUILayout.BeginArea(r, boxStyle);
            Bold(modalTitle ?? "");
            GUILayout.Space(8);
            pickerSideScroll = GUILayout.BeginScrollView(pickerSideScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(modalMessage ?? "", wrapStyle);
            foreach (string choice in modalChoices ?? new string[0])
                if (GUILayout.Button(choice, GUILayout.Height(26)))
                {
                    pendingCloseModal = true;
                    modalPick(choice);
                    GUIUtility.ExitGUI();
                }
            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (modalHasCancel && GUILayout.Button(Tip("Cancel"), GUILayout.Width(110)))
            {
                pendingCloseModal = true;
                GUILayout.EndHorizontal();
                KeepTip(); GUILayout.EndArea();
                return;
            }
            if (modalChoices == null && GUILayout.Button(Tip("OK"), GUILayout.Width(110)))
            {
                Action yes = modalYes;
                pendingCloseModal = true;
                GUILayout.EndHorizontal();
                KeepTip(); GUILayout.EndArea();
                if (yes != null) yes();
                return;
            }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        // ---------- Main OnGUI ----------

    }
}
