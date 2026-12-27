using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestEncounterPlanner(string game)
        {
            TestEncounterLists();
            if (!Directory.Exists(game)) { Lines.Add("SKIP encounter planner: no game folder"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game))
            {
                ProtoDatabase db = ProtoDatabase.Load(fs);
                var art = new GameArt(fs);
                EncounterKit kit = EncounterKit.Learn(fs, db, art, GroundLibrary.Learn(fs, db), RuinFragments.Learn(fs, db, art), TileBlend.Learn(fs,
                    db).Streets);
                Check(kit.Backdrops.Select(b => b.Terrain).Distinct().Count() == 4 && kit.Backdrops.Count >= 40 && kit.Lots.Count >= 30 &&
                    kit.Woods.Count >= 40 && kit.Ruins.Count > 10,
                    "Encounter planner: frames, lots, forest and ruins are cut from the game's encounter maps (" + kit.Backdrops.Count + ", " + kit.Lots.Count + ", " + kit.Woods.Count + ", " + kit.Ruins.Count + ")");
                TestEncounterFrames(kit, db);
                TestEncounterLots(kit, db);
                TestEncounterHand(fs, kit, db, art);
                TestEncounterJoin(fs, kit, db);
                TestEncounterFoes(fs, kit, db, art);
            }
        }

        /// <summary>Every frame makes a map that can be played: a free start, exits in reach, nobody shut in and no way out into the dark.</summary>
        private static void TestEncounterFrames(EncounterKit kit, ProtoDatabase db)
        {
            var bad = new List<string>();
            foreach (EncounterKit.Backdrop b in kit.Backdrops)
            {
                bool city = b.Terrain == "City";
                var wish = new EncounterWish { Terrain = b.Terrain, Map = b.Map, Seed = b.Map.Length * 31 + b.Start, Lots = city ? 0 : 2,
                    Woods = city ? 0 : 30, Rough = city ? 15 : 30 };
                EncounterPlan plan = EncounterPlanner.Make(kit, wish);
                FalloutMap map = EncounterBuilder.Build(kit, plan, "TEST.MAP", out _);
                MapReach.Result r = MapReach.Check(map, db);
                List<ValidationIssue> errors = MapValidator.Validate(map, CompatibilityOptions.Sfall,
                    db).Where(i => i.Severity == IssueSeverity.Error).ToList();
                byte[] bytes = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
                bool same = FalloutMapIO.ReadBytes(bytes, db.SubtypeOf).Objects[b.Level].Count == map.Objects[b.Level].Count &&
                    bytes.SequenceEqual(FalloutMapIO.WriteBytes(EncounterBuilder.Build(kit, EncounterPlanner.Make(kit, wish), "TEST.MAP", out _), db.SubtypeOf));
                bool ids = map.Objects[b.Level].Select(o => o.Id).Distinct().Count() == map.Objects[b.Level].Count;
                if (r.StartBlocked || r.Walkable > 12000 || r.ExitsReached * 2 < r.Exits || r.CrittersCutOff > 0 || errors.Count > 0 || !same ||
                    !ids || map.PresentElevations().Length != 1)
                    bad.Add(b.Map + " start " + !r.StartBlocked + " walk " + r.Walkable + " exits " + r.ExitsReached + "/" + r.Exits + " cut off " + r.CrittersCutOff + " errors " + errors.Count + " same " + same + " ids " + ids);
            }
            Check(bad.Count == 0, "Encounter planner: every frame gives a playable map, sealed, and the same one from the same seed " + string.Join("; ", bad));
        }

        /// <summary>Lots stand on open ground, apart from each other, and bring all their things and scripts.</summary>
        private static void TestEncounterLots(EncounterKit kit, ProtoDatabase db)
        {
            var bad = new List<string>();
            foreach (EncounterKit.Lot lot in kit.Lots.Concat(kit.Small).Concat(kit.Ruins))
            {
                FalloutMap map = FalloutMap.CreateNew("LOT.MAP", FalloutGame.Fallout2);
                EncounterBuilder.Put(kit, map, 0, lot, 50, 50);
                int want = lot.Clip != null ? lot.Clip.Count : lot.Ruin.Objects.Count;
                bool cliff = map.Objects[0].Any(o => kit.NameOf(o).StartsWith("mount", StringComparison.Ordinal));
                if (map.Objects[0].Count < want * 9 / 10 || cliff || map.Objects[0].Any(o => o.Sid != -1 &&
                    map.FindScriptBySid(o.Sid) == null)) bad.Add(lot.Label + " " + map.Objects[0].Count + "/" + want + (cliff ? " cliff" : ""));
            }
            int crowded = 0, few = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                EncounterPlan plan = EncounterPlanner.Make(kit, new EncounterWish { Seed = seed, Lots = 4 });
                if (plan.Lots.Any(l => plan.Problem(l.Lot, l.X, l.Y, l) != null)) crowded++;
                if (plan.Lots.Count < 4) few++;
            }
            Check(bad.Count == 0 && crowded == 0 && few <= 3, "Encounter planner: lots come whole and stand apart (30 plans, " + crowded + " crowded, " + few + " with a lot missing) " + string.Join("; ", bad.Take(8)));
        }

        /// <summary>The mouse on the planner: move, forbid, take away, paint and undo.</summary>
        private static void TestEncounterHand(GameFileSystem fs, EncounterKit kit, ProtoDatabase db, GameArt art)
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("HAND.MAP", FalloutGame.Fallout2), db, art))
            {
                hand.Set("gameFs", fs); hand.Set("encounterKit", kit);
                EncounterWish wish = hand.Get<EncounterWish>("encounterWish");
                wish.Seed = 5; wish.Lots = 3;
                hand.Call("NewEncounterPlan", false);
                TestEncounterZoom(hand);
                TestEncounterPick(hand, kit);
                EncounterPlan Plan() { return hand.Get<EncounterPlan>("encounterPlan"); }
                void Mouse(EventType type, int button, int square) { hand.Call("EncounterMouse", type, button, square, BuildingGeometry.HexesOf(square)[0], false); }
                EncounterPlan.Spot spot = Plan().Lots[0];
                int home = spot.Y * 100 + spot.X, grip = spot.Squares().First(), step = Enumerable.Range(3, 25).SelectMany(d => new[] { d, -d,
                    d * 100, -d * 100 }).First(d => Plan().Problem(spot.Lot, spot.X + d % 100, spot.Y + d / 100, spot) == null);
                Mouse(EventType.MouseDown, 0, grip); Mouse(EventType.MouseUp, 0, grip + step);
                bool moved = spot.Y * 100 + spot.X == home + step;
                Mouse(EventType.MouseDown, 0, grip + step); Mouse(EventType.MouseUp, 0, Plan().Lots[1].Y * 100 + Plan().Lots[1].X);
                bool kept = spot.Y * 100 + spot.X == home + step;
                Mouse(EventType.MouseDown, 1, grip + step);
                bool gone = Plan().Lots.Count == 2;
                hand.Call("UndoEncounter", false);
                bool back = Plan().Lots.Count == 3;
                System.Reflection.FieldInfo tool = typeof(FalloutMapPlayEditor).GetField("encounterTool",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                int woods = Plan().Woods.Count(w => w);
                hand.Set("encounterTool", Enum.Parse(tool.FieldType, "Forest"));
                Mouse(EventType.MouseDown, 0, 5050);
                bool painted = Plan().Woods.Count(w => w) > woods;
                Mouse(EventType.MouseDown, 1, 5050);
                Check(moved && kept && gone && back && painted && Plan().Woods.Count(w => w) == woods,
                    "Encounter planner: drag, right click, undo and the forest brush work (" + moved + " " + kept + " " + gone + " " + back + " " + painted + ")");
            }
        }

        /// <summary>A lot on the mouse can be let go, and no corral has an open side where a cliff stood.</summary>
        private static void TestEncounterPick(EditorHand hand, EncounterKit kit)
        {
            bool Holds() { return hand.Get<EncounterKit.Lot>("encounterLot") != null; }
            void Take() { hand.Set("encounterLot", kit.Lots[0]); hand.SetEnum("encounterTool", "Place"); }
            Take();
            int lots = hand.Get<EncounterPlan>("encounterPlan").Lots.Count, square = 5050;
            hand.Call("EncounterMouse", EventType.MouseDown, 1, square, BuildingGeometry.HexesOf(square)[0], false);
            bool right = !Holds() && hand.Get<EncounterPlan>("encounterPlan").Lots.Count == lots;
            Take();
            bool key = (bool)hand.Call("DropEncounterPick") && !Holds() && !(bool)hand.Call("DropEncounterPick");
            Check(right && key, "Encounter planner: a right click or Esc lets go of the picked lot, and the plan stays as it is");
            EncounterKit.Lot farm = kit.Lots.FirstOrDefault(l => l.Kind == "House with corral");
            if (farm == null) { Lines.Add("SKIP: no farm with a corral in this game"); return; }
            FalloutMap map = FalloutMap.CreateNew("FARM.MAP", FalloutGame.Fallout2);
            EncounterBuilder.Put(kit, map, 0, farm, 50, 50);
            var names = map.Objects[0].Select(o => kit.NameOf(o)).ToList();
            Check(names.Count(n => n == "fen6000") == 1 && names.Count(n => n == "fen7001") >= 3 && !names.Contains("fen9011"), "Encounter planner: the farm that stood at a cliff has a fence on that side too (" + names.Count(n => n.StartsWith("fen700")) + " pieces)");
        }

        /// <summary>The wheel zooms at the mouse, dragging moves the view, and Fit shows everything again.</summary>
        private static void TestEncounterZoom(EditorHand hand)
        {
            hand.Call("RenderEncounter", 800, 600);
            float Get(string name) { return hand.Get<float>(name); }
            float scale = (float)typeof(FalloutMapPlayEditor).GetField("uiScale",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null), whole = Get("encounterZoom"), midX = Get("encounterMidX"),
                midY = Get("encounterMidY");
            var mouse = new Vector2(150f, -90f);
            float Under(bool x) { return x ? Get("encounterMidX") + mouse.x * scale / Get("encounterZoom") : Get("encounterMidY") + mouse.y * scale / Get("encounterZoom"); }
            float ux = Under(true), uy = Under(false);
            bool Look(EventType type, int button, Vector2 delta) { bool used = (bool)hand.Call("EncounterLook", type, button, mouse, delta, true); hand.Call("RenderEncounter",
                800, 600); return used; }
            for (int i = 0; i < 5; i++) Look(EventType.ScrollWheel, 0, new Vector2(0, -3));
            float near = Get("encounterZoom");
            bool zoomed = near > whole * 1.5f && Mathf.Abs(Under(true) - ux) < 1f && Mathf.Abs(Under(false) - uy) < 1f;
            float before = Get("encounterMidX");
            bool panned = Look(EventType.MouseDown, 2, Vector2.zero) && Look(EventType.MouseDrag, 2, new Vector2(40, 0)) && Look(EventType.MouseUp, 2,
                Vector2.zero) && Mathf.Abs(before - Get("encounterMidX") - 40f * scale / near) < 1f && !Look(EventType.MouseDrag, 2, new Vector2(40, 0));
            for (int i = 0; i < 40; i++) Look(EventType.ScrollWheel, 0, new Vector2(0, -3));
            bool top = Get("encounterZoom") <= 3.01f;
            for (int i = 0; i < 60; i++) Look(EventType.ScrollWheel, 0, new Vector2(0, 3));
            bool back = Mathf.Abs(Get("encounterZoom") - whole) < 0.001f && Mathf.Abs(Get("encounterMidX") - midX) < 1f && Mathf.Abs(Get("encounterMidY") - midY) < 1f;
            Check(zoomed && panned && top && back, "Encounter planner: the wheel zooms at the mouse, the middle button moves the view (" + zoomed + " " + panned + " " + top + " " + back + ")");
        }

        /// <summary>The lists of the game: a map comes at the end, and goes without a gap.</summary>
        private static void TestEncounterLists()
        {
            const string world = "[Data]\r\nx=1\r\n\r\n[Random Maps: Desert]\r\nmap_00=A one ; first\r\nmap_01=B two\r\n\r\n[Random Maps: City]\r\nmap_00=C\r\n";
            string added = EncounterMaps.Added(world, "desert", "mine");
            bool end = added.Contains("map_01=B two\r\nmap_02=mine\r\n\r\n[Random Maps: City]") && EncounterMaps.Removed(added, "mine") == world;
            bool middle = EncounterMaps.Removed(added, "A one").Contains("[Random Maps: Desert]\r\nmap_00=B two\r\nmap_01=mine\r\n");
            var list = new MapMusic("[Map 000]\r\nlookup_name=Old\r\nmap_name=old\r\nsaved=Yes ; note\r\n\r\n[Map 001]\r\nlookup_name=New\r\nmap_name=new\r\n");
            list.Put("OLD.MAP", "saved", "No"); list.PutStarts("OLD.MAP", 0, new[] { 100, 200, 300 }); list.PutStarts("OLD.MAP", 1, new[] { 400 });
            bool starts = list.Get("old", "saved") == "No" && list.Starts("old").SequenceEqual(new[] { (1, 400) }) && list.Starts("new").Count == 0 &&
                list.LookupOf("new") == "New" && list.Count == 2;
            Check(end && middle && starts, "Encounter lists: a map is added at the end, taken out without a gap, and its settings change (" + end + " " + middle + " " + starts + ")");
        }

        /// <summary>A made map goes in the lists of a private game folder and comes out again.</summary>
        private static void TestEncounterJoin(GameFileSystem real, EncounterKit kit, ProtoDatabase db)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_encounter_" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (string file in new[] { "data/maps.txt", "data/worldmap.txt" })
                {
                    string to = Path.Combine(root, "data", file.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.WriteAllBytes(to, real.ReadFile(file));
                }
                using (GameFileSystem fs = GameFileSystem.Open(root))
                {
                    byte[] before = fs.ReadFile(EncounterMaps.World);
                    int maps = MapMusic.Load(fs).Count, desert = EncounterMaps.Find(fs).Count(m => m.terrain == "Desert");
                    FalloutMap map = EncounterBuilder.Build(kit, EncounterPlanner.Make(kit, new EncounterWish { Seed = 3, Lots = 3, Woods = 40 }), "MYENC1.MAP", out _);
                    int number = EncounterMaps.Join(fs, map, db, "Desert");
                    MapMusic list = MapMusic.Load(fs);
                    HashSet<int> blocked = CaveCheck.Blocked(map, map.EnteringElevation, db);
                    List<(int level, int tile)> starts = list.Starts("MYENC1");
                    bool joined = number == maps && EncounterMaps.Find(fs).Count(m => m.terrain == "Desert") == desert + 1 &&
                        EncounterMaps.Find(fs).Contains(("Desert", "MYENC1"));
                    bool settings = list.Get("MYENC1", "saved") == "No" && list.Of("MYENC1") == list.Of("DESERT1") && starts.Count >= 2 &&
                        starts.All(s => s.level == map.EnteringElevation && !blocked.Contains(s.tile));
                    bool twice = false;
                    try { EncounterMaps.Join(fs, map, db, "Desert"); } catch (InvalidOperationException) { twice = true; }
                    EncounterMaps.Leave(fs, "MYENC1.MAP");
                    bool left = fs.ReadFile(EncounterMaps.World).SequenceEqual(before) && MapMusic.Load(fs).Count == maps + 1;
                    Check(joined && settings && twice && left, "Encounter lists: a new map joins the game's desert encounters with " + starts.Count + " places to start, only once, and leaves again (" + joined + " " + settings + " " + twice + " " + left + ")");
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
