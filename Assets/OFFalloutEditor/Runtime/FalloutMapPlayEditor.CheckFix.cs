using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Check tab: works out the lists, jumps to a problem and repairs the simple ones as one Undo step.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly Color IssueMark = new Color(1f, 0.25f, 0.2f, 0.95f);
        private readonly List<int> issueHex = new List<int>();
        private int issueLevel;
        private FalloutMap issueMap;
        private WorldLocations checkWorld;
        private MapMusic checkWorldFor;

        /// <summary>Checking a big map is slow, so it runs only when something changed, and not in the middle of a drag.</summary>
        private void RefreshCheckLists()
        {
            if (gameFs != null && mapMusicFor != gameFs) LoadMapMusic();
            object now = (map, history.State, compat, protos, mapMusic, (worldLocations, worldUndoState), (gameFs, canvas.Art, edges, edges.Count, map.Name));
            bool sameMap = checkedFor != null && issueMap == map;
            if (sameMap && (painting || buildDragging || mapToolDragging)) return;
            if (!pendingCommit && now.Equals(checkedFor)) return;
            checkedFor = now;
            if (issueMap != map) issueHex.Clear();
            issueMap = map;
            List<ValidationIssue> hints = FindMissing();
            RefreshValidation();
            simpleProblems = lastIssues.Concat(hints).Count(IsSimple);
            checkErrors = lastIssues.Count(i => i.Severity == IssueSeverity.Error);
            checkWarnings = lastIssues.Count(i => i.Severity == IssueSeverity.Warning);
            ValidationIssue open = OpenScenery();
            if (open != null) hints.Add(open);
            hints.AddRange(BareBackWalls());
            checkGroups = IssueGroup.Make(lastIssues);
            missingGroups = IssueGroup.Make(hints);
        }

        /// <summary>Blockers and floors under back walls are left out of "Fix all": maps of the game leave some of them open on purpose.</summary>
        private static bool IsSimple(ValidationIssue i) { return i.Fix != MapFix.None && i.Fix != MapFix.Blockers && i.Fix != MapFix.BackFloor; }

        private bool HasMapList { get { return gameFs != null && !gameFs.IsFallout1 && map.Game == FalloutGame.Fallout2; } }

        private List<ValidationIssue> FindMissing()
        {
            // A cave module is a piece, not a map of the game.
            if (moduleEdit != null) return new List<ValidationIssue>();
            MapMusic music = HasMapList ? mapMusic : null;
            if (music != null && worldLocations == null && checkWorldFor != music) { checkWorld = WorldLocations.Load(gameFs); checkWorldFor = music; }
            List<ValidationIssue> hints = MapMissing.Find(map, protos, music, music == null ? null : worldLocations ?? checkWorld);
            // The walking check has said it already.
            if (MapReach.Check(map, protos) is MapReach.Result r && (r.StartBlocked || (r.Exits > 0 && r.ExitsReached == 0))) hints.RemoveAll(h => h.Help == MapHelp.Entrance);
            return hints;
        }

        /// <summary>Wide scenery and containers people can walk through.</summary>
        private ValidationIssue OpenScenery()
        {
            if (protos == null || canvas.Art == null || moduleEdit != null) return null;
            var open = new List<MapObject>();
            foreach (int e in map.PresentElevations()) open.AddRange(SceneryFill.Plan(map, e, protos, canvas.Art).Hexes.Keys);
            if (open.Count == 0) return null;
            return new ValidationIssue
            {
                Severity = IssueSeverity.Info, Category = MapMissing.Category, Places = open, Fix = MapFix.Blockers,
                Message = open.Count + (open.Count == 1 ? " wide object needs" : " wide objects need") + " more blockers, or people walk through parts of " + (open.Count == 1 ? "it" : "them") + ". Most game maps leave some open too."
            };
        }

        private void ShowNext(IssueGroup g)
        {
            int at = shownSpot.TryGetValue(g.Key, out int last) ? (last + 1) % g.Spots.Count : 0;
            shownSpot[g.Key] = at;
            ShowSpot(g.Spots[at], at + 1, g.Spots.Count);
        }

        /// <summary>Goes to the place, selects the object there and marks its hex while the Check tab is open.</summary>
        private void ShowSpot(IssueGroup.Spot s, int number, int of)
        {
            MapObject o = s.Object;
            int level = o == null ? s.Elevation : Array.FindIndex(map.Objects, l => l.Contains(o));
            if (level < 0) { statusMessage = "That object is not on the map any more."; checkedFor = null; return; }
            int tile = o == null ? s.Tile : o.Tile;
            JumpTo(tile, level);
            tool = ToolMode.Select;
            selectedObject = o;
            scriptIndexInput = o == null ? "-1" : o.ScriptIndex.ToString();
            if (o != null && protos != null && BuildingTemplate.IsBlocker(protos, o.Pid)) canvas.ShowWallBlockers = true;
            if (o != null && PidUtil.IsExitGrid(o.Pid)) canvas.ShowExitGrids = true;
            issueHex.Clear();
            bool onMap = tile >= 0 && tile < MapConstants.HexCount;
            if (onMap) issueHex.Add(tile);
            issueLevel = level;
            statusMessage = (of > 1 ? number + " of " + of + ": " : "") + (o == null ? "Hex " + tile : ObjectName(o) + (onMap ? " at hex " + tile : " has no place on the map")) + ", elevation " + level + "." + (o == null ? "" : " It is selected: see the Objects tab.");
        }

        private void DrawIssueMark(Rect canvasRect)
        {
            if (tab == SideTab.Check && issueMap == map && issueLevel == activeElevation && issueHex.Count > 0 && Event.current.type == EventType.Repaint) canvas.DrawHexMarks(canvasRect, issueHex, IssueMark);
        }

        private List<ValidationIssue> SimpleIssues()
        {
            RefreshValidation();
            return lastIssues.Concat(FindMissing()).Where(IsSimple).ToList();
        }

        private void FixOne(MapFix fix)
        {
            CommitPendingEdit();
            if (fix == MapFix.Blockers) { FixBlockers(); return; }
            if (fix == MapFix.BackFloor) { FixBackFloors(); return; }
            string said = ApplyFix(fix, SimpleIssues(), true);
            FinishFix(said == null ? new List<string>() : new List<string> { said });
            if (said == null || fix != MapFix.Start) return;
            JumpTo(map.EnteringTile, map.EnteringElevation);
            issueHex.Clear();
            issueHex.Add(map.EnteringTile);
            issueLevel = map.EnteringElevation;
        }

        /// <summary>One kind after the other, with a new check in between: one repair can solve or uncover another problem.</summary>
        private void FixAllSimple()
        {
            CommitPendingEdit();
            var said = new List<string>();
            var done = new HashSet<MapFix>();
            while (true)
            {
                List<ValidationIssue> left = SimpleIssues().Where(i => !done.Contains(i.Fix)).ToList();
                if (left.Count == 0) break;
                MapFix fix = left.Min(i => i.Fix);
                done.Add(fix);
                string text = ApplyFix(fix, left, said.Count == 0);
                if (text != null) said.Add(text);
            }
            FinishFix(said);
        }

        private string ApplyFix(MapFix fix, List<ValidationIssue> issues, bool first)
        {
            if (first) StartMapStep();
            return MapFixes.Apply(map, fix, issues, protos, edges, HasMapList && mapMusic != null ? mapMusic.IndexOf(map.Name) : -1, canvas.Art);
        }

        private void FinishFix(List<string> said)
        {
            checkedFor = null;
            if (said.Count == 0) { statusMessage = "This could not be fixed here. Nothing was changed."; return; }
            if (selectedObject != null && !map.AllTopLevelObjects().Contains(selectedObject)) selectedObject = null;
            EndMapStep();
            statusMessage = "Fixed: " + string.Join(" ", said);
        }

        private void FixBlockers()
        {
            if (protos == null || canvas.Art == null) { FinishFix(new List<string>()); return; }
            StartMapStep();
            var objects = new HashSet<MapObject>();
            int added = 0;
            foreach (int e in map.PresentElevations())
                // New blockers can make room for a few more, so look again. It ends when nothing is left to add.
                for (int round = 0; round < 5; round++)
                {
                    SceneryFill fill = SceneryFill.Plan(map, e, protos, canvas.Art);
                    if (fill.Count == 0 || fill.Count > SceneryFill.FreeIds(map)) break;
                    objects.UnionWith(fill.Hexes.Keys);
                    added += fill.Apply(map, protos);
                }
            blockersFor = default;
            FinishFix(added == 0 ? new List<string>() : new List<string> { "Added " + Blockers(added) + " under " + objects.Count + (objects.Count == 1 ? " object." : " objects.") });
        }
    }
}
