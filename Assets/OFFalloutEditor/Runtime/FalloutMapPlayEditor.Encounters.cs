using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Random encounters in the world map editor: which table each square of the map uses, painting squares, undo and saving.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private EncounterBook encounters;
        private bool encountersOpen, encounterDirty, encounterChanged, squarePaint, squarePainting;
        private (int x, int y) selSquare = (-1, -1);
        private readonly SnapshotUndo<string> encounterUndo = new SnapshotUndo<string>(s => s);
        private string encounterText;
        private Vector2 encounterScroll;

        private void ResetEncounters()
        {
            encounters = null; encountersOpen = false; encounterDirty = false; encounterChanged = false; squarePaint = false; squarePainting = false;
            selSquare = (-1, -1); encounterText = null; editTable = null; editGroup = null;
            encounterUndo.Clear();
        }

        private void LoadEncounters()
        {
            bool open = encountersOpen;
            ResetEncounters();
            encounters = EncounterBook.Load(gameFs);
            encountersOpen = open && encounters != null;
            if (encounters != null) encounterText = encounters.Snapshot();
        }

        private void DrawEncounterSwitch()
        {
            bool on = GUILayout.Toggle(encountersOpen, Tip("Encounters"), "Button");
            if (on == encountersOpen) return;
            if (on && encounters == null)
            {
                LoadEncounters();
                if (encounters == null) { ShowMessage("Encounters", "This game has no " + EncounterBook.List + "."); return; }
            }
            encountersOpen = on;
            GUIUtility.ExitGUI();
        }

        private void EncounterEdited() { encounterDirty = true; encounterChanged = true; }

        /// <summary>One undo step for each finished change: a stroke ends, or a text field is left.</summary>
        private void TrackEncounters(bool now)
        {
            if (encounters == null || !encounterChanged) return;
            if (!now && (Event.current.type != EventType.Repaint || squarePainting || GUIUtility.keyboardControl != 0)) return;
            encounterChanged = false;
            string text = encounters.Snapshot();
            if (text == encounterText) return;
            encounterUndo.Push(encounterText);
            encounterText = text;
        }

        private void UndoEncounters(bool redo)
        {
            TrackEncounters(true);
            string back = redo ? encounterUndo.Redo(encounterText) : encounterUndo.Undo(encounterText);
            if (back == null) return;
            string table = editTable?.Name, group = editGroup?.Name;
            encounters = EncounterBook.Read(back, encounters);
            encounterText = back;
            editTable = table == null ? null : encounters.TableOf(table);
            editGroup = group == null ? null : encounters.Groups.Find(g => g.Name == group);
            encounterDirty = true;
            statusMessage = redo ? "Encounters: redo." : "Encounters: undo.";
        }

        private bool SaveEncounters()
        {
            if (encounters == null || !encounterDirty) return true;
            try
            {
                TrackEncounters(true);
                gameFs.NeedVisible(EncounterBook.List);
                encounters.Save(gameFs);
                LoadEncounters();
                return true;
            }
            catch (Exception ex) { ShowMessage("Encounters are not saved", ex.Message); return false; }
        }

        private static Color OftenColor(EncounterBook.Square s)
        {
            int most = s.Often.Max(o => Array.FindIndex(EncounterBook.HowOften, h => h.Equals(o, StringComparison.OrdinalIgnoreCase)));
            Color[] c = { new Color(0.6f, 0.6f, 0.6f, 0.10f), new Color(0.2f, 0.7f, 1f, 0.18f), new Color(0.3f, 0.9f, 0.3f, 0.20f), new Color(1f, 0.85f, 0.2f, 0.24f), new Color(1f, 0.5f, 0.1f, 0.30f), new Color(1f, 0.15f, 0.1f, 0.36f) };
            return c[Mathf.Clamp(most, 0, 5)];
        }

        /// <summary>The squares over the world map. Those with the picked square's table have a bright edge.</summary>
        private void DrawSquares(Rect local)
        {
            float size = EncounterBook.SquareSize * worldZoom;
            string table = editTable != null ? editTable.Name : encounters.Squares.TryGetValue(selSquare, out EncounterBook.Square at) ? at.Table : null;
            foreach (EncounterBook.Square s in encounters.Squares.Values)
            {
                Vector2 p = WorldToScreen(local, s.X * EncounterBook.SquareSize, s.Y * EncounterBook.SquareSize);
                if (p.x > local.width || p.y > local.height || p.x + size < 0 || p.y + size < 0) continue;
                DrawRect(new Rect(p.x + 0.5f, p.y + 0.5f, size - 1f, size - 1f), OftenColor(s));
                if (areaMeet != null) { if (areaMeet.Areas.Contains((s.X, s.Y))) DrawRect(new Rect(p.x + 0.5f, p.y + 0.5f, size - 1f, size - 1f), new Color(1f, 1f, 1f, 0.62f)); continue; }
                if (s.Table.Equals(table, StringComparison.OrdinalIgnoreCase)) Frame(new Rect(p.x + 1f, p.y + 1f, size - 2f, size - 2f), new Color(1f, 1f, 1f, 0.55f), 1f);
                if (selSquare == (s.X, s.Y)) Frame(new Rect(p.x, p.y, size, size), new Color(1f, 0.6f, 0.15f), 3f);
            }
        }

        private static void Frame(Rect r, Color c, float w)
        {
            DrawRect(new Rect(r.x, r.y, r.width, w), c); DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            DrawRect(new Rect(r.x, r.y, w, r.height), c); DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        /// <summary>Left click picks a square, or paints with the picked one. The other buttons move the map as always.</summary>
        private bool HandleSquareInput(Rect view)
        {
            if (areaMeet != null) return HandleAreaInput(view);
            Event e = Event.current;
            if (e.type == EventType.MouseUp && squarePainting) { squarePainting = false; e.Use(); return true; }
            bool down = e.type == EventType.MouseDown && e.button == 0 && view.Contains(e.mousePosition);
            if (!down && !(e.type == EventType.MouseDrag && squarePainting)) return false;
            Vector2 w = ScreenToWorld(view, e.mousePosition);
            EncounterBook.Square s = encounters.At(w.x, w.y);
            if (down) GUIUtility.keyboardControl = 0;
            if (squarePaint && encounters.Squares.TryGetValue(selSquare, out EncounterBook.Square from))
            {
                squarePainting = true;
                if (s != null && s != from && (s.Table != from.Table || !s.Often.SequenceEqual(from.Often))) { s.Table = from.Table; s.Often = from.Often.ToArray(); EncounterEdited(); }
            }
            else if (s != null) { selSquare = (s.X, s.Y); editTable = encounters.TableOf(s.Table); editGroup = null; }
            e.Use();
            return true;
        }

        private void DrawEncounterPanel()
        {
            encounterScroll = GUILayout.BeginScrollView(encounterScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle);
            if (areaMeet != null) DrawAreaPanel();
            else if (editGroup != null) DrawGroup();
            else if (!encounters.Squares.TryGetValue(selSquare, out EncounterBook.Square s)) Box("Click a square of the world map to see whom one can meet there. Colours: grey nothing, blue rare, green uncommon, yellow common, orange frequent, red always.");
            else { DrawSquare(s); if (editTable != null) DrawTable(); }
            GUILayout.EndScrollView();
        }

        private void DrawSquare(EncounterBook.Square s)
        {
            Bold("Square " + s.X + ", " + s.Y + "  (" + s.Terrain + ")");
            for (int i = 0; i < 3; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(EncounterBook.Times[i], GUILayout.Width(90));
                int was = Mathf.Max(0, Array.FindIndex(EncounterBook.HowOften, h => h.Equals(s.Often[i], StringComparison.OrdinalIgnoreCase)));
                int now = Pick("encoften" + i, was, EncounterBook.HowOften, 0);
                GUILayout.EndHorizontal();
                if (now != was) { s.Often[i] = EncounterBook.HowOften[now]; EncounterEdited(); }
            }
            GUILayout.Label("Table: who can be met");
            string[] names = encounters.Tables.Select(t => t.Name + (t.About.Length > 0 ? "  (" + t.About + ")" : "")).ToArray();
            int at = encounters.Tables.IndexOf(encounters.TableOf(s.Table)), to = Pick("enctable", Mathf.Max(0, at), names, 0);
            if (to != at) { s.Table = encounters.Tables[to].Name; editTable = encounters.Tables[to]; EncounterEdited(); GUIUtility.ExitGUI(); }
            squarePaint = GUILayout.Toggle(squarePaint, Tip(" Paint this square onto others"));
            if (squarePaint) Mini("Drag over the map. Each square you touch gets this table and how often.");
        }
    }
}
