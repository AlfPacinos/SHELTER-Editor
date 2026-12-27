using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The "Pick on the map..." screen, and what the Objects tab shows about a connection.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        private static readonly Color ArriveMark = new Color(0.35f, 0.8f, 1f, 1f);
        private Vector2 linkListScroll, linkSideScroll, linkPanLast;
        private bool linkPanning;
        private int linkHover = -1;

        /// <summary>In the Objects tab: where the object leads, in words, with the buttons to change and follow it.</summary>
        private void DrawLinkInspector(MapObject o)
        {
            // A cave module holds a copy: its places are those of the cave it came from.
            if (moduleEdit != null || !MapLink.TryRead(o, protos, map.Version, out MapLink link)) return;
            Wrap(LinkWords(link));
            DrawLinkButtons(link, o);
        }

        /// <summary>The same for the settings of the Exit grids tool.</summary>
        private void DrawExitToolLink()
        {
            var link = new MapLink { Kind = MapLink.LinkKind.ExitGrid, HasMap = true, Map = exitMap, Hex = exitTile, Level = exitElevation, Turn = exitRotation };
            Wrap(LinkWords(link));
            DrawLinkButtons(link, null);
        }

        private void DrawLinkButtons(MapLink link, MapObject from)
        {
            if (moduleEdit != null) return;
            if (GUILayout.Button(Tip("Pick on the map..."), accentStyleButton)) { OpenLinkPick(from); GUIUtility.ExitGUI(); }
            if (link.Nowhere || link.ToWorld || link.ToTown) return;
            bool here = LinkStaysHere(link);
            if (GUILayout.Button(here ? Tip("Go there") : Tip("Open that map there"))) { FollowLink(link, LinkNoun(link.Kind), from); GUIUtility.ExitGUI(); }
            if (!here && from != null) Mini("The way back is set in that map.");
        }

        private void DrawLinkPick()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back", "Link:Back"))) { CloseLinkPick(); GUIUtility.ExitGUI(); }
            string missing = LinkMissing();
            GUI.enabled = missing == null;
            if (GUILayout.Button(Tip("Done", "Link:Done"), accentStyleButton, GUILayout.Width(80))) { ApplyLinkPick(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Fit"), GUILayout.Width(44))) linkCanvas.RequestFit();
            linkCanvas.ShowRoofs = LinkToggle(!linkCanvas.ShowRoofs, "Hide roofs", linkCanvas) == false;
            linkCanvas.ShowWallBlockers = GUILayout.Toggle(linkCanvas.ShowWallBlockers, Tip("Show blocked hexes"));
            GUILayout.FlexibleSpace();
            GUILayout.Label("Where does " + (linkFrom == null ? "the next exit grid" : ObjectName(linkFrom) + " at hex " + linkFrom.Tile) + " lead?", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = Mathf.Clamp(UiWidth * 0.28f, 280f, 420f);
            DrawLinkMap(new Rect(0, top, UiWidth - sideW - 4f, UiHeight - top));
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, UiHeight - top), panelStyle);
            linkSideScroll = GUILayout.BeginScrollView(linkSideScroll);
            DrawLinkPanel(missing);
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private static bool LinkToggle(bool on, string label, MapCanvasView view)
        {
            bool now = GUILayout.Toggle(on, Tip(label));
            if (now != on) view.Touch();
            return now;
        }

        private void DrawLinkPanel(string missing)
        {
            Section("Map");
            if (GUILayout.Button(Tip("This map", "Link:This map"), !linkToWorld && linkFile == null ? accentStyleButton : GUI.skin.button)) { ShowLinkMap(null); GUIUtility.ExitGUI(); }
            if (linkPicked.IsExit && GUILayout.Button(Tip("World map", "Link:World map"), linkToWorld ? accentStyleButton : GUI.skin.button)) { linkToWorld = true; linkNote = ""; GUIUtility.ExitGUI(); }
            if (!linkPicked.HasMap) Mini("A ladder of a Fallout 1 map always stays on its own map.");
            else if (gameFs == null) Mini("Load the game folder to pick another map.");
            else DrawLinkMapList();
            if (linkNote.Length > 0) Box(linkNote);

            if (!linkToWorld)
            {
                Section("Arrival on " + (linkFile ?? "this map"));
                GUILayout.BeginHorizontal();
                foreach (int level in linkMap.PresentElevations())
                    if (GUILayout.Button(Tip("Elevation " + level, "Link:Elevation"), level == linkPicked.Level ? accentStyleButton : GUI.skin.button)) { SetLinkLevel(level); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                Wrap(linkPicked.Hex < 0 ? "Hex: not picked yet." : "Hex " + linkPicked.Hex + ", facing " + TurnName(linkPicked.Turn) + ".");
                DrawTurnControl();
            }
            foreach (string warning in LinkWarnings()) Box(warning);
            if (missing != null) Box(missing);

            if (linkFrom == null) return;
            Section("Also");
            if (linkGrids.Count > 1) linkGroup = GUILayout.Toggle(linkGroup, Tip(" All " + linkGrids.Count + " exit grids that touch", "Link:Group"));
            if (LinkCanGoBack) linkBack = GUILayout.Toggle(linkBack, Tip(" Make the way back"));
            else if (linkToWorld) Mini("The world map needs no way back.");
            else if (linkFile != null) Wrap("The way back is set in " + linkFile + ". This editor does not change that map from here: click Done, save, then click Open that map there in the Objects tab.");
        }

        private static string TurnName(int turn) { return MapConstants.RotationNames[Mathf.Clamp(turn, 0, 5)]; }

        private void DrawLinkMapList()
        {
            linkSearch = TextField("Search", linkSearch);
            string search = (linkSearch ?? "").Trim();
            List<string> found = linkFiles.Where(f => search.Length == 0 || f.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            linkListScroll = GUILayout.BeginScrollView(linkListScroll, GUILayout.Height(190));
            string clicked = null;
            foreach (string f in found.Take(200))
            {
                bool usable = LinkMapProblem(f) == null;
                if (GUILayout.Button(f + (usable ? "" : "  (not possible)"), !linkToWorld && f.Equals(linkFile, System.StringComparison.OrdinalIgnoreCase) ? accentStyleButton : usable ? GUI.skin.button : tabStyle)) clicked = f;
            }
            GUILayout.EndScrollView();
            Mini(found.Count + " map(s)." + (found.Count > 200 ? " The first 200 are shown: search for more." : ""));
            if (clicked == null) return;
            ShowLinkMap(clicked);
            GUIUtility.ExitGUI();
        }

        /// <summary>Six arrows laid out as the directions lie on screen.</summary>
        private void DrawTurnControl()
        {
            foreach (int[] row in new[] { new[] { 5, 0 }, new[] { 4, 1 }, new[] { 3, 2 } })
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(row[0] == 4 ? 0f : 24f);
                foreach (int turn in row)
                {
                    if (GUILayout.Button(Tip("", "Link:Turn" + turn), turn == linkPicked.Turn ? accentStyleButton : GUI.skin.button, GUILayout.Width(46), GUILayout.Height(26))) linkPicked.Turn = turn;
                    if (Event.current.type == EventType.Repaint)
                    {
                        Vector2 mid = GUILayoutUtility.GetLastRect().center, way = ((Vector2)LinkBack.Turns[turn]).normalized * 9f;
                        DrawArrow(mid - way, mid + way, turn == linkPicked.Turn ? ThemeBg : ArriveMark, 2f);
                    }
                    if (turn == 4) GUILayout.Space(48f);
                }
                GUILayout.EndHorizontal();
            }
        }

        private static void DrawArrow(Vector2 a, Vector2 b, Color color, float thick)
        {
            Vector2 back = (a - b) * 0.45f, side = new Vector2(-back.y, back.x) * 0.7f;
            foreach (var (from, to) in new[] { (a, b), (b, b + back + side), (b, b + back - side) })
                for (float t = 0f; t <= 1f; t += Mathf.Max(0.02f, 1f / Mathf.Max(1f, (to - from).magnitude)))
                {
                    Vector2 p = Vector2.Lerp(from, to, t);
                    DrawRect(new Rect(p.x - thick / 2f, p.y - thick / 2f, thick, thick), color);
                }
        }

        private void DrawLinkMap(Rect view)
        {
            MarkArea(GuideTarget.Map, view);
            Event e = Event.current;
            if (e.type == EventType.Layout) return;
            if (linkCanvas.PixelScale != uiScale) { linkCanvas.PixelScale = uiScale; linkCanvas.Touch(); }
            if (linkToWorld)
            {
                DrawRect(view, new Color(0.05f, 0.05f, 0.06f));
                MapLine(view, view.y + 7f, "The world map: there is no hex to pick. Click Done, or choose a map on the right.", overlayStyle);
                return;
            }
            bool inside = view.Contains(e.mousePosition);
            linkHover = inside && linkCanvas.ScreenToHex(view, e.mousePosition, out int over, out _, out _) ? over : -1;
            LinkMapInput(view, e, inside);
            if (linkCanvas.NeedsRedraw) linkCanvas.Redraw(view, linkMap, linkPicked.Level, -1, linkFile == null && linkFrom != null && linkFrom.Elevation == linkPicked.Level ? linkFrom : null, true);
            if (e.type != EventType.Repaint) return;
            if (linkCanvas.Texture != null) GUI.DrawTexture(view, linkCanvas.Texture, ScaleMode.StretchToFill, false);
            linkCanvas.DrawMarkers(view, linkMap, linkPicked.Level, protos);
            linkCanvas.DrawHoverOverlay(view, linkHover);
            if (linkPicked.Hex >= 0 && linkCanvas.HexToGui(view, linkPicked.Hex, out Vector2 at, out Vector2 half))
            {
                linkCanvas.DrawHexMarks(view, new[] { linkPicked.Hex }, ArriveMark);
                Vector2 way = (Vector2)LinkBack.Turns[Mathf.Clamp(linkPicked.Turn, 0, 5)] / 16f * Mathf.Max(half.x, 14f);
                if (view.Contains(at + way)) DrawArrow(at, at + way, ArriveMark, 3f);
            }
            MapLine(view, view.y + 7f, "Click the hex where the player arrives. R turns the player. Right drag moves the view, the wheel zooms.", overlayStyle);
            MapLine(view, view.yMax - 31f, linkHover >= 0 ? "Hex " + linkHover : "", overlaySmallStyle);
        }

        private void LinkMapInput(Rect view, Event e, bool inside)
        {
            if (e.type == EventType.MouseDown && inside)
            {
                GUIUtility.keyboardControl = 0;
                if (e.button == 0 && !e.alt) { if (linkHover >= 0) linkPicked.Hex = linkHover; e.Use(); GUIUtility.ExitGUI(); }
                linkPanning = true;
                linkPanLast = e.mousePosition;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && linkPanning)
            {
                linkCanvas.PanByGui(view, e.mousePosition - linkPanLast);
                linkPanLast = e.mousePosition;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && linkPanning) { linkPanning = false; e.Use(); }
            else if (e.type == EventType.ScrollWheel && inside) { linkCanvas.ZoomAt(view, e.mousePosition, linkCanvas.Zoom * (e.delta.y > 0 ? 0.86f : 1.16f)); e.Use(); }
            else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.R && GUIUtility.keyboardControl == 0) { linkPicked.Turn = (linkPicked.Turn + 1) % 6; e.Use(); }
        }
    }
}
