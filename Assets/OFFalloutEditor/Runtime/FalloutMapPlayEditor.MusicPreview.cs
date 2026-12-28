using System;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Previews an .acm music track by decoding it in C# and playing it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private AudioSource musicPreviewSource;
        private AudioClip musicPreviewClip;
        private string musicPreviewMap = "";
        private string musicPreviewStatus = "";

        private string FindMusicFile(string name)
        {
            if (string.IsNullOrEmpty(name) || gameFs == null) return null;
            foreach (string full in gameFs.MusicFolders())
            {
                if (!Directory.Exists(full)) continue;
                string p = Path.Combine(full, name + ".acm");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        private void PreviewMusic(string name)
        {
            StopMusicPreview();
            if (string.IsNullOrEmpty(name)) { musicPreviewStatus = "Pick a track first."; return; }
            string acmPath = FindMusicFile(name);
            if (acmPath == null) { musicPreviewStatus = name + " has no .acm file."; return; }
            musicPreviewStatus = "Decoding...";
            try
            {
                byte[] data = File.ReadAllBytes(acmPath);
                if (!AcmDecoder.TryDecode(data, out float[] samples, out int ch, out int sr))
                {
                    musicPreviewStatus = "Decode failed.";
                    return;
                }
                int frames = samples.Length / ch;
                musicPreviewClip = AudioClip.Create(Path.GetFileNameWithoutExtension(acmPath), frames, ch, sr, false);
                musicPreviewClip.SetData(samples, 0);
            }
            catch (Exception ex) { musicPreviewStatus = "Decode failed: " + ex.Message; return; }
            if (musicPreviewClip == null) return;
            PlayPreview(musicPreviewClip);
            musicPreviewMap = map != null ? map.Name : "";
            musicPreviewStatus = "Playing " + name;
        }

        private void PlayPreview(AudioClip clip)
        {
            if (musicPreviewSource == null)
            {
                var go = new GameObject("AcmPreview") { hideFlags = HideFlags.HideAndDontSave };
                musicPreviewSource = go.AddComponent<AudioSource>();
                musicPreviewSource.spatialBlend = 0f;
                // Without a listener in the scene Unity plays everything silently.
                if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            }
            musicPreviewSource.clip = clip;
            musicPreviewSource.Play();
        }

        private void StopMusicPreview()
        {
            if (musicPreviewSource != null) musicPreviewSource.Stop();
            if (musicPreviewClip != null) { UnityEngine.Object.DestroyImmediate(musicPreviewClip); musicPreviewClip = null; }
            musicPreviewMap = "";
            musicPreviewStatus = "";
        }
    }
}