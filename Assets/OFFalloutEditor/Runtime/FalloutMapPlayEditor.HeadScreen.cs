using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Talking heads screen: a head for the dialogue window from a 3D model. This part keeps the list, saving, Undo, and starts
    /// the work in the background.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool headScreenOpen;
        private HeadLibrary thdLib;
        /// <summary>The copy being edited, and the saved one it came from.</summary>
        private HeadProject thd, thdSaved;
        private bool thdDirty, thdTouched;
        private string thdState = "", thdSeen = "", thdSaid = "";
        private SnapshotUndo<string> thdUndo = new SnapshotUndo<string>(s => s);
        private ModelFile thdFile;
        private string thdFileId = "", thdFailed = "";
        private HeadBuild thdBuild;
        private System.Threading.Tasks.Task<HeadBuild> thdTask;
        private HeadMaker thdMaker;
        private float thdMakerAt;
        private Vector2 thdListScroll, thdSideScroll;
        private int headsMade;

        private HeadLibrary TalkingHeadFiles { get { return thdLib ?? (thdLib = new HeadLibrary(Path.Combine(Application.persistentDataPath, "TalkingHeads"))); } }

        private void OpenHeadScreen()
        {
            if (gameFs == null || canvas.Art == null) { ShowMessage("Load the game folder first", "A talking head needs the colours of the game. Choose your Fallout folder first."); return; }
            if (gameFs.IsFallout1) { ShowMessage("Fallout 2 only", "New talking heads can only be added to Fallout 2."); return; }
            headScreenOpen = true;
            LoadHeads();
            if (thd == null && TalkingHeadFiles.Items.Count > 0) EditHead(TalkingHeadFiles.Items[0]);
            if (TalkingHeadFiles.Problems.Count == 0) return;
            ShowMessage("Some talking heads could not be read", string.Join("\n", TalkingHeadFiles.Problems));
            TalkingHeadFiles.Problems.Clear();
        }

        private void EditHead(HeadProject saved)
        {
            thdSaved = saved;
            thdState = thdSeen = saved == null ? "" : saved.State();
            thd = saved == null ? null : HeadProject.FromState(thdState, saved);
            thdUndo = new SnapshotUndo<string>(s => s);
            thdDirty = thdTouched = false;
            thdSaid = "";
            thdFile = null;
            thdFileId = thdFailed = "";
            thdBuild = null;
            thdTask = null;
            thdChoosing = null;
            LeaveHeadPointing();
            StopHeadSpeech();
            ForgetHeadMaker();
        }

        private void StartHead(HeadProject p)
        {
            EditHead(p);
            thdSaved = null;
            thdDirty = true;
        }

        private void NewHeadFromModel()
        {
            ConfirmLose(thdDirty, "talking head has", () => PickHeadModel("Choose a 3D model with a head (.glb)", (glb, file, name) =>
            {
                var p = new HeadProject { Name = name, Source = name, FileName = HeadProject.CleanName(name, HeadProject.LongestName) };
                p.Model = p.Keep(glb);
                StartHead(p);
                thdFile = file;
                thdFileId = p.Model;
            }));
        }

        private void NewHeadFromExample()
        {
            ConfirmLose(thdDirty, "talking head has", () => StartHead(new HeadProject { Name = "Example", FileName = "exmpl" }));
        }

        private void ChangeHeadModel()
        {
            PickHeadModel("Choose another 3D model (.glb)", (glb, file, name) =>
            {
                CommitHeadStep();
                thd.Model = thd.Keep(glb);
                thd.Source = name;
                thd.At = null;
                thd.ByHand = null;
                thdFile = file;
                thdFileId = thd.Model;
                LeaveHeadPointing();
            });
        }

        private void PickHeadModel(string title, Action<byte[], ModelFile, string> take)
        {
            pickerExt = ".GLB";
            StartPicker(PickerMode.OpenFile, title, DefaultMapDir(), "", path =>
            {
                try
                {
                    byte[] glb = File.ReadAllBytes(path);
                    ModelFile file = ModelMaker.Read(glb);
                    PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                    take(glb, file, Path.GetFileNameWithoutExtension(path));
                    if (file.Warnings.Count > 0) ShowMessage("The model opened, but", string.Join("\n", file.Warnings));
                }
                catch (Exception ex) { ShowMessage("Could not open the model", ex.Message); }
            });
        }

        /// <summary>Finds changes by comparing the settings, so no button or field has to report its own.</summary>
        private void WatchHead()
        {
            if (thd == null) return;
            string now = thd.State();
            if (now != thdSeen) { thdSeen = now; thdTouched = thdDirty = true; }
            if (Event.current.type == EventType.Repaint && GUIUtility.hotControl == 0 && GUIUtility.keyboardControl == 0) CommitHeadStep();
        }

        private void CommitHeadStep()
        {
            if (!thdTouched || thd == null) return;
            thdTouched = false;
            string now = thd.State();
            if (now == thdState) return;
            thdUndo.Push(thdState);
            thdState = thdSeen = now;
        }

        private void UndoHead(bool redo)
        {
            CommitHeadStep();
            string back = redo ? thdUndo.Redo(thdState) : thdUndo.Undo(thdState);
            if (back == null) return;
            // Undo never goes back over what is in the game: its files are written.
            List<HeadStand> stands = thd.Stands;
            thd = HeadProject.FromState(back, thd);
            thd.Stands = stands;
            thdState = thdSeen = thd.State();
            thdDirty = true;
            thdFailed = "";
            thdChoosing = null;
            GUIUtility.keyboardControl = 0;
            LeaveHeadPointing();
            StopHeadSpeech();
        }

        private bool SaveHead()
        {
            CommitHeadStep();
            thd.Name = thd.Name.Trim();
            if (thd.Name.Length == 0) thd.Name = "Unnamed";
            try
            {
                HeadProject copy = HeadProject.FromState(thd.State(), thd);
                TalkingHeadFiles.Save(copy, thdSaved);
                thdSaved = copy;
                thd.Path = copy.Path;
                thdState = thdSeen = thd.State();
                thdDirty = thdTouched = false;
                thdSaid = "Saved. It stands under Your talking heads.";
                return true;
            }
            catch (Exception ex) { ShowMessage("Could not save the talking head", ex.Message); return false; }
        }

        /// <summary>Between frames: takes finished work from the background and starts the next.</summary>
        private void FeedHead()
        {
            if (thd == null) return;
            if (thdTask != null && thdTask.IsCompleted) TakeHeadBuild();
            if (!thd.IsExample && thdFileId != thd.Model)
            {
                thdFileId = thd.Model;
                try { thdFile = ModelMaker.Read(thd.Bytes(thd.Model)); }
                catch (Exception ex) { thdFile = null; thdFailed = thd.FaceKey(); ShowMessage("Could not open the model", ex.Message); }
            }
            string key = thd.FaceKey();
            bool busy = GUIUtility.hotControl != 0;
            if (thdTask == null && !busy && thdPoint == 0 && key != thdFailed && (thd.IsExample || thdFile != null) && (thdBuild == null
                || thdBuild.Key != key))
                thdTask = HeadBuild.Start(thd, thd.IsExample ? null : thdFile);
            if (thdBuild == null) return;
            string want = thdBuild.Key + "|" + thd.LookKey();
            if (thdMaker != null && thdMaker.Key == want) return;
            // While a slider is dragged every picture gets its time to appear.
            if (busy && thdMaker != null && (Time.realtimeSinceStartup < thdMakerAt + 0.12f || thdMaker.Finished < 1)) return;
            if (thdMaker != null) thdMaker.Stop();
            thdMakerAt = Time.realtimeSinceStartup;
            thdMaker = new HeadMaker(thdBuild.Head, thd, canvas.Art.PaletteArgb, want, thdShowFile);
        }

        private void TakeHeadBuild()
        {
            System.Threading.Tasks.Task<HeadBuild> done = thdTask;
            thdTask = null;
            if (done.IsFaulted)
            {
                thdFailed = thd.FaceKey();
                Debug.LogWarning(done.Exception);
                ShowMessage("Could not use the model", "The editor could not make a face from this model: " + done.Exception.GetBaseException().Message);
                return;
            }
            HeadBuild b = done.Result;
            if (thd.At == null && !thd.IsExample && b.Key == thd.FaceKey())
            {
                // Finding the face is no step of the user.
                thd.At = b.Place;
                b.Key = thd.FaceKey();
                string now = thd.State();
                if (!thdTouched) thdState = now;
                thdSeen = now;
            }
            if (b.Key == thd.FaceKey() || thdBuild == null) { thdBuild = b; thdModelFor = ""; }
        }

        private void ForgetHeadMaker()
        {
            if (thdMaker != null) thdMaker.Stop();
            thdMaker = null;
            thdShownFor = thdModelFor = "";
        }

        private void CloseHeadScreen()
        {
            StopHeadSpeech();
            LeaveHeadPointing();
            ForgetHeadMaker();
            thdChoosing = null;
            headScreenOpen = false;
            if (thdDirty) EditHead(null);
            foreach (Texture2D t in new[] { thdShown, thdModel }) if (t != null) DestroyImmediate(t);
            thdShown = thdModel = null;
        }
    }
}
