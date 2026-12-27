using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Select area: what is selected, and moving, copying, pasting, turning and deleting it. Each is one Undo step.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private MapGroup group;
        private FalloutMap groupMap;
        private object groupState, groupNudge;
        private GroupOptions groupOptions = GroupOptions.All;
        private bool groupMoveStart;
        private GroupClip groupClip;
        /// <summary>The copy under the mouse, while a paste waits for its click.</summary>
        private GroupClip pasting;
        /// <summary>The selection at each state of the map, so Undo and Redo bring it back too.</summary>
        private readonly ConditionalWeakTable<object, MapGroup.Mark> groupMarks = new ConditionalWeakTable<object, MapGroup.Mark>();

        /// <summary>What was on the elevation and where the player start was, when the selection was last looked at.</summary>
        private HashSet<MapObject> groupHad;
        private (int tile, int level) groupEntering;

        /// <summary>The selection on the open elevation, or null.</summary>
        private MapGroup Group { get { SyncGroup(); return group != null && group.Level == activeElevation ? group : null; } }

        /// <summary>Follows the map: another map or an Undo changes what is selected, and deleted objects leave the selection.</summary>
        private void SyncGroup()
        {
            if (ReferenceEquals(map, groupMap) && ReferenceEquals(groupState, history.State)) return;
            if (!ReferenceEquals(map, groupMap))
            {
                groupMap = map;
                group = map != null && history.State != null && groupMarks.TryGetValue(history.State, out MapGroup.Mark mark) ? mark.On(map) : null;
                groupStart = -1;
                groupMoving = false;
            }
            else if (group != null)
            {
                group.Prune(map, protos, canvas.Art, groupHad);
                if (groupEntering != (map.EnteringTile, map.EnteringElevation))
                    group.HoldsStart = map.EnteringElevation == group.Level && map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount && group.Squares.Contains(HexShift.SquareOf(map.EnteringTile));
                RememberGroup();
            }
            groupState = history.State;
            groupMarksFor = default;
            NoteGroup();
        }

        private void NoteGroup()
        {
            groupHad = group == null || map == null ? null : new HashSet<MapObject>(map.Objects[group.Level]);
            if (map != null) groupEntering = (map.EnteringTile, map.EnteringElevation);
        }

        private void RememberGroup()
        {
            NoteGroup();
            groupState = history.State;
            groupMarksFor = default;
            if (groupState == null) return;
            groupMarks.Remove(groupState);
            if (group != null) groupMarks.Add(groupState, new MapGroup.Mark(group, map));
        }

        private void SetGroup(MapGroup picked)
        {
            CommitPendingEdit();
            SyncGroup();
            group = picked;
            RememberGroup();
        }

        private SandBlock GameSand()
        {
            EnsureTileBlend();
            return tileBlend == null ? null : tileBlend.Sand;
        }

        private GroupLift PickUpGroup() { return Group.PickUp(map, groupOptions, protos == null ? null : protos.TileNames, GameSand); }

        /// <summary>Selects a box of squares: alone, added (Shift) or taken away (Ctrl).</summary>
        private void SelectSquares(int from, int to, bool add, bool remove)
        {
            CommitPendingEdit();
            MapGroup box = MapGroup.Pick(map, activeElevation, BoxSquares(from, to), protos, canvas.Art), now = Group;
            if (now != null && add) now.Add(map, box);
            else if (now != null && remove) now.Drop(map, box);
            else if (remove) return;
            else now = box;
            SetGroup(now.Squares.Count == 0 ? null : now);
            statusMessage = group == null ? "Nothing is selected." : "Selected " + GroupText(group) + ". Drag inside it to move it.";
        }

        private static List<int> BoxSquares(int a, int b)
        {
            int x0 = Math.Min(a % 100, b % 100), x1 = Math.Max(a % 100, b % 100), y0 = Math.Min(a / 100, b / 100), y1 = Math.Max(a / 100, b / 100);
            return Enumerable.Range(0, (x1 - x0 + 1) * (y1 - y0 + 1)).Select(i => (y0 + i / (x1 - x0 + 1)) * 100 + x0 + i % (x1 - x0 + 1)).ToList();
        }

        /// <summary>What is in the selection; with a lift only what goes along.</summary>
        private string GroupText(MapGroup g, GroupLift lift = null)
        {
            bool objects = lift == null || lift.Options.Objects;
            int blockers = protos == null || !objects ? 0 : g.Objects.Count(o => BuildingTemplate.IsBlocker(protos, o.Pid)), walls = objects ? g.Objects.Count(o => o.ObjectType == ObjectType.Wall) : 0, other = objects ? g.Objects.Count - blockers - walls : 0;
            var parts = new List<string>();
            if (walls > 0) parts.Add(walls + (walls == 1 ? " wall" : " walls"));
            if (other > 0) parts.Add(other + (other == 1 ? " object" : " objects"));
            if (blockers > 0) parts.Add(Blockers(blockers));
            if (objects && g.Zones.Count > 0) parts.Add(g.Zones.Count + (g.Zones.Count == 1 ? " script area" : " script areas"));
            uint[] tiles = map.HasElevation(g.Level) ? map.Tiles[g.Level] : null;
            int floor = lift != null ? lift.Floor.Count : tiles == null ? 0 : g.Squares.Count(s => !GroundFill.IsEmpty(tiles[s])), roof = lift != null ? lift.Roof.Count : tiles == null ? 0 : g.Squares.Count(s => !GroundFill.IsEmpty(tiles[s] >> 16));
            if (floor > 0) parts.Add("floor on " + floor + (floor == 1 ? " square" : " squares"));
            if (roof > 0) parts.Add("roof on " + roof + (roof == 1 ? " square" : " squares"));
            return parts.Count == 0 ? "an empty area" : string.Join(", ", parts);
        }

        /// <summary>Moves the selection to a place counted from where it was picked up. Quick key presses join into one step.</summary>
        private void MoveGroup(Vector2Int by, bool nudge = false) { MoveGroupWith(Group, groupOptions, by, nudge); }

        /// <summary>Moves a group with the given options: the same lift, blockers and one Undo step as Select area.</summary>
        private void MoveGroupWith(MapGroup moving, GroupOptions options, Vector2Int by, bool nudge = false)
        {
            if (moving == null || !map.HasElevation(moving.Level)) return;
            CommitPendingEdit();
            GroupLift lift = moving.PickUp(map, options, protos == null ? null : protos.TileNames, GameSand);
            if (lift.Covers.Count == 0) { statusMessage = "There is nothing in the selection to move."; return; }
            if (!lift.Fit(ref by)) { statusMessage = "It does not fit there: a part would leave the map."; return; }
            if (by == lift.By) return;
            if (!nudge || !ReferenceEquals(groupNudge, history.State)) history.BreakGroup();
            int Bare() { return map.Tiles[moving.Level].Count(t => GroundFill.IsEmpty(t)); }
            int bare = Bare();
            moving.PutAt(map, by, groupMoveStart);
            caveOpen.Remove(moving.Level); // the cave brush must not draw a cave again where it was
            bare = Bare() - bare;
            FinishGroupEdit(nudge, moving);
            int links = moving.LinksToOldPlace(map, protos, LinkStaysHere);
            string floor = bare > 0 ? " It left " + bare + (bare == 1 ? " square" : " squares")
                + " without floor: paint them, or undo and tick Leave floor behind." : "";
            string lead = links > 0 ? " " + links + (links == 1 ? " exit, ladder or stairs still leads" : " exits, ladders or stairs still lead")
                + " to its old place: change where they lead in the Objects tab." : "";
            statusMessage = "Moved the selection." + floor + InTheWayText(moving) + lead;
        }

        private void FinishGroupEdit(bool join = false, MapGroup moving = null)
        {
            blockersFor = default;
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirtyAs("Move selection");
            CommitPendingEdit();
            if (moving == null || ReferenceEquals(moving, group)) RememberGroup();
            if (join) groupNudge = history.State; else history.BreakGroup();
        }

        private string InTheWayText(MapGroup moving = null)
        {
            MapGroup g = moving ?? group;
            int count = g == null || g.Lift == null ? 0 : InTheWayIn(g.Lift, g.Lift.By, g).Count;
            return count == 0 ? "" : " It stands on " + count + (count == 1 ? " other object" : " other objects") + " (red). Nothing was deleted.";
        }

        private List<MapObject> InTheWay(GroupLift lift, Vector2Int by) { return InTheWayIn(lift, by, null); }

        private List<MapObject> InTheWayIn(GroupLift lift, Vector2Int by, MapGroup moving)
        {
            MapGroup g = moving ?? Group;
            int level = g != null ? g.Level : activeElevation;
            var own = g != null && ReferenceEquals(g.Lift, lift) ? new HashSet<MapObject>(g.Objects) : new HashSet<MapObject>();
            return MapGroup.InTheWay(map, level, lift, by, own);
        }

        /// <summary>An arrow key: one square, or one hex when only loose objects move.</summary>
        private void NudgeGroup(int right, int down)
        {
            if (Group == null || !map.HasElevation(activeElevation)) return;
            CommitPendingEdit();
            GroupLift lift = PickUpGroup();
            Vector2Int step = lift.Whole ? HexShift.OfSquares(right - down, down) : down != 0 ? HexShift.Row(lift.By, down) : new Vector2Int(32 * right, 0);
            MoveGroup(lift.By + step, true);
        }

        private GroupClip ClipOfGroup()
        {
            if (Group == null || !map.HasElevation(activeElevation)) { statusMessage = "Select an area first."; return null; }
            CommitPendingEdit();
            GroupLift lift = PickUpGroup();
            if (lift.Covers.Count == 0) { statusMessage = "There is nothing in the selection to copy."; return null; }
            return GroupClip.Of(map, group, lift, gameFolder);
        }

        private void CopyGroup()
        {
            GroupClip clip = ClipOfGroup();
            if (clip == null) return;
            groupClip = clip;
            statusMessage = "Copied " + GroupText(group, group.Lift) + ". Ctrl+V pastes it, also on another elevation or in another map." + (group.HoldsStart ? " The player start is not copied." : "");
        }

        private void DuplicateGroup()
        {
            GroupClip clip = ClipOfGroup();
            if (clip != null) StartPaste(clip);
        }

        private void StartPaste(GroupClip clip)
        {
            if (clip == null) { statusMessage = "Nothing is copied yet. Select an area and press Ctrl+C."; return; }
            if (!CanPaste(clip)) return;
            tool = ToolMode.Area;
            pasting = clip;
            statusMessage = "Click the map to put the copy down. Esc or a right click stops.";
        }

        private bool CanPaste(GroupClip clip)
        {
            string problem = clip.Problem(map, protos, gameFolder);
            if (problem != null) ShowMessage("This cannot be pasted here", problem);
            return problem == null;
        }

        private void PasteAt(int hex)
        {
            GroupClip clip = pasting;
            if (clip == null || hex < 0) return;
            // Another map can have been opened since.
            if (!CanPaste(clip)) { pasting = null; return; }
            Vector2Int by = clip.StepTo(hex);
            if (!clip.Pieces.Fit(ref by)) { statusMessage = "It does not fit there: a part would leave the map."; return; }
            pasting = null;
            StartMapStep();
            SyncGroup();
            group = clip.Paste(map, activeElevation, by);
            FinishGroupEdit();
            statusMessage = "Pasted " + GroupText(group, group.Lift) + "." + InTheWayText();
        }

        private void DeleteGroup()
        {
            if (Group == null || !map.HasElevation(activeElevation)) return;
            CommitPendingEdit();
            GroupLift lift = PickUpGroup();
            if (lift.Covers.Count == 0) { statusMessage = "There is nothing in the selection to delete."; return; }
            StartMapStep();
            string what = GroupText(group, lift);
            bool start = group.HoldsStart;
            group.Delete(map);
            if (selectedObject != null && !map.Objects[selectedObject.Elevation].Contains(selectedObject)) selectedObject = null;
            group = null;
            FinishGroupEdit();
            statusMessage = "Deleted the selection: " + what + "." + (start ? " The player start stays." : "");
        }

        private void TurnGroup()
        {
            if (Group == null || !map.HasElevation(activeElevation)) return;
            string why = group.WhyNoTurn(map, groupOptions);
            if (why != null) { ShowMessage("This cannot turn", why); return; }
            StartMapStep();
            if (!group.Turn(map, protos, canvas.Art, groupMoveStart)) { statusMessage = "It cannot turn here: a part would leave the map."; return; }
            PickUpGroup().Turned = true;
            FinishGroupEdit();
            int same = group.SamePicture(canvas.Art);
            statusMessage = "Turned the selection by 60 degrees." + InTheWayText() + (same > 0 ? " " + same + (same == 1 ? " object has" : " objects have") + " one picture for all directions: only the place changed." : "");
        }
    }
}
