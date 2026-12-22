using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Markers for things the game does not draw: scroll blockers, wall blockers, exit grids and lights.</summary>
    public sealed partial class MapCanvasView
    {
        private static readonly Color ScrollColor = new Color(0.95f, 0.25f, 0.25f, 0.85f);
        private static readonly Color BlockerColor = new Color(1f, 0.6f, 0.15f, 0.85f);
        private static readonly Color ExitColor = new Color(0.3f, 0.95f, 0.4f, 0.9f);
        private static readonly Color WallHexColor = new Color(1f, 0.85f, 0.6f, 0.45f);
        private Texture2D lightTexture;

        public bool AnyMarkers { get { return ShowScrollBlockers || ShowWallBlockers || ShowLights || ShowExitGrids; } }

        /// <summary>Draws the markers chosen with the Show switches over the canvas. Call in Repaint, after the canvas texture.</summary>
        public void DrawMarkers(Rect rect, FalloutMap map, int elevation, ProtoDatabase protos)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || map == null || !AnyMarkers || !map.HasElevation(elevation)) return;
            List<MapObject> objects = map.Objects[elevation];
            if (ShowLights)
            {
                EnsureLightTexture();
                GUI.BeginClip(rect);
                Color old = GUI.color;
                foreach (MapObject o in objects.Where(o => o.LightDistance > 0 && o.Tile >= 0))
                {
                    MapScenePainter.HexCenter(o.Tile, out float wx, out float wy);
                    float rx = o.LightDistance * 32f, ry = o.LightDistance * 24f;
                    Vector2 a = WorldToGui(rect, wx - rx, wy - ry), b = WorldToGui(rect, wx + rx, wy + ry);
                    GUI.color = new Color(1f, 0.9f, 0.45f, Mathf.Clamp01(o.LightIntensity / 65536f) * 0.7f + 0.1f);
                    GUI.DrawTexture(new Rect(a.x - rect.x, a.y - rect.y, b.x - a.x, b.y - a.y), lightTexture, ScaleMode.StretchToFill, true);
                }
                GUI.color = old;
                GUI.EndClip();
            }
            if (ShowScrollBlockers) DrawHexMarks(rect, objects.Where(o => o.Pid == 0x0500000C).Select(o => o.Tile), ScrollColor);
            if (ShowExitGrids) DrawHexMarks(rect, objects.Where(o => PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile), ExitColor);
            if (ShowWallBlockers) DrawWallHexes(rect, map, elevation);
            if (ShowWallBlockers && protos != null) DrawHexMarks(rect, objects.Where(o => BuildingTemplate.IsBlocker(protos, o.Pid)).Select(o => o.Tile), BlockerColor);
        }

        /// <summary>The hexes that walls block themselves, pale, so a wall without orange hexes does not look open.</summary>
        public void DrawWallHexes(Rect rect, FalloutMap map, int elevation)
        {
            DrawHexMarks(rect, map.Objects[elevation].Where(o => o.ObjectType == ObjectType.Wall && o.Tile >= 0 && (o.Flags & WallBlockers.NoBlockFlag) == 0).Select(o => o.Tile), WallHexColor);
        }

        /// <summary>A soft round glow, stretched to the light radius.</summary>
        private void EnsureLightTexture()
        {
            if (lightTexture != null) return;
            const int size = 64;
            lightTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255f));
                }
            lightTexture.SetPixels32(px);
            lightTexture.Apply(false, true);
        }
    }
}
