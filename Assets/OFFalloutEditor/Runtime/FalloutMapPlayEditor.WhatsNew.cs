using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace OFFalloutEditor
{
    /// <summary>What's new: the published versions of the editor and what each brought, loaded from GitHub when the screen is opened.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string ReleasesUrl = "https://api.github.com/repos/AlfPacinos/SHELTER-Editor/releases?per_page=30";
        private bool whatsNewOpen, whatsNewLoading, whatsNewToIntro;
        private string whatsNewError = "";
        private List<ReleaseNote> whatsNewItems = new List<ReleaseNote>();
        private Vector2 whatsNewScroll;
        private int whatsNewAsked;

        // The names are those of GitHub's answer.
        [Serializable] public sealed class ReleaseNote { public string name = "", published_at = "", body = ""; public bool draft; }
        [Serializable] private sealed class ReleaseList { public List<ReleaseNote> items = new List<ReleaseNote>(); }

        private void OpenWhatsNew(bool fromIntro = false)
        {
            whatsNewToIntro = fromIntro;
            whatsNewOpen = true;
            LoadWhatsNew();
        }

        private void LoadWhatsNew()
        {
            whatsNewItems.Clear();
            whatsNewError = "";
            whatsNewLoading = true;
            StartCoroutine(FetchWhatsNew(++whatsNewAsked));
        }

        private IEnumerator FetchWhatsNew(int asked)
        {
            using (UnityWebRequest req = UnityWebRequest.Get(ReleasesUrl))
            {
                req.timeout = 20;
                req.SetRequestHeader("User-Agent", "SHELTER-Editor");
                yield return req.SendWebRequest();
                // An older answer that comes late does not mix with a newer one.
                if (asked != whatsNewAsked) yield break;
                whatsNewLoading = false;
                if (req.result != UnityWebRequest.Result.Success) { whatsNewError = req.error; yield break; }
                try { whatsNewItems = ReadReleases(req.downloadHandler.text); }
                catch (Exception e) { whatsNewError = e.Message; }
            }
        }

        public static List<ReleaseNote> ReadReleases(string json)
        {
            ReleaseList list = JsonUtility.FromJson<ReleaseList>("{\"items\":" + json + "}");
            return list.items.Where(r => !r.draft).ToList();
        }

        /// <summary>The marks of GitHub's text out, so it reads well as plain text.</summary>
        public static string PlainNotes(string body)
        {
            return string.Join("\n", (body ?? "").Replace("\r", "").Replace("**", "").Replace("`", "").Split('\n')
                .Select(l => l.StartsWith("- ", StringComparison.Ordinal) ? "\u2022 " + l.Substring(2) : l.TrimStart('#', ' '))).Trim();
        }

        private void DrawWhatsNew()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back")))
            {
                whatsNewOpen = false;
                if (whatsNewToIntro) OpenIntro();
                GUIUtility.ExitGUI();
            }
            Divider();
            OneLine("What's new", accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Reload"))) { LoadWhatsNew(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top), panelStyle);
            whatsNewScroll = GUILayout.BeginScrollView(whatsNewScroll);
            if (whatsNewLoading) Wrap("Loading from GitHub...");
            else if (whatsNewError.Length > 0) Wrap("Could not load it: " + whatsNewError + "\nThis screen needs the internet. Click Reload to try again.");
            else if (whatsNewItems.Count == 0) Wrap("Nothing found.");
            foreach (ReleaseNote r in whatsNewItems)
            {
                Section(r.name + (r.published_at.Length >= 10 ? "  -  " + r.published_at.Substring(0, 10) : ""));
                Wrap(PlainNotes(r.body));
                GUILayout.Space(10);
            }
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }
    }
}
