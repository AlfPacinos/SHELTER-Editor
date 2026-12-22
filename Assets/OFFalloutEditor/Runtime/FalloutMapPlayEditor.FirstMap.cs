using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The strip of the guided first map, over the map view.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float GuideHeight = 104f;
        private FirstMapGuide guide;
        private bool guideTested;
        private float guideLooked = -1f;

        private void StartFirstMap()
        {
            introOpen = false;
            guide = new FirstMapGuide();
            guideTested = false;
            guideLooked = -1f;
            LookForGuide();
        }

        private void LookForGuide()
        {
            guideLooked = Time.realtimeSinceStartup;
            if (guide.Update(FirstMapGuide.LookAt(map, activeElevation, protos, gameFs != null, map != null && !dirty && !pendingCommit && !string.IsNullOrEmpty(currentPath), guideTested))) canvasDirty = true;
        }

        private void DrawGuide(Rect area)
        {
            // Only before a layout pass, and not in every picture: it counts the whole level.
            if (Event.current.type == EventType.Layout && Time.realtimeSinceStartup - guideLooked > 0.3f) LookForGuide();
            FirstMapGuide.Step step = guide.Now;
            bool end = step == FirstMapGuide.Step.End;
            DrawRect(area, ThemeAccent);
            DrawRect(new Rect(area.x + 1f, area.y + 1f, area.width - 2f, area.height - 2f), ThemePanel);
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 6f, area.width - 20f, area.height - 10f));
            GUILayout.BeginHorizontal();
            OneLine(end ? FirstMapGuide.Titles[(int)step] : "Step " + ((int)step + 1) + " of " + (int)FirstMapGuide.Step.End + ": " + FirstMapGuide.Titles[(int)step], accentStyle);
            GUILayout.FlexibleSpace();
            if (!end && GUILayout.Button(Tip("Show me"), accentStyleButton, GUILayout.Width(90))) { ShowGuideStep(step); GUIUtility.ExitGUI(); }
            if (!end && GUILayout.Button(Tip("Skip step"), GUILayout.Width(80))) { guide.Skip(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip(end ? "Done" : "Stop guide", "Stop guide"), GUILayout.Width(90))) { guide = null; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            Wrap(FirstMapGuide.Texts[(int)step]);
            KeepTip(); GUILayout.EndArea();
        }

        /// <summary>Opens what the step needs. The user does the step itself.</summary>
        private void ShowGuideStep(FirstMapGuide.Step step)
        {
            switch (step)
            {
                case FirstMapGuide.Step.Folder: OpenFolderDialog(); break;
                case FirstMapGuide.Step.NewMap: ConfirmDiscardThen(() => { CreateMap(FalloutGame.Fallout2); OfferGround(); }); break;
                case FirstMapGuide.Step.Ground: OfferGround(); tool = ToolMode.Select; statusMessage = "Click Fill in the panel on the left."; break;
                case FirstMapGuide.Step.House:
                    GuideTool(ToolMode.Building);
                    // Close up there is no room to drag a house.
                    Rect view = GetCanvasRectForZoom();
                    if (canvas.Zoom > 0.7f) canvas.ZoomAt(view, view.center, 0.6f);
                    break;
                case FirstMapGuide.Step.Door: GuideTool(ToolMode.Door); break;
                case FirstMapGuide.Step.Person:
                    pendingTab = SideTab.Objects;
                    hasPendingTab = true;
                    selectedObject = null;
                    protoSearch = "";
                    protoTypeFilter = Math.Max(0, Array.IndexOf(ProtoFilterTypes, (int)ObjectType.Critter));
                    sideScroll = Vector2.zero;
                    break;
                case FirstMapGuide.Step.Start: GuideTool(ToolMode.Entrance); break;
                case FirstMapGuide.Step.Save: SaveCurrent(); break;
                case FirstMapGuide.Step.Test: RunMapInGame(); break;
            }
            canvasDirty = true;
        }

        private void GuideTool(ToolMode wanted)
        {
            pendingTab = SideTab.Build;
            hasPendingTab = true;
            groundOpen = false;
            tool = wanted;
            sideScroll = Vector2.zero;
        }
    }
}
