using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"Its day...": where a critter is at which hour, its rounds and what it guards. The map stays beside it, to click hexes.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] DayKinds = { "Stands at a hex", "Walks a round", "Wanders about", "Goes there and is gone" };
        private static readonly string[] Facings = { "Anywhere", "North-east", "East", "South-east", "South-west", "West", "North-west" };
        private static readonly Color DayMark = new Color(0.35f, 0.85f, 1f, 0.95f), DayDim = new Color(0.35f, 0.85f, 1f, 0.4f), GuardMark = new Color(1f, 0.35f, 0.3f, 0.95f);
        private bool dayOpen, dayPicking, dayPickGuard;
        private int selDay;
        private FalloutMap dayMap;
        private Vector2 dayScroll;

        private DayPart DayRow { get { return uses != null && selDay >= 0 && selDay < uses.Day.Parts.Count ? uses.Day.Parts[selDay] : null; } }

        private void DrawDayButton(MapObject o)
        {
            if (o.ObjectType != ObjectType.Critter || gameFs == null || gameFs.IsFallout1 || protos == null || moduleEdit != null) return;
            if (!GUILayout.Button(Tip("Its day..."))) return;
            if (usesDirty && usesOn == o && uses != null && uses.Day.On) dayOpen = true;
            else ConfirmLose(usesDirty, "script for " + uses?.Title + " has", () => { LoadUses(o); if (usesOn == o) { usesOpen = false; dayOpen = true; dayMap = map; dayPicking = false; } });
            GUIUtility.ExitGUI();
        }

        /// <summary>The day of this critter. Exporting its dialogue again gives it the old script back, so its day is also looked for by its owner.</summary>
        private SceneryScript DayOf(MapObject o, string script, SceneryScript made)
        {
            string key = (map.Name ?? "").ToUpperInvariant() + ":" + o.Id, dir = DialoguePatch.Folder(gameFs);
            if (made == null && Directory.Exists(dir))
                foreach (string file in Directory.GetFiles(dir, "*" + SceneryScript.Extension))
                {
                    SceneryScript s = null;
                    try { s = JsonUtility.FromJson<SceneryScript>(File.ReadAllText(file, Encoding.UTF8)); }
                    catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
                    if (s?.Day == null || !s.Day.On || s.Day.Critter != key || !string.Equals(s.BaseName, script, StringComparison.OrdinalIgnoreCase)) continue;
                    made = s;
                    made.ScriptIndex = DialogueSetup.LineOf(DialogueSetup.Lines(gameFs), made.Name);
                    break;
                }
            if (made == null) made = new SceneryScript { Title = ObjectName(o), Name = SceneryScript.FreeName(ObjectName(o), DialogueSetup.Lines(gameFs), "D"), BaseName = script, Day = { On = true, Level = o.Elevation, Critter = key } };
            return made;
        }

        private void DrawDay()
        {
            CritterDay d = uses.Day;
            dayScroll = GUILayout.BeginScrollView(dayScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { TrackUses(true); dayOpen = dayPicking = false; GUIUtility.ExitGUI(); }
            GUI.enabled = usesUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo"))) { UndoUses(false); GUIUtility.ExitGUI(); }
            GUI.enabled = usesUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo"))) { UndoUses(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            Bold("The day of " + uses.Title + (usesDirty ? ", unsaved" : ""));
            if (GUILayout.Button(Tip("Put it in the game", "Put day in the game"), accentStyleButton)) { TrackUses(true); FindDayCritter(); AskExportUses(); }

            Section("What it does");
            List<DayPart> order = d.InOrder.ToList();
            for (int i = 0; i < order.Count; i++)
            {
                DayPart p = order[i];
                GUILayout.BeginHorizontal();
                string when = order.Count == 1 ? "All day" : p.Hour + ":00 to " + order[(i + 1) % order.Count].Hour + ":00";
                if (GUILayout.Button(Tip(when + "  " + DayKinds[(int)p.Kind], "Day row"), p == DayRow ? accentStyleButton : GUI.skin.button, GUILayout.MinWidth(60))) { selDay = d.Parts.IndexOf(p); dayPicking = false; GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("x", "Delete day row"), GUILayout.Width(24))) { d.Parts.Remove(p); selDay = 0; dayPicking = false; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            GUI.enabled = d.Parts.Count < CritterDay.MostParts;
            if (GUILayout.Button(Tip("Add a part of the day")))
            {
                int hour = d.Parts.Count == 0 ? 8 : 0;
                while (d.Parts.Any(p => p.Hour == hour)) hour = (hour + 6) % 24 == 0 ? hour + 1 : (hour + 6) % 24;
                d.Parts.Add(new DayPart { Hour = hour, Hexes = { usesOn.Tile } });
                selDay = d.Parts.Count - 1;
                GUIUtility.ExitGUI();
            }
            GUI.enabled = true;
            if (DayRow != null) DrawDayRow(DayRow, d.Parts.Count > 1);
            DrawGuard(d);
            Section("Script");
            if (usesHad.Length > 0)
            {
                Mini("It gets a copy of its script " + usesHad + " with the day in front. Its dialogue and the rest stay. When you change " + usesHad + " later, put the day in the game again.");
                d.DropOld = GUILayout.Toggle(d.DropOld, Tip(" Leave out how it moved before", "Drop old day"));
            }
            compilerPath = TextField("sslc.exe", compilerPath);
            if (GUILayout.Button(Tip("Find sslc.exe..."))) FindCompiler();
            GUILayout.EndScrollView();
            TrackUses(false);
        }

        private void DrawDayRow(DayPart p, bool hours)
        {
            GUILayout.BeginVertical(boxStyle);
            if (hours) p.Hour = Mathf.Clamp(IntField("From hour (0-23)", p.Hour), 0, 23);
            DayKind kind = (DayKind)Pick("daykind", (int)p.Kind, DayKinds, 0);
            if (kind != p.Kind)
            {
                if (kind != DayKind.Round && p.Hexes.Count > 1) p.Hexes.RemoveRange(1, p.Hexes.Count - 1);
                p.Kind = kind;
            }
            GUILayout.Label(p.Kind == DayKind.Round ? "Hexes: " + (p.Hexes.Count == 0 ? "none" : string.Join(", ", p.Hexes)) : "Hex: " + (p.Hexes.Count == 0 ? "none" : p.Hexes[0].ToString()), wrapStyle);
            bool pick = dayPicking && !dayPickGuard;
            if (GUILayout.Toggle(pick, Tip(pick ? "Click the map, then here to stop" : "Choose on the map", "Pick day hex"), "Button") != pick) { dayPicking = !pick; dayPickGuard = false; GUIUtility.ExitGUI(); }
            if (p.Kind == DayKind.Round && p.Hexes.Count > 0 && GUILayout.Button(Tip("Remove the last hex"))) p.Hexes.RemoveAt(p.Hexes.Count - 1);
            if (p.Kind == DayKind.Stand)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Looks", GUILayout.Width(60));
                p.Facing = Pick("dayface", p.Facing + 1, Facings, 0) - 1;
                GUILayout.EndHorizontal();
            }
            if (p.Kind == DayKind.Wander) p.Radius = IntField("Hexes away, at most", p.Radius);
            if (p.Kind == DayKind.Wander || p.Kind == DayKind.Round) p.Wait = IntField("Seconds it waits", p.Wait);
            GUILayout.EndVertical();
        }

        private void DrawGuard(CritterDay d)
        {
            Section("Guard");
            d.Guards = GUILayout.Toggle(d.Guards, Tip(" It guards a place"));
            if (!d.Guards) return;
            GUILayout.BeginVertical(boxStyle);
            GUILayout.Label(d.GuardHex < 0 ? "Around itself" : "Around hex " + d.GuardHex);
            bool pick = dayPicking && dayPickGuard;
            if (GUILayout.Toggle(pick, Tip(pick ? "Click the map" : "Choose the place on the map", "Pick guard hex"), "Button") != pick) { dayPicking = !pick; dayPickGuard = true; GUIUtility.ExitGUI(); }
            if (d.GuardHex >= 0 && GUILayout.Button(Tip("Around itself", "Guard itself"))) d.GuardHex = -1;
            d.GuardRadius = IntField("Hexes away, at most", d.GuardRadius);
            d.Warnings = IntField("Warnings", d.Warnings);
            d.GuardWait = IntField("Seconds between them", d.GuardWait);
            GUILayout.Label("Says as a warning");
            d.WarnSays = TextBox("daywarn", d.WarnSays, 36f);
            GUILayout.Label("Says when it attacks");
            d.FightSays = TextBox("dayfight", d.FightSays, 36f);
            GUILayout.Label("The player may pass when");
            bool dialogue = graphDirty;
            askKinds = SceneryScript.Asks;
            try { DrawConditions(d.MayPass, "daypass"); }
            finally { graphDirty = dialogue; askKinds = DialogueKinds.CondOrder; }
            Mini(d.MayPass.Count == 0 ? "No condition: nobody may pass." : "When all of these are true, it does nothing.");
            GUILayout.EndVertical();
        }

        /// <summary>A click on the map while a hex is wanted.</summary>
        private bool PickDayHex(Rect canvasRect, Vector2 mouse)
        {
            if (!dayOpen || !dayPicking || uses == null) return false;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out _, out _)) return true;
            if (activeElevation != uses.Day.Level) { statusMessage = "It stays on elevation " + uses.Day.Level + ". Choose a hex there."; return true; }
            DayPart p = DayRow;
            if (dayPickGuard) { uses.Day.GuardHex = tile; dayPicking = false; }
            else if (p != null && p.Kind == DayKind.Round) { if (p.Hexes.Count < CritterDay.MostHexes) p.Hexes.Add(tile); }
            else if (p != null) { p.Hexes.Clear(); p.Hexes.Add(tile); dayPicking = false; }
            GUIUtility.keyboardControl = 0;
            return true;
        }

        private void DrawDayMarks(Rect canvasRect)
        {
            if (!dayOpen || uses == null || dayMap != map || activeElevation != uses.Day.Level) return;
            foreach (DayPart p in uses.Day.Parts) if (p != DayRow) canvas.DrawHexMarks(canvasRect, p.Hexes, DayDim);
            if (DayRow != null) { canvas.DrawHexMarks(canvasRect, DayRow.Hexes, DayMark); if (DayRow.Kind == DayKind.Round) canvas.DrawHexNumbers(canvasRect, DayRow.Hexes, boldStyle); }
            if (uses.Day.Guards && uses.Day.GuardHex >= 0) canvas.DrawHexMarks(canvasRect, new[] { uses.Day.GuardHex }, GuardMark);
        }

        /// <summary>Undo on the map makes the objects anew, so the critter is found again by its number.</summary>
        private void FindDayCritter()
        {
            if (map == null || map.AllTopLevelObjects().Contains(usesOn)) return;
            usesOn = map.AllTopLevelObjects().FirstOrDefault(o => o.Id == usesOn.Id && o.Pid == usesOn.Pid) ?? usesOn;
        }
    }
}
