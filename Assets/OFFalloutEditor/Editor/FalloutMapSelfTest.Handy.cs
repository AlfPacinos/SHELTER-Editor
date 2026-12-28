using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tool keys, picking from the map, recent pictures and stars, the menu of an object, and the light of the tutorial.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestHandy(GameFileSystem fs, ProtoDatabase db)
        {
            TestPalette();
            TestGuideTargets();
            var art = new GameArt(fs);
            var map = FalloutMap.CreateNew("HANDY.MAP", FalloutGame.Fallout2);
            map.EnteringTile = BuildingGeometry.Tile(30, 30);
            using (var hand = new EditorHand(map, db, art))
            {
                TestToolKeys(hand);
                TestObjectKeys(hand, db, art);
                TestPicking(hand, db, art);
            }
            PlayerPrefs.DeleteKey("OFFalloutEditor.Play.Palette.");
        }

        private static void TestPalette()
        {
            var p = new MapPalette();
            for (int i = 0; i < 30; i++) p.Use(new PaletteEntry(PaletteKind.Object, i));
            bool newest = p.Recent.Count == MapPalette.MostRecent && p.Recent[0].Id == 29 && !p.Use(new PaletteEntry(PaletteKind.Object, 29));
            p.Use(new PaletteEntry(PaletteKind.Object, 20));
            bool once = p.Recent[0].Id == 20 && p.Recent.Count(r => r.Id == 20) == 1;
            p.ToggleStar(new PaletteEntry(PaletteKind.Roof, 7));
            p.ToggleStar(new PaletteEntry(PaletteKind.Object, 25));
            bool front = p.All.First().Kind == PaletteKind.Roof && p.All.Count() == MapPalette.MostRecent + 1;
            MapPalette back = MapPalette.FromText(p.ToText());
            bool kept = back.Recent.SequenceEqual(p.Recent) && back.Stars.SequenceEqual(p.Stars);
            bool broken = MapPalette.FromText("9:1,x,0:5|1:").Stars.Count == 1 && MapPalette.FromText(null).All.Count() == 0;
            Check(newest && once && front && kept && broken, "Recent: newest first, nothing twice, stars in front, kept over a restart (" + newest + once + front + kept + broken + ")");
        }

        private static void TestGuideTargets()
        {
            var none = new List<string>();
            foreach (TutorialLesson l in TutorialLessons.All)
                foreach (TutorialStep s in l.Steps)
                {
                    List<GuideTarget> all = TutorialGuide.Of(s);
                    if (s.Show.Length > 0 && !all.Any(t => t.Name == "Show me") || all.Count == 0) none.Add(l.Id + ", " + s.Title);
                    if (all.Any(t => t.Line < 0 || t.Line >= s.How.Length || t.Sign.Length == 0)) none.Add(l.Id + ", " + s.Title + " (line)");
                }
            Check(none.Count == 0, "Tutorial light: every step has a place to point at " + string.Join("; ", none));

            var step = new TutorialStep("T", "Why it is.", "x", "y", StepRule.Up).Do("Click *Show me*. It opens the *Tool* tab.",
                "Click *Save*, then *OK*.", "Type a name at *Stamp name*.", "Click free ground on the map.");
            string got = string.Join(" ", TutorialGuide.Of(step).Select(t => t.Name + "/" + t.Sign));
            Check(got == "Show me/Click here Save/Click here OK/Click here Stamp name/Fill this in @map/Click here", "Tutorial light: only what has to be clicked, in order (" + got + ")");
            step = new TutorialStep("T", "Why it is.", "x", "y", StepRule.Up).Do("Scroll down to *Stamps*. If a roof is in the way, click *Roofs*.",
                "Click a quest on the left, then click *Add stage*.", "Put the mouse beside a house, hold the left button and drag a box round it.",
                "Click a picture.", "Press Ctrl+C. If you do not like it, press Ctrl+Z.", "Click the button that begins with Learn streets.");
            got = string.Join(" ", TutorialGuide.Of(step).Select(t => t.Name + "/" + t.Sign));
            Check(got == "Stamps/Look here @list/Click here Add stage/Click here @boxes/Drag here @map/Drag here @pictures/Click here @map/Press Ctrl+C Learn streets/Click here",
                "Tutorial light: lists, pictures, keys and dragging are told apart, and optional clicks stay dark (" + got + ")");
            var save = new GuideTarget { Name = "Save" };
            bool fits = save.Fits("Save") && save.Fits("▼ Save") && new GuideTarget { Name = "File" }.Fits("File \u25BE") && !save.Fits("Save all") && !save.Fits("")
                && new GuideTarget { Name = "Place", Begins = true }.Fits("Place my house");
            Check(fits, "Tutorial light: finds a button by its name, also a folded part");
        }

        private static void TestToolKeys(EditorHand hand)
        {
            Type mode = hand.Get<object>("tool").GetType();
            var seen = new HashSet<string>();
            foreach (KeyCode key in "SAPXFBWDNVYCEGOLKZHJUMI".Select(c => (KeyCode)Enum.Parse(typeof(KeyCode), c.ToString())))
            {
                hand.Call("MapKey", key, new Vector2(-1f, -1f));
                seen.Add(hand.Get<object>("tool").ToString());
            }
            string[] missing = Enum.GetNames(mode).Where(n => !seen.Contains(n)).ToArray();
            bool free = !(bool)hand.Call("MapKey", KeyCode.T, new Vector2(-1f, -1f)) && !(bool)hand.Call("MapKey", KeyCode.R, new Vector2(-1f, -1f));
            Check(missing.Length == 0 && free, "Keys: one for every tool, T and R stay free " + string.Join(", ", missing));
        }

        private static void TestObjectKeys(EditorHand hand, ProtoDatabase db, GameArt art)
        {
            int home = BuildingGeometry.Tile(100, 100);
            MapObject locker = hand.Place(ByArt(db, art, "locker1"), home);
            var selected = hand.Get<List<MapObject>>("selectedObjects");
            selected.Clear();
            selected.Add(locker);
            hand.SetTool("Select");
            string before = Picture(hand.Map);
            int turn = locker.Rotation;
            foreach (KeyCode key in new[] { KeyCode.RightArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.UpArrow }) hand.Call("MapKey", key, Vector2.zero);
            bool back = Picture(hand.Map) == before;
            hand.Call("MapKey", KeyCode.RightArrow, Vector2.zero);
            bool moved = locker.Tile != home;
            Check(back && moved, "Keys: the arrows move a selected object one hex, there and back (" + back + moved + ")");
            hand.Call("MapKey", KeyCode.R, Vector2.zero);
            Check(locker.Rotation == (turn + 1) % 6, "Keys: R turns the selected object");
            hand.Call("CommitPendingEdit");

            hand.Call("FillObjectMenu", locker, Vector2.zero);
            string one = MenuText(hand);
            selected.Add(hand.Place(ByArt(db, art, "tree7"), BuildingGeometry.Tile(110, 110)));
            hand.Call("FillObjectMenu", locker, Vector2.zero);
            string many = MenuText(hand);
            Check(one == "Edit Contents Place another Copy its properties Duplicate Turn Delete" && many == "Duplicate Turn Delete", "Menu of an object: " + one + " / " + many);
            hand.Call("FillObjectMenu", locker, Vector2.zero);
            string[] untold = hand.Get<List<(string Label, Action Do)>>("objectMenu").Select(m => "Menu:" + m.Label)
                .Concat(new[] { "Menu:Edit", "Menu:Contents", "Menu:Place another", "Menu:Copy its properties" })
                .Where(k => !UiTips.Text.ContainsKey(k)).ToArray();
            Check(untold.Length == 0, "Menu of an object: every line has a tooltip " + string.Join(", ", untold));
        }

        private static string MenuText(EditorHand hand) { return string.Join(" ", hand.Get<List<(string Label, Action Do)>>("objectMenu").Select(m => m.Label)); }

        private static void TestPicking(EditorHand hand, ProtoDatabase db, GameArt art)
        {
            ProtoInfo tree = ByArt(db, art, "tree7");
            MapObject o = hand.Place(tree, BuildingGeometry.Tile(120, 120));
            o.Rotation = 3;
            hand.Set("selectedProto", null);
            hand.SetTool("Select");
            hand.Call("TakeObject", o);
            bool same = hand.Get<ProtoInfo>("selectedProto") == tree && hand.Get<int>("placeRotation") == 3 && hand.Get<object>("tool").ToString() == "Object";
            bool shown = hand.Get<object>("stripCategory").ToString() == "Scenery" && hand.Get<List<ProtoInfo>>("stripProtos").Contains(tree);
            Check(same && shown, "Pick from the map: the same object, turned the same way, and its picture in the strip (" + same + shown + ")");
            hand.Call("TakeEntry", new PaletteEntry(PaletteKind.Roof, 5));
            Check(hand.Get<int>("brushArtId") == 5 && hand.Get<object>("tool").ToString() == "Roof", "Recent: a roof tile takes the roof tool");
            var recent = (List<PaletteEntry>)hand.Call("RecentPictures", "");
            Check(recent.Count >= 2 && recent[0].Id == tree.Pid, "Recent: what was placed last stands in front");
        }
    }
}
