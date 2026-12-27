using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Encounter planner: the picture of the map, and the mouse on it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Texture2D encounterPicture;
        private uint[] encounterPixels;
        private bool encounterStale;
        private EncounterPlan.Spot encounterDrag;
        private int encounterDragX, encounterDragY, encounterLastSquare = -1;
        private bool encounterDragStart;
        private readonly Dictionary<EncounterKit.Lot, Texture2D> encounterLotPictures = new Dictionary<EncounterKit.Lot, Texture2D>();

        private void DropEncounterPicture()
        {
            if (encounterPicture != null) Destroy(encounterPicture);
            encounterPicture = null;
            foreach (Texture2D t in encounterLotPictures.Values) if (t != null) Destroy(t);
            encounterLotPictures.Clear();
        }

        private Vector2 EncounterPoint(Rect view, int hex)
        {
            MapScenePainter.HexCenter(hex, out float x, out float y);
            float z = encounterZoom / uiScale;
            return new Vector2(view.center.x + (x - encounterMidX) * z, view.center.y + (y - encounterMidY) * z);
        }

        private void DrawEncounterView(Rect view)
        {
            MarkArea(GuideTarget.Map, view);
            DrawRect(view, new Color(0.05f, 0.05f, 0.06f));
            if (encounterPlan == null) { GUI.Label(new Rect(view.x + 20f, view.y + 20f, view.width - 40f, 30f), "Reading the encounter maps of the game...", overlaySmallStyle); return; }
            Event e = Event.current;
            int width = Mathf.Max(64, Mathf.RoundToInt(view.width * uiScale)), height = Mathf.Max(64, Mathf.RoundToInt(view.height * uiScale));
            if (e.type == EventType.Repaint && (encounterStale || encounterMoved || encounterPicture == null || encounterPicture.width != width || encounterPicture.height != height)) RenderEncounter(width, height);
            if (encounterPicture != null) GUI.DrawTexture(view, encounterPicture);
            EventType type = e.type == EventType.Ignore && e.rawType == EventType.MouseUp ? EventType.MouseUp : e.type;
            if (EncounterLook(type, e.button, e.mousePosition - view.center, e.delta, view.Contains(e.mousePosition))) { e.Use(); type = EventType.Used; }
            float z = encounterZoom / uiScale;
            int hex = HexMath.WorldToHex(encounterMidX + (e.mousePosition.x - view.center.x) / z, encounterMidY + (e.mousePosition.y - view.center.y) / z, out _);
            int square = view.Contains(e.mousePosition) && hex >= 0 && hex < MapConstants.HexCount ? HexShift.SquareOf(hex) : -1;
            string hint = EncounterMouse(type, e.button, square, hex, out bool used);
            if (used) e.Use();
            if (e.type == EventType.Repaint) DrawEncounterMarks(view, square, ref hint);
            DrawRect(new Rect(view.x, view.yMax - 28f, view.width, 28f), new Color(0.05f, 0.05f, 0.06f, 0.8f));
            GUI.Label(new Rect(view.x + 8f, view.yMax - 24f, view.width - 16f, 20f), hint, overlaySmallStyle);
        }

        private EncounterPlan.Spot EncounterSpotAt(int square)
        {
            if (square < 0) return null;
            return encounterPlan.Lots.Concat(encounterPlan.Small).FirstOrDefault(l => l.Squares().Contains(square))
                ?? encounterPlan.Small.Concat(encounterPlan.Lots).FirstOrDefault(l => l.Squares().SelectMany(s => GroupGround.Near(s, true)).Contains(square));
        }

        /// <summary>What the mouse does with the tool that is on. Returns the line of help below the picture.</summary>
        private string EncounterMouse(EventType type, int button, int square, int hex, out bool used)
        {
            used = type == EventType.MouseMove;
            bool left = button == 0;
            string people = PeopleMouse(type, button, square >= 0 ? hex : -1, ref used);
            if (people != null) return people;
            switch (encounterTool)
            {
                case EncounterTool.Move:
                    if (type == EventType.MouseDown && square >= 0)
                    {
                        EncounterPlan.Spot spot = EncounterSpotAt(square);
                        encounterDragStart = left && spot == null && HexLattice.Disc(encounterPlan.Start, 2).Contains(hex);
                        if (left && spot != null) { encounterDrag = spot; encounterDragX = spot.X - square % 100; encounterDragY = spot.Y - square / 100; }
                        else if (!left && spot != null) { ChangeEncounter(); if (!encounterPlan.Lots.Remove(spot)) encounterPlan.Small.Remove(spot); }
                        else if (left && !encounterDragStart) encounterPan = true;
                        used = true;
                    }
                    else if (type == EventType.MouseDrag && (encounterDrag != null || encounterDragStart)) used = true;
                    else if (type == EventType.MouseUp && (encounterDrag != null || encounterDragStart)) { DropEncounterDrag(square, hex); used = true; }
                    return "Drag a lot, or a small thing, to another place. Drag the green mark to move the player's start. Right click takes a lot away. Wheel: zoom. Drag empty ground: move the view.";
                case EncounterTool.Place:
                    if (type == EventType.MouseDown && square >= 0)
                    {
                        if (left) PlaceEncounterLot(square); else if (button == 1) DropEncounterPick();
                        used = true;
                    }
                    return encounterLot == null ? "Pick a lot in the panel on the right first." : "Click where " + encounterLot.Label + " should stand. Right click or Esc: let go of it.";
                default:
                    if ((type == EventType.MouseDown || type == EventType.MouseDrag) && square >= 0)
                    {
                        if (type == EventType.MouseDown) { ChangeEncounter(); encounterLastSquare = -1; }
                        if (square != encounterLastSquare) { encounterPlan.PaintWoods(square, 1 + encounterBrush * 2, left && encounterTool == EncounterTool.Forest); encounterStale = true; }
                        encounterLastSquare = square;
                        used = true;
                    }
                    return "Hold the left button and drag to " + (encounterTool == EncounterTool.Forest ? "paint forest. The right button takes it away." : "take forest away.");
            }
        }

        private void ChangeEncounter() { encPlanUndo.Push(encounterPlan); encounterByHand = encounterStale = true; }

        private void DropEncounterDrag(int square, int hex)
        {
            EncounterPlan.Spot spot = encounterDrag;
            bool start = encounterDragStart;
            encounterDrag = null; encounterDragStart = false;
            if (square < 0) return;
            if (start)
            {
                if (!encounterPlan.Backdrop.Open.Contains(hex) || encounterPlan.Backdrop.Solid.Contains(hex) || EncounterSpotAt(square) != null) { statusMessage = "The player needs open ground to start on."; return; }
                ChangeEncounter();
                encounterPlan.Start = hex;
                return;
            }
            int x = square % 100 + encounterDragX, y = square / 100 + encounterDragY;
            if (x == spot.X && y == spot.Y) return;
            if (encounterPlan.Problem(spot.Lot, x, y, spot) != null) return;
            ChangeEncounter();
            spot.X = x; spot.Y = y;
        }

        private void PlaceEncounterLot(int square)
        {
            if (encounterLot == null || encounterPlan.Problem(encounterLot, square % 100, square / 100) != null) return;
            ChangeEncounter();
            encounterPlan.Lots.Add(new EncounterPlan.Spot { Lot = encounterLot, X = square % 100, Y = square / 100 });
        }

        private void DrawEncounterMarks(Rect view, int square, ref string hint)
        {
            void Mark(int s, Color c) { Vector2 p = EncounterPoint(view, BuildingGeometry.HexesOf(s)[0]); float r = Mathf.Max(2f, 10f * encounterZoom / uiScale); DrawRect(new Rect(p.x - r, p.y - r * 0.6f, r * 2f, r * 1.2f), c); }
            Color good = new Color(0.3f, 0.9f, 0.4f, 0.55f), bad = new Color(0.95f, 0.3f, 0.2f, 0.6f), over = new Color(1f, 0.75f, 0.2f, 0.35f);
            Vector2 start = EncounterPoint(view, encounterDragStart && square >= 0 ? BuildingGeometry.HexesOf(square)[0] : encounterPlan.Start);
            DrawRect(new Rect(start.x - 6f, start.y - 4f, 12f, 8f), Color.black);
            DrawRect(new Rect(start.x - 5f, start.y - 3f, 10f, 6f), new Color(0.3f, 1f, 0.4f));
            MarkPeople(view, square, ref hint);
            if (encounterDrag != null && square >= 0)
            {
                var at = new EncounterPlan.Spot { Lot = encounterDrag.Lot, X = square % 100 + encounterDragX, Y = square / 100 + encounterDragY };
                string problem = encounterPlan.Problem(at.Lot, at.X, at.Y, encounterDrag);
                if (at.Fits) foreach (int s in at.Squares()) Mark(s, problem == null ? good : bad);
                hint = problem ?? encounterDrag.Lot.Label + ": let go to put it here.";
            }
            else if (encounterTool == EncounterTool.Place && encounterLot != null && square >= 0)
            {
                var at = new EncounterPlan.Spot { Lot = encounterLot, X = square % 100, Y = square / 100 };
                string problem = encounterPlan.Problem(at.Lot, at.X, at.Y);
                if (at.Fits) foreach (int s in at.Squares()) Mark(s, problem == null ? good : bad);
                if (problem != null) hint = problem;
            }
            else if (encounterTool == EncounterTool.Move && EncounterSpotAt(square) is EncounterPlan.Spot spot)
            {
                foreach (int s in spot.Squares()) Mark(s, over);
                hint = spot.Lot.Label + ". Drag to move it, right click to take it away.";
            }
        }

        private void DrawEncounterLots()
        {
            string[] kinds = encounterKit.Lots.Concat(encounterKit.Ruins).Select(l => l.Kind).Distinct().OrderBy(k => k).ToArray();
            int at = Mathf.Max(0, Array.IndexOf(kinds, encounterKind));
            encounterKind = kinds[Choice("enckind", "Kind of lot", at, kinds)];
            List<EncounterKit.Lot> lots = encounterKit.Lots.Concat(encounterKit.Ruins).Where(l => l.Kind == encounterKind).ToList();
            if (encounterLot != null && encounterTool == EncounterTool.Place && GUILayout.Button(Tip("Deselect", "Enc:Deselect"))) { DropEncounterPick(); GUIUtility.ExitGUI(); }
            const int columns = 2;
            for (int i = 0; i < lots.Count; i += columns)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < i + columns; k++)
                {
                    if (k >= lots.Count) { GUILayout.FlexibleSpace(); continue; }
                    EncounterKit.Lot lot = lots[k];
                    GUILayout.BeginVertical(lot == encounterLot && encounterTool == EncounterTool.Place ? boxStyle : GUIStyle.none, GUILayout.Width(126f));
                    if (GUILayout.Button(new GUIContent(EncounterLotPicture(lot), UiTips.Tip("lot", "Enc:lot").tooltip), GUILayout.Width(122f), GUILayout.Height(84f))) 
                    {
                        // A second click on the same picture lets go of it.
                        if (lot != encounterLot || encounterTool != EncounterTool.Place) { encounterLot = lot; encounterTool = EncounterTool.Place; } else DropEncounterPick();
                    }
                    Mini(lot.Map);
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
        }

        private Texture2D EncounterLotPicture(EncounterKit.Lot lot)
        {
            if (encounterLotPictures.TryGetValue(lot, out Texture2D known)) return known;
            FalloutMap scratch = FalloutMap.CreateNew("LOT.MAP", FalloutGame.Fallout2);
            EncounterBuilder.Put(encounterKit, scratch, 0, lot, 50, 50);
            var squares = new HashSet<int>(lot.Shape.SelectMany(s => GroupGround.Near((50 + s.y) * 100 + 50 + s.x, true)));
            foreach (int s in squares) if (GroundFill.IsEmpty(scratch.Tiles[0][s])) scratch.Tiles[0][s] = (scratch.Tiles[0][s] & 0xFFFF0000u) | (uint)groundLibrary.Sand.TileAt(s, (0, 0));
            return encounterLotPictures[lot] = MapPreview.Render(scratch, canvas.Art, 240, 164);
        }
    }
}
