using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The world map editor: the Fallout 2 locations of data\city.txt drawn on the world map picture.
    /// Click a circle to pick it, drag it to move it, edit it in the side panel.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool worldMapOpen;
        private WorldLocations worldLocations;
        private Texture2D worldMapTexture;
        private int selLocation = -1;
        private bool worldDirty, worldDragging, worldPanning;
        private float worldZoom = 0.5f;
        private Vector2 worldPan, worldDragOffset;

        /// <summary>Forgets the world map of the last game folder.</summary>
        private void ResetWorldMap()
        {
            if (worldPainting != null && worldPainting.Unkept) KeepPainting();
            DropPainting();
            ResetEncounters();
            worldLocations = null;
            worldMapNames = null;
            DropLabelPictures();
            labelFor = null;
            selLocation = -1;
            worldDirty = false;
            worldMapOpen = false;
            if (worldMapTexture != null) { Destroy(worldMapTexture); worldMapTexture = null; }
        }

        private void OpenWorldMapEditor()
        {
            if (gameFs == null) { ShowMessage("World map editor", "Load the game folder first: the world map lives in the game data."); return; }
            if (gameFs.IsFallout1) { OpenF1World(); return; }
            worldDragging = worldPanning = false; // The screen may have closed between a click and its end.
            if (worldLocations == null) worldLocations = WorldLocations.Load(gameFs);
            if (worldLocations.Locations.Count == 0)
            {
                ShowMessage("World map editor", "This game has no data\\city.txt. Only Fallout 2 (and games built on it) keep their world map locations in a file the editor can change.");
                worldLocations = null;
                return;
            }
            if (worldMapTexture == null) worldMapTexture = BuildWorldMapTexture(gameFs, canvas.Art);
            worldMapOpen = true;
            worldPaintOpen = false;
        }

        /// <summary>Joins the world map tiles (art\intrface\wrldmp00.frm and on) into one picture.</summary>
        public static Texture2D BuildWorldMapTexture(GameFileSystem fs, GameArt art)
        {
            if (art == null) return null;
            // The tiles that the map of the game really uses. Mods can have more of them, and in another order.
            WorldTiles all = WorldTiles.Load(fs, out _);
            if (all != null) return PictureOf(all.Map, all.Width, all.Height, art.PaletteArgb);
            int across = 4;
            byte[] wm = fs.ReadFile("data/worldmap.txt");
            if (wm != null)
            {
                string line = Encoding.GetEncoding(28591).GetString(wm).Split('\n').FirstOrDefault(l => l.Trim().StartsWith("num_horizontal_tiles"));
                if (line != null && int.TryParse(line.Split('=')[1].Split(';')[0].Trim(), out int n) && n > 0) across = n;
            }
            var frames = Enumerable.Range(0, 40).Select(i => art.GetFrame("art/intrface/wrldmp" + i.ToString("00") + ".frm", 0, 0)).TakeWhile(f => f != null).ToList();
            if (frames.Count == 0) return null;
            int tw = frames[0].Width, th = frames[0].Height, down = (frames.Count + across - 1) / across;
            var tex = new Texture2D(tw * across, th * down, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[tex.width * tex.height];
            uint[] pal = art.PaletteArgb;
            for (int i = 0; i < frames.Count; i++)
            {
                FrmFrame f = frames[i];
                int ox = (i % across) * tw, oy = (i / across) * th;
                for (int y = 0; y < Math.Min(th, f.Height); y++)
                    for (int x = 0; x < Math.Min(tw, f.Width); x++)
                    {
                        uint c = pal[f.Pixels[y * f.Width + x]];
                        px[(tex.height - 1 - (oy + y)) * tex.width + ox + x] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                    }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D PictureOf(byte[] map, int w, int h, uint[] palette)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp };
            Color32[] all = palette.Select(ColourOf).ToArray();
            var px = new Color32[map.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[(h - 1 - y) * w + x] = all[map[y * w + x]];
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        private void DrawWorldMapEditor()
        {
            if (worldPaintOpen) { DrawWorldPaint(); return; }
            HandleWorldUndoKeys();
            TrackWorldChanges();
            TrackEncounters(false);
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { worldMapOpen = false; CloseAreas(); editGroup = null; }
            Divider();
            GUI.enabled = areaMeet == null;
            DrawEncounterSwitch();
            GUI.enabled = !encountersOpen;
            if (GUILayout.Button(Tip("New location"))) NewLocation();
            GUI.enabled = true;
            GUI.enabled = areaMeet == null;
            if (GUILayout.Button(Tip("Paint the map"))) { OpenWorldPaint(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            DrawWorldUndoButtons();
            Divider();
            if (GUILayout.Button(Tip("Save to game folder"))) SaveWorldLocations();
            if (GUILayout.Button(Tip("Reload"))) ConfirmLose(worldDirty
                || encounterDirty, "world map has", () => { if (encounters != null) LoadEncounters(); worldLocations = WorldLocations.Load(gameFs); selLocation =
                -1; worldDirty = false; });
            GUILayout.FlexibleSpace();
            GUILayout.Label(worldLocations.Locations.Count + " locations", accentStyle);
            if (worldDirty || encounterDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = Mathf.Clamp(UiWidth * 0.34f, 320f, 480f);
            Rect view = new Rect(0, top, UiWidth - sideW - 4f, UiHeight - top);
            DrawWorldView(view);
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, UiHeight - top));
            if (encountersOpen) DrawEncounterPanel(); else DrawLocationPanel();
            KeepTip(); GUILayout.EndArea();
        }

        private Vector2 WorldToScreen(Rect view, float x, float y) { return new Vector2(view.x + worldPan.x + x * worldZoom,
            view.y + worldPan.y + y * worldZoom); }
        private Vector2 ScreenToWorld(Rect view, Vector2 p) { return new Vector2((p.x - view.x - worldPan.x) / worldZoom,
            (p.y - view.y - worldPan.y) / worldZoom); }

        private void DrawWorldView(Rect view)
        {
            MarkArea(GuideTarget.Map, view);
            DrawRect(view, new Color(0.06f, 0.07f, 0.08f));
            GUI.BeginClip(view);
            Rect local = new Rect(0, 0, view.width, view.height);
            if (worldMapTexture != null)
                GUI.DrawTexture(new Rect(worldPan.x, worldPan.y, worldMapTexture.width * worldZoom, worldMapTexture.height * worldZoom), worldMapTexture);
            if (encountersOpen) DrawSquares(local);
            for (int i = 0; i < worldLocations.Locations.Count; i++)
            {
                WorldLocation l = worldLocations.Locations[i];
                Vector2 c = WorldToScreen(local, l.X, l.Y);
                float r = Mathf.Max(4f, l.Radius * worldZoom);
                Color col = i == selLocation ? new Color(1f, 0.6f, 0.15f) : l.StartOn ? new Color(0.35f, 1f, 0.45f) : new Color(0.75f, 0.75f, 0.75f);
                DrawCircle(c, r, col);
                if (worldZoom >= 0.35f || i == selLocation)
                    GUI.Label(new Rect(c.x - 80f, c.y + r + 1f, 160f, 18f), l.Name, i == selLocation ? accentStyle : overlaySmallStyle);
            }
            GUI.EndClip();
            GUI.Label(new Rect(view.x + 8f, view.yMax - 22f, view.width - 16f, 20f), areaMeet != null ? "Click or drag over the squares where it should happen. Right drag pans, wheel zooms." : encountersOpen ? "Click a square to see whom one can meet there. Right drag pans, wheel zooms." : "Click a circle to pick it, double click to open its map, drag to move it. Right drag pans, wheel zooms.", overlaySmallStyle);
            HandleWorldInput(view);
        }

        private static void DrawCircle(Vector2 c, float r, Color col)
        {
            int steps = Mathf.Clamp(Mathf.RoundToInt(r * 1.5f), 16, 64);
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                DrawRect(new Rect(c.x + Mathf.Cos(a) * r - 1f, c.y + Mathf.Sin(a) * r - 1f, 2.5f, 2.5f), col);
            }
            DrawRect(new Rect(c.x - 2f, c.y - 2f, 4f, 4f), col);
        }

        private void HandleWorldInput(Rect view)
        {
            if (encountersOpen && HandleSquareInput(view)) return;
            Event e = Event.current;
            bool inside = view.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && inside && e.button == 0)
            {
                Vector2 w = ScreenToWorld(view, e.mousePosition);
                int hit = -1;
                float best = float.MaxValue;
                for (int i = 0; i < worldLocations.Locations.Count; i++)
                {
                    WorldLocation l = worldLocations.Locations[i];
                    float d = Vector2.Distance(w, new Vector2(l.X, l.Y));
                    if (d <= Mathf.Max(l.Radius, 8f / worldZoom) && d < best) { best = d; hit = i; }
                }
                selLocation = hit;
                worldDragging = hit >= 0;
                if (hit >= 0) worldDragOffset = new Vector2(worldLocations.Locations[hit].X, worldLocations.Locations[hit].Y) - w;
                GUIUtility.keyboardControl = 0;
                e.Use();
                if (hit >= 0 && e.clickCount == 2) { OpenLocationMap(hit); return; }
            }
            else if (e.type == EventType.MouseDrag && worldDragging && selLocation >= 0)
            {
                Vector2 w = ScreenToWorld(view, e.mousePosition) + worldDragOffset;
                WorldLocation l = worldLocations.Locations[selLocation];
                int nx = Mathf.RoundToInt(w.x), ny = Mathf.RoundToInt(w.y);
                if (nx != l.X || ny != l.Y) { l.X = nx; l.Y = ny; worldDirty = true; }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && worldDragging) worldDragging = false;
            else PanWorld(view, e, inside);
        }

        /// <summary>The right button moves the map, the wheel makes it larger and smaller.</summary>
        private void PanWorld(Rect view, Event e, bool inside)
        {
            if (e.type == EventType.MouseDown && inside && (e.button == 1 || e.button == 2)) { worldPanning = true; e.Use(); }
            else if (e.type == EventType.MouseDrag && worldPanning) { worldPan += e.delta; e.Use(); }
            else if (e.type == EventType.MouseUp) worldPanning = false;
            else if (e.type == EventType.ScrollWheel && inside)
            {
                Vector2 before = ScreenToWorld(view, e.mousePosition);
                worldZoom = Mathf.Clamp(worldZoom * (e.delta.y > 0 ? 0.85f : 1.18f), 0.15f, 3f);
                Vector2 after = WorldToScreen(view, before.x, before.y);
                worldPan += e.mousePosition - after;
                e.Use();
            }
        }

        private void CenterWorldOn(WorldLocation l)
        {
            float sideW = Mathf.Clamp(UiWidth * 0.34f, 320f, 480f), top = TopBarHeight - 24f;
            worldPan = new Vector2((UiWidth - sideW) * 0.5f - l.X * worldZoom, (UiHeight - top) * 0.5f - l.Y * worldZoom);
        }

        private void SaveWorldLocations()
        {
            bool both = encounterDirty;
            if (!SaveEncounters()) return;
            if (both && !worldDirty) { ShowMessage("Encounters saved", "Wrote data\\worldmap.txt in " + gameFs.WriteFolder + ". Start the game again to see the changes."); return; }
            // Some games ship places that look wrong here. Only new problems stop a save.
            var issues = worldLocations.Validate().Except(WorldLocations.Load(gameFs).Validate()).ToList();
            if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues.Take(20))); return; }
            try
            {
                string dataDir = Path.Combine(gameFs.WriteFolder, "data");
                gameFs.NeedVisible("data/city.txt");
                Directory.CreateDirectory(dataDir);
                string path = Path.Combine(dataDir, "city.txt");
                SafeFile.WriteText(path, worldLocations.Write(), true);
                worldDirty = false;
                ShowMessage("World map saved", "Wrote " + path + " (" + worldLocations.Locations.Count + " locations).\nThe game keeps world map state in saved games: start a new game to see the changes.");
            }
            catch (Exception ex) { ShowMessage("Could not save city.txt", ex.Message); }
        }
    }
}
