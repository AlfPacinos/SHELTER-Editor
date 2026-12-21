using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapEditorWindow : EditorWindow
    {
        private void DrawDialogueTab()
        {
            EditorGUILayout.LabelField("Dialogue files (.MSG)", EditorStyles.boldLabel);
            if (gameFs == null)
            {
                EditorGUILayout.HelpBox("Load the game folder to list dialogue files from the game data. You can still make a new dialogue below.", MessageType.Info);
            }
            else
            {
                dialogueSearch = EditorGUILayout.TextField("Find dialogue", dialogueSearch);
                string filter = (dialogueSearch ?? "").Trim().ToUpperInvariant();
                var filtered = dialogueNames.Where(n => filter.Length == 0 || n.Contains(filter)).ToList();
                GUILayout.Label(filtered.Count + " dialogue file(s). Click one to open it.", EditorStyles.miniLabel);
                dialogueListScroll = GUILayout.BeginScrollView(dialogueListScroll, GUILayout.Height(130));
                int shown = 0;
                foreach (string name in filtered)
                {
                    if (shown++ >= 150) break;
                    if (GUILayout.Button(name, EditorStyles.miniButton)) OpenDialogue(name);
                }
                GUILayout.EndScrollView();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New dialogue")) NewDialogue();
            if (dialogueDoc != null && GUILayout.Button("Reload") && gameFs != null) OpenDialogue(dialogueDoc.Name);
            GUILayout.EndHorizontal();
            if (dialogueDoc == null)
            {
                EditorGUILayout.HelpBox("Open a dialogue file, or click New dialogue. A dialogue file holds numbered lines of text. Scripts show these lines by message ID.", MessageType.None);
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Editing: " + dialogueDoc.Name, EditorStyles.boldLabel);
            dialogueDoc.Name = EditorGUILayout.TextField("File name (8.3 .MSG)", dialogueDoc.Name);
            string nameError;
            if (!DialogueDocument.IsValidName(dialogueDoc.Name, out nameError)) EditorGUILayout.HelpBox(nameError, MessageType.Error);
            List<string> problems = dialogueDoc.Validate();
            if (problems.Count > 0) EditorGUILayout.HelpBox(string.Join("\n", problems.Take(4).ToArray()), MessageType.Warning);

            dialogueScroll = GUILayout.BeginScrollView(dialogueScroll, GUILayout.ExpandHeight(true));
            int removeIndex = -1;
            for (int i = 0; i < dialogueDoc.Entries.Count; i++)
            {
                DialogueEntry entry = dialogueDoc.Entries[i];
                GUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.BeginHorizontal();
                entry.Id = EditorGUILayout.IntField("Message ID", entry.Id);
                entry.Sound = EditorGUILayout.TextField("Sound", entry.Sound, GUILayout.Width(110));
                GUILayout.EndHorizontal();
                entry.Text = EditorGUILayout.TextArea(entry.Text ?? "", GUILayout.MinHeight(34));
                if (GUILayout.Button("Remove line", EditorStyles.miniButton, GUILayout.Width(86))) removeIndex = i;
                GUILayout.EndVertical();
                if (removeIndex >= 0) { dialogueDoc.Entries.RemoveAt(removeIndex); break; }
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Add line"))
            {
                int nextId = 100;
                foreach (DialogueEntry entry in dialogueDoc.Entries) if (entry.Id >= nextId) nextId = entry.Id + 100;
                dialogueDoc.Entries.Add(new DialogueEntry { Id = nextId, Sound = "", Text = "" });
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save to game folder")) SaveDialogueToGame();
            if (GUILayout.Button("Save As...")) SaveDialogueAs();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(dialogueStatus)) GUILayout.Label(dialogueStatus, EditorStyles.wordWrappedMiniLabel);
        }

        private void OpenDialogue(string name)
        {
            if (gameFs == null) return;
            byte[] data = gameFs.ReadFile(DialogueDocument.Folder + "/" + name.ToLowerInvariant());
            if (data == null) { dialogueStatus = name + " was not found in the game data."; return; }
            dialogueDoc = DialogueDocument.Read(name, data);
            dialogueStatus = "Loaded " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
            Repaint();
        }

        private void NewDialogue()
        {
            dialogueDoc = DialogueDocument.CreateNew("NEWDIAL.MSG");
            dialogueDoc.Entries.Add(new DialogueEntry { Id = 100, Text = "You see a person." });
            dialogueDoc.Entries.Add(new DialogueEntry { Id = 200, Text = "Hello." });
            dialogueStatus = "New dialogue created. Set the name and text, then save.";
        }

        private void RememberDialogueName(string name)
        {
            if (!dialogueNames.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                dialogueNames.Add(name);
                dialogueNames.Sort(StringComparer.OrdinalIgnoreCase);
            }
        }

        private bool SaveDialogueToGame()
        {
            if (dialogueDoc == null) return false;
            string error;
            if (!DialogueDocument.IsValidName(dialogueDoc.Name, out error)) { dialogueStatus = error; return false; }
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder)) { dialogueStatus = "Load the game folder first."; return false; }
            string dir = Path.Combine(gameFolder, "data", "text", "english", "dialog");
            Directory.CreateDirectory(dir);
            dialogueDoc.Name = DialogueDocument.NormalizeName(dialogueDoc.Name);
            File.WriteAllBytes(Path.Combine(dir, dialogueDoc.Name), dialogueDoc.WriteBytes());
            RememberDialogueName(dialogueDoc.Name);
            dialogueStatus = "Saved " + dialogueDoc.Name + " to " + dir + ". The game reads this loose file before master.dat.";
            return true;
        }

        private bool SaveDialogueAs()
        {
            if (dialogueDoc == null) return false;
            string defaultDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(gameFolder, "data", "text", "english", "dialog") : EditorPrefs.GetString(PrefLastDir, "");
            if (!Directory.Exists(defaultDir)) defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string path = EditorUtility.SaveFilePanel("Save Fallout dialogue", defaultDir, DialogueDocument.NormalizeName(dialogueDoc.Name).ToLowerInvariant(), "msg");
            if (string.IsNullOrEmpty(path)) return false;
            string fileName = Path.GetFileName(path);
            string error;
            if (!DialogueDocument.IsValidName(fileName, out error)) { EditorUtility.DisplayDialog("Invalid dialogue file name", error, "OK"); return false; }
            dialogueDoc.Name = DialogueDocument.NormalizeName(fileName);
            File.WriteAllBytes(path, dialogueDoc.WriteBytes());
            string dir = Path.GetDirectoryName(path) ?? "";
            EditorPrefs.SetString(PrefLastDir, dir);
            string dialogDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(gameFolder, "data", "text", "english", "dialog") : null;
            if (dialogDir != null && string.Equals(Path.GetFullPath(dir), Path.GetFullPath(dialogDir), StringComparison.OrdinalIgnoreCase)) RememberDialogueName(dialogueDoc.Name);
            dialogueStatus = "Saved " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
            return true;
        }

    }
}
