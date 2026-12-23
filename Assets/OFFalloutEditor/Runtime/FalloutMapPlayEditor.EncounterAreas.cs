using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Picks the squares of the world map where an encounter can happen, and puts it in the game's files.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private EncounterMeet areaMeet;
        private bool areaPainting, areaAdding;
        private (int x, int y) areaLast = (-1, -1);

        private void OpenAreas(EncounterMeet m)
        {
            OpenWorldMapEditor();
            if (!worldMapOpen) return;
            areaMeet = m;
            encountersOpen = true;
            areaLast = (-1, -1);
        }

        private void CloseAreas() { if (areaMeet != null) encountersOpen = false; areaMeet = null; areaPainting = false; }

        private bool HandleAreaInput(Rect view)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseUp && areaPainting) { areaPainting = false; e.Use(); return true; }
            bool down = e.type == EventType.MouseDown && e.button == 0 && view.Contains(e.mousePosition);
            if (!down && !(e.type == EventType.MouseDrag && areaPainting)) return false;
            Vector2 w = ScreenToWorld(view, e.mousePosition);
            PaintArea(encounters.At(w.x, w.y), down);
            e.Use();
            return true;
        }

        /// <summary>The first square says whether the stroke adds or takes away.</summary>
        private void PaintArea(EncounterBook.Square s, bool first)
        {
            if (s == null) return;
            if (first) { areaPainting = true; areaAdding = !areaMeet.Areas.Contains((s.X, s.Y)); }
            areaLast = (s.X, s.Y);
            if (areaAdding) areaMeet.Areas.Add((s.X, s.Y)); else areaMeet.Areas.Remove((s.X, s.Y));
        }

        private static bool NeverHappens(EncounterBook.Square s) { return s.Often.All(o => o.Equals("None", StringComparison.OrdinalIgnoreCase)); }

        private string AreaReport(EncounterMeet m)
        {
            List<EncounterBook.Square> all = encounters.Squares.Where(s => m.Areas.Contains(s.Key)).Select(s => s.Value).ToList();
            int never = all.Count(NeverHappens);
            string land = string.Join(", ", all.GroupBy(s => s.Terrain).OrderByDescending(g => g.Count()).Select(g => g.Count() + " " + g.Key.ToLowerInvariant()));
            return all.Count + (all.Count == 1 ? " area: " : " areas: ") + land + "." + (never > 0 ? " In " + never + " of them nothing ever happens: change that under Encounters in the World Map." : "");
        }

        private static int ChanceOf(EncounterLine l) { if (l.Raw == null) return l.Chance; Match m = Regex.Match(l.Raw, @"chance:\s*(\d+)", RegexOptions.IgnoreCase); return m.Success ? int.Parse(m.Groups[1].Value) : 0; }

        private void DrawAreaPanel()
        {
            Bold("Where can it happen?");
            Box("Click a square, or drag over many. Picked squares are white. Click one to take it out again. The colours show how often something happens: grey never, blue rare, green uncommon, yellow common, orange frequent, red always.");
            Mini(areaMeet.Areas.Count == 0 ? "No area picked yet." : AreaReport(areaMeet));
            if (encounters.Squares.TryGetValue(areaLast, out EncounterBook.Square s))
            {
                EncounterBook.Table t = encounters.TableOf(s.Table);
                GUILayout.Space(6);
                Bold("Square " + s.X + ", " + s.Y + "  (" + s.Terrain + ")");
                Mini("Morning: " + s.Often[0] + ", afternoon: " + s.Often[1] + ", night: " + s.Often[2] + ".");
                if (t != null)
                {
                    int all = t.Lines.Sum(ChanceOf) + areaMeet.Line.Chance;
                    if (all > 0) Mini("Here it is about " + Mathf.Max(1, Mathf.RoundToInt(100f * areaMeet.Line.Chance / all)) + " of 100 encounters. The others here stay: " + t.Lines.Count + " of " + (t.About.Length > 0 ? t.About : t.Name) + ".");
                }
            }
            GUILayout.Space(6);
            GUI.enabled = areaMeet.Areas.Count > 0;
            if (GUILayout.Button(Tip("Clear areas"))) areaMeet.Areas.Clear();
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Done", "Areas done"), accentStyleButton)) { worldMapOpen = false; CloseAreas(); GUIUtility.ExitGUI(); }
        }

        /// <summary>Why the encounter cannot be added, or null.</summary>
        private string MeetProblem(EncounterMeet m)
        {
            if (!MapNaming.IsValidMapName(map.Name, out string wrong)) return wrong;
            if (dirty || pendingCommit || string.IsNullOrEmpty(currentPath)) return "Save the map first: click Save at the top.";
            if (!gameFs.FileExists("maps/" + MapNaming.Normalize(map.Name).ToLowerInvariant())) return "The game does not have " + map.Name + " yet. Save it in the maps folder of the game, or of your mod.";
            if (m.Areas.Count == 0) return "Pick the areas where it can happen.";
            string line = m.Line.Problem(new HashSet<string>(encounters.Groups.Select(g => g.Name.ToLowerInvariant())));
            return line == null ? null : "The encounter is not ready: " + line + ".";
        }

        private void AddMeet(EncounterMeet m)
        {
            string problem = MeetProblem(m);
            if (problem != null) { ShowMessage("Not yet", problem); return; }
            ShowConfirm("Add this encounter to the game?", "On " + map.Name + " the player meets " + m.Line.Min + " to " + m.Line.Max + " of " + EncounterMeet.Plain(m.Line.Group) + ", in " + m.Areas.Count + " areas of the world map. The other encounters there stay.\n\nThis changes data\\maps.txt, data\\worldmap.txt and text\\english\\game\\worldmap.msg; copies are kept." + (encounterDirty ? " Your other changes under Encounters in the World Map are saved with it." : ""), () => WriteMeet(m));
        }

        private bool WriteMeet(EncounterMeet m)
        {
            TrackEncounters(true);
            string before = encounters.Snapshot();
            try
            {
                string terrain = encounters.Squares.Where(s => m.Areas.Contains(s.Key)).GroupBy(s => s.Value.Terrain).OrderByDescending(g => g.Count()).First().Key;
                gameFs.NeedVisible(MapMusic.ListPath, EncounterBook.List, EncounterBook.SaidList);
                (int number, string look) = EncounterMaps.Prepare(gameFs, map, protos, terrain);
                if (m.Was != null) encounters.Remove(m.Was);
                m.Line.Map = look;
                if (string.IsNullOrWhiteSpace(m.Line.Said)) m.Line.Said = EncounterMeet.Plain(m.Line.Group) + ".";
                encounters.Place(m.Line, m.Areas);
                encounters.Save(gameFs);
                m.Was = m.Line.Write();
                ForgetEncounterLists();
                if (map.MapIndex != number) { StartMapStep(); map.MapIndex = number; EndMapStep(); WriteCurrent(currentPath, map.Name); }
                statusMessage = "The player can meet it now in " + m.Areas.Count + " areas. Start a new game to see it.";
                return true;
            }
            catch (Exception ex)
            {
                encounters = EncounterBook.Read(before, encounters);
                ShowMessage("The encounter was not added", ex.Message);
                return false;
            }
        }

        private void TakeMeetOut(string written)
        {
            string before = encounters.Snapshot();
            try
            {
                encounters.Remove(written);
                encounters.Save(gameFs);
                if (mapMeet != null && mapMeet.Was == written) mapMeet.Was = null;
                ForgetEncounterLists();
                statusMessage = "The encounter is out of the game. The map stays.";
            }
            catch (Exception ex) { encounters = EncounterBook.Read(before, encounters); ShowMessage("The encounter was not taken out", ex.Message); }
        }

        /// <summary>The files changed: everything read from them is read again when it is needed.</summary>
        private void ForgetEncounterLists()
        {
            encounterMaps = null;
            mapIndexLookup = null; mapNumbers = null; mapMusicFor = null;
            if (!worldDirty) worldLocations = null;
            encounters = null; encounterDirty = encounterChanged = false; encounterText = null;
            editTable = null; editGroup = null;
            encounterUndo.Clear();
        }

        /// <summary>Map tab: the encounters that belong to this map alone.</summary>
        private void DrawMapMeets()
        {
            if (!HaveEncounters()) return;
            if (editGroup != null) { DrawGroup(); return; }
            bool open = mapMeet != null && mapMeet.Map == map;
            foreach (var on in encounters.On(encounterLook))
            {
                string written = on.line.Write();
                if (open && mapMeet.Was == written) continue;
                GUILayout.BeginVertical(boxStyle);
                Mini(on.line.Min + "-" + on.line.Max + " " + EncounterMeet.Plain(on.line.Group) + ", in " + on.squares.Count + " areas");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Change...", "Change encounter")))
                {
                    mapMeet = new EncounterMeet { Map = map, Was = written, Line = EncounterLine.Read(written) };
                    mapMeet.Line.Said = on.line.Said;
                    mapMeet.Areas.UnionWith(on.squares);
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(Tip("Take out", "Take out encounter"))) ShowConfirm("Take this encounter out?", "The player will not meet it on " + map.Name + " any more. The map itself stays.", () => TakeMeetOut(written));
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            if (!open) { if (GUILayout.Button(Tip("New encounter on this map..."))) { mapMeet = new EncounterMeet { Map = map }; GUIUtility.ExitGUI(); } return; }
            GUILayout.BeginVertical(boxStyle);
            DrawMeet(mapMeet);
            if (GUILayout.Button(mapMeet.Was == null ? Tip("Add this encounter to the game") : Tip("Save the changed encounter"), accentStyleButton)) { AddMeet(mapMeet); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Close", "Close encounter"))) { mapMeet = null; GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
        }
    }
}
