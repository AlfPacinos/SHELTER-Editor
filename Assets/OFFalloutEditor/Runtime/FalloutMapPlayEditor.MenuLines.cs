using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What stands in the menus of the main screen.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<MenuLine> FileMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("New"), () => ConfirmDiscardThen(() => { CreateMap(newMapGame); OfferGround(); })),
                Line(Tip("Open Map..."), OpenMapDialog),
                Line(Tip("Open from Game..."), OpenGameMaps),
                Line(Tip("Reopen", "Map tab reopen"), ReopenClosedTab, "", TabsUsable && closedTabs.Count > 0),
                Title("Save"),
                Line(Tip("Save"), SaveCurrent, "", map != null),
                Line(Tip("Save As..."), SaveAs, "", map != null),
                Line(Tip("Save all", "Map tabs save all"), RequestSaveAll, "", mapTabs.Any(t => t.Dirty || t.PendingCommit) || dirty),
                Line(Tip("Close all", "Map tabs close all"), RequestCloseAll, "", TabsUsable),
                Title("New maps are for"),
                Tick(Tip("Fallout 1", "New for 1"), () => newMapGame == FalloutGame.Fallout1, () => SetNewMapGame(FalloutGame.Fallout1)),
                Tick(Tip("Fallout 2", "New for 2"), () => newMapGame == FalloutGame.Fallout2, () => SetNewMapGame(FalloutGame.Fallout2)),
                Tick(Tip("Sfall"), () => (compat & CompatibilityOptions.Sfall) != 0, () => SwitchCompat(CompatibilityOptions.Sfall)),
                Tick(Tip("Hi-Res Patch"), () => (compat & CompatibilityOptions.HiResPatch) != 0, () => SwitchCompat(CompatibilityOptions.HiResPatch)),
                Title("Editor"),
                Line(Tip("Options..."), () => OpenOptions()),
                Line(Tip("Main menu"), OpenIntro),
                Line(Tip("Quit"), AskClose)
            };
        }

        private List<MenuLine> EditMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("Undo"), () => UndoEdit(false), "Ctrl+Z", history.CanUndo || pendingCommit),
                Line(Tip("Redo"), () => UndoEdit(true), "Ctrl+Y", history.CanRedo),
                Line(Tip("History"), () => historyOpen = !historyOpen),
                Title("With the mouse on the map"),
                Tick(Tip("Copy properties", "Copy properties"), () => copyPropsActive, () => { SetCopyProperties(!copyPropsActive); menuOpen = ""; })
            };
        }

        private List<MenuLine> ViewMenu()
        {
            return new List<MenuLine>
            {
                new MenuLine { Label = Tip("Zoom +"), Do = () => ZoomBy(1.25f), Stays = true, Key = "wheel" },
                new MenuLine { Label = Tip("Zoom -"), Do = () => ZoomBy(1f / 1.25f), Stays = true, Key = "wheel" },
                Line(Tip("Fit"), () => { canvas.RequestFit(); canvasDirty = true; }, "Home"),
                Tick(Tip("Ruler", "Ruler"), () => rulerActive, () => { SetRuler(!rulerActive); menuOpen = ""; }),
                Title("Text and buttons"),
                Line(Tip("Bigger", "UI bigger"), () => SetUiSize(uiSize + 5), "", uiSize < UiSizeMax),
                Line(Tip("Smaller", "UI smaller"), () => SetUiSize(uiSize - 5), "", uiSize > UiSizeMin),
                Title("Game"),
                Tick(Tip("Game data", "Game data line"), () => showGameDetails, () => showGameDetails = !showGameDetails)
            };
        }

        /// <summary>Everything that can be made beside the map itself.</summary>
        private List<MenuLine> CreateMenu()
        {
            var all = new List<MenuLine>
            {
                Title("People"),
                Line(Tip("Characters..."), OpenCharacters),
                Line(Tip("Talking heads..."), OpenHeadScreen),
                Line(Tip("Dialogues and quests"), () => { pendingTab = SideTab.Story; hasPendingTab = true; sideScroll = Vector2.zero; }),
                Title("Places"),
                Line(Tip("World Map"), () => OpenWorldMapEditor()),
                Line(Tip("Encounter planner..."), () => OpenEncounterPlanner()),
                Line(Tip("Cave planner..."), () => OpenCavePlanner()),
                Title("Things"),
                Line(Tip("Items and scenery..."), () => OpenProtoEditor(null)),
                Line(Tip("New scenery..."), () => OpenSceneryMaker()),
                Line(Tip("Perks..."), () => OpenPerks()),
                Line(Tip("Tilesets..."), () => OpenTilesets()),
                Line(Tip("Stamp files..."), () => OpenStampFiles()),
                Line(Tip("Pieces from other games..."), () => OpenPieces()),
                Line(Tip("Main menu art..."), () => OpenMenuArt())
            };
            if (FixboyInstalled) all.Add(Line(Tip("Fix-Boy recipes..."), () => OpenFixboy()));
            return all;
        }

        private List<MenuLine> HelpMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("Help (F1)"), () => OpenHelp(null), "F1"),
                Line(Tip("Tutorial"), OpenTutorial),
                Line(Tip("What's new..."), OpenWhatsNew)
            };
        }

        /// <summary>What is seen on the map. A tick means it is shown.</summary>
        private List<MenuLine> ShowLines()
        {
            return new List<MenuLine>
            {
                Title("Parts of the map"),
                Layer("Walls", () => canvas.ShowWalls, on => canvas.ShowWalls = on),
                Layer("Roofs", () => canvas.ShowRoofs, on => canvas.ShowRoofs = on),
                Layer("Objects", () => canvas.ShowObjects, on => canvas.ShowObjects = on),
                Layer("Critters", () => canvas.ShowCritters, on => canvas.ShowCritters = on),
                Title("Marks"),
                Marks("Hex grid", () => canvas.ShowHexGrid, on => canvas.ShowHexGrid = on),
                Marks("Scroll blockers", () => canvas.ShowScrollBlockers, on => canvas.ShowScrollBlockers = on),
                Marks("Wall blockers", () => canvas.ShowWallBlockers, on => canvas.ShowWallBlockers = on),
                Marks("Exit grids", () => canvas.ShowExitGrids, on => canvas.ShowExitGrids = on),
                Marks("Lights", () => canvas.ShowLights, on => canvas.ShowLights = on),
                Marks("Idle", () => canvas.ShowIdle, SetIdle)
            };
        }

        private MenuLine Layer(string name, Func<bool> shown, Action<bool> set)
        {
            return Tick(Tip(name, "Hide:" + name), shown, () =>
            {
                set(!shown());
                canvasDirty = true;
                statusMessage = name + (shown() ? " shown again." : " hidden on the map (the map file keeps them).")
                    + (!shown() && name == "Walls" && canvas.ShowRoofs ? " Hide Roofs too to see inside buildings." : "");
            });
        }

        private MenuLine Marks(string name, Func<bool> shown, Action<bool> set)
        {
            return Tick(Tip(name, "Show:" + name), shown, () =>
            {
                set(!shown());
                canvasDirty = true;
                statusMessage = shown() ? MarkerReport(name) : name + " hidden.";
            });
        }

        private void ZoomBy(float factor)
        {
            Rect r = GetCanvasRectForZoom();
            canvas.ZoomAt(r, r.center, canvas.Zoom * factor);
            canvasDirty = true;
        }

        private void SetNewMapGame(FalloutGame game)
        {
            newMapGame = game;
            PlayerPrefs.SetInt(PrefGame, (int)game);
            if (map != null && !dirty && currentPath == null && map.AllTopLevelObjects().Count() == 0 && map.GlobalVars.Count == 0 && map.LocalVars.Count == 0)
                ChangeMapVersion(game);
        }

        private void SwitchCompat(CompatibilityOptions part)
        {
            compat ^= part;
            PlayerPrefs.SetInt(PrefCompat, (int)compat);
            MapEdgeFile.EnsureBlocks(edges, map);
        }
    }
}
