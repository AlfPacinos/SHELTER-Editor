using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A character from a 3D model: opens the model, keeps its settings, and makes the moves. The settings are part of the
    /// character, so its Undo works here too.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool modelOpen;
        private ModelFile modelFile;
        /// <summary>The model that is in memory, and the settings the shown body was made with.</summary>
        private string modelFileId = "", modelBodyKey = "";
        private ModelBody modelBody;
        private ModelMaker modelMaker;
        private Vector2 modelScroll;
        private int modelsMade;

        private void NewCharacterFromModel()
        {
            ConfirmLose(chrDirty, "character has", () =>
            {
                pickerExt = ".GLB";
                StartPicker(PickerMode.OpenFile, "Choose a 3D model of a person (.glb)", DefaultMapDir(), "", path =>
                {
                    PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                    ReadModel(() => File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path), true);
                });
            });
        }

        private void NewCharacterFromExample()
        {
            ConfirmLose(chrDirty, "character has", () => ReadModel(() => Resources.Load<TextAsset>("ExampleBody").bytes, "Example", true));
        }

        private void ChangeModel()
        {
            pickerExt = ".GLB";
            StartPicker(PickerMode.OpenFile, "Choose another 3D model (.glb)", DefaultMapDir(), "", path => ReadModel(() => File.ReadAllBytes(path),
                Path.GetFileNameWithoutExtension(path), false));
        }

        private void ReadModel(Func<byte[]> read, string name, bool fresh)
        {
            try
            {
                byte[] glb = read();
                ModelFile file = ModelMaker.Read(glb);
                CharacterProject p = fresh ? new CharacterProject { Name = name, ArtName = CharacterProject.ArtNameFor(0, name) } : chr;
                ModelSetup m = p.Model;
                m.Model = p.Keep(glb);
                m.Source = name;
                m.Turns = 0;
                m.StandUp(file);
                m.OwnBones = true;
                m.Joints.Clear();
                if (fresh) StartCharacter(p);
                modelFile = file;
                modelFileId = m.Model;
                OpenModel();
                if (file.Warnings.Count > 0) ShowMessage("The model opened, but", string.Join("\n", file.Warnings));
            }
            catch (Exception ex) { ShowMessage("Could not open the model", ex.Message); }
        }

        private void OpenModel()
        {
            GUIUtility.keyboardControl = 0;
            CommitCharacterStep();
            modelBodyKey = "";
            modelBody = null;
            modelOpen = true;
            chrCode = "aa";
            ForgetModelPictures();
        }

        /// <summary>Back to the character. What was set stays with it.</summary>
        private void CloseModel()
        {
            if (modelMaker != null) { modelMaker.Stop(); modelMaker = null; }
            modelOpen = false;
            modelBody = null;
            modelFile = null;
            modelFileId = "";
            ForgetModelPictures();
            RestartPreview();
        }

        /// <summary>Between frames: reads the model again after Undo, and attaches the body after a change.</summary>
        private void BuildModel()
        {
            ModelSetup m = chr == null ? null : chr.Model;
            if (chr == null || m.Model.Length == 0 || chr.Bytes(m.Model) == null) { CloseModel(); return; }
            if (modelFileId != m.Model)
            {
                try { modelFile = ModelMaker.Read(chr.Bytes(m.Model)); }
                catch (Exception ex) { CloseModel(); ShowMessage("Could not open the model", ex.Message); return; }
                modelFileId = m.Model;
                modelBodyKey = "";
            }
            // While a joint is dragged only its dot moves; attaching a body takes a moment.
            if (modelBodyKey != m.BodyKey() && (GUIUtility.hotControl == 0 || modelBody == null))
            {
                modelBodyKey = m.BodyKey();
                try { modelBody = m.Body(modelFile); }
                catch (Exception ex) { CloseModel(); ShowMessage("Could not use the model", ex.Message); return; }
                modelFrontFor = "";
            }
            if (modelMaker != null && modelMaker.Done) FinishModel();
            FeedModelPreview();
        }

        private void MakeModelMoves()
        {
            if (modelBody == null || modelMaker != null) return;
            if (!modelBody.Stands) { ShowMessage("The model does not stand", ModelLies()); return; }
            modelMaker = new ModelMaker(chr.Model.Body(modelFile), chr.Model, canvas.Art.PaletteArgb, chr.Model.Codes());
        }

        private void FinishModel()
        {
            ModelMaker done = modelMaker;
            modelMaker = null;
            if (done.Error.Length > 0) { ShowMessage("Could not make the moves", done.Error); return; }
            CommitCharacterStep();
            // One step back is enough: every set of moves takes some 20 MB.
            if (chr.Model.Made.Count > 0) chrUndo = new SnapshotUndo<string>(s => s);
            int n = done.Put(chr);
            DropUnusedPictures();
            modelsMade++;
            if (chr.Like == 0) ChooseModelLike();
            CloseModel();
            chrBuildAt = 0f;
            chrSaid = n + " moves made from the model. Now say who it is, then click Add to the game...";
        }

        /// <summary>Forgets files that neither a character nor a step of Undo uses any more.</summary>
        private void DropUnusedPictures()
        {
            if (chr == null) return;
            var states = new List<string> { chr.State(), chrState };
            foreach (CharacterProject c in Characters.Items.Append(chrSaved).Where(c => c != null && c.Data == chr.Data)) states.Add(c.State());
            foreach (string id in chr.Data.Keys.ToList()) if (!states.Any(s => s.Contains(id)) && !chrUndo.Any(s => s.Contains(id))) chr.Data.Remove(id);
        }

        /// <summary>A new character needs somebody to behave like. A plain person of the game is a good start; the user can change it.</summary>
        private void ChooseModelLike()
        {
            string start = chr.Sort == 1 ? "hf" : "hm";
            ProtoInfo like = protos.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && CritterArtName(p.Fid).StartsWith(start));
            if (like != null) chr.Like = like.Pid;
        }

        private void DrawModelScreen()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to character", "Leave model"))) { CloseModel(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = modelMaker == null;
            if (GUILayout.Button(Tip("Make the moves"), accentStyleButton)) { MakeModelMoves(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Other model..."))) { ChangeModel(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = modelMaker == null && (chrUndo.CanUndo || chrTouched);
            if (GUILayout.Button(Tip("Undo", "Undo character"))) { UndoCharacter(false); GUIUtility.ExitGUI(); }
            GUI.enabled = modelMaker == null && chrUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo character"))) { UndoCharacter(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (modelMaker != null)
            {
                GUILayout.Label("Making the moves: " + modelMaker.Finished + " of " + modelMaker.Codes.Count, accentStyle);
                if (GUILayout.Button(Tip("Stop", "Stop model"))) { modelMaker.Stop(); modelMaker = null; GUIUtility.ExitGUI(); }
            }
            else OneLine(chr.Model.Source + ", " 
                + (modelFile.Triangles.Length / 3).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " triangles", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, h = UiHeight - top, side = Mathf.Clamp(UiWidth * 0.24f, 270f, 340f), rest = UiWidth - side - 12f,
                views = Mathf.Round(rest * 0.6f);
            GUI.enabled = modelMaker == null;
            GUILayout.BeginArea(new Rect(0, top, side, h), panelStyle);
            fieldLabelWidth = 96f;
            DrawModelSettings();
            KeepTip(); GUILayout.EndArea();
            DrawModelViews(new Rect(side + 6f, top, views, h));
            DrawModelPreview(new Rect(side + views + 12f, top, rest - views, h));
            GUI.enabled = true;
        }

        private void DrawModelSettings()
        {
            ModelSetup m = chr.Model;
            modelScroll = GUILayout.BeginScrollView(modelScroll, false, true, GUIStyle.none, theme.verticalScrollbar);
            Section("1. How it stands");
            Mini("In the left picture the model has to look at you, with its feet down.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Turn it", "Turn model"))) { m.Turns = (m.Turns + 1) % 4; m.Joints.Clear(); }
            bool lying = GUILayout.Toggle(m.Lying, Tip("It lies down", "Model lies"));
            if (lying != m.Lying) { m.Lying = lying; m.Upright = false; m.Joints.Clear(); }
            GUILayout.EndHorizontal();
            bool over = GUILayout.Toggle(m.Over, Tip("It stands on its head", "Model over"));
            if (over != m.Over) { m.Over = over; m.Upright = false; m.Joints.Clear(); }

            if (!modelBody.Stands)
            {
                GUILayout.Label(ModelLies(), accentStyle, GUILayout.ExpandWidth(true));
                if (GUILayout.Button(Tip("It does stand"))) m.Upright = true;
            }

            Section("2. Its joints");
            if (modelBody.Stands) Wrap(modelBody.OwnSkeleton && m.Joints.Count == 0 ? "The model has a skeleton, and the editor knows its bones. There is nothing to do here."
                : "Each dot has to sit in the middle of its joint. Drag the ones that are wrong, in both pictures.");
            modelTwins = GUILayout.Toggle(modelTwins, Tip("Move left and right together"));
            GUI.enabled = modelMaker == null && m.Joints.Count > 0;
            if (GUILayout.Button(Tip("Find the joints again"))) m.Joints.Clear();
            GUI.enabled = modelMaker == null;
            if (modelBody.OwnSkeleton) m.OwnBones = !GUILayout.Toggle(!m.OwnBones, Tip("Attach the body anew"));

            Section("3. How it looks");
            m.Height = IntSlider("Height, pixels", m.Height, 30, 90);
            m.Brightness = IntSlider("Brightness, %", m.Brightness, 50, 250);
            m.Contrast = IntSlider("Contrast, %", m.Contrast, 50, 200);
            m.Colour = IntSlider("Colour, %", m.Colour, 0, 200);
            m.Shadow = GUILayout.Toggle(m.Shadow, Tip("Shadow on the ground"));

            Section("4. How it moves");
            int moves = GUILayout.SelectionGrid(m.Moves, UiTips.Tips(ModelMoveNames, "Model moves:"), 3);
            if (moves != m.Moves) TakeModelMoves(moves);

            Section("5. Weapons it can use");
            for (int i = 0; i < ModelWeapon.Letters.Length; i++)
            {
                char w = ModelWeapon.Letters[i];
                bool on = m.Weapons.IndexOf(w) >= 0, now = GUILayout.Toggle(on, Tip(WeaponName(w), "Model weapon"));
                if (now != on) m.Weapons = new string(ModelWeapon.Letters.Where(c => c == w ? now : m.Weapons.IndexOf(c) >= 0).ToArray());
            }
            Mini(m.Codes().Count + " moves. The game shows a plain fall for the bloody deaths, which are not made here.");
            GUILayout.EndScrollView();
        }

        /// <summary>What to click when the model does not stand.</summary>
        private string ModelLies()
        {
            ModelSetup m = chr.Model;
            string untick = m.Lying ? "It lies down" : m.Over ? "It stands on its head" : "";
            return "The model does not stand on its feet now. " + (untick.Length > 0 ? "Untick " + untick + "." : "Tick It lies down or It stands on its head.");
        }

        private static readonly string[] ModelMoveNames = { "Like a man", "Like a woman", "Other" };

        /// <summary>A new character with a woman's moves is a woman, until the user says something else.</summary>
        private void TakeModelMoves(int moves)
        {
            chr.Model.Moves = moves;
            if (moves > 1 || chr.Sort > 1 || chrStanding != CharacterImport.Standing.New) return;
            chr.Sort = moves;
            chr.ArtName = CharacterProject.ArtNameFor(moves, ArtTail());
        }

        private static string WeaponName(char w)
        {
            string name = CritterCodes.Find(w + "a").Group.Substring(CritterCodes.Weapon.Length).Trim();
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }
    }
}
