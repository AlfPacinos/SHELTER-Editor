using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self test for Fill the ground in the editor: what stays, one Undo step, own templates.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGroundKeepsFloor(GroundLibrary lib)
        {
            // A house floor on an empty map.
            uint[] now = FalloutMap.CreateEmptyTileBlock();
            var house = new HashSet<int>(Enumerable.Range(0, 180).Select(i => (45 + i / 15) * 100 + 40 + i % 15));
            foreach (int s in house) now[s] = 0x01230000u | 200u;
            bool kept = true, clear = true;
            for (int seed = 1; seed <= 10; seed++)
            {
                int[] floor = GroundFill.Desert(now, lib, seed, 35, true);
                kept &= Enumerable.Range(0, 10000).All(s => floor[s] == GroundFill.Keep == house.Contains(s));
                clear &= house.SelectMany(Around).Where(s => !house.Contains(s)).All(s => floor[s] == lib.Sand.TileAt(s, (0, 0)));
            }
            Check(kept && clear, "Ground: a floor that is there stays, and no rough patch touches it");

            // Only a loose map: it can be the user's own, so nothing may be learned from it.
            string game = Path.Combine(Path.GetTempPath(), "of_ground_loose");
            DeleteGameFolder(game);
            try
            {
                Directory.CreateDirectory(Path.Combine(game, "data", "maps"));
                File.WriteAllBytes(Path.Combine(game, "data", "maps", "mine.map"), FalloutMapIO.WriteBytes(FalloutMap.CreateNew("MINE.MAP", FalloutGame.Fallout2), null));
                using (GameFileSystem loose = GameFileSystem.Open(game))
                    Check(loose.ListMapNames().Contains("MINE.MAP") && !loose.EveryArchiveMap().Any(), "Ground: nothing is learned from loose maps, which can be the user's own");
            }
            finally { DeleteGameFolder(game); }
        }

        private static void TestSavedGround(ArtNames names, uint[] tiles)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_grounds");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var grounds = new SavedGrounds(dir);
            grounds.Save(SavedGround.From(tiles, names, ""), "My/ground");
            grounds.Save(SavedGround.From(FalloutMap.CreateEmptyTileBlock(), names, ""), "my/ground");
            var missing = new List<string>();
            SavedGround back = new SavedGrounds(dir).Items.FirstOrDefault(g => g.Name == "My/ground");
            uint[] again = back?.ToTiles(names, missing);
            bool same = again != null && Enumerable.Range(0, 10000).All(s => again[s] >> 16 == 1 && (GroundFill.IsEmpty(tiles[s]) ? GroundFill.IsEmpty(again[s]) : names.OfTile(FloorAt(tiles, s)) == names.OfTile(FloorAt(again, s))));
            Check(same && missing.Count == 0 && grounds.Items[1].Name == "my/ground 2" && Directory.GetFiles(dir).Length == 2, "Ground template: the floor of a game map is the same after saving and loading, without its roof; a second one of the same name gets a number");

            string first = grounds.Items[0].Path;
            grounds.Save(grounds.Items[0], "Klamath");
            bool renamed = !File.Exists(first) && File.Exists(grounds.Items[0].Path);
            grounds.Items[1].GroundTiles = new[] { "", "nosuchtile" };
            grounds.Items[1].Runs = new[] { 9999, 0, 1, 1 };
            uint[] strange = grounds.Items[1].ToTiles(names, missing);
            grounds.Delete(grounds.Items[1]);
            File.WriteAllText(Path.Combine(dir, "bad" + SavedGrounds.Extension), "{\"GroundTiles\":[\"\"],\"Runs\":[5,7]}");
            var last = new SavedGrounds(dir);
            Check(renamed && missing.SequenceEqual(new[] { "nosuchtile" }) && strange.All(GroundFill.IsEmpty) && last.Items.Count == 1 && last.Items[0].Name == "Klamath" && last.Problems.Count == 1,
                "Ground template: rename and delete leave one file, an unknown tile stays empty, a damaged file is named and skipped");
            Directory.Delete(dir, true);
        }

        /// <summary>The real editor object, without its window.</summary>
        private static void TestGroundEditor(GameFileSystem vfs, ProtoDatabase db, GameArt art, GroundLibrary lib)
        {
            var go = new GameObject("ground test");
            try
            {
                var ed = go.AddComponent<FalloutMapPlayEditor>();
                const BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance;
                FieldInfo Field(string n) { return typeof(FalloutMapPlayEditor).GetField(n, f); }
                object Do(string n, params object[] a) { return typeof(FalloutMapPlayEditor).GetMethod(n, f).Invoke(ed, a); }
                FalloutMap Map() { return (FalloutMap)Field("map").GetValue(ed); }
                Do("CreateMap", FalloutGame.Fallout2);
                var history = (MapHistory)Field("history").GetValue(ed);
                Do("OfferGround");
                Check(Field("groundLibrary").GetValue(ed) == null && Map().Tiles[0].All(v => v == MapConstants.EmptySquare) && !history.CanUndo && ((string)Field("statusMessage").GetValue(ed)).Contains("Fill the ground"),
                    "Ground: a new map only opens the panel; nothing is read or filled yet");
                Field("tab").SetValue(ed, Field("pendingTab").GetValue(ed));
                string page = (string)Do("HelpContext");
                HelpBook book = HelpBook.Load(HelpBook.DefaultPath);
                Check(page == "groundfill" && book.Find(page) != null && GroundPatterns.For(new ArtNames(db, art)).All(p => book.Find(page).Lines.Any(l => l.Contains("**" + p.Name + "**"))), "Ground: F1 opens its page, and the page names every ready-made floor");

                Field("protos").SetValue(ed, db);
                Field("gameFs").SetValue(ed, vfs);
                ((MapCanvasView)Field("canvas").GetValue(ed)).Art = art;
                Field("groundLibrary").SetValue(ed, lib);
                // A map with a roof, an object and one floor square.
                Map().Tiles[0][5050] = 0x01230000u | 200u;
                Map().Tiles[0][10] = 0x01230001u;
                ProtoInfo rock = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Scenery);
                Map().Objects[0].Add(MapObjectFactory.CreateFromProto(Map(), rock, 20100, 0, 0, true));
                Do("MarkDirty"); Do("CommitPendingEdit");
                uint[] start = (uint[])Map().Tiles[0].Clone();
                int steps = history.UndoCount;

                Do("PressFillGround");
                uint[] one = (uint[])Map().Tiles[0].Clone();
                Field("groundSeed").SetValue(ed, 77);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Do("GroundChanged");
                long ms = watch.ElapsedMilliseconds;
                uint[] two = (uint[])Map().Tiles[0].Clone();
                Field("groundPick").SetValue(ed, "pattern:Grass");
                Do("GroundChanged");
                uint[] three = (uint[])Map().Tiles[0].Clone();
                bool safe = new[] { one, two, three }.All(t => t[5050] == start[5050] && t[10] >> 16 == 0x0123 && t.All(v => !GroundFill.IsEmpty(v))) && Map().Objects[0].Count == 1;
                Check(safe && !one.SequenceEqual(two) && history.UndoCount == steps + 1 && three.Where((v, s) => s != 5050).Select(v => v & 0xFFF).Distinct().Count() == 2,
                    "Ground: another seed and template take the place of the last fill, as one Undo step (" + ms + " ms); floor, roof and object stay");
                Do("UndoEdit", false);
                bool undone = Map().Tiles[0].SequenceEqual(start) && history.UndoCount == steps;
                Do("UndoEdit", true);
                Check(undone && Map().Tiles[0].SequenceEqual(three), "Ground: one Undo gives the map from before all fills, Redo the last one");

                // After another edit, or an undo, a change of the settings must leave the map alone.
                Do("GroundChanged");
                bool quiet = Map().Tiles[0].SequenceEqual(three);
                Do("UndoEdit", false);
                Do("PressFillGround");
                Map().SetTileArtId(0, 77, false, 300, 0, false);
                Do("MarkDirty"); Do("CommitPendingEdit");
                steps = history.UndoCount;
                Field("groundPick").SetValue(ed, "pattern:Asphalt");
                Do("GroundChanged");
                quiet &= FloorAt(Map().Tiles[0], 77) == 300 && history.UndoCount == steps;
                Check(quiet, "Ground: any other edit ends the fill; the settings no longer change the map");

                Field("groundOnlyEmpty").SetValue(ed, false);
                uint[] full = (uint[])Map().Tiles[0].Clone();
                Do("PressFillGround");
                bool asked = Map().Tiles[0].SequenceEqual(full) && (bool)Field("hasPendingModal").GetValue(ed);
                ((Action)Field("pendingModalYes").GetValue(ed))();
                Check(asked && Map().Tiles[0].Select(v => v & 0xFFF).Distinct().Count() == 1 && Map().Tiles[0][10] >> 16 == 0x0123 && history.UndoCount == steps + 1, "Ground: replacing a floor asks first, then replaces all of it and keeps the roofs");

                Do("PickGroundMap", "DESERT2.MAP");
                Field("groundPick").SetValue(ed, "map");
                Do("GroundChanged");
                var desert = (FalloutMap)Field("groundSource").GetValue(ed);
                Check(desert != null && Enumerable.Range(0, 10000).All(s => FloorAt(Map().Tiles[0], s) == FloorAt(desert.Tiles[0], s)) && Map().Objects[0].Count == 1 && history.UndoCount == steps + 1,
                    "Ground: the ground of a game map is copied square by square, floor only");

                // The ready-made floors in the paint tools: the bucket lays one, then another over all of it.
                var patterns = GroundPatterns.For(new ArtNames(db, art));
                bool poured = true;
                Map().Tiles[0] = FalloutMap.CreateEmptyTileBlock();
                foreach (string name in new[] { "Grass", "Metal plates", "Vault floor" })
                {
                    FloorPattern pattern = patterns.First(p => p.Name == name);
                    Field("floorPattern").SetValue(ed, pattern);
                    Field("brushArtId").SetValue(ed, pattern.First);
                    Do("FloodFill", 50, 50);
                    poured &= Enumerable.Range(0, 10000).All(s => FloorAt(Map().Tiles[0], s) == pattern.At(s));
                }
                Check(poured, "Ground: the paint bucket lays a ready-made floor, and lays another over all of it");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
