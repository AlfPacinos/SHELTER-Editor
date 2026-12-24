using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace OFFalloutEditor
{
    /// <summary>What's New: the update history of the editor, loaded from GitHub.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool whatsNewOpen;
        private bool whatsNewLoading;
        private string whatsNewError = "";
        private List<WhatsNewItem> whatsNewItems = new List<WhatsNewItem>();
        private Vector2 whatsNewScroll;

        [Serializable]
        private class WhatsNewItem { public string Date = ""; public string Message = ""; }

        [Serializable]
        private class WhatsNewCommit { public WhatsNewCommitInfo commit; }
        [Serializable]
        private class WhatsNewCommitInfo { public string message; public WhatsNewAuthor author; }
        [Serializable]
        private class WhatsNewAuthor { public string date; }
        [Serializable]
        private class WhatsNewWrapper { public List<WhatsNewCommit> items; }

        private void OpenWhatsNew()
        {
            whatsNewItems.Clear();
            whatsNewError = "";
            whatsNewLoading = true;
            whatsNewOpen = true;
            StartCoroutine(FetchWhatsNew());
        }

        private IEnumerator FetchWhatsNew()
        {
            var req = UnityWebRequest.Get("https://api.github.com/repos/AlfPacinos/SHELTER-Editor/commits?per_page=100");
            req.SetRequestHeader("User-Agent", "SHELTER-Editor");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                whatsNewError = req.error;
                whatsNewLoading = false;
                yield break;
            }
            try
            {
                string wrapped = "{\"items\":" + req.downloadHandler.text + "}";
                var wrapper = JsonUtility.FromJson<WhatsNewWrapper>(wrapped);
                if (wrapper == null || wrapper.items == null)
                {
                    whatsNewError = "Could not read the history.";
                    whatsNewLoading = false;
                    yield break;
                }
                foreach (WhatsNewCommit c in wrapper.items)
                {
                    if (c == null || c.commit == null) continue;
                    string msg = (c.commit.message ?? "").Trim();
                    int nl = msg.IndexOf('\n');
                    if (nl >= 0) msg = msg.Substring(0, nl).Trim();
                    string date = (c.commit.author != null && c.commit.author.date != null && c.commit.author.date.Length >= 10) ? c.commit.author.date.Substring(0, 10) : "";
                    whatsNewItems.Add(new WhatsNewItem { Date = date, Message = msg });
                }
            }
            catch (Exception e)
            {
                whatsNewError = e.Message;
            }
            whatsNewLoading = false;
        }

        private void DrawWhatsNew()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { whatsNewOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("What's new", accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Reload"))) { OpenWhatsNew(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top), panelStyle);
            if (whatsNewLoading) { Wrap("Loading the update history..."); }
            else if (whatsNewError.Length > 0) { Wrap("Could not load the history: " + whatsNewError); }
            else
            {
                whatsNewScroll = GUILayout.BeginScrollView(whatsNewScroll);
                foreach (WhatsNewItem item in whatsNewItems)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(item.Date, miniStyle, GUILayout.Width(90f));
                    GUILayout.Label(item.Message, wrapStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.Space(4);
                }
                if (whatsNewItems.Count == 0) Mini("No history found.");
                GUILayout.EndScrollView();
            }
            KeepTip(); GUILayout.EndArea();
        }
    }
}