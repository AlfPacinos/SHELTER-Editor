using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Fallout 1 world map view: a read-only list of map names by number, with a button to open the map for planning.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool f1WorldOpen;
        private List<F1World.Place> f1Places = new List<F1World.Place>();
        private Vector2 f1WorldScroll;

        private void OpenF1World()
        {
            if (gameFs == null) { ShowMessage("Fallout 1 world map", "Load a Fallout 1 game folder first."); return; }
            if (!gameFs.IsFallout1) { OpenWorldMapEditor(); return; }
            f1Places = F1World.Places(gameFs);
            f1WorldOpen = true;
        }

        private void DrawF1World()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { f1WorldOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Fallout 1 world map (read only)", accentStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(f1Places.Count + " map name(s)", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top), panelStyle);
            Wrap("Fallout 1 keeps its world map places inside the program, so entrances and positions cannot be edited here. This list comes from text/english/game/map.msg: the map names by number. Click Open map to look at a map and plan where its entrances should go. The map is a normal copy; the game's file does not change until you save it.");
            f1WorldScroll = GUILayout.BeginScrollView(f1WorldScroll);
            foreach (F1World.Place p in f1Places)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(p.Number.ToString("00"), GUILayout.Width(40f));
                GUILayout.Label(p.Map, GUILayout.Width(180f));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("Open " + p.Map, "Open picked map"), GUILayout.Width(110f)))
                {
                    f1WorldOpen = false;
                    OpenFromGame(p.Map);
                    GUIUtility.ExitGUI();
                }
                GUILayout.EndHorizontal();
            }
            if (f1Places.Count == 0) Mini("This folder has no readable text/english/game/map.msg list.");
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }
    }
}
