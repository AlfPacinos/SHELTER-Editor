using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Opening a module in the Play mode editor sets the user's map aside; closing it brings the same map, undo steps and view back.</summary>
        private static void TestModuleEditing(ProtoDatabase db, CaveBrush caves, CaveGenerator.Kit kit, CaveModuleLibrary lib, CaveBrush.Style style)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var host = new UnityEngine.GameObject("module test") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            host.SetActive(false);
            try
            {
                FalloutMapPlayEditor ed = host.AddComponent<FalloutMapPlayEditor>();
                object Get(string f) { return typeof(FalloutMapPlayEditor).GetField(f, any).GetValue(ed); }
                void Set(string f, object v) { typeof(FalloutMapPlayEditor).GetField(f, any).SetValue(ed, v); }
                object Call(string m, params object[] a) { return typeof(FalloutMapPlayEditor).GetMethod(m, any).Invoke(ed, a); }
                var own = FalloutMap.CreateNew("MYMAP.MAP", FalloutGame.Fallout2);
                Set("map", own); Set("edges", MapEdgeFile.CreateDefault(own)); Set("protos", db); Set("caveBrushData", caves); Set("moduleLibrary", lib); Set("currentPath", "C:/x/MYMAP.MAP"); Set("dirty", true);
                var history = (MapHistory)Get("history");
                history.Reset(own, (System.Collections.Generic.List<EdgeBlock>)Get("edges"));
                int before = lib.Entries.Count;
                Call("StartModuleEdit", CaveModuleLibrary.Blank(kit), new CaveModuleLibrary.Entry { Family = style.Family }, "test");
                bool apart = Get("map") != own && Get("history") != history && Get("currentPath") == null && !(bool)Get("dirty");
                bool refused = false;
                try { Call("LoadMapData", new byte[0], "C:/x/OTHER.MAP"); } catch (TargetInvocationException ex) { refused = ex.InnerException is InvalidOperationException; }
                bool saved = (bool)Call("SaveModule", true);
                Call("CloseModule");
                Check(apart && refused, "Cave modules: a module opens apart from the user's map, and no other map can be opened over it");
                Check(saved && lib.Entries.Count == before + 1 && File.Exists(lib.PathOf(lib.Entries.Last())), "Cave modules: Save module writes it to the library");
                Check(Get("map") == own && Get("history") == history && (string)Get("currentPath") == "C:/x/MYMAP.MAP" && (bool)Get("dirty") && Get("moduleEdit") == null, "Cave modules: closing a module gives the user's map back, with its undo steps, file and unsaved mark");
                Set("dirty", false);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        /// <summary>Cave modules: cutting, reading back, and a library of edited, new and hidden ones.</summary>
        private static void TestCaveModules(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            CaveBrush.Style style = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
            Check(kit.UsesModules && kit.AllModules.Count > 100 && Enumerable.Range(1, 15).All(s => kit.AllModules.Any(m => m.Sides == s)), "Cave modules: every way to open has a piece (" + kit.AllModules.Count + " pieces)");
            int wrong = kit.AllModules.Count(m =>
            {
                CaveModules.Module back = CaveModuleLibrary.Read(CaveModuleLibrary.ToMap(kit, m, db), db, caves.RockTiles, -1, null, out _);
                return back == null || back.Sides != m.Sides || back.Corners != m.Corners;
            });
            Check(wrong == 0, "Cave modules: every piece opened as a map reads back as the same shape (" + wrong + " do not)");

            string folder = Path.Combine(Path.GetTempPath(), "of_module_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var lib = CaveModuleLibrary.Load(folder, db.SubtypeOf);
                CaveModules.Module original = kit.AllModules.First(m => m.Sides == (CaveModules.N | CaveModules.S) && m.Corners == 0), hidden = kit.AllModules.First(m => m.Sides == CaveModules.E);
                FalloutMap edited = CaveModuleLibrary.ToMap(kit, original, db);
                int mark = kit.AllModules.Count;
                lib.Save(new CaveModuleLibrary.Entry { Family = style.Family, Origin = original.Origin }, edited, db.SubtypeOf);
                lib.SetHidden(hidden.Origin, style.Family, null, true);
                FalloutMap blank = CaveModuleLibrary.Blank(kit);
                Check(CaveModuleLibrary.Read(blank, db, caves.RockTiles, -1, null, out string why)?.Corners == 15, "Cave modules: a new module is open floor " + why);
                lib.Save(new CaveModuleLibrary.Entry { Family = style.Family }, blank, db.SubtypeOf);

                CaveModuleLibrary again = CaveModuleLibrary.Load(folder, db.SubtypeOf);
                CaveGenerator.Kit mine = CaveGenerator.PrepareModules(caves, style, db, again);
                Check(again.Problems.Count == 0 && again.Entries.Count == 3 && mine.AllModules.Count == mark + 1, "Cave modules: the library is read back, and an edited piece takes the place of the original");
                Check(mine.AllModules.Count(m => m.Origin == original.Origin) == 1 && mine.AllModules.First(m => m.Origin == original.Origin).Entry != null, "Cave modules: the edited piece is the user's");
                Check(mine.AllModules.First(m => m.Origin == hidden.Origin).Hidden, "Cave modules: a hidden piece stays in the list, marked hidden");

                // With every other north-south tunnel hidden, a straight tunnel has to be built from the edited one.
                foreach (CaveModules.Module m in mine.AllModules.Where(m => m.Sides == original.Sides && m.Entry == null && !m.Hidden).ToList()) again.SetHidden(m.Origin, style.Family, null, true);
                mine = CaveGenerator.PrepareModules(caves, style, db, again);
                var plan = new CavePlan();
                for (int gy = 2; gy <= 7; gy++) PaintBlock(plan, 5, gy, 1, CavePlan.Floor);
                CaveMouth mouth = caves.Mouths.First();
                plan.PlaceEntrance(mouth, 55, 15);
                var map = FalloutMap.CreateNew("CAVEMOD.MAP", FalloutGame.Fallout2);
                string report = CaveGenerator.Generate(map, 0, db, mine, plan, 1, null, out int start, art, true);
                int left = 5 * CaveModules.Size, top = 5 * CaveModules.Size;
                HashSet<int> inRoom = start < 0 ? new HashSet<int>() : new HashSet<int>(CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db)).GroupBy(CaveBrush.SquareOf).Where(g => g.Count() == 4).Select(g => g.Key));
                // The floor is the module's; the cliffs round it are made anew.
                bool same = Enumerable.Range(0, 100).Where(i => inRoom.Contains((top + i / 10) * 100 + left + i % 10)).Count(i => (map.Tiles[0][(top + i / 10) * 100 + left + i % 10] & 0x0FFF) == (edited.Tiles[0][(CaveModuleLibrary.FrameY + i / 10) * 100 + CaveModuleLibrary.FrameX + i % 10] & 0x0FFF)) > 20;
                Check(same && start >= 0, "Cave modules: Generate cave builds with the floor of the user's module. " + report);

                TestModuleEditing(db, caves, mine, again, style);
                again.Delete(again.Entries.Last());
                again.Delete(again.ForOrigin(original.Origin));
                kit = CaveGenerator.PrepareModules(caves, style, db, CaveModuleLibrary.Load(folder, db.SubtypeOf));
                Check(kit.AllModules.First(m => m.Origin == original.Origin).Entry == null && Directory.GetFiles(folder, "*.MAP").Length == 1, "Cave modules: Restore original brings the piece of the game back");

                FalloutMap closed = CaveModuleLibrary.Blank(kit);
                for (int s = 0; s < 10000; s++) if ((closed.Tiles[0][s] & 0x0FFF) > 1 && (s % 100 <= 46 || s % 100 >= 53 || s / 100 <= 46 || s / 100 >= 53)) closed.Tiles[0][s] = ((uint)MapConstants.NoTile << 16) | (uint)caves.RockTiles.First();
                Check(CaveModuleLibrary.Read(closed, db, caves.RockTiles, -1, null, out why) == null && why.Contains("No side is open"), "Cave modules: a module with no opening is refused, with the reason: " + why);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            // Leave the shared pieces as they were for the tests after this one.
            CaveGenerator.PrepareModules(caves, style, db);
        }
    }
}
