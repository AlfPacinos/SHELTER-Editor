using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Talking heads screen: recorded lines, the lips to them, and writing the head into the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>The recording whose line of a dialogue is being chosen.</summary>
        private HeadSpeech thdChoosing;
        private DialogueDocument thdLines;
        private string thdLineSearch = "";
        private Vector2 thdLineScroll;
        private readonly Dictionary<string, LipFile> thdLips = new Dictionary<string, LipFile>();
        private readonly Dictionary<string, float[]> thdSounds = new Dictionary<string, float[]>();
        private int thdNumber = -1;
        private (GameFileSystem, HeadProject, int, int) thdNumberFor;

        /// <summary>Its number in the open game, -1 when it is not in there.</summary>
        private int HeadNumber()
        {
            var now = (gameFs, thd, thd.Stands.Count, headsMade);
            if (now != thdNumberFor) { thdNumberFor = now; thdNumber = HeadImport.NumberIn(gameFs, thd); }
            return thdNumber;
        }

        private void DrawHeadSpeeches()
        {
            Mini("Recordings of a voice, for the lines of a dialogue. The lips follow the words. Without any, the head just looks at the player.");
            HeadSpeech gone = null;
            foreach (HeadSpeech s in thd.Speeches)
            {
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                bool on = thdSpeaking == s;
                if (GUILayout.Button(on ? Tip("Stop", "Stop head line")
                    : Tip("Play", "Play head line"), GUILayout.Width(56f))) { if (on) StopHeadSpeech(); else PlayHeadSpeech(s); GUIUtility.ExitGUI(); }
                OneLine(s.Dialogue.Length > 0 ? s.Dialogue + ", line " + s.Line : "No line of a dialogue yet", miniStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("x", "Remove head line"), GUILayout.Width(26f))) gone = s;
                GUILayout.EndHorizontal();
                s.Name = HeadProject.CleanName(TextField("Sound name", s.Name), HeadProject.LongestSound);
                GUILayout.Label(Tip("Words that are said"));
                s.Words = TextBox("thdwords" + thd.Speeches.IndexOf(s), s.Words, 40f);
                float[] sound = HeadSound(s);
                float seconds = sound == null ? 0f : sound.Length / (float)LipFile.Rate;
                if (s.Words.Length > 24f * seconds + 12f) Mini("These are many words for " + seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " seconds. Are they the right ones?");
                if (GUILayout.Button(Tip("Choose its line..."))) { thdChoosing = s; thdLineSearch = ""; ReadHeadLines(s.Dialogue); GUIUtility.ExitGUI(); }
                GUILayout.EndVertical();
            }
            if (gone != null) { if (thdSpeaking == gone) StopHeadSpeech(); thd.Speeches.Remove(gone); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Add a recording (.wav)..."))) { AddHeadSpeech(); GUIUtility.ExitGUI(); }
        }

        private void AddHeadSpeech()
        {
            pickerExt = ".WAV";
            StartPicker(PickerMode.OpenFile, "Choose a recording of one line (.wav)", DefaultMapDir(), "", path =>
            {
                try
                {
                    byte[] acm = AcmWriter.Write(WaveSound.SpeechFromWav(File.ReadAllBytes(path)));
                    PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                    var s = new HeadSpeech { Name = thd.FreeSound(Path.GetFileNameWithoutExtension(path)), Sound = thd.Keep(acm) };
                    thd.Speeches.Add(s);
                    thdSaid = "Recording " + s.Name + " added at the bottom. Choose its line, then click Play.";
                }
                catch (Exception ex) { ShowMessage("Could not read the recording", ex.Message); }
            });
        }

        private float[] HeadSound(HeadSpeech s)
        {
            if (thdSounds.TryGetValue(s.Sound, out float[] known)) return known;
            byte[] acm = thd.Bytes(s.Sound);
            bool good = acm != null && AcmDecoder.TryDecode(acm, out known, out _, out int rate) && rate == LipFile.Rate;
            return thdSounds[s.Sound] = good ? known : null;
        }

        private LipFile HeadLips(HeadSpeech s)
        {
            string key = s.Sound + "|" + s.Words;
            if (!thdLips.TryGetValue(key, out LipFile lip))
            {
                float[] sound = HeadSound(s);
                if (sound == null) throw new InvalidDataException("The sound " + s.Name + " is damaged. Remove it and add the recording again.");
                thdLips[key] = lip = LipSync.Make("line", sound, s.Words);
            }
            return lip;
        }

        private void ReadHeadLines(string file)
        {
            thdLineScroll = Vector2.zero;
            byte[] data = file.Length == 0 ? null : gameFs.ReadFile(DialogueDocument.Folder + "/" + file.ToLowerInvariant());
            thdLines = data == null ? null : DialogueDocument.Read(file, data);
        }

        /// <summary>In the place of the settings: first the dialogue, then the line of it.</summary>
        private void DrawHeadLineChooser()
        {
            GUILayout.Label("Which line does " + thdChoosing.Name + " say?", accentStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Back to the head"))) { thdChoosing = null; GUIUtility.ExitGUI(); }
            if (thdLines != null && GUILayout.Button(Tip("Other dialogue"))) { thdLines = null; thdLineSearch = ""; }
            GUILayout.EndHorizontal();
            thdLineSearch = TextField(thdLines == null ? "Find dialogue" : "Find line", thdLineSearch);
            string find = thdLineSearch.Trim();
            thdLineScroll = GUILayout.BeginScrollView(thdLineScroll, GUILayout.ExpandHeight(true));
            if (thdLines == null)
            {
                List<string> names = dialogueNames.Where(n => find.Length == 0 || n.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                foreach (string n in names.Take(150))
                    if (GUILayout.Button(Tip(n, "Head dialogue"))) { ReadHeadLines(n); thdLineSearch = ""; GUIUtility.ExitGUI(); }
                if (names.Count > 150) Mini("And " + (names.Count - 150) + " more. Type a part of the name.");
                if (names.Count == 0) Mini("No dialogue has that name. A dialogue of your own is listed after you put it in the game.");
            }
            else
            {
                Mini(thdLines.Name + ": click the line this recording says.");
                List<DialogueEntry> shown = thdLines.Entries.Where(e => e.Text.Trim().Length > 0 && (find.Length == 0
                    || e.Id.ToString() == find || e.Text.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
                foreach (DialogueEntry e in shown.Take(200))
                    if (GUILayout.Button(new GUIContent(e.Id + "  " + e.Text, UiTips.Text["Head line row"]), WrappedButton())) { TakeHeadLine(e); GUIUtility.ExitGUI(); }
                if (shown.Count > 200) Mini("And " + (shown.Count - 200) + " more. Type a part of the words.");
            }
            GUILayout.EndScrollView();
        }

        private static GUIStyle WrappedButton() { return new GUIStyle(GUI.skin.button) { wordWrap = true, alignment = TextAnchor.MiddleLeft }; }

        private void TakeHeadLine(DialogueEntry e)
        {
            thdChoosing.Dialogue = thdLines.Name;
            thdChoosing.Line = e.Id;
            thdChoosing.Text = e.Text;
            // The words of the dialogue are those that are said, unless the user typed others.
            string text = e.Text.Trim();
            if (thdChoosing.Words.Trim().Length == 0) thdChoosing.Words = text;
            else if (thdChoosing.Words.Trim() != text)
            {
                HeadSpeech s = thdChoosing;
                ShowConfirm("Take the words of the dialogue?", "The line says:\n" + text + "\n\nYou typed other words. Replace them?", () => s.Words = text);
            }
            thdChoosing = null;
        }

        /// <summary>The dialogue files that name a sound of this head, or did.</summary>
        private List<string> HeadTalks()
        {
            return thd.Speeches.Select(s => s.Dialogue).Concat(thd.Stands.SelectMany(s => s.Voices).Select(v => Path.GetFileName(v.Split(' ')[0])))
                .Where(n => n.Length > 0).ToList();
        }

        private void AskAddHead()
        {
            CommitHeadStep();
            StopHeadSpeech();
            LeaveHeadPointing();
            List<string> problems = HeadImport.Problems(gameFs, thd);
            if (dialogueDoc != null && TextLinesUnsaved() && HeadTalks().Contains(dialogueDoc.Name, StringComparer.OrdinalIgnoreCase))
                problems.Add("The dialogue " + dialogueDoc.Name + " is open with changes. Save it first.");
            if (thdFailed == thd.FaceKey()) problems.Add("The model of this head could not be used. Choose another one.");
            else if (thdTask != null || thdMaker == null || !thdMaker.Done || thdBuild == null || thdBuild.Key != thd.FaceKey()
                || thdMaker.Key != thdBuild.Key + "|" + thd.LookKey())
                problems.Add("The pictures are still being drawn. Wait until Drawing... at the top right is gone.");
            else if (thdMaker.Error.Length > 0) problems.Add("The pictures could not be drawn: " + thdMaker.Error);
            if (problems.Count > 0) { ShowMessage("Not ready yet", string.Join("\n", problems)); return; }
            bool update = HeadNumber() >= 0;
            int lines = thd.Speeches.Count, placed = thd.Speeches.Count(s => s.Dialogue.Length > 0);
            string text = "Close the game first.\n\nThis writes into " + gameFs.WriteFolder + ":\n- its 16 pictures: art\\heads\\" + HeadImport.NameIn(gameFs, thd) + "*.frm\n"
                + (update ? "Its number stays, so dialogues that use it stay right.\n" : "- one line at the end of art\\heads\\heads.lst\n")
                + (lines > 0 ? "- " + lines + (lines == 1 ? " recording" : " recordings") + " in sound\\speech\\" + HeadImport.NameIn(gameFs, thd) + "\n" : "")
                + (placed > 0 ? "- the names of the sounds in the dialogue files. Their words stay as they are\n" : "")
                + "Changed lists and dialogue files are kept as .bak, .bak.2 and so on (up to 5 copies).";
            ShowConfirm(update ? "Update " + thd.Name + " in the game?" : "Add " + thd.Name + " to the game?", text, AddHead);
        }

        private void AddHead()
        {
            int number;
            try { number = HeadImport.Write(gameFs, thd, thdMaker.Frms(), HeadLips); }
            catch (Exception ex)
            {
                ShowMessage("The talking head was not added", ex.Message + "\n\nClose the game if it is running, then try again.");
                return;
            }
            headsMade++;
            bool saved = SaveHead();
            string trouble = saved ? "" : pendingModalMessage + "\nKeep it open and save it again. Without that you cannot update it later.\n\n";
            string name = thd.Name;
            ReloadGameFolder();
            // The dialogue on screen may be one that names a sound now.
            if (dialogueDoc != null && !TextLinesUnsaved() && HeadTalks().Contains(dialogueDoc.Name,
                StringComparer.OrdinalIgnoreCase)) OpenDialogue(dialogueDoc.Name);
            headsFor = null;
            LoadHeads();
            string voices = thd.Speeches.Any(s => s.Dialogue.Length == 0) ? "\n\nRecordings without a line are in the game too, but nobody says them. Click Choose its line... for each." : "";
            ShowMessage(name + " is in the game", trouble + "It is head number " + number + ". Open a dialogue in the story editor, click Choose head... and take it, then put the dialogue in the game."
                + " For somebody of the game, select the critter on the map: Talking head in the Objects tab." + voices);
        }
    }
}
