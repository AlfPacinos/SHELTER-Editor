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

        private void RefreshPickerList()
        {
            if (!Directory.Exists(pickerDir))
            {
                string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
                pickerDir = !string.IsNullOrEmpty(parent) && Directory.Exists(parent) ? parent : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
        }

        private void DrawPickerModal()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.75f));
            float w = Mathf.Max(1f, Mathf.Min(720f, Screen.width - 40f));
            float h = Mathf.Max(1f, Mathf.Min(560f, Screen.height - 40f));
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUILayout.BeginArea(r, boxStyle);
            Bold(pickerTitle);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Up"), GUILayout.Width(46)))
            {
                string parent = Path.GetDirectoryName(pickerDir.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) { pickerDir = parent; pickerError = ""; GUIUtility.ExitGUI(); }
            }
            string typedDir = GUILayout.TextField(pickerDir, GUILayout.ExpandWidth(true));
            if (typedDir != pickerDir) { pickerDir = typedDir; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Go"), GUILayout.Width(46)))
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
                GUILayout.Label("File name", GUILayout.Width(80));
                pickerFile = GUILayout.TextField(pickerFile, GUILayout.ExpandWidth(true));
                GUILayout.EndHorizontal();
            }
            pickerScroll = GUILayout.BeginScrollView(pickerScroll, GUILayout.ExpandHeight(true));
            if (Directory.Exists(pickerDir))
            {
                string[] dirs = null, files = null;
                try
                {
                    dirs = Directory.GetDirectories(pickerDir);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    files = Directory.GetFiles(pickerDir);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                }
                catch (Exception ex) { pickerError = ex.Message; }
                int shown = 0;
                if (dirs != null)
                {
                    foreach (string d in dirs)
                    {
                        if (shown++ >= 150) break;
                        if (GUILayout.Button(Tip("[Folder] " + Path.GetFileName(d), "[Folder]")))
                        {
                            pickerDir = d;
                            pickerError = "";
                            pickerScroll = Vector2.zero;
                            GUILayout.EndScrollView();
                            KeepTip(); GUILayout.EndArea();
                            return;
                        }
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
                        bool picked = Path.GetFileName(f) == pickerFile;
                        if (GUILayout.Button(Path.GetFileName(f), picked && pickerMode == PickerMode.OpenMap ? accentStyleButton : GUI.skin.button))
                        {
                            pickerFile = Path.GetFileName(f);
                            // Maps: the first click shows the preview, the second opens.
                            if (pickerMode == PickerMode.OpenFile || (pickerMode == PickerMode.OpenMap && picked))
                            {
                                PickerMode mode = pickerMode;
                                Action<string> accept = pickerAccept;
                                GUILayout.EndScrollView();
                                KeepTip(); GUILayout.EndArea();
                                pendingClosePicker = true;
                                if (accept != null) accept(f);
                                return;
                            }
                            GUIUtility.ExitGUI();
                        }
                    }
                }
                if (shown == 0) Mini("No folders or matching files here.");
            }
            GUILayout.EndScrollView();
            if (pickerMode == PickerMode.OpenMap && !string.IsNullOrEmpty(pickerFile) && File.Exists(Path.Combine(pickerDir, pickerFile)))
            {
                string path = Path.Combine(pickerDir, pickerFile);
                float ph = Mathf.Clamp(Screen.height * 0.3f, 140f, 320f);
                DrawMapPreview("file:" + path, () => File.ReadAllBytes(path), ph * 1.6f, ph);
            }
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Cancel"), GUILayout.Width(90))) { pendingClosePicker = true; pickerAccept = null; GUILayout.EndHorizontal(); KeepTip(); GUILayout.EndArea(); return; }
            GUILayout.FlexibleSpace();
            if (pickerMode == PickerMode.GameFolder)
            {
                if (GUILayout.Button(Tip("Use this folder"), GUILayout.Width(150)))
                {
                    if (!Directory.Exists(pickerDir)) { pickerError = "Folder not found."; }
                    else
                    {
                        Action<string> accept = pickerAccept;
                        string dir = pickerDir;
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
                if (GUILayout.Button(pickerMode == PickerMode.OpenMap || pickerMode == PickerMode.OpenFile ? "Open" : "Save", GUILayout.Width(110)))
                {
                    if (string.IsNullOrEmpty(pickerFile)) pickerError = "Type a file name or click a file in the list.";
                    else
                    {
                        string path = Path.Combine(pickerDir, pickerFile);
                        Action<string> accept = pickerAccept;
                        GUILayout.EndHorizontal();
                        KeepTip(); GUILayout.EndArea();
                        pendingClosePicker = true;
                        bool saving = pickerMode != PickerMode.OpenMap && pickerMode != PickerMode.OpenFile;
                        if (accept != null && saving && File.Exists(path))
                            ShowConfirm("Replace file?", Path.GetFileName(path) + " already exists in this folder. Replace it? The old file is kept once as " + Path.GetFileName(path) + ".bak.", () => accept(path));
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
            if (Screen.width <= 0 || Screen.height <= 0) return;
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.75f));
            float w = Mathf.Max(1f, Mathf.Min(620f, Screen.width - 40f));
            float h = Mathf.Max(1f, Mathf.Min(380f, Screen.height - 40f));
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUILayout.BeginArea(r, boxStyle);
            Bold(modalTitle ?? "");
            GUILayout.Space(8);
            pickerSideScroll = GUILayout.BeginScrollView(pickerSideScroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(modalMessage ?? "", wrapStyle);
            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (modalHasCancel && GUILayout.Button(Tip("Cancel"), GUILayout.Width(100)))
            {
                pendingCloseModal = true;
                GUILayout.EndHorizontal();
                KeepTip(); GUILayout.EndArea();
                return;
            }
            if (GUILayout.Button(Tip("OK"), GUILayout.Width(100)))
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
