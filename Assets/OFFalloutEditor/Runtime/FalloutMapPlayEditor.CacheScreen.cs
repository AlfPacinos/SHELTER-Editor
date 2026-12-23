using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Cache screen: shows the prototype and learned-data cache files, their size, and clears them.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool cacheOpen;
        private List<CacheTools.Info> cacheList = new List<CacheTools.Info>();
        private Vector2 cacheScroll;

        private void OpenCache()
        {
            cacheList = CacheTools.List();
            cacheOpen = true;
        }

        private void DrawCache()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to the map"))) { cacheOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Cache", accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Refresh cache list"))) { cacheList = CacheTools.List(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Clear cache"))) AskClearCache();
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top), panelStyle);
            cacheScroll = GUILayout.BeginScrollView(cacheScroll);
            Wrap("The editor keeps prototypes and what it learned from the game maps in cache files, so the next start is faster. A change in the game folder or a mod makes a new key. Clearing the cache is safe: the next start reads and learns again.");
            Bold("Total: " + CacheTools.SizeText(CacheTools.TotalBytes()) + " in " + cacheList.Count + " file(s)");
            Mini("Folder: " + CacheTools.Dir);
            foreach (CacheTools.Info f in cacheList)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(f.Kind, GUILayout.Width(140f));
                GUILayout.Label(f.Name, GUILayout.Width(340f));
                GUILayout.Label(CacheTools.SizeText(f.Bytes), GUILayout.Width(90f));
                GUILayout.Label(f.Age, miniStyle);
                GUILayout.EndHorizontal();
            }
            if (cacheList.Count == 0) Mini("The cache is empty.");
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void AskClearCache()
        {
            ShowConfirm("Clear the cache?", "Deletes " + cacheList.Count + " cache file(s), " + CacheTools.SizeText(CacheTools.TotalBytes()) + ". The editor reads prototypes and learns map data again on the next start. Maps and mods do not change.", () =>
            {
                int n = CacheTools.Clear();
                cacheList = CacheTools.List();
                statusMessage = "Cleared " + n + " cache file(s).";
            });
        }
    }
}
