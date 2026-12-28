using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The menus of the main screen: File, Edit, View, Create and Help in the top row, and Show on the map. One is open at a time.
    /// A click takes a line; a click beside the menu only closes it.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>One line of a menu. Without a Do it is a title.</summary>
        private sealed class MenuLine
        {
            public GUIContent Label;
            public string Key = "";
            public Action Do;
            /// <summary>Not null: a line with a tick, and the menu stays open.</summary>
            public Func<bool> On;
            public bool Off, Stays;
        }

        private const float MenuLineHigh = 24f, MenuTitleHigh = 22f;
        private static readonly string[] MenuNames = { "File", "Edit", "View", "Create", "Help" };
        private const string ShowMenu = "Show";
        private string menuOpen = "", menuWanted = "";
        private List<MenuLine> menuLines = new List<MenuLine>();
        private readonly Dictionary<string, Rect> menuHeads = new Dictionary<string, Rect>();
        private Rect menuAt;

        private static MenuLine Title(string text) { return new MenuLine { Label = new GUIContent(text) }; }
        private static MenuLine Line(GUIContent label, Action what, string key = "", bool can = true)
        {
            return new MenuLine { Label = label, Do = what, Key = key, Off = !can };
        }
        private static MenuLine Tick(GUIContent label, Func<bool> on, Action what) { return new MenuLine { Label = label, Do = what, On = on, Stays = true }; }

        private List<MenuLine> LinesOf(string menu)
        {
            if (StoryOpen) return StoryLines(menu);
            switch (menu)
            {
                case "File": return FileMenu();
                case "Edit": return EditMenu();
                case "View": return ViewMenu();
                case "Create": return CreateMenu();
                case "Help": return HelpMenu();
                default: return ShowLines();
            }
        }

        /// <summary>The button that opens a menu, in the row that is laid out now.</summary>
        private void MenuHead(string name, string tip = null)
        {
            GUILayout.Button(Tip(name + " \u25BE", tip ?? "Menu head:" + name), menuOpen == name ? accentStyleButton : GUI.skin.button, GUILayout.ExpandWidth(false));
            // The button only draws: the click was taken by HandleMenus.
            if (Event.current.type == EventType.Repaint) menuHeads[name] = InWindow(GUILayoutUtility.GetLastRect());
        }

        private static Rect InWindow(Rect r) { return new Rect(r.position + GUIUtility.GUIToScreenPoint(Vector2.zero) - windowCorner, r.size); }
        private static Vector2 windowCorner;

        private void OpenMenu(string name)
        {
            CommitPendingEdit();
            menuOpen = name;
            menuLines = LinesOf(name);
            float wide = 150f, high = 8f;
            foreach (MenuLine l in menuLines)
            {
                wide = Mathf.Max(wide, GUI.skin.label.CalcSize(l.Label).x + (l.Key.Length > 0 ? miniStyle.CalcSize(new GUIContent(l.Key)).x + 24f : 0f) + 44f);
                high += l.Do == null ? MenuTitleHigh : MenuLineHigh;
            }
            menuHeads.TryGetValue(name, out Rect head);
            menuAt = new Rect(Mathf.Min(head.x, UiWidth - wide - 4f), Mathf.Max(0f, Mathf.Min(head.yMax + 2f, UiHeight - high - 2f)), wide, high);
        }

        /// <summary>Where a line of the open menu stands, or nothing when the menu does not have it.</summary>
        private Rect MenuPlace(string label)
        {
            float y = menuAt.y + 4f;
            foreach (MenuLine l in menuLines)
            {
                float high = l.Do == null ? MenuTitleHigh : MenuLineHigh;
                if (menuOpen.Length > 0 && l.Do != null && l.Label.text == label) return new Rect(menuAt.x + 2f, y, menuAt.width - 4f, high);
                y += high;
            }
            return default;
        }

        private int MenuLineAt(Vector2 mouse, out Rect row)
        {
            row = default;
            float y = menuAt.y + 4f;
            for (int i = 0; i < menuLines.Count; i++)
            {
                float high = menuLines[i].Do == null ? MenuTitleHigh : MenuLineHigh;
                row = new Rect(menuAt.x + 2f, y, menuAt.width - 4f, high);
                if (row.Contains(mouse)) return i;
                y += high;
            }
            return -1;
        }

        /// <summary>Before anything else of the main screen gets the mouse.</summary>
        private void HandleMenus()
        {
            Event e = Event.current;
            if (e.type == EventType.Repaint) windowCorner = GUIUtility.GUIToScreenPoint(Vector2.zero);
            if (menuWanted.Length > 0 && e.type == EventType.Layout) { OpenMenu(menuWanted); menuWanted = ""; }
            string head = moduleEdit != null && menuOpen.Length == 0 && !HeadHit(ShowMenu, e.mousePosition) ? "" : HeadAt(e.mousePosition);
            if (menuOpen.Length == 0)
            {
                if (e.type != EventType.MouseDown || e.button != 0 || head.Length == 0) return;
                MarkUsed(head + " \u25BE");
                OpenMenu(head);
                e.Use();
                return;
            }
            if (e.type == EventType.KeyDown) { bool escape = e.keyCode == KeyCode.Escape; menuOpen = ""; if (escape) e.Use(); return; }
            if (e.type == EventType.ScrollWheel) { e.Use(); return; }
            // With a menu open the mouse only has to go over the next one.
            if (e.type == EventType.Repaint && head.Length > 0 && head != menuOpen && head != ShowMenu && menuOpen != ShowMenu) { OpenMenu(head); return; }
            if (e.type != EventType.MouseDown) return;
            int at = MenuLineAt(e.mousePosition, out _);
            bool inside = menuAt.Contains(e.mousePosition);
            e.Use();
            if (!inside) { menuOpen = ""; return; }
            if (at < 0 || menuLines[at].Do == null || menuLines[at].Off || e.button != 0) return;
            TakeMenuLine(menuLines[at]);
            GUIUtility.ExitGUI();
        }

        private void TakeMenuLine(MenuLine line)
        {
            MarkUsed(line.Label.text);
            if (!line.Stays) menuOpen = "";
            history.BreakGroup();
            line.Do();
        }

        private bool HeadHit(string name, Vector2 mouse) { return menuHeads.TryGetValue(name, out Rect r) && r.Contains(mouse); }
        private string HeadAt(Vector2 mouse)
        {
            if (StoryOpen) return StoryMenuNames.FirstOrDefault(n => HeadHit(n, mouse)) ?? "";
            if (map != null && HeadHit(ShowMenu, mouse)) return ShowMenu;
            return moduleEdit != null ? "" : MenuNames.FirstOrDefault(n => HeadHit(n, mouse)) ?? "";
        }

        /// <summary>Last of all, over everything of the main screen.</summary>
        private void DrawOpenMenu()
        {
            if (menuOpen.Length == 0 || Event.current.type != EventType.Repaint) return;
            DrawRect(new Rect(menuAt.x - 1f, menuAt.y - 1f, menuAt.width + 2f, menuAt.height + 2f), ThemeAccent);
            DrawRect(menuAt, ThemePanel);
            int over = MenuLineAt(Event.current.mousePosition, out _);
            float y = menuAt.y + 4f;
            for (int i = 0; i < menuLines.Count; i++)
            {
                MenuLine l = menuLines[i];
                Rect row = new Rect(menuAt.x + 2f, y, menuAt.width - 4f, l.Do == null ? MenuTitleHigh : MenuLineHigh);
                y += row.height;
                if (l.Do == null) { GUI.Label(new Rect(row.x + 8f, row.y + 3f, row.width - 8f, row.height), l.Label.text, miniStyle); continue; }
                if (i == over)
                {
                    if (!l.Off) DrawRect(row, ThemeHover);
                    areaTip = l.Label.tooltip;
                }
                GUI.enabled = !l.Off;
                if (l.On != null)
                {
                    var box = new Rect(row.x + 8f, row.y + 6f, 12f, 12f);
                    DrawRect(box, ThemeEdge);
                    DrawRect(new Rect(box.x + 1f, box.y + 1f, 10f, 10f), l.On() ? ThemeAccent : ThemePanel);
                }
                GUI.Label(new Rect(row.x + 26f, row.y + 2f, row.width - 28f, row.height), l.Label.text, GUI.skin.label);
                if (l.Key.Length > 0) GUI.Label(new Rect(row.x, row.y + 1f, row.width - 8f, row.height - 2f), l.Key, menuKeyStyle);
                GUI.enabled = true;
                Mark(l.Label.text, row, 0);
            }
        }

        private GUIStyle menuKeyStyle { get { return toolKeyStyle ?? miniStyle; } }
    }
}
