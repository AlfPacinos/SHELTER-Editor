using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Help screen: an index of chapters and pages, a search box and the page itself.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool helpOpen;
        private HelpBook helpBook;
        private HelpBook.Page helpPage;
        private string helpSearch = "";
        private Vector2 helpIndexScroll, helpPageScroll;
        private GUIStyle helpText, helpBullet, helpTitle, helpChapter, helpLink;

        /// <summary>The tooltip shown last, for the GUI test.</summary>
        private string shownTip = "";
        /// <summary>Tooltip of a control inside a layout area, kept before the area closes and clears it.</summary>
        private string areaTip = "";

        private void KeepTip()
        {
            if (Event.current.type == EventType.Repaint && !string.IsNullOrEmpty(GUI.tooltip)) areaTip = GUI.tooltip;
        }
        private GUIStyle tipStyle;

        /// <summary>A box with the hovered control's tooltip, beside the mouse, over everything else.</summary>
        private void DrawTooltip()
        {
            if (Event.current.type != EventType.Repaint) return;
            string tip = !string.IsNullOrEmpty(GUI.tooltip) ? GUI.tooltip : areaTip;
            areaTip = "";
            shownTip = tip ?? "";
            if (string.IsNullOrEmpty(tip)) return;
            if (tipStyle == null)
            {
                tipStyle = new GUIStyle(wrapStyle ?? GUI.skin.label) { fontSize = 13, padding = new RectOffset(8, 8, 5, 5) };
                tipStyle.normal.textColor = Ink(new Color(0.95f, 0.93f, 0.86f));
            }
            var content = new GUIContent(tip);
            float w = Mathf.Min(330f, tipStyle.CalcSize(content).x + 4f), h = tipStyle.CalcHeight(content, w);
            Vector2 m = Event.current.mousePosition;
            float x = Mathf.Min(m.x + 16f, UiWidth - w - 4f), y = m.y + 20f;
            if (y + h > UiHeight - 4f) y = m.y - h - 8f;
            Rect r = new Rect(x, y, w, h);
            DrawRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.85f, 0.6f, 0.2f));
            DrawRect(r, new Color(0.1f, 0.1f, 0.11f, 0.97f));
            GUI.Label(r, content, tipStyle);
        }

        private void OpenHelp(string pageId)
        {
            if (helpBook == null) helpBook = HelpBook.Load(HelpBook.DefaultPath);
            helpPage = pageId == null ? null : helpBook.Find(pageId);
            helpPageScroll = Vector2.zero;
            helpOpen = true;
        }

        /// <summary>The page about what the user is doing now, for F1.</summary>
        private string HelpContext()
        {
            if (tutorialOpen) return "tutorial";
            if (introOpen) return "start";
            if (projectsOpen) return "totalconversion";
            if (modsOpen) return "mods";
            if (fixboyOpen) return "fixboy";
            if (perksOpen) return "perks";
            if (usesOpen && map != null) return "useitem";
            if (dayOpen) return "critterday";
            if (modExportOpen) return modMoveTo != null ? "modmove" : "modexport";
            if (modCheckOpen) return "modcheck";
            if (findOpen) return "findtext";
            if (optionsOpen) return "options";
            if (whatsNewOpen) return "whatsnew";
            if (cacheOpen) return "cache";
            if (stampFilesOpen) return "stampfiles";
            if (piecesOpen) return "pieces";
            if (sceneryOpen) return "newscenery";
            if (menuArtOpen) return "menuart";
            if (f1WorldOpen) return "fallout1world";
            if (chrCheckOpen) return "crittermoves";
            if (worldMapOpen) return worldPaintOpen ? "paintworld" : encountersOpen ? "encounters" : "worldmap";
            if (tilesetsOpen) return "tilesets";
            if (protoEditorOpen) return "protos";
            if (headScreenOpen) return "newheads";
            if (charactersOpen) return modelOpen ? "models3d" : "characters";
            if (moduleEdit != null || (cavePlannerOpen && caveModulesOpen)) return "cavemodules";
            if (cavePlannerOpen) return "caveplanner";
            if (encounterOpen) return "encounterplanner";
            if (linkPickOpen) return "connect";
            if (designerOpen) return "dialogue";
            if (questEditorOpen) return "quests";
            if (contentsOpen) return "containers";
            if (groundOpen && tab == SideTab.Build && tool == ToolMode.Select) return "groundfill";
            switch (tool)
            {
                case ToolMode.Floor: case ToolMode.Roof: return "paint";
                case ToolMode.Object: return "place";
                case ToolMode.Area: return "selectarea";
                case ToolMode.Delete: return "delete";
                case ToolMode.Entrance: return "entrance";
                case ToolMode.Building: return "building";
                case ToolMode.WallLine: return "walls";
                case ToolMode.Door: case ToolMode.Window: return "doors";
                case ToolMode.Basement: case ToolMode.Upstairs: return "floors";
                case ToolMode.Fill: case ToolMode.FillRect: case ToolMode.Erase: return "fill";
                case ToolMode.Road: return "road";
                case ToolMode.Spray: return "spray";
                case ToolMode.Blocker: return "blockers";
                case ToolMode.ExitGrid: return "exits";
                case ToolMode.Street: return "street";
                case ToolMode.Ruin: return "ruin";
                case ToolMode.Cave: return "cavebrush";
            }
            switch (tab)
            {
                case SideTab.Objects: return selectedObject != null ? "select" : "place";
                case SideTab.Variables: return "scripts";
                case SideTab.Check: return "check";
                case SideTab.Story: return "dialogue";
                case SideTab.Build: return "paint";
                default: return "screen";
            }
        }

        private void HandleHelpKey()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.F1) return;
            if (helpOpen) helpOpen = false; else OpenHelp(HelpContext());
            e.Use();
        }

        private void EnsureHelpStyles()
        {
            if (helpText != null) return;
            helpText = new GUIStyle(wrapStyle) { richText = true, fontSize = 14 };
            helpBullet = new GUIStyle(helpText) { padding = new RectOffset(18, 4, 1, 1) };
            helpTitle = new GUIStyle(boldStyle) { fontSize = 21, richText = true };
            helpChapter = new GUIStyle(accentStyle) { fontSize = 14, fontStyle = FontStyle.Bold };
            helpLink = new GUIStyle(GUI.skin.label) { richText = true, padding = new RectOffset(12, 4, 2, 2) };
            helpLink.normal.textColor = Ink(new Color(0.82f, 0.86f, 0.92f));
            helpLink.hover.textColor = Ink(new Color(1f, 0.75f, 0.3f));
        }

        private void DrawHelp()
        {
            EnsureHelpStyles();
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to map"))) helpOpen = false;
            if (GUILayout.Button(Tip("Index"))) { helpPage = null; helpSearch = ""; }
            GUI.enabled = !introOpen && moduleEdit == null && !cavePlannerOpen && !encounterOpen && !designerOpen && !questEditorOpen
                && !worldMapOpen && !tilesetsOpen && !protoEditorOpen && !charactersOpen && !headScreenOpen && !linkPickOpen;
            if (modExportOpen || modCheckOpen || modsOpen || projectsOpen || fixboyOpen || findOpen || cacheOpen || f1WorldOpen || chrCheckOpen || optionsOpen
                || whatsNewOpen || stampFilesOpen || menuArtOpen || piecesOpen || sceneryOpen || perksOpen) GUI.enabled = false;
            if (GUILayout.Button(Tip("Start screen"))) OpenIntro();
            if (GUILayout.Button(Tip("Tutorial"))) OpenTutorial();
            GUI.enabled = true;
            Divider();
            List<HelpBook.Page> all = helpBook.Pages.ToList();
            int at = helpPage == null ? -1 : all.IndexOf(helpPage);
            GUI.enabled = at > 0;
            if (GUILayout.Button(Tip("< Previous"))) ShowHelpPage(all[at - 1]);
            GUI.enabled = at >= 0 && at < all.Count - 1;
            if (GUILayout.Button(Tip("Next >"))) ShowHelpPage(all[at + 1]);
            GUI.enabled = true;
            Divider();
            GUILayout.Label("Search", GUILayout.Width(55));
            GUI.SetNextControlName("helpsearch");
            helpSearch = GUILayout.TextField(helpSearch, GUILayout.MinWidth(160), GUILayout.MaxWidth(320));
            GUILayout.FlexibleSpace();
            GUILayout.Label("How to use the editor  (F1)", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, indexW = Mathf.Clamp(UiWidth * 0.26f, 240f, 360f);
            GUILayout.BeginArea(new Rect(0, top, indexW, UiHeight - top));
            DrawHelpIndex();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(indexW + 6f, top, UiWidth - indexW - 10f, UiHeight - top));
            helpPageScroll = GUILayout.BeginScrollView(helpPageScroll);
            if (helpPage != null) DrawHelpPage(helpPage);
            else DrawHelpContents();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void ShowHelpPage(HelpBook.Page page)
        {
            helpPage = page;
            helpPageScroll = Vector2.zero;
            GUIUtility.keyboardControl = 0;
        }

        /// <summary>The index on the left: every chapter and its pages, or the pages a search finds.</summary>
        private void DrawHelpIndex()
        {
            helpIndexScroll = GUILayout.BeginScrollView(helpIndexScroll, panelStyle);
            if (helpSearch.Trim().Length > 0)
            {
                List<HelpBook.Page> found = helpBook.Search(helpSearch);
                GUILayout.Label(found.Count + " page(s) found", helpChapter);
                foreach (HelpBook.Page p in found) HelpLink(p, p.Chapter + ": ");
            }
            else
                foreach (HelpBook.Chapter c in helpBook.Chapters)
                {
                    GUILayout.Space(6);
                    GUILayout.Label(c.Title, helpChapter);
                    foreach (HelpBook.Page p in c.Pages) HelpLink(p, "");
                }
            GUILayout.EndScrollView();
        }

        private void HelpLink(HelpBook.Page p, string prefix)
        {
            string label = (p == helpPage ? "<color=#FFB040>> </color>" : "") + prefix + p.Title;
            if (GUILayout.Button(label, helpLink)) ShowHelpPage(p);
        }

        /// <summary>The first page: the whole index, chapter by chapter, with numbers.</summary>
        private void DrawHelpContents()
        {
            GUILayout.Label("How to use S.H.E.L.T.E.R.", helpTitle);
            GUILayout.Label("Click a page to read it. Press <b>F1</b> anywhere in the editor to open the page about what you are doing.", helpText);
            GUILayout.Space(8);
            int n = 1;
            foreach (HelpBook.Chapter c in helpBook.Chapters)
            {
                GUILayout.Space(8);
                GUILayout.Label(n + ". " + c.Title, helpChapter);
                int k = 1;
                foreach (HelpBook.Page p in c.Pages) HelpLink(p, n + "." + k++ + "  ");
                n++;
            }
        }

        private void DrawHelpPage(HelpBook.Page page)
        {
            GUILayout.Label(page.Chapter, helpChapter);
            GUILayout.Label(page.Title, helpTitle);
            GUILayout.Space(6);
            foreach (string raw in page.Lines)
            {
                string line = raw.TrimEnd();
                if (line.Length == 0) { GUILayout.Space(6); continue; }
                var step = System.Text.RegularExpressions.Regex.Match(line, @"^(\d+)\.\s+(.*)$");
                if (line.StartsWith("- ")) GUILayout.Label("•  " + HelpBook.Rich(line.Substring(2)), helpBullet);
                else if (step.Success) GUILayout.Label("<b>" + step.Groups[1].Value + ".</b>  " + HelpBook.Rich(step.Groups[2].Value), helpBullet);
                else GUILayout.Label(HelpBook.Rich(line), helpText);
            }
            GUILayout.Space(16);
            List<HelpBook.Page> sameChapter = helpBook.Chapters.First(c => c.Title == page.Chapter).Pages;
            if (sameChapter.Count > 1)
            {
                GUILayout.Label("More in " + page.Chapter, helpChapter);
                foreach (HelpBook.Page p in sameChapter.Where(p => p != page)) HelpLink(p, "");
            }
        }
    }
}
