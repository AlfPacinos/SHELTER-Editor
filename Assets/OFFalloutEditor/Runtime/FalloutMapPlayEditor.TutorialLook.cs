using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What the tutorial sees of the editor, and what "Show me" opens.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        // Things that happen are counted, so that a step can wait for one more.
        private int mapsMade, testsStarted, undosSeen, movesSeen, cavesSeen, copiesSeen, linksSet, worldOpened;
        private MapObject watchedPick;
        private readonly Dictionary<ToolMode, int> toolEdits = new Dictionary<ToolMode, int>();
        private object watchedState, watchedCave, watchedCopy;
        private (int id, int tile, int turn) watchedObject;

        /// <summary>Compares with the last look: which tool made the last edit, was there an Undo, did the selected object move.</summary>
        private void WatchForLesson()
        {
            object state = history.State;
            if (watchedState != null && !ReferenceEquals(state, watchedState))
            {
                if (history.CanRedo) undosSeen++;
                else if (history.CanUndo) toolEdits[tool] = (toolEdits.TryGetValue(tool, out int n) ? n : 0) + 1;
            }
            watchedState = state;
            if (generatedPlan != null && !ReferenceEquals(generatedPlan, watchedCave)) cavesSeen++;
            watchedCave = generatedPlan;
            if (groupClip != null && !ReferenceEquals(groupClip, watchedCopy)) copiesSeen++;
            watchedCopy = groupClip;
            var now = selectedObject == null ? (-1, 0, 0) : (selectedObject.Id, selectedObject.Tile, selectedObject.Rotation);
            if (now.Item1 >= 0 && now.Item1 == watchedObject.id && now != watchedObject && ReferenceEquals(selectedObject, watchedPick) && !history.CanRedo) movesSeen++;
            watchedObject = now;
            watchedPick = selectedObject;
        }

        private static int OneIf(bool b) { return b ? 1 : 0; }

        private int CountObjects(Func<MapObject, bool> which) { return map == null || !map.HasElevation(activeElevation) ? 0 : map.Objects[activeElevation].Count(which); }

        private int LessonNumber(string key)
        {
            if (key.StartsWith("edit:")) return toolEdits.TryGetValue((ToolMode)Enum.Parse(typeof(ToolMode), key.Substring(5)), out int n) ? n : 0;
            switch (key)
            {
                case TutorialRun.MapKey: return (map == null ? 0 : (map.Name.GetHashCode() + mapsMade * 7919) * 31 + activeElevation) ^ (graph == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(graph) * 397);
                case "folder": return OneIf(gameFs != null);
                case "made": return mapsMade;
                case "tested": return testsStarted;
                case "undone": return undosSeen;
                case "moved": return movesSeen;
                case "caves": return cavesSeen;
                case "copied": return copiesSeen;
                case "linked": return linksSet;
                case "inmod": return OneIf(OpenMod != null && map != null && !dirty && !pendingCommit && !string.IsNullOrEmpty(currentPath) && ModPackage.Inside(currentPath, WriteFolder));
                case "saved": return OneIf(map != null && !dirty && !pendingCommit && !string.IsNullOrEmpty(currentPath));
                case "floor": return map == null || !map.HasElevation(activeElevation) ? 0 : map.Tiles[activeElevation].Count(t => !GroundFill.IsEmpty(t));
                case "objects": return CountObjects(o => !BuildingTemplate.IsBlocker(protos, o.Pid));
                case "walls": return CountObjects(o => o.ObjectType == ObjectType.Wall);
                case "people": return CountObjects(o => o.ObjectType == ObjectType.Critter);
                case "doors": return protos == null ? 0 : CountObjects(o => BuildingTemplate.IsDoor(protos, o.Pid));
                case "exits": return CountObjects(o => PidUtil.IsExitGrid(o.Pid));
                case "ladders": return CountObjects(IsWayObject);
                case "carried": return map == null ? 0 : map.Objects[activeElevation].Sum(o => o.Inventory.Sum(i => i.Quantity));
                case "contents": return contentsSeen;
                case "stamped": return stampsSaved;
                case "tabbed": return tabSwitches;
                case "reopened": return tabReopens;
                case "found": return findsDone;
                case "start": return map == null ? 0 : map.EnteringTile;
                case "levels": return map == null ? 0 : map.PresentElevations().Length;
                case "selected": return OneIf(selectedObject != null);
                case "objectlisted": return objectListPicks;
                case "roofs": return OneIf(canvas.ShowRoofs);
                case "planner": return OneIf(cavePlannerOpen);
                case "encplanner": return OneIf(encounterOpen);
                case "enchand": return encounterPlan == null ? TutorialRun.Unknown : encounterPlan.Lots.Sum(l => (l.X * 100 + l.Y) * 7 + l.Lot.Count) & 0x7FFFFFFF;
                case "encwoods": return encounterPlan == null ? TutorialRun.Unknown : encounterPlan.Woods.Count(x => x);
                case "encseed": return encounterPlan == null ? TutorialRun.Unknown : encounterPlan.Seed;
                case "encmeet": return OneIf(planMeet != null && planMeet.Line.Group.Length > 0);
                case "encareas": return planMeet == null ? 0 : planMeet.Areas.Count;
                case "encpeople": return encounterPlan == null ? TutorialRun.Unknown : encounterPlan.People.Count;
                case "encmade": return encountersMade;
                case "planfloor": return cavePlan.Count(CavePlan.Floor);
                case "planways": return cavePlan.Entrances.Count;
                case "designer": return OneIf(designerOpen);
                case "owntalk": return OneIf(designerOpen && graph != null && !graph.IsFromGame);
                case "words": return graph == null ? TutorialRun.Unknown : string.Join("|", graph.Nodes.Select(x => x.NpcText)).GetHashCode() & 0x7FFFFFFF;
                case "replies": return graph == null ? TutorialRun.Unknown : graph.Nodes.Sum(x => x.Replies.Count);
                case "links": return graph == null ? TutorialRun.Unknown : graph.Nodes.Sum(x => x.Replies.Count(r => r.Target >= 0));
                case "conditions": return graph == null ? TutorialRun.Unknown : graph.Nodes.Sum(x => x.Replies.Sum(r => r.Conditions.Count));
                case "results": return graph == null ? TutorialRun.Unknown : graph.Nodes.Sum(x => x.Replies.Sum(r => r.Actions.Count));
                case "gobacks": return graph == null ? TutorialRun.Unknown : graph.Nodes.Sum(x => x.Replies.Count(r => r.Target == DialogueReply.GoBack));
                case "rolls": return graph == null ? TutorialRun.Unknown : graph.Nodes.Sum(x => x.Replies.Count(r => r.Check != CheckKind.None && r.FailTarget != -1));
                case "moods": return graph == null ? TutorialRun.Unknown : string.Join("", graph.Nodes.SelectMany(x => x.Replies).Where(r => r.Reaction != Reaction.Neutral).Select(r => (int)r.Reaction + "|")).GetHashCode() & 0x7FFFFFFF;
                case "memories": return graph == null ? TutorialRun.Unknown : graph.AllActions().Count(a => a.Kind == ActionKind.SetLocal || a.Kind == ActionKind.LocalFlagOn);
                case "starts": return graph == null ? TutorialRun.Unknown : graph.Starts.Count;
                case "startrules": return graph == null ? TutorialRun.Unknown : graph.Starts.Sum(x => x.Conditions.Count(c => c.Kind == CondKind.LocalVar && c.Op == CondOp.Equal && c.Value == 1));
                case "quiet": return graph == null ? TutorialRun.Unknown : graph.AllActions().Count(a => a.Kind == ActionKind.StopTalking);
                case "talksaved": return OneIf(graph != null && !graphDirty && graphPath.Length > 0);
                case "npc": return OneIf(PickedCritter() != null);
                case "compiler": return OneIf(!string.IsNullOrEmpty(compilerPath) && System.IO.File.Exists(compilerPath));
                case "scriptname": return graph == null ? TutorialRun.Unknown : graph.ScriptName.GetHashCode() & 0x7FFFFFFF;
                case "inlist": return OneIf(graph != null && !graph.IsFromGame && DialogueSetup.IsLineOf(ScriptLines(), graph.ScriptIndex, graph.ScriptName.Trim().ToUpperInvariant()));
                case "gametalk": return OneIf(graph != null && graph.IsFromGame);
                case "simulated": return OneIf(sim != null);
                case "goods": return graph == null ? TutorialRun.Unknown : graph.Shop == null ? 0 : graph.Shop.Goods.Count;
                case "follower": return OneIf(designerOpen && graph != null && graph.UsesFollower);
                case "quests": return questBook == null ? TutorialRun.Unknown : questBook.Quests.Count;
                case "qstage":
                    return questBook == null ? TutorialRun.Unknown
                        : OneIf(questEditorOpen && selQuest >= 0 && selQuest < questBook.Quests.Count && selStage >= 0);
                case "day": return OneIf(dayOpen);
                case "dayhexes": return dayOpen && uses != null && uses.Day != null && uses.Day.Parts.Count > 0 ? uses.Day.Parts.Max(p => p.Hexes.Count) : 0;
                case "uses": return OneIf(usesOpen);
                case "world": return OneIf(worldMapOpen);
                case "paintworld": return OneIf(worldMapOpen && worldPaintOpen);
                case "landsteps": return worldPainting == null ? 0 : worldPainting.Paint.Made;
                case "projects": return OneIf(projectsOpen && projectNew);
                case "worldopened": return worldOpened;
                case "place": return OneIf(worldMapOpen && selLocation >= 0);
                case "places": return worldLocations == null ? TutorialRun.Unknown : worldLocations.Locations.Count;
                case "encounters": return OneIf(encountersOpen);
                case "square": return OneIf(encountersOpen && selSquare.x >= 0);
                case "tables": return encounters == null ? TutorialRun.Unknown : encounters.Tables.Count;
                case "protos": return OneIf(protoEditorOpen);
                case "history": return OneIf(historyOpen);
                case "snapshots": return snapshotsSaved;
                case "movecheck": return OneIf(chrCheckOpen);
                case "models": return modelsMade;
                case "headopen": return OneIf(headScreenOpen && thd != null);
                case "heads": return headsMade;
                case "modelopen": return OneIf(modelOpen);
                case "replaceseen": return replacesSeen;
                case "cache": return OneIf(cacheOpen);
                case "stampfiles": return OneIf(stampFilesOpen);
                case "pieces": return OneIf(piecesOpen);
                case "perks": return OneIf(perksOpen);
                case "newperks": return perkBook == null ? 0 : perkBook.Ids().Count - PerkTable.Count;
                case "newscenery": return OneIf(sceneryOpen);
                case "sceneries": return sceneriesMade;
                case "labels": return labelsMade;
                case "menuart": return OneIf(menuArtOpen);
                case "options": return OneIf(optionsOpen);
                case "openmod": return OneIf(OpenMod != null);
                case "modcheck": return OneIf(modCheckOpen);
                case "modexport": return OneIf(modExportOpen && modWritten.Length > 0);
                default: throw new ArgumentException("The tutorial does not know " + key);
            }
        }

        /// <summary>Ladders and stairs.</summary>
        private bool IsWayObject(MapObject o)
        {
            return protos != null && o.ObjectType == ObjectType.Scenery && protos.TryGet(o.Pid, out ProtoInfo p) && (p.Subtype == 1 || p.Subtype == 3 || p.Subtype == 4);
        }

        /// <summary>Back to the map, as the Back button of each screen does it. Work in the screens stays.</summary>
        private void CloseScreens()
        {
            introOpen = tutorialOpen = helpOpen = modsOpen = projectsOpen = modCheckOpen = designerOpen = questEditorOpen = worldMapOpen = fixboyOpen = false;
            usesOpen = encounterOpen = cavePlannerOpen = caveModulesOpen = dayOpen = dayPicking = false;
            if (worldPaintOpen) CloseWorldPaint();
            CloseAreas();
            editGroup = null;
            if (modExportOpen) LeaveModExport();
            if (linkPickOpen) CloseLinkPick();
            findOpen = contentsOpen = false;
            cacheOpen = f1WorldOpen = chrCheckOpen = historyOpen = optionsOpen = whatsNewOpen = stampFilesOpen = menuArtOpen = piecesOpen = false;
            sceneryOpen = perksOpen = false;
        }

        private void ShowLessonStep(string what)
        {
            // These ask about unsaved work when they close, so the user closes them.
            if (tilesetsOpen || protoEditorOpen || charactersOpen || headScreenOpen) { ShowMessage("Close this screen first", "Click < Back at the top, then Show me again."); return; }
            CloseScreens();
            canvasDirty = true;
            if (what.StartsWith("tool:")) { LessonTool((ToolMode)Enum.Parse(typeof(ToolMode), what.Substring(5))); return; }
            switch (what)
            {
                case "map": break;
                case "folder": OpenOptions(); break;
                case "opengame": showGameMapPicker = false; OpenGameMaps(); break;
                case "new": CreateMap(FalloutGame.Fallout2); OfferGround(); break;
                case "ground": OfferGround(); tool = ToolMode.Select; statusMessage = "Click Fill in the panel at the right."; break;
                case "people": LessonList(ObjectType.Critter, ""); LessonPictures(StripCategory.Critters, ""); break;
                case "items": LessonList(ObjectType.Item, ""); break;
                case "ladder": LessonList(ObjectType.Scenery, "ladder"); LessonPictures(StripCategory.Scenery, "ladder"); break;
                case "scenery": LessonPictures(StripCategory.Scenery, ""); break;
                case "recent": LessonPictures(StripCategory.Recent, ""); break;
                case "select": TakeTool(ToolMode.Select); LessonTab(SideTab.Objects); break;
                case "objects": LessonTab(SideTab.Objects); break;
                case "maptab": LessonTab(SideTab.Map); break;
                case "check": LessonTab(SideTab.Check); break;
                case "findtext": OpenFindText(); break;
                case "save": SaveCurrent(); break;
                case "saveas": SaveAs(); break;
                case "test": RunMapInGame(); break;
                case "planner":
                    OpenCavePlanner();
                    if (cavePlannerOpen && lesson != null && lesson.Step != null && lesson.Step.Key == "planner" && cavePlan.Count(CavePlan.Floor) + cavePlan.Entrances.Count > 0)
                        ShowConfirm("Clear the old plan?", "A cave plan from before is still here. Start with an empty one? Undo plan brings it back.", () => { planUndo.Push(cavePlan); cavePlan.Clear(); });
                    break;
                case "encplanner": encounterSide = 0; OpenEncounterPlanner(); break;
                case "encenemies": encounterSide = 1; OpenEncounterPlanner(); break;
                case "designer":
                    OpenDesigner();
                    // While a test runs, the panel of the talk is hidden. Steps that only explain may be about the test.
                    if (lesson != null && lesson.Step != null && lesson.Step.Rule != StepRule.Read) sim = null;
                    break;
                case "quests": OpenQuestEditor(); break;
                case "world": encountersOpen = false; OpenWorldMapEditor(); break;
                case "encounters": OpenWorldMapEditor(); if (worldMapOpen) { if (encounters == null) LoadEncounters(); encountersOpen = encounters != null; } break;
                case "paintworld": if (worldMapOpen && worldPaintOpen) break; OpenWorldMapEditor(); if (worldMapOpen) OpenWorldPaint(); break;
                case "tilesets": OpenTilesets(); break;
                case "characters": OpenCharacters(); break;
                case "heads": OpenHeadScreen(); break;
                case "stampfiles": OpenStampFiles(); break;
                case "pieces": OpenPieces(); break;
                case "perks": OpenPerks(); break;
                case "newscenery": OpenSceneryMaker(); break;
                case "menuart": OpenMenuArt(); break;
                case "startscreen": OpenIntro(); break;
                case "options": OpenOptions(); break;
                case "mods": OpenMods(); break;
                case "projects": OpenProjects(true); break;
                case "projectopen": OpenProjects(false); break;
                case "modcheck": OpenModCheck(); break;
                case "modexport": OpenModExport(); break;
                default: throw new ArgumentException("The tutorial cannot show " + what);
            }
        }

        private void LessonTab(SideTab wanted)
        {
            pendingTab = wanted;
            hasPendingTab = true;
            sideScroll = Vector2.zero;
        }

        /// <summary>The pictures below the map.</summary>
        private void LessonPictures(StripCategory what, string search)
        {
            stripCategory = what;
            stripSearch = search;
            stripOrigin = "";
            stripPage = 0;
        }

        private void LessonList(ObjectType type, string search)
        {
            LessonTab(SideTab.Objects);
            selectedObject = null;
            selectedProto = null;
            tool = ToolMode.Select;
            protoSearch = search;
            protoTypeFilter = Math.Max(0, Array.IndexOf(ProtoFilterTypes, (int)type));
        }

        private void LessonTool(ToolMode wanted)
        {
            LessonTab(SideTab.Build);
            groundOpen = false;
            tool = wanted;
            if (wanted == ToolMode.Building) LessonPictures(StripCategory.Buildings, "");
            // Close up there is no room to drag a house or a street.
            Rect view = GetCanvasRectForZoom();
            if (canvas.Zoom > 0.7f) canvas.ZoomAt(view, view.center, 0.6f);
        }
    }
}
