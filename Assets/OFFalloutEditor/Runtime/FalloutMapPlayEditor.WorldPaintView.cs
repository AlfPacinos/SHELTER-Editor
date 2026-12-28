using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>World Map, Paint the map: the picture and the mouse on it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool paintStroke;
        private Color32[] paintColours;
        private Vector2 paintAt;
        private readonly List<Vector2> paintWay = new List<Vector2>();

        /// <summary>The map on screen: the own one, or that of another game while land is copied from it.</summary>
        private WorldPaint ShownPaint { get { return cutFrom ?? worldPainting.Paint; } }

        private void DrawPaintView(Rect view, WorldPaint paint)
        {
            MarkArea(GuideTarget.Map, view);
            Event e = Event.current;
            // A button let go outside the window comes as an ignored event.
            PaintMouse(view, e, e.rawType == EventType.MouseUp ? EventType.MouseUp : e.type);
            if (e.type != EventType.Repaint) return;
            FlushPaint(paint);
            ShowPaint(paint);
            WorldPaint shown = ShownPaint;
            DrawRect(view, new Color(0.06f, 0.07f, 0.08f));
            GUI.BeginClip(view);
            var local = new Rect(0, 0, view.width, view.height);
            Texture2D t = cutFrom != null ? cutTexture : paintTexture;
            if (t != null) GUI.DrawTexture(new Rect(worldPan.x, worldPan.y, shown.Width * worldZoom, shown.Height * worldZoom), t);
            if (paintPlaces && cutFrom == null) DrawPaintPlaces(local);
            if (local.Contains(e.mousePosition)) DrawPaintMark(local, e.mousePosition, shown);
            GUI.EndClip();
            string hint = cutFor != CutFor.Nothing ? "Drag a box over the land to take. Esc stops. Right drag pans, wheel zooms."
                : paintMode == PaintByCopy ? "Click to put the piece down. Right drag pans, wheel zooms." : "Left drag paints. Right drag pans, wheel zooms.";
            GUI.Label(new Rect(view.x + 8f, view.yMax - 22f, view.width - 16f, 20f), hint, overlaySmallStyle);
        }

        private void DrawPaintPlaces(Rect local)
        {
            foreach (WorldLocation l in worldLocations.Locations)
            {
                Vector2 c = WorldToScreen(local, l.X, l.Y);
                DrawCircle(c, Mathf.Max(4f, l.Radius * worldZoom), l.StartOn ? new Color(0.35f, 1f, 0.45f) : new Color(0.75f, 0.75f, 0.75f));
                if (worldZoom >= 0.35f) GUI.Label(new Rect(c.x - 80f, c.y + l.Radius * worldZoom + 1f, 160f, 18f), l.Name, overlaySmallStyle);
            }
        }

        /// <summary>Shows at the mouse what a click would change.</summary>
        private void DrawPaintMark(Rect local, Vector2 mouse, WorldPaint shown)
        {
            Vector2 w = ScreenToWorld(local, mouse);
            if (cutFor != CutFor.Nothing) { DrawCutBox(local, w, shown); return; }
            if (landEdit != null) return;
            if (paintMode == PaintByBrush) { DrawCircle(mouse, Mathf.Max(2f, paintSize * 0.5f * worldZoom), Color.white); return; }
            int across = paintMode == PaintByCopy ? landPiece == null ? 0 : landPiece.Across : paintSquares, down = paintMode == PaintByCopy
                ? landPiece == null ? 0 : landPiece.Down : paintSquares;
            if (across == 0) return;
            Vector2Int s = CornerOf(w, across, down);
            Vector2 a = WorldToScreen(local, s.x * WorldPaint.Size, s.y * WorldPaint.Size);
            var box = new Rect(a.x, a.y, across * WorldPaint.Size * worldZoom, down * WorldPaint.Size * worldZoom);
            if (paintMode == PaintByCopy) GUI.DrawTexture(box, PieceTexture(landPiece));
            DrawFrame(box, new Color(1f, 0.65f, 0.2f), 2f);
        }

        /// <summary>The upper left square of a block with the mouse in its middle.</summary>
        private static Vector2Int CornerOf(Vector2 world, int across, int down)
        {
            return new Vector2Int(Mathf.FloorToInt(world.x / WorldPaint.Size - (across - 1) * 0.5f),
                Mathf.FloorToInt(world.y / WorldPaint.Size - (down - 1) * 0.5f));
        }

        private static void DrawFrame(Rect r, Color c, float thick)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thick), c);
            DrawRect(new Rect(r.x, r.yMax - thick, r.width, thick), c);
            DrawRect(new Rect(r.x, r.y, thick, r.height), c);
            DrawRect(new Rect(r.xMax - thick, r.y, thick, r.height), c);
        }

        private void PaintMouse(Rect view, Event e, EventType type)
        {
            bool inside = view.Contains(e.mousePosition);
            if (type == EventType.MouseDown && inside && e.button == 0)
            {
                // A stroke whose end was lost, under a dialog, becomes a step of its own.
                EndPaintStroke();
                cutting = false;
                GUIUtility.keyboardControl = 0;
                Vector2 at = ScreenToWorld(view, e.mousePosition);
                e.Use();
                if (cutFor != CutFor.Nothing) { cutStart = at; cutting = true; return; }
                if (landEdit != null) return;
                if (paintMode == PaintByCopy) { PutPiece(at); return; }
                paintStroke = true;
                paintAt = at;
                worldPainting.Paint.Begin();
                paintWay.Clear();
                paintWay.Add(at);
            }
            else if (type == EventType.MouseUp && cutting && e.button == 0) { cutting = false; TakeCut(cutStart, ScreenToWorld(view,
                e.mousePosition)); e.Use(); }
            else if (type == EventType.MouseDrag && cutting) e.Use();
            else if (type == EventType.MouseDrag && paintStroke) { paintWay.Add(ScreenToWorld(view, e.mousePosition)); e.Use(); }
            else if (type == EventType.MouseUp && paintStroke && e.button == 0) { EndPaintStroke(); e.Use(); }
            else if (!paintStroke) PanWorld(view, e, inside);
        }

        /// <summary>All the way of the mouse since the last picture, in one go.</summary>
        private void FlushPaint(WorldPaint paint)
        {
            if (paintWay.Count == 0) return;
            byte number = paintId == OldLand || paintId == NoLines ? (byte)0 : ChosenNumber(paint);
            if (paintMode == PaintByBrush) paint.Way(paintAt.x, paintAt.y, paintWay.Select(p => (p.x, p.y)).ToList(), paintSize, number == 0
                ? WorldPaint.OldMap : number);
            else
            {
                var squares = new HashSet<(int, int)>();
                Vector2 from = paintAt;
                foreach (Vector2 to in paintWay)
                {
                    int steps = Mathf.CeilToInt(Vector2.Distance(from, to) / 8f);
                    for (int i = 0; i <= steps; i++)
                    {
                        Vector2Int c = CornerOf(Vector2.Lerp(from, to, steps == 0 ? 1f : i / (float)steps), paintSquares, paintSquares);
                        for (int y = 0; y < paintSquares; y++) for (int x = 0; x < paintSquares; x++) squares.Add((c.x + x, c.y + y));
                    }
                    from = to;
                }
                if (paintId == NoLines) paint.Unline(squares); else paint.Place(squares, number);
            }
            paintAt = paintWay[paintWay.Count - 1];
            paintWay.Clear();
        }

        private void EndPaintStroke()
        {
            if (!paintStroke) return;
            paintStroke = false;
            FlushPaint(worldPainting.Paint);
            worldPainting.Paint.End();
        }

        private void ShowPaint(WorldPaint p)
        {
            if (paintTexture == null)
            {
                paintTexture = new Texture2D(p.Width, p.Height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp };
                paintColours = PaintColours(p);
                p.AllNew();
            }
            if (p.NewRight < p.NewLeft) return;
            int w = p.NewRight - p.NewLeft + 1, h = p.NewBottom - p.NewTop + 1;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0, at = (p.NewBottom - y) * p.Width + p.NewLeft; x < w; x++, at++) px[y * w + x] = paintColours[p.Result[at]];
            paintTexture.SetPixels32(p.NewLeft, p.Height - 1 - p.NewBottom, w, h, px);
            paintTexture.Apply(false);
            p.Seen();
        }
    }
}
