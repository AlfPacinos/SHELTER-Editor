using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Encounter planner: the enemies. The game brings a group; others are put on the map by hand.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] EncounterSides = { "Land", "Enemies" }, FoeLooks = { "To the player", "North-east", "East", "South-east", "South-west", "West", "North-west" };
        private int encounterSide, foeLooks;
        /// <summary>The enemies of the plan, and those of the open map.</summary>
        private EncounterMeet planMeet, mapMeet;
        private EncounterFoe encounterFoe;
        private string foeGroup = "";
        private EncounterPlan.Person dragPerson;

        private bool HaveEncounters()
        {
            if (encounters == null) LoadEncounters();
            if (encounters != null) return true;
            Mini("This game has no " + EncounterBook.List + ".");
            return false;
        }

        private void DrawPlanEnemies()
        {
            if (!HaveEncounters()) return;
            if (editGroup != null) { DrawGroup(); return; }
            Section("The game brings a group");
            if (planMeet == null)
            {
                Mini("Each time, the game puts a group near the player. How many come changes, and the difficulty counts.");
                if (GUILayout.Button(Tip("Add a group"))) { planMeet = new EncounterMeet(); GUIUtility.ExitGUI(); }
            }
            else
            {
                DrawMeet(planMeet);
                if (GUILayout.Button(Tip("Take the group away"))) { planMeet = null; GUIUtility.ExitGUI(); }
                Mini("After Make this map, save the map. Then click Add this encounter to the game in the Map tab.");
            }
            Section("Put them on the map yourself");
            Mini("They are always there, at the same place, with the weapons and the behaviour of their group.");
            string[] names = encounters.Groups.Select(g => g.Name).ToArray();
            if (names.Length == 0) return;
            if (foeGroup.Length == 0) foeGroup = planMeet != null && planMeet.Line.Group.Length > 0 ? planMeet.Line.Group : names[0];
            GUILayout.Label("From the group");
            int at = Mathf.Max(0, Array.FindIndex(names, n => n.Equals(foeGroup, StringComparison.OrdinalIgnoreCase)));
            foeGroup = names[Pick("encfoes", at, names, 0)];
            DrawFoes(EncounterFoe.In(encounters, encounters.Groups[at]));
            GUILayout.Label("They look");
            foeLooks = Pick("encfoelooks", foeLooks, FoeLooks, 0);
            Mini(encounterPlan.People.Count + " on the map. Click a picture, then the map. With Move you can drag them; a right click takes them away.");
        }

        private void DrawFoes(List<EncounterFoe> foes)
        {
            if (foes.Count == 0) { Mini("Nobody alive is in this group."); return; }
            const int columns = 3;
            for (int i = 0; i < foes.Count; i += columns)
            {
                GUILayout.BeginHorizontal();
                foreach (EncounterFoe f in foes.Skip(i).Take(columns))
                {
                    bool on = encounterTool == EncounterTool.Enemy && encounterFoe != null && encounterFoe.Pid == f.Pid && encounterFoe.Group == f.Group && encounterFoe.Weapon == f.Weapon;
                    GUILayout.BeginVertical(on ? boxStyle : GUIStyle.none, GUILayout.Width(104f));
                    Texture2D face = protos.TryGet(f.Pid, out ProtoInfo p) ? thumbs.ForObject(canvas.Art, p.Fid, 3) : null;
                    if (GUILayout.Button(new GUIContent(face, UiTips.Tip("foe", "Enc:foe").tooltip), GUILayout.Width(100f), GUILayout.Height(84f))) { if (on) DropEncounterPick(); else { encounterFoe = f; encounterTool = EncounterTool.Enemy; } }
                    Mini((p == null || string.IsNullOrEmpty(p.Name) ? "Critter " + f.Pid : p.Name) + (f.Weapon >= 0 ? ", " + (ItemNameOf(f.Weapon) ?? "armed") : ""));
                    GUILayout.EndVertical();
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>The fields of one encounter: who, how many, when and where. Only a new group touches the open file.</summary>
        private void DrawMeet(EncounterMeet m)
        {
            bool dirtyWas = encounterDirty, changedWas = encounterChanged;
            int groups = encounters.Groups.Count;
            DrawLine(m.Line);
            if (encounters.Groups.Count == groups) { encounterDirty = dirtyWas; encounterChanged = changedWas; }
            EncounterBook.Group g = encounters.Groups.Find(x => x.Name.Equals(m.Line.Group, StringComparison.OrdinalIgnoreCase));
            if (g != null) Mini("In this group: " + string.Join(", ", EncounterFoe.In(encounters, g).Select(f => protos.TryGet(f.Pid, out ProtoInfo p) && !string.IsNullOrEmpty(p.Name) ? p.Name : "critter " + f.Pid).Distinct()) + ".");
            GUILayout.Space(4);
            if (GUILayout.Button(Tip("Pick areas on the world map..."))) { OpenAreas(m); GUIUtility.ExitGUI(); }
            Mini(m.Areas.Count == 0 ? "No area picked yet." : AreaReport(m));
        }

        private EncounterPlan.Person PersonAt(int hex)
        {
            if (hex < 0) return null;
            MapScenePainter.HexCenter(hex, out float x, out float y);
            // A click on the body counts, not only one on the feet.
            return encounterPlan.People.Select(p => { MapScenePainter.HexCenter(p.Tile, out float px, out float py); return (p, dx: Mathf.Abs(px - x), up: py - y); })
                .Where(p => p.dx <= 20f && p.up >= -14f && p.up <= 62f).OrderBy(p => p.dx + Mathf.Abs(p.up)).Select(p => p.p).FirstOrDefault();
        }

        private string PersonProblem(int hex, EncounterPlan.Person except)
        {
            if (hex < 0 || !encounterPlan.Backdrop.Open.Contains(hex)) return "They need open ground inside the exits.";
            if (hex == encounterPlan.Start) return "The player starts there.";
            if (encounterPlan.People.Any(p => p != except && p.Tile == hex)) return "Somebody stands there.";
            if (encounterMade == null || except != null && except.Tile == hex) return null;
            return CaveCheck.Blocked(encounterMade, encounterPlan.Backdrop.Level, protos).Contains(hex) ? "Something is in the way there." : null;
        }

        /// <summary>The mouse for people. Null: the other tools go on. Hex: -1 outside of the picture.</summary>
        private string PeopleMouse(EventType type, int button, int hex, ref bool used)
        {
            if (dragPerson != null)
            {
                if (type == EventType.MouseUp)
                {
                    EncounterPlan.Person p = dragPerson;
                    dragPerson = null;
                    used = true;
                    if (hex >= 0 && hex != p.Tile) { if (PersonProblem(hex, p) is string no) statusMessage = no; else { ChangeEncounter(); p.Tile = hex; } }
                }
                else if (type == EventType.MouseDrag) used = true;
                return "Let go where they should stand.";
            }
            bool enemy = encounterTool == EncounterTool.Enemy;
            if (!enemy && encounterTool != EncounterTool.Move) return null;
            EncounterPlan.Person at = PersonAt(hex);
            if (type == EventType.MouseDown && hex >= 0 && button <= 1 && (enemy || at != null))
            {
                used = true;
                if (at != null && button == 1) { ChangeEncounter(); encounterPlan.People.Remove(at); }
                else if (button == 1) DropEncounterPick();
                else if (at != null && !enemy) dragPerson = at;
                else if (button == 0 && encounterFoe != null && PersonProblem(hex, null) == null)
                {
                    ChangeEncounter();
                    encounterPlan.People.Add(new EncounterPlan.Person { Foe = encounterFoe, Tile = hex, Rotation = foeLooks - 1 });
                }
            }
            if (enemy) return encounterFoe == null ? "Pick somebody under Enemies on the right first." : at != null ? "Right click takes them away." : "Click where they should stand. Right click on free ground or Esc: let go.";
            return at != null ? "Drag to move them, right click to take them away." : null;
        }

        private void MarkPeople(Rect view, int square, ref string hint)
        {
            if (square < 0 || dragPerson == null && encounterTool != EncounterTool.Enemy && encounterTool != EncounterTool.Move) return;
            float z = encounterZoom / uiScale;
            Vector2 mouse = Event.current.mousePosition;
            int hex = HexMath.WorldToHex(encounterMidX + (mouse.x - view.center.x) / z, encounterMidY + (mouse.y - view.center.y) / z, out _);
            if (hex < 0) return;
            void Mark(int h, Color c) { Vector2 p = EncounterPoint(view, h); float r = Mathf.Max(3f, 14f * z); DrawRect(new Rect(p.x - r, p.y - r * 0.5f, r * 2f, r), c); }
            EncounterPlan.Person at = dragPerson == null ? PersonAt(hex) : null;
            if (at != null) { Mark(at.Tile, new Color(1f, 0.75f, 0.2f, 0.45f)); return; }
            if (dragPerson == null && (encounterTool != EncounterTool.Enemy || encounterFoe == null)) return;
            string problem = PersonProblem(hex, dragPerson);
            Mark(hex, problem == null ? new Color(0.3f, 0.9f, 0.4f, 0.6f) : new Color(0.95f, 0.3f, 0.2f, 0.6f));
            if (problem != null) hint = problem;
        }
    }
}
