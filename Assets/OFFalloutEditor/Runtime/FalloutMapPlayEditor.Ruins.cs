using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Print ruin: pick a piece of ruined building from the city maps and click to place a copy.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private RuinFragments ruins;
        private int ruinIndex;
        private bool ruinRandom;
        private Vector2 ruinScroll;
        private readonly Dictionary<RuinFragments.Fragment, Texture2D> ruinPreviews = new Dictionary<RuinFragments.Fragment, Texture2D>();

        private void EnsureRuins()
        {
            if (ruins != null || gameFs == null || protos == null || canvas.Art == null) return;
            if (!LearnCache.TryLoad("ruins", gameFs, out ruins))
            {
                ruins = RuinFragments.Learn(gameFs, protos, canvas.Art);
                LearnCache.Save("ruins", gameFs, ruins);
            }
        }

        private void ResetRuins()
        {
            ruins = null;
            foreach (Texture2D t in ruinPreviews.Values) if (t != null) Destroy(t);
            ruinPreviews.Clear();
        }

        private RuinFragments.Fragment CurrentRuin()
        {
            if (ruins == null || ruins.Fragments.Count == 0) return null;
            return ruins.Fragments[Mathf.Clamp(ruinIndex, 0, ruins.Fragments.Count - 1)];
        }

        private void PlaceRuinAt(int tile)
        {
            EnsureRuins();
            RuinFragments.Fragment f = CurrentRuin();
            if (f == null) { statusMessage = "No ruins were found in the game's city maps."; return; }
            map.EnsureElevation(activeElevation);
            var before = new HashSet<MapObject>(map.Objects[activeElevation]);
            (int dx, int dy) move = RuinFragments.MoveTo(f, tile);
            BuildingEdit result = ruins.Place(map, activeElevation, f, move);
            BlockRuinEdge(f, move, before);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirtyAs("Ruin");
            statusMessage = result.Message;
            if (ruinRandom) ruinIndex = toolRandom.Next(ruins.Fragments.Count);
        }

        /// <summary>Outline of the picked ruin's walls under the mouse.</summary>
        private void DrawRuinGhost(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || tool != ToolMode.Ruin || hoverTile < 0) return;
            RuinFragments.Fragment f = CurrentRuin();
            if (f == null) return;
            (int dx, int dy) = RuinFragments.MoveTo(f, hoverTile);
            var hexes = f.Objects.Where(o => o.ObjectType == ObjectType.Wall).Select(o => BuildingGeometry.Tile(BuildingGeometry.Hx(o.Tile) + dx, BuildingGeometry.Hy(o.Tile) + dy)).ToList();
            canvas.DrawHexMarks(canvasRect, hexes, new Color(1f, 0.85f, 0.2f, 0.9f));
        }

        private Texture2D RuinPreview(RuinFragments.Fragment f)
        {
            if (ruinPreviews.TryGetValue(f, out Texture2D cached)) return cached;
            var scratch = FalloutMap.CreateNew("RUIN.MAP", FalloutGame.Fallout2);
            for (int i = 0; i < MapConstants.SquareCount; i++) scratch.Tiles[0][i] = ((uint)MapConstants.NoTile << 16) | (uint)MapConstants.NoTile;
            ruins.Place(scratch, 0, f, (0, 0));
            Texture2D tex = canvas.Art != null ? MapPreview.Render(scratch, canvas.Art, 150, 100) : null;
            ruinPreviews[f] = tex;
            return tex;
        }

        private void DrawRuinSettings()
        {
            if (ruins == null) { if (GUILayout.Button(Tip("Learn ruins from the city maps (a few seconds)"))) EnsureRuins(); return; }
            if (ruins.Fragments.Count == 0) { Mini("No ruins were found in the game's city maps."); return; }
            ruinRandom = GUILayout.Toggle(ruinRandom, Tip(" Random piece after each click"));
            Mini(ruins.Fragments.Count + " ruin pieces from the city maps. Click one, then click the map. The floor joins desert and rough ground with broken edges.");
            float cell = 150f;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((sidePanelWidth - 50f) / (cell + 6f)));
            ruinScroll = GUILayout.BeginScrollView(ruinScroll, GUILayout.Height(Mathf.Min(360f, UiHeight * 0.4f)));
            for (int i = 0; i < ruins.Fragments.Count; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Math.Min(ruins.Fragments.Count, i + perRow); j++)
                {
                    RuinFragments.Fragment f = ruins.Fragments[j];
                    GUILayout.BeginVertical(GUILayout.Width(cell));
                    Rect r = GUILayoutUtility.GetRect(cell, 100f, GUILayout.Width(cell), GUILayout.Height(100f));
                    if (Event.current.type == EventType.Repaint)
                    {
                        DrawRect(r, j == ruinIndex ? ThemeAccent : new Color(0.05f, 0.05f, 0.06f));
                        Texture2D tex = RuinPreview(f);
                        if (tex != null) GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), tex, ScaleMode.ScaleToFit);
                    }
                    if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition)) { ruinIndex = j; Event.current.Use(); }
                    GUILayout.Label(f.Label, miniStyle);
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }
    }
}
