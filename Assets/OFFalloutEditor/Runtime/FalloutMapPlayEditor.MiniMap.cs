using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The small picture of the whole elevation in the corner of the map view. A click on it moves the view there.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Texture2D miniMap;
        private FalloutMap miniMapOf;
        private int miniMapElevation = -1;
        private bool miniMapOld;
        private object miniMapState, miniMapArt;
        private float miniMapAt;
        private Rect miniMapWorld;

        /// <summary>Its place on the screen, in the shape of the map; empty when the map view is too small for it.</summary>
        private Rect MiniMapRect(Rect canvasRect)
        {
            float w = canvas.BoundsMaxX - canvas.BoundsMinX, h = canvas.BoundsMaxY - canvas.BoundsMinY;
            if (map == null || w <= 1f || h <= 1f || canvasRect.width < 420f || canvasRect.height < 260f) return Rect.zero;
            float scale = Mathf.Min(150f / w, 100f / h);
            return new Rect(canvasRect.xMax - w * scale - 6f, canvasRect.yMax - h * scale - 6f, w * scale, h * scale);
        }

        /// <summary>The place of the world under a point of the mini map.</summary>
        private Vector2 MiniMapToWorld(Rect at, Vector2 point)
        {
            return new Vector2(Mathf.Lerp(canvas.BoundsMinX, canvas.BoundsMaxX, (point.x - at.x) / at.width),
                Mathf.Lerp(canvas.BoundsMinY, canvas.BoundsMaxY, (point.y - at.y) / at.height));
        }

        private Vector2 WorldToMiniMap(Rect at, Vector2 world)
        {
            return new Vector2(Mathf.Lerp(at.x, at.xMax, Mathf.InverseLerp(canvas.BoundsMinX, canvas.BoundsMaxX, world.x)),
                Mathf.Lerp(at.y, at.yMax, Mathf.InverseLerp(canvas.BoundsMinY, canvas.BoundsMaxY, world.y)));
        }

        private void DrawMiniMap(Rect canvasRect)
        {
            Rect at = MiniMapRect(canvasRect);
            if (at.width <= 0f || Event.current.type != EventType.Repaint) return;
            RefreshMiniMap(at);
            DrawRect(new Rect(at.x - 1f, at.y - 1f, at.width + 2f, at.height + 2f), ThemeEdge);
            DrawRect(at, ThemeBg);
            if (miniMap != null) GUI.DrawTexture(at, miniMap, ScaleMode.StretchToFill, false);
            Vector2 a = WorldToMiniMap(at, canvas.GuiToWorld(canvasRect, canvasRect.x, canvasRect.y));
            Vector2 b = WorldToMiniMap(at, canvas.GuiToWorld(canvasRect, canvasRect.xMax, canvasRect.yMax));
            Rect view = Rect.MinMaxRect(a.x, a.y, Mathf.Max(a.x + 2f, b.x), Mathf.Max(a.y + 2f, b.y));
            DrawRect(new Rect(view.x, view.y, view.width, 1f), ThemeAccent);
            DrawRect(new Rect(view.x, view.yMax - 1f, view.width, 1f), ThemeAccent);
            DrawRect(new Rect(view.x, view.y, 1f, view.height), ThemeAccent);
            DrawRect(new Rect(view.xMax - 1f, view.y, 1f, view.height), ThemeAccent);
        }

        /// <summary>A new picture for another map or elevation at once, and a second after the last change otherwise.</summary>
        private void RefreshMiniMap(Rect at)
        {
            if (canvas.Art == null) return;
            Rect world = Rect.MinMaxRect(canvas.BoundsMinX, canvas.BoundsMinY, canvas.BoundsMaxX, canvas.BoundsMaxY);
            bool other = miniMap == null || miniMapOf != map || miniMapElevation != activeElevation || miniMapArt != (object)canvas.Art;
            miniMapArt = canvas.Art;
            bool changed = pendingCommit || !ReferenceEquals(miniMapState, history.State);
            miniMapState = history.State;
            if (changed || world != miniMapWorld) { miniMapWorld = world; miniMapOld = true; miniMapAt = Time.realtimeSinceStartup + 1f; }
            if (!other && (!miniMapOld || Time.realtimeSinceStartup < miniMapAt)) return;
            if (miniMap != null) DestroyImmediate(miniMap);
            miniMapOf = map;
            miniMapElevation = activeElevation;
            miniMapOld = false;
            miniMap = MapPreview.RenderArea(map, activeElevation, canvas.Art, world, Mathf.RoundToInt(at.width * 1.5f), Mathf.RoundToInt(at.height * 1.5f));
        }
    }
}
