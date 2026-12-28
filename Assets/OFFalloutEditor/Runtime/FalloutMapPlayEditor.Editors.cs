using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>One place for all the editors that are not the map itself: world map, encounters, caves, items and scenery, characters, tilesets and Fix-Boy recipes.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool editorsOpen;

        private void OpenEditors()
        {
            if (moduleEdit != null) { ShowMessage("Close the cave module first", "Save or close the cave module you are editing first."); return; }
            introOpen = false;
            editorsOpen = true;
        }

        private void DrawEditors()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { editorsOpen = false; GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            OneLine("Editors", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top));
            editorsScroll = GUILayout.BeginScrollView(editorsScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiWidth - 34f));
            if (GUILayout.Button(Tip("World Map"))) { editorsOpen = false; OpenWorldMapEditor(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Encounter planner..."))) { editorsOpen = false; OpenEncounterPlanner(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Cave planner..."))) { editorsOpen = false; OpenCavePlanner(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Items and scenery..."))) { editorsOpen = false; OpenProtoEditor(null); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Characters..."))) { editorsOpen = false; OpenCharacters(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Talking heads..."))) { editorsOpen = false; OpenHeadScreen(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Tilesets..."))) { editorsOpen = false; OpenTilesets(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Stamp files..."))) { editorsOpen = false; OpenStampFiles(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Pieces from other games..."))) { editorsOpen = false; OpenPieces(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("New scenery..."))) { editorsOpen = false; OpenSceneryMaker(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Main menu art..."))) { editorsOpen = false; OpenMenuArt(); GUIUtility.ExitGUI(); }
            if (FixboyInstalled && GUILayout.Button(Tip("Fix-Boy recipes..."))) { editorsOpen = false; OpenFixboy(); GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private Vector2 editorsScroll;
    }
}