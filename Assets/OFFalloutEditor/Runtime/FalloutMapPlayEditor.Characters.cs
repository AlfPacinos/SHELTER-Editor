using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>New character screen: the user's own sprite sheets or FRM files as a new critter. This part keeps the list, saving and undo.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool charactersOpen;
        private CharacterLibrary chrLib;
        /// <summary>The copy being edited, and the saved one in the library it came from.</summary>
        private CharacterProject chr, chrSaved;
        private bool chrDirty, chrTouched;
        /// <summary>The settings at the last undo step, and as last seen.</summary>
        private string chrState = "", chrSeen = "", chrCode = "aa";
        private SnapshotUndo<string> chrUndo = new SnapshotUndo<string>(s => s);
        private Vector2 chrListScroll, chrScroll;

        private CharacterLibrary Characters { get { return chrLib ?? (chrLib = new CharacterLibrary(Path.Combine(Application.persistentDataPath, "Characters"))); } }

        private void OpenCharacters()
        {
            if (gameFs == null || protos == null || canvas.Art == null) { ShowMessage("Load the game folder first", "A new character needs the colours and critters of the game. Choose your Fallout folder in Options... > Game folder"); return; }
            if (gameFs.IsFallout1) { ShowMessage("Fallout 2 only", "New characters can only be added to Fallout 2."); return; }
            charactersOpen = true;
            if (chr == null && Characters.Items.Count > 0) EditCharacter(Characters.Items[0]);
            if (Characters.Problems.Count > 0) { ShowMessage("Some character files could not be read", string.Join("\n", Characters.Problems)); Characters.Problems.Clear(); }
        }

        private void EditCharacter(CharacterProject saved)
        {
            chrSaved = saved;
            chrState = chrSeen = saved == null ? "" : saved.State();
            chr = saved == null ? null : CharacterProject.FromState(chrState, saved);
            chrUndo = new SnapshotUndo<string>(s => s);
            chrDirty = chrTouched = false;
            chrChoosing = "";
            chrCode = "aa";
            chrScroll = Vector2.zero;
            DropCharacterPictures();
        }

        /// <summary>Finds changes by comparing the settings, so no button or field has to report its own.</summary>
        private void WatchCharacter()
        {
            if (chr == null) return;
            string now = chr.State();
            if (now != chrSeen) { chrSeen = now; chrTouched = chrDirty = true; chrBuildAt = Time.realtimeSinceStartup + 0.15f; }
            // A whole drag, or a typed word, becomes one undo step.
            if (Event.current.type == EventType.Repaint && GUIUtility.hotControl == 0 && GUIUtility.keyboardControl == 0 && !chrFootDrag) CommitCharacterStep();
        }

        private void CommitCharacterStep()
        {
            if (!chrTouched || chr == null) return;
            chrTouched = false;
            string now = chr.State();
            if (now == chrState) return;
            chrUndo.Push(chrState);
            chrState = chrSeen = now;
        }

        private void UndoCharacter(bool redo)
        {
            CommitCharacterStep();
            string back = redo ? chrUndo.Redo(chrState) : chrUndo.Undo(chrState);
            if (back == null) return;
            CharacterProject old = CharacterProject.FromState(back, chr);
            old.KeepPlace(chr);
            chr = old;
            chrState = chrSeen = chr.State();
            chrDirty = true;
            chrBuildAt = 0f;
            GUIUtility.keyboardControl = 0;
        }

        private void StartCharacter(CharacterProject p)
        {
            EditCharacter(p);
            chrSaved = null;
            chrDirty = true;
        }

        private void NewCharacterFromSheets()
        {
            ConfirmLose(chrDirty, "character has", () => { StartCharacter(new CharacterProject { ArtName = CharacterProject.ArtNameFor(0, "") }); PickCharacterSheet("aa"); });
        }

        private void NewCharacterFromFrm()
        {
            ConfirmLose(chrDirty, "character has", () =>
            {
                pickerExt = ".FRM";
                StartPicker(PickerMode.OpenFile, "Choose the standing picture: its name ends with AA.FRM", DefaultMapDir(), "", path =>
                {
                    try
                    {
                        var p = new CharacterProject();
                        int files = CharacterSource.AddFrmSet(p, path);
                        string name = Path.GetFileNameWithoutExtension(path);
                        p.Name = name.Substring(0, name.Length - 2);
                        p.Sort = Math.Max(0, Array.FindIndex(new[] { "[hn][ma]", "[hn]f", "." }, r => System.Text.RegularExpressions.Regex.IsMatch(p.Name.ToLowerInvariant(), "^" + r)));
                        p.ArtName = CharacterProject.ArtNameFor(p.Sort, p.Name.Length > 4 ? p.Name.Substring(2) : p.Name);
                        StartCharacter(p);
                        statusMessage = files + " FRM files taken in.";
                    }
                    catch (Exception ex) { ShowMessage("Could not read the FRM files", ex.Message); }
                });
            });
        }

        private bool SaveCharacter()
        {
            CommitCharacterStep();
            try
            {
                Characters.Save(chr, chrSaved);
                chrSaved = chr;
                chrState = chrSeen = chrSaved.State();
                chr = CharacterProject.FromState(chrState, chrSaved);
                chrDirty = false;
                statusMessage = "Character " + chr.Name + " saved.";
                return true;
            }
            catch (Exception ex) { ShowMessage("Could not save the character", ex.Message); return false; }
        }

        private void LoadCharacterFile()
        {
            pickerExt = CharacterProject.Extension.ToUpperInvariant();
            ConfirmLose(chrDirty, "character has", () => StartPicker(PickerMode.OpenFile, "Load a character (" + CharacterProject.Extension + ")", DefaultMapDir(), "", path =>
            {
                try { EditCharacter(Characters.Import(path)); }
                catch (Exception ex) { ShowMessage("Could not load the character", ex.Message); }
            }));
        }

        private void ExportCharacter()
        {
            pickerExt = CharacterProject.Extension.ToUpperInvariant();
            StartPicker(PickerMode.SaveFile, "Save a copy to share", DefaultMapDir(), Tileset.FileNameOf(chr.Name) + CharacterProject.Extension, path =>
            {
                if (!path.EndsWith(CharacterProject.Extension, StringComparison.OrdinalIgnoreCase)) path += CharacterProject.Extension;
                try { CharacterLibrary.Write(chr, path, true); statusMessage = "Saved a copy: " + path; }
                catch (Exception ex) { ShowMessage("Could not save the copy", ex.Message); }
            });
        }

        private void DuplicateCharacter()
        {
            CharacterProject copy = CharacterProject.FromState(chr.State(), chr);
            CharacterLibrary.Forget(copy);
            copy.Name += " 2";
            copy.ArtName = copy.ArtName.Substring(0, Math.Min(5, copy.ArtName.Length)) + "2";
            ConfirmLose(chrDirty, "character has", () => StartCharacter(copy));
        }

        private void DeleteCharacter()
        {
            ShowConfirm("Delete this character here?", "Delete " + chr.Name + " and its file? If it is in the game, it stays there, but you can no longer change it here.", () =>
            {
                try { if (chrSaved != null) Characters.Delete(chrSaved); }
                catch (Exception ex) { ShowMessage("Could not delete the character", ex.Message); return; }
                EditCharacter(Characters.Items.FirstOrDefault());
            });
        }

        private void DrawCharacters()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0 && chr != null)
            {
                bool undo = e.keyCode == KeyCode.Z, redo = e.keyCode == KeyCode.Y;
                // The moves that are being made belong to the settings of now.
                if ((undo || redo) && modelMaker == null) UndoCharacter(redo || e.shift);
                if (undo || redo) e.Use();
            }
            WatchCharacter();
            if (modelOpen && e.type == EventType.Layout) BuildModel();
            if (modelOpen) { DrawModelScreen(); return; }
            if (e.type == EventType.Layout) BuildCharacter();
            DrawCharacterBar();
            float top = TopBarHeight - 24f, h = UiHeight - top, listW = 170f, midW = Mathf.Clamp(UiWidth * 0.34f, 400f, 560f), rightX = listW + midW + 12f, rightW = UiWidth - rightX;
            GUILayout.BeginArea(new Rect(0, top, listW, h), panelStyle);
            DrawCharacterList();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(listW + 6f, top, chr == null ? UiWidth - listW - 6f : midW, h), panelStyle);
            fieldLabelWidth = 112f;
            if (chr == null) Wrap("Make a new critter for the game. Start on the left: with a 3D model of a person, with a set of FRM files, or with sprite sheets (PNG). One sheet with the standing pose is enough to begin; the editor makes the other moves until you add them.");
            else if (chrChoosing.Length > 0) DrawCritterChooser(midW - 40f);
            else DrawCharacterPanel();
            KeepTip(); GUILayout.EndArea();
            if (chr == null) return;
            float sheetH = Mathf.Round(h * 0.56f);
            GUILayout.BeginArea(new Rect(rightX, top, rightW, sheetH), panelStyle);
            DrawCharacterSheet(rightW - 24f, sheetH - 16f);
            KeepTip(); GUILayout.EndArea();
            DrawCharacterPreview(new Rect(rightX, top + sheetH + 6f, rightW, h - sheetH - 6f));
        }

        private void DrawCharacterBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { if (chrChoosing.Length > 0) chrChoosing = ""; else ConfirmLose(chrDirty, "character has", CloseCharacters); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = chr != null;
            if (GUILayout.Button(Tip("Save character"))) { SaveCharacter(); GUIUtility.ExitGUI(); }
            bool there = chrStanding != CharacterImport.Standing.New;
            if (GUILayout.Button(there ? Tip("Update in the game...") : Tip("Add to the game..."), accentStyleButton)) { AskAddCharacter(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Check moves..."))) { OpenCharacterCheck(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = chr != null && (chrUndo.CanUndo || chrTouched);
            if (GUILayout.Button(Tip("Undo", "Undo character"))) { UndoCharacter(false); GUIUtility.ExitGUI(); }
            GUI.enabled = chr != null && chrUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo character"))) { UndoCharacter(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (chr != null) OneLine((there ? "in the game, " : "") + (chrDirty ? "unsaved" : "saved"), chrDirty ? accentStyle : miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private void CloseCharacters()
        {
            if (modelOpen) CloseModel();
            CloseCharacterCheck();
            charactersOpen = false;
            if (chrDirty) { chr = chrSaved = null; chrDirty = chrTouched = false; }
            DropCharacterPictures();
        }

        private void DrawCharacterList()
        {
            Mini("NEW");
            if (GUILayout.Button(Tip("From sprite sheets..."))) { NewCharacterFromSheets(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From FRM files..."))) { NewCharacterFromFrm(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From a 3D model..."))) { NewCharacterFromModel(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From the example body"))) { NewCharacterFromExample(); GUIUtility.ExitGUI(); }
            GUILayout.Space(4);
            if (GUILayout.Button(Tip("Load a file...", "Load character"))) { LoadCharacterFile(); GUIUtility.ExitGUI(); }
            GUI.enabled = chr != null;
            if (GUILayout.Button(Tip("Save a copy...", "Copy character"))) { ExportCharacter(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Duplicate", "Duplicate character"))) { DuplicateCharacter(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Delete", "Delete character"))) { DeleteCharacter(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Section("Your characters");
            chrListScroll = GUILayout.BeginScrollView(chrListScroll);
            if (chr != null && chrSaved == null) GUILayout.Label("> " + chr.Name + " (new)", accentStyle);
            foreach (CharacterProject c in Characters.Items)
                if (GUILayout.Button(Tip(c.Name, "Character row"), c == chrSaved ? accentStyleButton : GUI.skin.button) && c != chrSaved)
                {
                    ConfirmLose(chrDirty, "character has", () => EditCharacter(c));
                    GUIUtility.ExitGUI();
                }
            if (Characters.Items.Count == 0) Mini("None saved yet.");
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
        }
    }
}
