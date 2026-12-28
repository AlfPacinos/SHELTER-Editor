using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Talking heads screen: the dialogue window with the head in it, acting as in the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] HeadMoodNames = { "Neutral", "Good", "Bad" }, HeadPlayNames = { "Waiting", "Speaking", "Still" };
        /// <summary>Mouths in an order as if somebody spoke.</summary>
        private static readonly int[] HeadBabble = { 6, 1, 2, 3, 2, 0, 5, 1, 4, 7, 2, 8, 3, 6, 7, 2, 0, 0, 2, 1, 5, 3, 2, 8, 1, 6, 0, 0, 0 };
        private int thdMood, thdPlay, thdBackground = -1, thdOther;
        private bool thdCompare = true;
        private readonly Queue<string> thdNext = new Queue<string>();
        private string thdShowFile = "nf1", thdShownFor = "";
        private float thdFrom;
        private Texture2D thdShown;
        private AudioClip thdClip;
        private LipFile thdLip;
        private HeadSpeech thdSpeaking;

        private void DrawHeadStage(Rect area)
        {
            GUILayout.BeginArea(area, panelStyle);
            GUILayout.BeginHorizontal();
            OneLine("As the game shows it", accentStyle);
            GUILayout.FlexibleSpace();
            if (thdTask != null) OneLine(thd.At == null && !thd.IsExample ? "Looking for the face..." : "Making the face...", accentStyle);
            else if (thdMaker != null && !thdMaker.Done) OneLine("Drawing " + thdMaker.Finished + " of " + thdMaker.Count, miniStyle);
            thdCompare = GUILayout.Toggle(thdCompare, Tip("Compare"));
            GUI.enabled = thdCompare && heads.Heads.Count > 0;
            if (GUILayout.Button(Tip("Next", "Next head of the game"))) thdOther = (thdOther + 1) % heads.Heads.Count;
            GUI.enabled = heads.Backgrounds.Count > 0;
            if (GUILayout.Button(Tip("Background", "Head background"))) NextHeadBackground();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            int mood = GUILayout.SelectionGrid(thdMood, UiTips.Tips(HeadMoodNames, "Head mood:"), 3, GUILayout.MaxWidth(210f));
            if (mood != thdMood) ChangeHeadMood(mood);
            GUILayout.Space(8f);
            int play = GUILayout.SelectionGrid(thdSpeaking != null ? -1 : thdPlay, UiTips.Tips(HeadPlayNames, "Head play:"), 3, GUILayout.MaxWidth(220f));
            if (play >= 0 && play != (thdSpeaking != null ? -1
                : thdPlay)) { StopHeadSpeech(); thdPlay = play; thdNext.Clear(); ShowHeadFile(play == 1 ? HeadLetter + "p" : HeadLetter + "f1"); }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Rect r = GUILayoutUtility.GetRect(100f, 60f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                headBudget = 4;
                bool two = thdCompare && heads.Heads.Count > 0;
                float wide = two ? (r.width - 6f) / 2f : r.width, k = Mathf.Min(wide / HeadRender.Width, r.height / HeadRender.Height);
                if (k >= 1f && k < 2f) k = Mathf.Max(1f, Mathf.Floor(k * 4f) / 4f);
                var mine = new Rect(Mathf.Round(r.x + (wide - HeadRender.Width * k) / 2f), r.y, HeadRender.Width * k, HeadRender.Height * k);
                DrawHeadWindow(mine);
                if (two)
                {
                    TalkingHeads.Entry other = heads.Heads[Mathf.Min(thdOther, heads.Heads.Count - 1)];
                    DrawHeadPicture(new Rect(mine.x + wide + 6f, mine.y, mine.width, mine.height), other.Index, thdBackground, 1);
                }
            }
            KeepTip(); GUILayout.EndArea();
        }

        private void NextHeadBackground()
        {
            int at = heads.Backgrounds.FindIndex(b => b.Index == thdBackground);
            thdBackground = at + 1 >= heads.Backgrounds.Count ? -1 : heads.Backgrounds[at + 1].Index;
        }

        private string HeadLetter { get { return HeadActs.Moods.Substring(thdMood, 1); } }

        /// <summary>The game goes from one mood to the next over the neutral one.</summary>
        private void ChangeHeadMood(int to)
        {
            string from = HeadLetter, now = HeadActs.Moods.Substring(to, 1);
            thdMood = to;
            thdNext.Clear();
            if (from != "n" && now != "n") { thdNext.Enqueue("n" + now); ShowHeadFile(from + "n"); }
            else ShowHeadFile(from + now);
        }

        private void ShowHeadFile(string file)
        {
            thdShowFile = file;
            thdFrom = Time.realtimeSinceStartup;
            if (thdMaker != null) thdMaker.Want(file);
        }

        /// <summary>The file and the picture of this moment, as the game would choose them.</summary>
        private int HeadFrame()
        {
            if (thdSpeaking != null)
            {
                if (musicPreviewSource == null || !musicPreviewSource.isPlaying) StopHeadSpeech();
                else { thdShowFile = HeadLetter + "p"; return thdLip.MouthAt(musicPreviewSource.timeSamples); }
            }
            float passed = Time.realtimeSinceStartup - thdFrom;
            bool changing = thdShowFile[1] != 'f' && thdShowFile[1] != 'p';
            int frame = (int)(passed * HeadActs.Fps), count = thdMaker.FramesOf(thdShowFile);
            if (changing)
            {
                if (frame < count) return frame;
                if (thdNext.Count > 0) { ShowHeadFile(thdNext.Dequeue()); return 0; }
                ShowHeadFile(HeadLetter + (thdPlay == 1 ? "p" : "f1"));
                return 0;
            }
            if (thdPlay == 1) { thdShowFile = HeadLetter + "p"; return HeadBabble[(int)(passed * 9f) % HeadBabble.Length]; }
            if (thdPlay == 2) return 0;
            if (frame < count) return frame;
            // Every now and then it blinks, looks aside or nods, and rests in between.
            if (passed > count / (float)HeadActs.Fps + 1.6f) ShowHeadFile(HeadLetter + "f" + (UnityEngine.Random.value < 0.5f ? 1
                : UnityEngine.Random.value < 0.5f ? 2 : 3));
            return 0;
        }

        private void DrawHeadWindow(Rect r)
        {
            DrawRect(r, new Color(0.05f, 0.05f, 0.06f));
            if (thdBackground >= 0) DrawHeadPicture(r, -1, thdBackground, 1);
            if (thdMaker == null) return;
            if (thdMaker.Error.Length > 0) { GUI.Label(r, "Could not draw the head: " + thdMaker.Error, wrapStyle); return; }
            int frame = HeadFrame();
            byte[] now = thdMaker.Picture(thdShowFile, frame);
            string key = thdMaker.Key + thdShowFile + frame;
            if (now == null) thdMaker.Want(thdShowFile);
            else if (key != thdShownFor) { thdShownFor = key; PaintHead(now); }
            if (thdShown != null) GUI.DrawTexture(r, thdShown, ScaleMode.StretchToFill, true);
        }

        private void PaintHead(byte[] picture)
        {
            if (thdShown == null)
                thdShown = new Texture2D(HeadRender.Width, HeadRender.Height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            uint[] palette = canvas.Art.PaletteArgb;
            var px = new Color32[picture.Length];
            for (int y = 0; y < HeadRender.Height; y++)
                for (int x = 0; x < HeadRender.Width; x++)
                {
                    byte i = picture[y * HeadRender.Width + x];
                    uint c = palette[i];
                    if (i != 0) px[(HeadRender.Height - 1 - y) * HeadRender.Width + x] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
            thdShown.SetPixels32(px);
            thdShown.Apply(false, false);
        }

        private void PlayHeadSpeech(HeadSpeech s)
        {
            StopHeadSpeech();
            float[] sound = HeadSound(s);
            if (sound == null) { ShowMessage("Could not play the line", "The sound is damaged. Remove the line and add the recording again."); return; }
            try { thdLip = HeadLips(s); }
            catch (Exception ex) { ShowMessage("Could not play the line", ex.Message); return; }
            PlayPreview(thdClip = NewClip(s.Name, sound));
            thdSpeaking = s;
            thdNext.Clear();
            ShowHeadFile(HeadLetter + "p");
        }

        private static AudioClip NewClip(string name, float[] sound)
        {
            AudioClip clip = AudioClip.Create(name, sound.Length, 1, LipFile.Rate, false);
            clip.SetData(sound, 0);
            return clip;
        }

        private void StopHeadSpeech()
        {
            if (thdSpeaking == null) return;
            thdSpeaking = null;
            if (musicPreviewSource != null) musicPreviewSource.Stop();
            if (thdClip != null) DestroyImmediate(thdClip);
            thdClip = null;
            ShowHeadFile(HeadLetter + "f1");
        }
    }
}
