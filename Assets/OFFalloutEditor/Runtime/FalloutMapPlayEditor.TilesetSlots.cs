using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tilesets screen: the sprite list on the right, the slots sprites go into, and the picture of the result.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] SpriteTabs = { "Walls", "Doors, windows", "Tiles", "Rocks, scenery" };
        private int spriteTab;
        private string spriteSearch = "", chosenSprite = "";
        private Vector2 spriteScroll;
        private bool slotDragging;
        private float slotAreaWidth = 400f;
        private readonly Dictionary<string, List<string>> spriteLists = new Dictionary<string, List<string>>();

        private List<string> SpriteList()
        {
            string search = spriteSearch.Trim().ToLowerInvariant(), key = spriteTab + "/" + search;
            if (spriteLists.TryGetValue(key, out List<string> list)) return list;
            IEnumerable<string> all = spriteTab == 0 ? Names.Walls.Keys : spriteTab == 1 ? Names.Building.Where(b => PidUtil.TypeOf(b.Value.Pid) == (int)ObjectType.Scenery).Select(b => b.Key) : spriteTab == 2 ? Names.Tiles.Keys : (IEnumerable<string>)Names.Scenery.Keys;
            return spriteLists[key] = all.Where(n => search.Length == 0 || n.Contains(search)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        private Texture2D SpriteTexture(string name, bool tile)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (tile) return thumbs.ForTile(canvas.Art, Names.Tile(name));
            return Names.Walls.TryGetValue(name, out ProtoInfo p) || Names.Scenery.TryGetValue(name, out p) ? thumbs.ForObject(canvas.Art, p.Fid, 0) : null;
        }

        private static void DrawSprite(Rect r, Texture2D tex)
        {
            if (tex == null) return;
            float scale = Mathf.Min(1.5f, Mathf.Min(r.width / tex.width, r.height / tex.height));
            GUI.DrawTexture(new Rect(r.center.x - tex.width * scale / 2f, r.yMax - (r.height + tex.height * scale) / 2f, tex.width * scale, tex.height * scale), tex);
        }

        private void DrawSpriteBrowser(float width)
        {
            Section("Sprites of the game");
            int picked = GUILayout.SelectionGrid(spriteTab, UiTips.Tips(SpriteTabs, "Sprites:"), 2);
            if (picked != spriteTab) { spriteTab = picked; spriteScroll = Vector2.zero; chosenSprite = ""; GUIUtility.ExitGUI(); }
            string typed = TextField("Find sprite", spriteSearch);
            if (typed != spriteSearch) { spriteSearch = typed; spriteScroll = Vector2.zero; }
            List<string> list = SpriteList();
            Mini(chosenSprite.Length > 0 ? "Chosen: " + chosenSprite + ". Click a slot to put it there." : list.Count + " sprites. Click one, then click a slot.");
            bool tiles = spriteTab == 2;
            float cellW = tiles ? 84f : 64f, cellH = tiles ? 58f : 92f;
            int cols = Mathf.Max(1, (int)(width / cellW)), rows = (list.Count + cols - 1) / cols;
            spriteScroll = GUILayout.BeginScrollView(spriteScroll);
            Rect all = GUILayoutUtility.GetRect(cols * cellW, rows * cellH, GUILayout.ExpandWidth(false));
            // Only the rows in sight: a game has thousands of sprites.
            int first = Mathf.Max(0, (int)(spriteScroll.y / cellH) - 1), last = Mathf.Min(rows - 1, first + (int)(UiHeight / cellH) + 3);
            for (int i = first * cols; i < Mathf.Min(list.Count, (last + 1) * cols); i++)
            {
                var r = new Rect(all.x + i % cols * cellW, all.y + i / cols * cellH, cellW - 3f, cellH - 3f);
                bool on = list[i] == chosenSprite;
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(r, on ? new Color(0.87f, 0.62f, 0.2f, 0.45f) : new Color(1f, 1f, 1f, 0.05f));
                    DrawSprite(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 20f), SpriteTexture(list[i], tiles));
                    GUI.Label(new Rect(r.x, r.yMax - 18f, r.width, 18f), list[i], overlaySmallStyle);
                }
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition)) { chosenSprite = on ? "" : list[i]; GUIUtility.keyboardControl = 0; Event.current.Use(); }
            }
            GUILayout.EndScrollView();
        }

        /// <summary>
        /// A place for a sprite. Left click or drag puts the chosen sprite, right click empties it, Shift and click takes the
        /// sprite in it. Tiles only go in tile slots.
        /// </summary>
        private void Slot(Rect r, bool tile, string[] shown, Action<string> set, string tip = null)
        {
            Event e = Event.current;
            bool over = r.Contains(e.mousePosition);
            string top = shown.LastOrDefault(n => !string.IsNullOrEmpty(n)) ?? "";
            if (e.type == EventType.Repaint)
            {
                DrawRect(r, over ? new Color(0.87f, 0.62f, 0.2f, 0.7f) : new Color(1f, 1f, 1f, 0.22f));
                DrawRect(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), new Color(0.09f, 0.09f, 0.1f));
                foreach (string n in shown.Where(n => !string.IsNullOrEmpty(n)))
                {
                    Texture2D tex = SpriteTexture(n, tile);
                    if (tex != null) DrawSprite(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), tex);
                    else DrawRect(new Rect(r.center.x - 4f, r.center.y - 4f, 8f, 8f), new Color(0.9f, 0.25f, 0.2f));
                }
            }
            GUI.Label(r, new GUIContent("", (top.Length == 0 ? "Empty" : SpriteTexture(top, tile) == null ? top + ": this game does not have it" : top) + (tip != null ? " (" + tip + ")" : "") + "\nLeft click: put the chosen sprite. Right click: empty. Shift + click: take this sprite."));
            if (!over || (e.type != EventType.MouseDown && !(e.type == EventType.MouseDrag && slotDragging))) return;
            if (e.type == EventType.MouseDown) { slotDragging = true; GUIUtility.keyboardControl = 0; }
            if (e.button == 1) { if (top.Length > 0) { set(""); TouchTileset(); } }
            else if (e.button == 0 && e.shift) { if (top.Length > 0) { spriteTab = tile ? 2 : Names.Walls.ContainsKey(top) ? 0 : tileset.Kind == TilesetKind.Cave ? 3 : 1; spriteSearch = ""; chosenSprite = top; } }
            else if (e.button == 0)
            {
                if (chosenSprite.Length == 0) statusMessage = slotHint = "Choose a sprite in the list on the right first.";
                else if ((spriteTab == 2) != tile) statusMessage = slotHint = tile ? "This slot takes a tile: pick one under Tiles." : "This slot takes a wall, door or rock, not a tile.";
                else { slotHint = ""; if (chosenSprite != top || shown.Length > 1) { set(chosenSprite); TouchTileset(); } }
            }
            e.Use();
        }

        private string slotHint = "";

        /// <summary>The next "count" places of a row that wraps at the edge of the panel.</summary>
        private Rect[] FlowRects(int count, float w, float h)
        {
            int cols = Mathf.Max(1, (int)(slotAreaWidth / w));
            Rect all = GUILayoutUtility.GetRect(cols * w, (count + cols - 1) / cols * h, GUILayout.ExpandWidth(false));
            return Enumerable.Range(0, count).Select(i => new Rect(all.x + i % cols * w, all.y + i / cols * h, w - 4f, h - 4f)).ToArray();
        }

        /// <summary>A block of tiles as it lies on the map: x grows to the left, as in the game.</summary>
        private void DrawTileGrid(TileGrid grid, float largest, Func<int, int, string> tip = null)
        {
            float w = Mathf.Min(largest, Mathf.Floor(slotAreaWidth / grid.W)), h = Mathf.Max(12f, Mathf.Round(w * 0.55f));
            Rect all = GUILayoutUtility.GetRect(w * grid.W, h * grid.H, GUILayout.ExpandWidth(false));
            for (int y = 0; y < grid.H; y++)
                for (int x = 0; x < grid.W; x++)
                {
                    int cx = x, cy = y;
                    Slot(new Rect(all.x + (grid.W - 1 - x) * w, all.y + y * h, w - 1f, h - 1f), true, new[] { grid.At(x, y) }, n => grid.Set(cx, cy, n), tip == null ? null : tip(x, y));
                }
        }

        /// <summary>A number with - and + beside it.</summary>
        private int Steps(string label, int value, int min, int max, int step = 1)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(170f));
            int now = value;
            if (GUILayout.Button(Tip("-", "Less"), GUILayout.Width(28f))) now = Mathf.Max(min, value - step);
            GUILayout.Label(value.ToString(), GUILayout.Width(30f));
            if (GUILayout.Button(Tip("+", "More"), GUILayout.Width(28f))) now = Mathf.Min(max, value + step);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            return now;
        }
    }
}
