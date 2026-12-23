using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Encounter planner: draws the map, and zooms and moves the view.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float EncounterMaxZoom = 3f;
        /// <summary>Zoom: texture pixels for one pixel of the game's art. Mid: the place in the middle of the view.</summary>
        private float encounterZoom = 1f, encounterMidX, encounterMidY;
        private bool encounterMoved, encounterPan, encounterWhole = true;
        private FalloutMap encounterMade;
        private EncounterKit.Backdrop encounterShown;
        private Rect encounterArea;
        private float encounterFit = 1f;

        /// <summary>Draws the open part of the map. The map is built again only when the plan has changed.</summary>
        private void RenderEncounter(int width, int height)
        {
            if (encounterStale || encounterMade == null) encounterMade = EncounterBuilder.Build(encounterKit, encounterPlan, "PLAN.MAP", out _);
            encounterStale = encounterMoved = false;
            if (encounterShown != encounterPlan.Backdrop) MeasureEncounter();
            encounterFit = Mathf.Min(EncounterMaxZoom, width / (encounterArea.width + 80f), height / (encounterArea.height + 80f));
            HoldEncounterView();
            if (encounterPixels == null || encounterPixels.Length != width * height) encounterPixels = new uint[width * height];
            MapScenePainter.Render(encounterPixels, width, height, encounterMade, encounterPlan.Backdrop.Level, canvas.Art, encounterZoom,
                width / 2f - (encounterMidX - MapScenePainter.WorldCenterX) * encounterZoom, height / 2f - (encounterMidY - MapScenePainter.WorldCenterY) * encounterZoom, out _, out _, false);
            if (encounterPicture == null || encounterPicture.width != width || encounterPicture.height != height)
            {
                if (encounterPicture != null) DestroyImmediate(encounterPicture);
                encounterPicture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            }
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    uint v = encounterPixels[y * width + x];
                    pixels[(height - 1 - y) * width + x] = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
                }
            encounterPicture.SetPixels32(pixels);
            encounterPicture.Apply();
        }

        /// <summary>Another frame lies at another place, so the view starts with all of it.</summary>
        private void MeasureEncounter()
        {
            encounterShown = encounterPlan.Backdrop;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (int h in encounterShown.Open.Concat(encounterShown.Exits))
            {
                MapScenePainter.HexCenter(h, out float x, out float y);
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
            }
            encounterArea = Rect.MinMaxRect(x0, y0, x1, y1);
            encounterWhole = true;
        }

        /// <summary>Keeps the zoom in its limits and the middle of the view on the map.</summary>
        private void HoldEncounterView()
        {
            if (encounterZoom <= encounterFit) encounterWhole = true;
            if (encounterWhole) { encounterZoom = encounterFit; encounterMidX = encounterArea.center.x; encounterMidY = encounterArea.center.y; return; }
            encounterZoom = Mathf.Min(encounterZoom, EncounterMaxZoom);
            encounterMidX = Mathf.Clamp(encounterMidX, encounterArea.xMin, encounterArea.xMax);
            encounterMidY = Mathf.Clamp(encounterMidY, encounterArea.yMin, encounterArea.yMax);
        }

        private void FitEncounter() { encounterWhole = encounterMoved = true; HoldEncounterView(); }

        /// <summary>Zooms and keeps what is under this point where it is. At: from the middle of the view.</summary>
        private void ZoomEncounter(float times, Vector2 at)
        {
            float to = Mathf.Clamp(encounterZoom * times, encounterFit, EncounterMaxZoom);
            encounterMidX += at.x * uiScale * (1f / encounterZoom - 1f / to);
            encounterMidY += at.y * uiScale * (1f / encounterZoom - 1f / to);
            encounterZoom = to;
            encounterWhole = false;
            encounterMoved = true;
            HoldEncounterView();
        }

        /// <summary>Lets go of the lot or person on the mouse, or of what is being dragged. False when there was nothing.</summary>
        private bool DropEncounterPick()
        {
            bool drags = encounterDrag != null || encounterDragStart || dragPerson != null;
            encounterDrag = null; encounterDragStart = false; dragPerson = null;
            if (drags) return true;
            bool holds = encounterTool == EncounterTool.Place && encounterLot != null || encounterTool == EncounterTool.Enemy && encounterFoe != null;
            if (!holds) return false;
            if (encounterTool == EncounterTool.Place) encounterLot = null; else encounterFoe = null;
            encounterTool = EncounterTool.Move;
            return true;
        }

        /// <summary>The wheel, and dragging the view. True when the tools should not see the event.</summary>
        private bool EncounterLook(EventType type, int button, Vector2 at, Vector2 delta, bool inside)
        {
            if (type == EventType.ScrollWheel && inside) { ZoomEncounter(delta.y > 0 ? 0.86f : 1.16f, at); return true; }
            if (type == EventType.MouseDown && button == 2 && inside) { encounterPan = true; return true; }
            if (!encounterPan) return false;
            if (type == EventType.MouseUp) { encounterPan = false; return true; }
            if (type != EventType.MouseDrag) return false;
            encounterMidX -= delta.x * uiScale / encounterZoom;
            encounterMidY -= delta.y * uiScale / encounterZoom;
            encounterMoved = true;
            HoldEncounterView();
            return true;
        }
    }
}
