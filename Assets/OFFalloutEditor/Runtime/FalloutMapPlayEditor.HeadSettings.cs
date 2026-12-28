using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Talking heads screen: the bar at the top, the list on the left, and the settings.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawHeadScreen()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0 && thd != null)
            {
                bool undo = e.keyCode == KeyCode.Z, redo = e.keyCode == KeyCode.Y;
                if (undo || redo) { UndoHead(redo || e.shift); e.Use(); }
            }
            if (e.type == EventType.MouseDown && GUIUtility.keyboardControl != 0)
            {
                // What was typed is a step of its own, whatever is clicked next.
                CommitHeadStep();
                GUIUtility.keyboardControl = 0;
            }
            WatchHead();
            if (e.type == EventType.Layout) FeedHead();
            DrawHeadBar();
            float top = TopBarHeight - 24f, h = UiHeight - top, listW = 190f, midW = Mathf.Clamp(UiWidth * 0.27f, 300f, 400f),
                rightX = listW + midW + 12f, rightW = UiWidth - rightX;
            GUILayout.BeginArea(new Rect(0, top, listW, h), panelStyle);
            DrawHeadList();
            KeepTip(); GUILayout.EndArea();
            if (readyTake != null)
            {
                DrawReadyPeople(new Rect(listW + 6f, top, UiWidth - listW - 6f, h));
                return;
            }
            GUILayout.BeginArea(new Rect(listW + 6f, top, thd == null ? UiWidth - listW - 6f : midW, h), panelStyle);
            fieldLabelWidth = 104f;
            if (thd == null) DrawHeadWelcome();
            else if (thdChoosing != null) DrawHeadLineChooser();
            else DrawHeadSettings();
            KeepTip(); GUILayout.EndArea();
            if (thd == null) return;
            float stageH = Mathf.Round(h * 0.5f);
            DrawHeadStage(new Rect(rightX, top, rightW, stageH));
            DrawHeadModel(new Rect(rightX, top + stageH + 6f, rightW, h - stageH - 6f));
        }

        private void DrawHeadBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back")))
            {
                if (readyTake != null) CloseReadyPeople();
                else if (thdChoosing != null) thdChoosing = null;
                else ConfirmLose(thdDirty, "talking head has", CloseHeadScreen);
                GUIUtility.ExitGUI();
            }
            Divider();
            GUI.enabled = thd != null;
            if (GUILayout.Button(Tip("Save talking head"))) { SaveHead(); GUIUtility.ExitGUI(); }
            int number = thd == null ? -1 : HeadNumber();
            if (GUILayout.Button(number >= 0 ? Tip("Update in the game...", "Update head") : Tip("Add to the game...", "Add head"), accentStyleButton)) { AskAddHead(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = thd != null && (thdUndo.CanUndo || thdTouched);
            if (GUILayout.Button(Tip("Undo", "Undo head"))) { UndoHead(false); GUIUtility.ExitGUI(); }
            GUI.enabled = thd != null && thdUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo head"))) { UndoHead(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (thd != null) OneLine(thd.Name, boldStyle);
            if (thd != null) OneLine((number >= 0 ? "head " + number + " in the game, " : "") + (thdDirty ? "unsaved" : "saved"), thdDirty ? accentStyle : miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawHeadList()
        {
            GUILayout.Label("Your talking heads", accentStyle);
            List<HeadProject> all = TalkingHeadFiles.Items;
            thdListScroll = GUILayout.BeginScrollView(thdListScroll, GUILayout.Height(Mathf.Clamp(all.Count * 30f + 34f, 100f, UiHeight * 0.42f)));
            if (thd != null && thdSaved == null) GUILayout.Label("> " + thd.Name + " (new)", accentStyle);
            foreach (HeadProject p in all)
                if (GUILayout.Button(Tip(p.Name, "Head row"), p == thdSaved ? accentStyleButton : GUI.skin.button) && p != thdSaved)
                {
                    ConfirmLose(thdDirty, "talking head has", () => EditHead(p));
                    GUIUtility.ExitGUI();
                }
            if (all.Count == 0) Mini("None saved yet. What you save with Save talking head stands here, and you can change it any time.");
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
            GUI.enabled = thd != null;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Duplicate", "Duplicate head"), GUILayout.Width(92f))) { DuplicateHead(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Delete", "Delete head"))) { DeleteHead(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Save a copy...", "Copy head"))) { ExportHead(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Load a file...", "Load head"))) { LoadHeadFile(); GUIUtility.ExitGUI(); }
            Section("Make a new one");
            if (GUILayout.Button(Tip("From a 3D model...", "Head from model"))) { NewHeadFromModel(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From a ready person...", "Head from person"))) { NewHeadFromPerson(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From the example person"))) { NewHeadFromExample(); GUIUtility.ExitGUI(); }
        }

        private void DrawHeadWelcome()
        {
            GUILayout.Label("Talking heads", accentStyle);
            Wrap("The large face in the dialogue window. Give the editor a 3D model with a head, and it makes the three moods, the blinking and the moving lips.");
            GUILayout.Space(6);
            Wrap("From a 3D model: a .glb, .fbx or .obj file with a head or a whole person. The editor finds the face by itself. No Blender and no animations are needed.");
            Wrap("From a ready person: nine people come with the editor. Click one, and it speaks a moment later.");
            Wrap("From the example person: a plain face to try things with.");
            Wrap("Later you can add recordings (.wav), and the lips follow the words.");
        }

        private void DrawHeadSettings()
        {
            HeadProject p = thd;
            thdSideScroll = GUILayout.BeginScrollView(thdSideScroll, false, true, GUIStyle.none, theme.verticalScrollbar);
            if (thdSaid.Length > 0) Wrap(thdSaid);
            Section("1. Who it is");
            p.Name = TextField("Head name", p.Name);
            GUI.enabled = HeadNumber() < 0;
            p.FileName = HeadProject.CleanName(TextField("Head file name", p.FileName), HeadProject.LongestName);
            GUI.enabled = true;
            if (p.IsExample) Mini("Made from the example person of the editor.");
            else OneLine("3D model: " + p.Source, miniStyle);
            if (GUILayout.Button(p.IsExample ? Tip("Use a 3D model...", "Other head model") : Tip("Other 3D model...", "Other head model"))) { ChangeHeadModel(); GUIUtility.ExitGUI(); }

            Section("2. The face");
            DrawHeadFaceSettings();

            Section("3. How it looks");
            p.Size = IntSlider("Head size", p.Size, 30, 120);
            p.Across = IntSlider("Head left, right", p.Across, -100, 100);
            p.Down = IntSlider("Head up, down", p.Down, -60, 80);
            p.Brightness = IntSlider("Brightness, %", p.Brightness, 30, 250);
            p.Contrast = IntSlider("Contrast, %", p.Contrast, 50, 200);
            p.Colour = IntSlider("Colour, %", p.Colour, 0, 200);
            p.Lamp = IntSlider("Lamp aside", p.Lamp, -80, 80);
            p.Soft = IntSlider("Dark side, %", p.Soft, 0, 100);
            if (GUILayout.Button(Tip("Look like the heads of the game"))) TakeUsualLook(p);

            Section("4. How it acts");
            DrawHeadActing(p);

            Section("5. What it says");
            DrawHeadSpeeches();
            GUILayout.EndScrollView();
        }

        private static void TakeUsualLook(HeadProject p)
        {
            var usual = new HeadProject();
            p.Size = usual.Size;
            p.Across = usual.Across;
            p.Down = usual.Down;
            p.Brightness = usual.Brightness;
            p.Contrast = usual.Contrast;
            p.Colour = usual.Colour;
            p.Lamp = usual.Lamp;
            p.Soft = usual.Soft;
        }

        private void DrawHeadFaceSettings()
        {
            HeadProject p = thd;
            if (!p.IsExample)
            {
                if (thdBuild != null && thdBuild.Off > 0.09f && p.Dots.Count == 0)
                    GUILayout.Label("The editor is not sure about this face. Click Show it where the face is.", accentStyle, GUILayout.ExpandWidth(true));
                if (GUILayout.Button(thdPoint > 0 ? Tip("Do not show the face", "Stop showing face")
                    : Tip("Show it where the face is"))) { if (thdPoint > 0) LeaveHeadPointing(); else StartHeadPointing(); GUIUtility.ExitGUI(); }
                GUI.enabled = p.Dots.Count > 0 || thdPoint > 0;
                if (GUILayout.Button(Tip("Find the face again"))) { LeaveHeadPointing(); p.At = null; p.ByHand = null; }
                GUI.enabled = true;
                if (thdBuild != null && thdBuild.HasShapes) p.OwnShapes = GUILayout.Toggle(p.OwnShapes, Tip("Use the model's own face moves"));
                p.Shoulders = GUILayout.Toggle(p.Shoulders, Tip("Add shoulders when there are none"));
            }
            if (p.IsExample || p.Shoulders)
            {
                GUILayout.Label(Tip("Shirt"));
                p.Shirt = GUILayout.SelectionGrid(p.Shirt, UiTips.Tips(HeadProject.ShirtNames, "Shirt:"), 3);
            }
        }

        private void LoadHeadFile()
        {
            pickerExt = HeadProject.Extension.ToUpperInvariant();
            ConfirmLose(thdDirty, "talking head has", () => StartPicker(PickerMode.OpenFile, "Load a talking head (" + HeadProject.Extension + ")", DefaultMapDir(), "", path =>
            {
                try
                {
                    HeadProject p = HeadLibrary.Read(path);
                    p.Stands.Clear();
                    StartHead(p);
                }
                catch (Exception ex) { ShowMessage("Could not load the talking head", ex.Message); }
            }));
        }

        private void ExportHead()
        {
            pickerExt = HeadProject.Extension.ToUpperInvariant();
            StartPicker(PickerMode.SaveFile, "Save a copy to share", DefaultMapDir(), Tileset.FileNameOf(thd.Name) + HeadProject.Extension, path =>
            {
                if (!path.EndsWith(HeadProject.Extension, StringComparison.OrdinalIgnoreCase)) path += HeadProject.Extension;
                try { HeadLibrary.Write(thd, path, true); thdSaid = "Saved a copy: " + path; }
                catch (Exception ex) { ShowMessage("Could not save the copy", ex.Message); }
            });
        }

        private void DuplicateHead()
        {
            HeadProject copy = HeadProject.FromState(thd.State(), thd);
            copy.Path = "";
            copy.Stands.Clear();
            copy.Name += " 2";
            copy.FileName = copy.FileName.Substring(0, Math.Min(HeadProject.LongestName - 1, copy.FileName.Length)) + "2";
            ConfirmLose(thdDirty, "talking head has", () => StartHead(copy));
        }

        private void DeleteHead()
        {
            ShowConfirm("Delete this talking head here?", "Delete " + thd.Name + " and its file? If it is in the game, it stays there, but you can no longer change it here.", () =>
            {
                try { if (thdSaved != null) TalkingHeadFiles.Delete(thdSaved); }
                catch (Exception ex) { ShowMessage("Could not delete the talking head", ex.Message); return; }
                EditHead(TalkingHeadFiles.Items.FirstOrDefault());
            });
        }
    }
}
