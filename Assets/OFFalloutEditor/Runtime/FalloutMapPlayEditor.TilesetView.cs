using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tilesets screen: the picture of what the tileset draws. It follows every change.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private TilesetScene tilesetScene;
        private Texture2D tilesetTexture;
        private List<string> tilesetWrong = new List<string>();
        private float tilesetViewAt, tilesetZoom = 1f;
        private Vector2 tilesetMove;
        private bool tilesetRoofs, tilesetRedraw;

        private void FitTilesetView() { tilesetZoom = 1f; tilesetMove = Vector2.zero; tilesetViewAt = 0f; }

        private void MakeTilesetScene()
        {
            tilesetWrong = new List<string>();
            tilesetScene = null;
            try
            {
                switch (tileset.Kind)
                {
                    case TilesetKind.Building: BuildingTemplate style = tileset.ToStyle(Names, tilesetWrong); if (style != null) tilesetScene = TilesetScene.House(style, protos, true); break;
                    case TilesetKind.Floor: FloorPattern pattern = tileset.ToPattern(Names, tilesetWrong); if (pattern != null) tilesetScene = TilesetScene.Floor(pattern); break;
                    case TilesetKind.Road: StreetStyles.Profile[] road = tileset.ToRoad(Names, tilesetWrong); if (road != null) tilesetScene = TilesetScene.Road(road); break;
                    default:
                        if (caveBrushData == null) { tilesetWrong.Add("The game's caves are not read yet."); break; }
                        // Under a name of its own, so the saved one stays in the tools.
                        Tileset copy = Tileset.FromJson(tileset.ToJson());
                        copy.Name = "\u0001preview";
                        CaveBrush.Style picked = SelectedCaveStyle(), cave = copy.AddCave(caveBrushData, protos, canvas.Art, Names, tilesetWrong);
                        if (cave != null) tilesetScene = TilesetScene.Cave(cave);
                        caveBrushData.RemoveOwn("own:" + copy.Name);
                        caveStyleIndex = Mathf.Max(0, caveBrushData.Styles.IndexOf(picked));
                        break;
                }
            }
            catch (Exception ex) { tilesetScene = null; tilesetWrong.Add("The picture could not be drawn: " + ex.Message); }
            tilesetRedraw = true;
        }

        private void DrawTilesetView(Rect r)
        {
            Event e = Event.current;
            DrawRect(r, new Color(0.05f, 0.05f, 0.06f));
            var picture = new Rect(r.x, r.y + 28f, r.width, r.height - 28f);
            // Made in Layout, after the mouse is let go, so a drag over many slots stays smooth.
            if (e.type == EventType.Layout && tilesetViewAt >= 0f && Time.realtimeSinceStartup >= tilesetViewAt && !slotDragging) { tilesetViewAt = -1f; MakeTilesetScene(); }
            if (e.type == EventType.Repaint)
            {
                int w = Mathf.Max(8, Mathf.RoundToInt(picture.width * uiScale)), h = Mathf.Max(8, Mathf.RoundToInt(picture.height * uiScale));
                if (tilesetScene != null && (tilesetRedraw || tilesetTexture == null || tilesetTexture.width != w || tilesetTexture.height != h))
                {
                    if (tilesetTexture != null) DestroyImmediate(tilesetTexture);
                    tilesetTexture = tilesetScene.Render(canvas.Art, w, h, tilesetZoom, tilesetMove * uiScale, tilesetRoofs);
                    tilesetRedraw = false;
                }
                if (tilesetScene != null && tilesetTexture != null) GUI.DrawTexture(picture, tilesetTexture);
            }
            if (tilesetWrong.Count > 0)
            {
                GUILayout.BeginArea(new Rect(picture.x + 10f, picture.y + 6f, picture.width - 20f, picture.height - 12f));
                GUILayout.Label("Not ready yet", accentStyle);
                foreach (string p in tilesetWrong) Wrap("- " + p);
                GUILayout.EndArea();
            }
            GUILayout.BeginArea(new Rect(r.x, r.y, r.width, 28f), panelStyle);
            GUILayout.BeginHorizontal();
            OneLine("How it looks", accentStyle);
            GUILayout.FlexibleSpace();
            if (tileset.Kind == TilesetKind.Building)
            {
                bool roofs = GUILayout.Toggle(tilesetRoofs, Tip(" Show the roof"));
                if (roofs != tilesetRoofs) { tilesetRoofs = roofs; tilesetRedraw = true; }
            }
            if (GUILayout.Button(Tip("Fit", "Fit tileset view"), GUILayout.Width(44f))) { tilesetZoom = 1f; tilesetMove = Vector2.zero; tilesetRedraw = true; }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            if (!picture.Contains(e.mousePosition)) return;
            if (e.type == EventType.ScrollWheel)
            {
                float zoom = Mathf.Clamp(tilesetZoom * (e.delta.y < 0 ? 1.25f : 0.8f), 0.5f, 12f);
                // The spot under the mouse stays where it is.
                Vector2 from = e.mousePosition - picture.center;
                tilesetMove = from - (from - tilesetMove) * (zoom / tilesetZoom);
                tilesetZoom = zoom; tilesetRedraw = true; e.Use();
            }
            else if (e.type == EventType.MouseDrag && !slotDragging) { tilesetMove += e.delta; tilesetRedraw = true; e.Use(); }
        }
    }
}
