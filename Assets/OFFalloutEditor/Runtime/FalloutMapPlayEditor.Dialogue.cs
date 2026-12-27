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
        private void DrawDialogueTab()
        {
            if (Section("story.open", "Story"))
            {
                Box("The story editor has two views in one screen: Dialogues and Quests. In Dialogues, design a conversation with an NPC: what it says, the player's replies, what each reply needs and what it does. In Quests, edit the Pip-Boy quest list.");
                if (GUILayout.Button(Tip("Open story editor"), accentStyleButton, GUILayout.Height(30))) OpenDesigner();
            }
            if (Section("story.text", "Text lines (.MSG files)"))
            {
                Mini("The raw numbered text lines of a message file, as the game stores them.");
                if (gameFs == null)
                {
                    Box("Load the game folder to list dialogue files from the game data. You can still make a new dialogue below.");
                }
                else
                {
                    dialogueSearch = TextField("Find dialogue", dialogueSearch);
                    string filter = (dialogueSearch ?? "").Trim().ToUpperInvariant();
                    var filtered = dialogueNames.Where(n => filter.Length == 0 || n.Contains(filter)).ToList();
                    Mini(filtered.Count + " dialogue file(s). Click one to open it.");
                    dialogueListScroll = GUILayout.BeginScrollView(dialogueListScroll, GUILayout.Height(130));
                    string open = null;
                    int shown = 0;
                    foreach (string name in filtered)
                    {
                        if (shown++ >= 150) break;
                        if (GUILayout.Button(name)) { open = name; break; }
                    }
                    GUILayout.EndScrollView();
                    if (open != null) { ConfirmLose(TextLinesUnsaved(), "text lines have", () => OpenDialogue(open)); GUIUtility.ExitGUI(); }
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("New dialogue"))) { ConfirmLose(TextLinesUnsaved(), "text lines have", NewDialogue); GUIUtility.ExitGUI(); }
                if (dialogueDoc != null && GUILayout.Button(Tip("Reload")) && gameFs != null) { ConfirmLose(TextLinesUnsaved(), "text lines have", () => OpenDialogue(dialogueDoc.Name)); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                if (dialogueDoc == null)
                {
                    Box("Open a dialogue file, or click New dialogue. A dialogue file holds numbered lines of text. Scripts show these lines by message ID.");
                    return;
                }

                GUILayout.Space(6);
                Bold("Editing: " + dialogueDoc.Name);
                dialogueDoc.Name = TextField("File name (8.3 .MSG)", dialogueDoc.Name);
                string nameError;
                if (!DialogueDocument.IsValidName(dialogueDoc.Name, out nameError)) Box(nameError);

                List<string> problems = dialogueDoc.Validate();
                if (problems.Count > 0) Box(string.Join("\n", problems.Take(4).ToArray()));

                dialogueScroll = GUILayout.BeginScrollView(dialogueScroll, GUILayout.ExpandHeight(true));
                int removeIndex = -1;
                for (int i = 0; i < dialogueDoc.Entries.Count; i++)
                {
                    DialogueEntry entry = dialogueDoc.Entries[i];
                    GUILayout.BeginVertical(boxStyle);
                    GUILayout.BeginHorizontal();
                    entry.Id = IntField("Message ID", entry.Id);
                    GUILayout.EndHorizontal();
                    entry.Sound = TextField("Sound", entry.Sound);
                    GUILayout.Label("Text");
                    entry.Text = TextBox("message", entry.Text, 48f);
                    if (GUILayout.Button(Tip("Remove line"), GUILayout.Width(99))) removeIndex = i;
                    GUILayout.EndVertical();
                    if (removeIndex >= 0) { dialogueDoc.Entries.RemoveAt(removeIndex); GUIUtility.ExitGUI(); break; }
                }
                GUILayout.EndScrollView();
                if (GUILayout.Button(Tip("Add line")))
                {
                    int nextId = 100;
                    foreach (DialogueEntry entry in dialogueDoc.Entries) if (entry.Id >= nextId) nextId = entry.Id + 100;
                    dialogueDoc.Entries.Add(new DialogueEntry { Id = nextId, Sound = "", Text = "" });
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Save to game folder"))) SaveDialogueToGame();
                if (GUILayout.Button(Tip("Save As..."))) SaveDialogueAs();
                GUILayout.EndHorizontal();
                if (!string.IsNullOrEmpty(dialogueStatus)) Wrap(dialogueStatus);
            }
        }

        // The text lines as they were last loaded or saved.
        private string textLinesSaved = "";

        private string TextLines()
        {
            return dialogueDoc == null ? "" : dialogueDoc.Name + "\n" + string.Join("\n", dialogueDoc.Entries.Select(e => e.Id + "\t" + e.Sound + "\t" + e.Text));
        }

        private bool TextLinesUnsaved() { return dialogueDoc != null && TextLines() != textLinesSaved; }

        private void OpenDialogue(string name)
        {
            if (gameFs == null) return;
            byte[] data = gameFs.ReadFile(DialogueDocument.Folder + "/" + name.ToLowerInvariant());
            if (data == null) { dialogueStatus = name + " was not found in the game data."; return; }
            dialogueDoc = DialogueDocument.Read(name, data);
            textLinesSaved = TextLines();
            dialogueStatus = "Loaded " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
        }

        private void NewDialogue()
        {
            dialogueDoc = DialogueDocument.CreateNew("NEWDIAL.MSG");
            dialogueDoc.Entries.Add(new DialogueEntry { Id = 100, Text = "You see a person." });
            dialogueDoc.Entries.Add(new DialogueEntry { Id = 200, Text = "Hello." });
            textLinesSaved = TextLines();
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
            string dir = Path.Combine(WriteFolder, "text", "english", "dialog");
            dialogueDoc.Name = DialogueDocument.NormalizeName(dialogueDoc.Name);
            try
            {
                if (gameFs != null) gameFs.NeedVisible("text/english/dialog/" + dialogueDoc.Name);
                Directory.CreateDirectory(dir);
                SafeFile.Write(Path.Combine(dir, dialogueDoc.Name), dialogueDoc.WriteBytes(), true);
            }
            catch (Exception ex) { ShowMessage("Could not save the dialogue", ex.Message); dialogueStatus = "Not saved: " + ex.Message; return false; }
            textLinesSaved = TextLines();
            RememberDialogueName(dialogueDoc.Name);
            dialogueStatus = "Saved " + dialogueDoc.Name + " to " + dir + ". The game reads this loose file before master.dat.";
            return true;
        }

        private void SaveDialogueAs()
        {
            if (dialogueDoc == null) return;
            string defaultDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(WriteFolder, "text", "english", "dialog") : DefaultMapDir();
            if (!Directory.Exists(defaultDir)) defaultDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            StartSavePicker(PickerMode.SaveDialogue, "Save Fallout dialogue", defaultDir, DialogueDocument.NormalizeName(dialogueDoc.Name).ToLowerInvariant(), path =>
            {
                string fileName = Path.GetFileName(path);
                string error;
                if (!DialogueDocument.IsValidName(fileName, out error)) { ShowMessage("Invalid dialogue file name", error); return; }
                dialogueDoc.Name = DialogueDocument.NormalizeName(fileName);
                try { SafeFile.Write(path, dialogueDoc.WriteBytes(), true); }
                catch (Exception ex) { ShowMessage("Could not save the dialogue", ex.Message); return; }
                textLinesSaved = TextLines();
                string dir = Path.GetDirectoryName(path) ?? "";
                PlayerPrefs.SetString(PrefLastDir, dir);
                string dialogDir = !string.IsNullOrEmpty(gameFolder) ? Path.Combine(WriteFolder, "text", "english", "dialog") : null;
                if (dialogDir != null && string.Equals(Path.GetFullPath(dir), Path.GetFullPath(dialogDir), StringComparison.OrdinalIgnoreCase)) RememberDialogueName(dialogueDoc.Name);
                dialogueStatus = "Saved " + dialogueDoc.Name + " (" + dialogueDoc.Entries.Count + " line(s)).";
            });
        }


    }
}
