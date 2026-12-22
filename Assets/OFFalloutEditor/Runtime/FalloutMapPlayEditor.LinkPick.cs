using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"Pick on the map...": chooses by clicking where an exit grid, a ladder or stairs lead. This part holds the choice and writes it.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        private bool linkPickOpen;
        private readonly MapCanvasView linkCanvas = new MapCanvasView();
        /// <summary>The object that is being connected; null for the settings of the Exit grids tool.</summary>
        private MapObject linkFrom;
        private MapLink linkPicked;
        private bool linkToWorld, linkGroup = true, linkBack = true;
        /// <summary>The map on screen and its file; the file is null for the open map.</summary>
        private FalloutMap linkMap;
        private string linkFile;
        private string linkSearch = "", linkNote = "";
        private List<string> linkFiles = new List<string>();
        private List<MapObject> linkGrids = new List<MapObject>();
        private List<string> linkWarned;
        private (FalloutMap, int, int, bool) linkWarnedFor;

        private void OpenLinkPick(MapObject from)
        {
            linkFrom = from;
            if (from == null) linkPicked = new MapLink { Kind = MapLink.LinkKind.ExitGrid, HasMap = true, Map = exitMap, Hex = exitTile, Level = exitElevation, Turn = exitRotation };
            else if (!MapLink.TryRead(from, protos, map.Version, out linkPicked)) return;
            linkWarned = null;
            mapNumbers = null; // The list may have changed since.
            linkGrids = from != null && linkPicked.IsExit ? LinkBack.Group(map, from) : new List<MapObject>();
            linkFiles = gameFs == null ? new List<string>() : gameFs.ListMapNames();
            linkSearch = linkNote = "";
            linkCanvas.Art = canvas.Art;
            linkCanvas.ShowRoofs = canvas.ShowRoofs;
            linkCanvas.ShowExitGrids = true;
            MapLink was = linkPicked;
            bool set = was.Hex >= 0 && was.Hex < MapConstants.HexCount && !was.ToWorld && !was.ToTown;
            linkToWorld = from != null && was.ToWorld;
            string file = set && !LinkStaysHere(was) ? Numbers().FileFor(was.Map) : null;
            ShowLinkMap(file);
            if (set && linkFile == file && linkMap.HasElevation(was.Level) && (file != null || LinkStaysHere(was)))
            {
                SetLinkLevel(was.Level);
                linkPicked.Hex = was.Hex;
                linkPicked.Turn = Mathf.Clamp(was.Turn, 0, 5);
                linkCanvas.CenterOnHex(was.Hex);
            }
            linkPickOpen = true;
        }

        /// <summary>Shows a map to click on: null for the open one. A map that cannot be a target only leaves a note.</summary>
        private void ShowLinkMap(string file)
        {
            FalloutMap shown = map;
            if (file != null)
            {
                string why = LinkMapProblem(file);
                if (why != null) { linkNote = why; return; }
                if (string.Equals(file, map.Name, StringComparison.OrdinalIgnoreCase) || Numbers().NumberOf(file) == OwnNumber()) file = null;
            }
            if (file != null)
            {
                try
                {
                    byte[] data = gameFs.ReadMapForEdit(file);
                    if (data == null) throw new System.IO.FileNotFoundException("it is not in the game folder.");
                    shown = FalloutMapIO.ReadBytes(data, SubtypeResolver);
                }
                catch (Exception ex)
                {
                    linkNote = file + " could not be read: " + ex.Message;
                    if (linkMap != null) return;
                    file = null; shown = map;
                }
            }
            linkNote = file == null && linkNote.Length > 0 && linkMap == null ? linkNote : "";
            linkFile = file;
            linkMap = shown;
            if (linkPickOpen) linkToWorld = false;
            linkPicked.Hex = -1;
            linkPicked.Turn = MapLink.UsualTurn;
            if (file != null && canvas.Art != null) canvas.Art.Preload(shown);
            SetLinkLevel(file == null ? activeElevation : shown.EnteringElevation);
        }

        private string LinkMapProblem(string file)
        {
            if (!linkPicked.HasMap) return "A ladder of a Fallout 1 map always stays on its own map.";
            return Numbers().NumberOf(file) == OwnNumber() && OwnNumber() > 0 ? null : Numbers().WhyNot(file);
        }

        private void SetLinkLevel(int level)
        {
            int[] there = linkMap.PresentElevations();
            if (!linkMap.HasElevation(level)) level = there.Length > 0 ? there[0] : 0;
            if (level != linkPicked.Level) linkPicked.Hex = -1;
            linkPicked.Level = level;
            linkCanvas.RequestFit();
        }

        /// <summary>Why Done cannot be clicked now; null when it can.</summary>
        private string LinkMissing()
        {
            if (linkToWorld) return null;
            if (linkFile == null && linkPicked.IsExit && OwnNumber() < 1) return "Exit grids go by the number of a map. " + Numbers().WhyNot(map.Name);
            if (linkPicked.Hex < 0) return "Click the map to set where the player arrives.";
            return null;
        }

        /// <summary>What looks wrong with the picked hex. It can still be used.</summary>
        private List<string> LinkWarnings()
        {
            // Asked at every event: on a big map counting anew takes some milliseconds.
            var key = (linkMap, linkPicked.Level, linkPicked.Hex, linkToWorld);
            if (linkWarned == null || !key.Equals(linkWarnedFor)) { linkWarned = FindLinkWarnings(); linkWarnedFor = key; }
            return linkWarned;
        }

        private List<string> FindLinkWarnings()
        {
            var list = new List<string>();
            if (linkToWorld || linkPicked.Hex < 0 || !linkMap.HasElevation(linkPicked.Level)) return list;
            if (protos != null && CaveCheck.Blocked(linkMap, linkPicked.Level, protos).Contains(linkPicked.Hex)) list.Add("This hex is blocked: a wall, an object or a blocker stands there.");
            if (linkMap.Objects[linkPicked.Level].Any(o => o.Tile == linkPicked.Hex && PidUtil.IsExitGrid(o.Pid))) list.Add("An exit grid lies on this hex. Pick one a few steps away from it.");
            return list;
        }

        private MapLink LinkResult()
        {
            MapLink to = linkPicked;
            if (linkToWorld) { to.Map = MapLink.WorldMap; to.Hex = -1; to.Level = to.Turn = 0; }
            else to.Map = linkFile == null ? MapLink.NumberHere(to.Kind, OwnNumber()) : Numbers().NumberOf(linkFile);
            return to;
        }

        private bool LinkCanGoBack { get { return linkFrom != null && !linkToWorld && linkFile == null && protos != null; } }

        /// <summary>Writes the choice, and the way back when asked for, as one Undo step.</summary>
        private void ApplyLinkPick()
        {
            if (LinkMissing() != null) return;
            MapLink to = LinkResult();
            string file = linkFile;
            bool goBack = LinkCanGoBack && linkBack;
            MapObject from = linkFrom;
            List<MapObject> all = from != null && linkGroup && to.IsExit ? linkGrids : new List<MapObject> { from };
            CloseLinkPick();
            if (from == null)
            {
                exitMap = to.Map; exitTile = to.Hex; exitElevation = to.Level; exitRotation = to.Turn;
                statusMessage = "New exit grids lead" + LinkWords(to).Substring("Leads".Length) + " Drag on the map to place them.";
                return;
            }
            linksSet++;
            StartMapStep();
            foreach (MapObject o in all) to.Write(o, map.Version);
            string back = goBack ? " " + MakeWayBack(from, all, to) : "";
            EndMapStep();
            statusMessage = ObjectName(from) + (all.Count > 1 ? " and " + (all.Count - 1) + " more: " : ": ") + LinkWords(to) + back
                + (file == null ? "" : " The way back is set in " + file + ": save, then click Open that map there in the Objects tab.");
        }

        private void CloseLinkPick()
        {
            linkPickOpen = false;
            linkMap = null;
            linkFrom = null;
            linkWarned = null;
            linkWarnedFor = default;
            linkGrids = new List<MapObject>();
            canvasDirty = true;
        }

        /// <summary>Puts the matching ladder, stairs or exit grids beside the arrival. Runs inside the Undo step of the link.</summary>
        private string MakeWayBack(MapObject from, List<MapObject> group, MapLink to)
        {
            int own = OwnNumber();
            // Measured from the whole group, also when only one of its grids was changed.
            List<MapObject> starts = to.IsExit ? LinkBack.Group(map, from) : group;
            if (LinkBack.Existing(map, starts, to, own, protos) != null) return "A way back is there already.";
            int arrive = LinkBack.ArriveBeside(map, starts, protos, out int turn);
            if (arrive < 0) return "No way back: there is no free hex beside the start.";
            var link = new MapLink { Kind = to.Kind, HasMap = to.HasMap, Map = to.Map, Hex = arrive, Level = from.Elevation, Turn = turn };
            if (to.IsExit)
            {
                List<int> line = LinkBack.GridLine(map, to, own, protos);
                if (line.Count == 0 || !protos.TryGet(from.Pid, out ProtoInfo grid)) return "No way back: there is no room for exit grids near the arrival.";
                foreach (int hex in line)
                {
                    MapObject g = MapObjectFactory.CreateFromProto(map, grid, hex, to.Level, 0, false);
                    link.Write(g, map.Version);
                    map.Objects[to.Level].Add(g);
                }
                return "Way back: " + line.Count + " exit grid(s) near hex " + line[line.Count / 2] + ", leading to hex " + arrive + ".";
            }
            MapObject waiting = LinkBack.Unused(map, from, to, protos);
            if (waiting != null)
            {
                link.Kind = MapLink.KindOf(waiting.Pid, protos);
                link.Map = MapLink.NumberHere(link.Kind, own);
                link.Write(waiting, map.Version);
                return "Way back: the " + LinkNoun(link.Kind) + " at hex " + waiting.Tile + " now leads to hex " + arrive + ".";
            }
            ProtoInfo other = LinkBack.Partner(map, from, protos);
            int spot = other == null ? -1 : LinkBack.SpotFor(map, other, to, own, protos, canvas.Art);
            if (spot < 0) return "No way back: there is no room beside the arrival.";
            MapObject made = MapObjectFactory.CreateFromProto(map, other, spot, to.Level, 0, true);
            link.Kind = MapLink.KindOf(made.Pid, protos);
            link.Map = MapLink.NumberHere(link.Kind, own);
            link.Write(made, map.Version);
            map.Objects[to.Level].Add(made);
            int blockers = AddBlockersFor(made);
            return "Way back: " + ObjectName(made) + " at hex " + spot + ", leading to hex " + arrive + "." + AddedBlockers(blockers);
        }
    }
}
