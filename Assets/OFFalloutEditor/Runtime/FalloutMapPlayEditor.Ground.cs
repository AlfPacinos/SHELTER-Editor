using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Fill the ground: lays a whole floor from a template. The map itself is the preview: right after a fill, another seed or
    /// template takes the place of that fill, and all of it is one Undo step. Any other edit ends that.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string GroundDesert = "desert", GroundOfMap = "map", GroundPattern = "pattern:", GroundOwn = "own:";
        private string groundPick = GroundDesert;
        private int groundSeed = 1, groundAmount = 20;
        private bool groundOnlyEmpty = true;
        private GroundLibrary groundLibrary;
        private SavedGrounds savedGrounds;
        private List<FloorPattern> groundPatterns;
        /// <summary>The level whose floor is copied, and the map it is from.</summary>
        private FalloutMap groundSource;
        private string groundSourceName = "";
        private int groundSourceLevel;

        // The fill that can still be replaced: the squares before it, its level, and the undo state it made.
        private uint[] groundBefore;
        private int groundLevel;
        private object groundState;
        private bool groundMayReplace, groundWaiting;

        private SavedGrounds OwnGrounds { get { return savedGrounds ?? (savedGrounds = new SavedGrounds(Path.Combine(Application.persistentDataPath, "Grounds"))); } }
        private List<FloorPattern> GamePatterns { get { return groundPatterns ?? (groundPatterns = Names == null ? new List<FloorPattern>() : GroundPatterns.For(Names)); } }
        private SavedGround PickedGround { get { return groundPick.StartsWith(GroundOwn) ? OwnGrounds.Items.FirstOrDefault(g => g.Name == groundPick.Substring(GroundOwn.Length)) : null; } }

        /// <summary>True while the last edit of the map is a fill: the next one may replace it.</summary>
        private bool GroundLive { get { return groundBefore != null && !pendingCommit && activeElevation == groundLevel && ReferenceEquals(groundState, history.State); } }

        private void ResetGround()
        {
            groundLibrary = null;
            groundPatterns = null;
            groundSource = null;
            groundSourceName = "";
        }

        /// <summary>After New: the Build tab with this panel, and a hint. Nothing is filled or read yet.</summary>
        private void OfferGround()
        {
            pendingTab = SideTab.Build;
            hasPendingTab = true;
            groundOpen = true;
            sideScroll = Vector2.zero;
            statusMessage = "New map. Fill the ground, or start drawing.";
        }

        private uint[] GroundNow() { return GroundLive ? groundBefore : map.HasElevation(activeElevation) ? map.Tiles[activeElevation] : FalloutMap.CreateEmptyTileBlock(); }

        /// <summary>Squares with a floor that the fill would take away.</summary>
        private int GroundReplaces() { return groundOnlyEmpty ? 0 : GroundNow().Count(v => !GroundFill.IsEmpty(v)); }

        private void PressFillGround()
        {
            int replaces = GroundReplaces();
            if (replaces == 0 || (GroundLive && groundMayReplace)) { StartGroundFill(replaces > 0); return; }
            ShowConfirm("Replace the floor?", replaces + " squares on elevation " + activeElevation + " have a floor. It will be replaced. Roofs, walls and objects stay. Undo takes it back.", () => StartGroundFill(true));
        }

        /// <summary>A setting changed: a fill that is still the last edit follows it. It never takes away floor without a yes.</summary>
        private void GroundChanged()
        {
            if (!GroundLive || groundWaiting) return;
            if (GroundReplaces() > 0 && !groundMayReplace) { statusMessage = "Click Fill to replace the floor that was there too."; return; }
            StartGroundFill(groundMayReplace);
        }

        private bool GroundNeedsLibrary { get { return groundPick == GroundDesert || groundPick == GroundPattern + GroundPatterns.RoughGround; } }

        private void StartGroundFill(bool mayReplace)
        {
            if (groundWaiting) return;
            if (!GroundNeedsLibrary || groundLibrary != null || gameFs == null || protos == null) { FillGround(mayReplace); return; }
            statusMessage = "Reading the game's grounds...";
            groundWaiting = true;
            StartCoroutine(FillGroundAfterStatus(mayReplace, map, activeElevation));
        }

        /// <summary>Reading the maps stops the picture for a moment, so the status line is shown first.</summary>
        private IEnumerator FillGroundAfterStatus(bool mayReplace, FalloutMap asked, int level)
        {
            yield return null;
            yield return null;
            groundWaiting = false;
            try { EnsureGroundLibrary(); }
            catch (Exception ex) { statusMessage = "The game's grounds could not be read."; ShowMessage("Could not read the game's maps", ex.Message); yield break; }
            if (ReferenceEquals(map, asked) && activeElevation == level) FillGround(mayReplace);
        }

        private void EnsureGroundLibrary()
        {
            if (groundLibrary != null || gameFs == null || protos == null) return;
            if (!LearnCache.TryLoad("groundlibrary", gameFs, out groundLibrary))
            {
                groundLibrary = GroundLibrary.Learn(gameFs, protos);
                LearnCache.Save("groundlibrary", gameFs, groundLibrary);
            }
        }

        /// <summary>The new floor for the chosen template, or null with the reason in the status line.</summary>
        private int[] MakeGround(uint[] now, out string what)
        {
            what = "";
            if (Names == null) { statusMessage = "Load the game folder first."; return null; }
            if (GroundNeedsLibrary) EnsureGroundLibrary();
            if (groundPick == GroundDesert)
            {
                if (groundLibrary == null || !groundLibrary.Sand.Ready) { statusMessage = "This game folder has no desert to learn from."; return null; }
                what = "desert with rough patches";
                return GroundFill.Desert(now, groundLibrary, groundSeed, groundAmount, groundOnlyEmpty);
            }
            if (groundPick == GroundOfMap)
            {
                if (groundSource == null || !groundSource.HasElevation(groundSourceLevel)) { statusMessage = "Pick a map in the list first."; return null; }
                what = "the ground of " + groundSourceName;
                return GroundFill.Copy(now, groundSource.Tiles[groundSourceLevel], groundOnlyEmpty);
            }
            if (groundPick.StartsWith(GroundOwn))
            {
                SavedGround own = PickedGround;
                if (own == null) { statusMessage = "Pick a template first."; return null; }
                var missing = new List<string>();
                what = own.Name;
                uint[] tiles = own.ToTiles(Names, missing);
                if (missing.Count > 0) what += " (" + missing.Count + " kinds of tile are not in this game; their squares stay empty)";
                return GroundFill.Copy(now, tiles, groundOnlyEmpty);
            }
            FloorPattern pattern = GroundPatterns.For(Names, groundSeed).FirstOrDefault(p => GroundPattern + p.Name == groundPick);
            if (pattern == null) { statusMessage = "This game folder does not have these tiles."; return null; }
            if (pattern.OnDesert && groundLibrary != null) pattern.Move = GroundLibrary.PlaceOf(groundLibrary.Sand, now, out _, out _);
            what = pattern.Name.ToLowerInvariant();
            return GroundFill.Pattern(now, pattern, groundOnlyEmpty);
        }

        private void FillGround(bool mayReplace)
        {
            if (map == null || moduleEdit != null) return;
            CommitPendingEdit();
            bool again = GroundLive;
            uint[] before = (uint[])GroundNow().Clone();
            int[] floor = MakeGround(before, out string what);
            if (floor == null) return;
            int filled = floor.Count(t => t != GroundFill.Keep);
            if (filled == 0 && !again) { statusMessage = "Every square has a floor already. Switch off Only where there is no floor to replace it."; return; }

            map.EnsureElevation(activeElevation);
            uint[] tiles = map.Tiles[activeElevation];
            for (int s = 0; s < tiles.Length; s++) tiles[s] = tiles[s] & 0xFFFF0000u | (floor[s] == GroundFill.Keep ? before[s] & 0xFFFFu : (uint)floor[s]);
            if (groundOnlyEmpty && GroundNeedsLibrary && groundLibrary != null) GroundFill.JoinRoads(tiles, floor, groundLibrary.Roads, groundLibrary.Sand, groundSeed);
            MapEdgeFile.EnsureBlocks(edges, map);
            dirty = true;
            canvasDirty = true;
            history.BreakGroup();
            if (again) history.Amend(map, edges); else history.Commit(map, edges);
            history.BreakGroup();
            groundBefore = before;
            groundLevel = activeElevation;
            groundState = history.State;
            groundMayReplace = mayReplace;
            statusMessage = "Filled " + filled + " squares with " + what + ".";
        }

        private void PickGroundMap(string name)
        {
            try
            {
                FalloutMap source = FalloutMapIO.ReadBytes(gameFs.ReadMapForEdit(name), protos.SubtypeOf);
                groundSourceLevel = source.HasElevation(source.EnteringElevation) ? source.EnteringElevation : source.PresentElevations().FirstOrDefault();
                groundSource = source;
                groundSourceName = name;
            }
            catch (Exception ex) { groundSource = null; groundSourceName = ""; statusMessage = "The map " + name + " could not be read: " + ex.Message; }
        }

        private void SaveGround(string name)
        {
            if (Names == null || !map.HasElevation(activeElevation) || map.Tiles[activeElevation].All(GroundFill.IsEmpty)) { statusMessage = "There is no floor on this elevation to save."; return; }
            try
            {
                SavedGround ground = SavedGround.From(map.Tiles[activeElevation], Names, name);
                OwnGrounds.Save(ground, name);
                groundPick = GroundOwn + ground.Name;
                statusMessage = "Saved the template " + ground.Name + ". It is in the template list.";
            }
            catch (Exception ex) { ShowMessage("The template could not be saved", ex.Message); }
        }

        private void RenameGround(SavedGround ground, string name)
        {
            try { OwnGrounds.Save(ground, name); groundPick = GroundOwn + ground.Name; statusMessage = "The template is now called " + ground.Name + "."; }
            catch (Exception ex) { ShowMessage("The template could not be renamed", ex.Message); }
        }

        private void DeleteGround(SavedGround ground)
        {
            try { OwnGrounds.Delete(ground); groundPick = GroundDesert; statusMessage = "Deleted the template " + ground.Name + "."; }
            catch (Exception ex) { ShowMessage("The template could not be deleted", ex.Message); }
        }
    }
}
