using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Encounter planner: makes a map for a random encounter from pieces of the game's own. The picture is the real map.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private enum EncounterTool { Move, Place, Forest, Clear, Enemy }

        private bool encounterOpen, encounterReading, encounterByHand;
        private EncounterKit encounterKit;
        private EncounterPlan encounterPlan;
        private readonly EncounterWish encounterWish = new EncounterWish();
        private readonly SnapshotUndo<EncounterPlan> encPlanUndo = new SnapshotUndo<EncounterPlan>(p => p.Clone());
        private EncounterTool encounterTool = EncounterTool.Move;
        private EncounterKit.Lot encounterLot;
        private int encounterBrush = 1;
        private string encounterName = "MYENC1.MAP", encounterKind = "";
        private Vector2 encPlanScroll;
        private static readonly string[] EncounterToolNames = { "Move", "Place", "Forest", "Clear forest", "Enemy" };
        private const string AnyFrame = "Any";

        private void OpenEncounterPlanner()
        {
            if (moduleEdit != null) { statusMessage = "Go back to the modules first: a cave module is open."; return; }
            if (gameFs == null || protos == null || canvas.Art == null) { ShowMessage("Load the game folder first", "The planner builds with pieces of the game's own encounter maps."); return; }
            if (gameFs.IsFallout1) { ShowMessage("Only for Fallout 2", "Fallout 1 has its random encounters inside the program, so a new map cannot be added to them."); return; }
            encounterOpen = true;
            if (encounterKit != null || encounterReading) return;
            encounterReading = true;
            StartCoroutine(ReadEncounters());
        }

        /// <summary>Reading the maps stops the picture for a few seconds, so the screen is shown first.</summary>
        private IEnumerator ReadEncounters()
        {
            yield return null;
            yield return null;
            encounterReading = false;
            try
            {
                EnsureGroundLibrary();
                EnsureTileBlend();
                EnsureRuins();
                if (LearnCache.TryLoad("encounterkit", gameFs, out encounterKit))
                {
                    // The game data, art and the other learned sets are attached again, and the grass is tied to the ground patches of the ground library.
                    encounterKit.Db = protos;
                    encounterKit.Art = canvas.Art;
                    encounterKit.Library = groundLibrary;
                    encounterKit.Pieces = ruins;
                    encounterKit.Streets = tileBlend == null ? null : tileBlend.Streets;
                    if (groundLibrary != null && encounterKit.Grass.Count > 0)
                    {
                        var known = new Dictionary<string, GroundPatch>();
                        foreach (GroundPatch patch in groundLibrary.Patches) if (!known.ContainsKey(patch.Key())) known[patch.Key()] = patch;
                        var tied = new Dictionary<GroundPatch, List<(MapObject o, int x, int y)>>();
                        foreach (var pair in encounterKit.Grass) tied[known.TryGetValue(pair.Key.Key(), out GroundPatch real) ? real : pair.Key] = pair.Value;
                        encounterKit.Grass.Clear();
                        foreach (var pair in tied) encounterKit.Grass[pair.Key] = pair.Value;
                    }
                }
                else
                {
                    encounterKit = EncounterKit.Learn(gameFs, protos, canvas.Art, groundLibrary, ruins, tileBlend == null ? null : tileBlend.Streets);
                    LearnCache.Save("encounterkit", gameFs, encounterKit);
                }
                if (encounterKit.Backdrops.Count == 0) throw new InvalidOperationException("No random encounter maps were found in this game.");
                if (EncounterTerrains().IndexOf(encounterWish.Terrain) < 0) encounterWish.Terrain = EncounterTerrains()[0];
                NewEncounterPlan(false);
            }
            catch (Exception ex) { encounterKit = null; encounterOpen = false; ShowMessage("Could not read the encounter maps", ex.Message); }
        }

        private void ResetEncounterPlanner()
        {
            encounterKit = null; encounterPlan = null; encounterLot = null; encounterMade = null; encounterShown = null; encounterFoe = null; planMeet = mapMeet = null; areaMeet = null;
            encounterOpen = false;
            encPlanUndo.Clear();
            DropEncounterPicture();
        }

        private List<string> EncounterTerrains() { return encounterKit.Backdrops.Select(b => b.Terrain).Distinct().ToList(); }

        private void NewEncounterPlan(bool undo)
        {
            if (undo && encounterPlan != null) encPlanUndo.Push(encounterPlan);
            encounterPlan = EncounterPlanner.Make(encounterKit, encounterWish);
            encounterByHand = false;
            encounterStale = true;
        }

        private void UndoEncounter(bool redo)
        {
            EncounterPlan back = redo ? encPlanUndo.Redo(encounterPlan) : encPlanUndo.Undo(encounterPlan);
            if (back == null) return;
            encounterPlan = back;
            encounterByHand = encounterStale = true;
        }

        private void DrawEncounterPlanner()
        {
            Event k = Event.current;
            if (k.type == EventType.KeyDown && k.keyCode == KeyCode.Escape && encounterPlan != null && DropEncounterPick()) k.Use();
            if (k.type == EventType.KeyDown && (k.control || k.command) && GUIUtility.keyboardControl == 0 && encounterPlan != null)
            {
                if (k.keyCode == KeyCode.Z) { UndoEncounter(k.shift); k.Use(); }
                else if (k.keyCode == KeyCode.Y) { UndoEncounter(true); k.Use(); }
            }
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { encounterOpen = false; GUIUtility.ExitGUI(); }
            GUI.enabled = encounterPlan != null;
            Divider();
            encounterTool = (EncounterTool)GUILayout.Toolbar((int)encounterTool, UiTips.Tips(EncounterToolNames, "Enc:"), GUILayout.Width(450));
            GUI.enabled = encounterPlan != null && (encounterTool == EncounterTool.Forest || encounterTool == EncounterTool.Clear);
            GUILayout.Label("Size", miniStyle);
            encounterBrush = GUILayout.Toolbar(encounterBrush, UiTips.Tips(new[] { "1", "2", "3" }, "EncSize:"), GUILayout.Width(110));
            Divider();
            GUI.enabled = encounterPlan != null && encPlanUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo plan", "Enc:Undo"))) UndoEncounter(false);
            GUI.enabled = encounterPlan != null && encPlanUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo plan", "Enc:Redo"))) UndoEncounter(true);
            GUI.enabled = encounterPlan != null;
            Divider();
            if (GUILayout.Button(Tip("Zoom -", "Enc:Zoom -"))) ZoomEncounter(1f / 1.4f, Vector2.zero);
            if (GUILayout.Button(Tip("Zoom +", "Enc:Zoom +"))) ZoomEncounter(1.4f, Vector2.zero);
            if (GUILayout.Button(Tip("Fit", "Enc:Fit"))) FitEncounter();
            Divider();
            if (GUILayout.Button(Tip("New plan"))) { encounterWish.Seed = new System.Random().Next(1, 100000); NewEncounterPlan(true); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Make this map"), accentStyleButton)) { MakeEncounterMap(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = Mathf.Clamp(UiWidth * 0.28f, 280f, 420f);
            DrawEncounterView(new Rect(0, top, UiWidth - sideW - 4f, UiHeight - top));
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, UiHeight - top), panelStyle);
            encPlanScroll = GUILayout.BeginScrollView(encPlanScroll);
            if (encounterPlan == null) Wrap("Reading the encounter maps of the game. This takes a few seconds, once.");
            else DrawEncounterPlanPanel();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawEncounterPlanPanel()
        {
            encounterSide = GUILayout.Toolbar(encounterSide, UiTips.Tips(EncounterSides, "EncSide:"));
            if (encounterSide == 1) { DrawPlanEnemies(); return; }
            Section("Plan");
            EncounterWish w = encounterWish;
            string was = WishKey();
            int seedWas = w.Seed, roughWas = w.Rough;
            List<string> terrains = EncounterTerrains();
            string terrain = terrains[Choice("encterrain", "Terrain", Mathf.Max(0, terrains.IndexOf(w.Terrain)), terrains.ToArray())];
            if (terrain != w.Terrain) { w.Terrain = terrain; w.Map = ""; w.Rough = terrain == "City" ? 15 : 30; if (terrain == "City") w.Lots = 0; else if (w.Lots == 0) w.Lots = 2; }
            string[] frames = new[] { AnyFrame }.Concat(encounterKit.Backdrops.Where(b => b.Terrain == w.Terrain).Select(b => b.Map)).ToArray();
            int frame = Choice("encframe", "Frame of", Mathf.Max(0, Array.IndexOf(frames, w.Map)), frames);
            w.Map = frame == 0 ? "" : frames[frame];
            w.Seed = IntField("Plan seed", w.Seed);
            w.Lots = IntSlider("Lots", w.Lots, 0, 6);
            w.Small = IntSlider("Small things", w.Small, 0, 24);
            w.Woods = IntSlider("Forest, %", w.Woods, 0, 70);
            w.Rough = IntSlider("Rough ground, %", w.Rough, 0, GroundFill.MaxAmount);
            if (w.Terrain == "City") { w.Streets = IntSlider("Streets", w.Streets, 0, 4); w.Ruins = IntSlider("Ruins", w.Ruins, 0, 30); }
            if (WishKey() != was)
            {
                // The ground alone does not touch what was moved by hand.
                if (w.Rough != roughWas && encounterByHand) { encounterPlan.Rough = w.Rough; encounterStale = true; }
                else if (!encounterByHand) NewEncounterPlan(false);
            }
            if (encounterByHand)
            {
                Box("You changed this plan by hand, so the settings above wait.");
                if (GUILayout.Button(Tip("Plan again with these settings"))) { NewEncounterPlan(true); GUIUtility.ExitGUI(); }
            }
            Section("Place a lot");
            DrawEncounterLots();
            Section("The new map");
            encounterName = TextField("New map name", encounterName);
            if (!MapNaming.IsValidMapName(encounterName, out string wrong)) Box(wrong);
            Wrap(encounterPlan.Lots.Count + " lots, " + encounterPlan.Small.Count + " small things, frame of " + encounterPlan.Backdrop.Map + ". Make this map opens it in the editor, where every tool works on it. To meet it in the game, save it and use Random encounters in the Map tab.");
        }

        private string WishKey()
        {
            EncounterWish w = encounterWish;
            return string.Join("|", w.Terrain, w.Map, w.Seed, w.Lots, w.Small, w.Woods, w.Rough, w.Streets, w.Ruins);
        }

        private void MakeEncounterMap()
        {
            if (!MapNaming.IsValidMapName(encounterName, out string wrong)) { ShowMessage("Name the map first", wrong); return; }
            string name = MapNaming.Normalize(encounterName);
            if (gameFs.FileExists("maps/" + name.ToLowerInvariant())) { ShowMessage("Choose another name", "The game has a map with the name " + name + " already."); return; }
            ConfirmDiscardThen(() =>
            {
                FalloutMap made;
                string report;
                try { made = EncounterBuilder.Build(encounterKit, encounterPlan, name, out report); }
                catch (Exception ex) { ShowMessage("Could not make the map", ex.Message); return; }
                CreateMap(FalloutGame.Fallout2);
                map = made;
                activeElevation = made.EnteringElevation;
                edges = MapEdgeFile.CreateDefault(map);
                history.Reset(map, edges);
                encounterOpen = introOpen = false;
                encountersMade++;
                joinTerrain = encounterPlan.Backdrop.Terrain;
                mapMeet = planMeet?.For(map);
                MarkDirtyAs("Encounter");
                canvas.CenterOnHex(map.EnteringTile);
                RefreshCanvas();
                savedMap = null; savedEdges = null;
                StoreActiveTab();
                statusMessage = report + " Save it, then add it under Random encounters in the Map tab.";
            });
        }

        /// <summary>Counts made maps, for the tutorial.</summary>
        private int encountersMade;
    }
}
