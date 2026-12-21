using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Nobody's work may get lost: saving, recovery, test maps, dialogue export and cave modules.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const BindingFlags EditorAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static object Field(object o, string name) { return o.GetType().GetField(name, EditorAny).GetValue(o); }
        private static void SetField(object o, string name, object value) { o.GetType().GetField(name, EditorAny).SetValue(o, value); }
        private static object Run(object o, string method, params object[] args) { return o.GetType().GetMethod(method, EditorAny).Invoke(o, args); }
        private static byte[] Empty(string name) { return FalloutMapIO.WriteBytes(FalloutMap.CreateNew(name, FalloutGame.Fallout2), null); }

        private static void TestSaveSafety()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_save_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string[] prefs = { "PrefLastDir", "PrefLastMap" };
            var keys = prefs.Select(p => (string)typeof(FalloutMapPlayEditor).GetField(p, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).ToArray();
            var kept = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k) : null).ToArray();
            var go = new GameObject("save test"); // not in Play mode, so the editor does not start by itself
            try
            {
                var ed = go.AddComponent<FalloutMapPlayEditor>();
                TestSaveAs(ed, temp);
                TestRecovery(ed, Path.Combine(temp, "recovery"));
                TestRestoreAfterSave(Path.Combine(temp, "game"));
                TestDialogueFiles(ed, Path.Combine(temp, "game2"));
                TestCompilerLimit(temp);

                // One cave module at a time: the stored map is the user's.
                object open = Activator.CreateInstance(typeof(FalloutMapPlayEditor).GetNestedType("ModuleEdit", BindingFlags.NonPublic), true);
                SetField(ed, "moduleEdit", open);
                Run(ed, "OpenCavePlanner");
                Run(ed, "StartModuleEdit", FalloutMap.CreateNew("MODULE.MAP", FalloutGame.Fallout2), null, "second");
                Check(!(bool)Field(ed, "cavePlannerOpen") && ReferenceEquals(Field(ed, "moduleEdit"), open), "A second cave module cannot be opened over the first, so the user's map stays stored");
                SetField(ed, "moduleEdit", null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                for (int i = 0; i < keys.Length; i++) if (kept[i] == null) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetString(keys[i], kept[i]);
                try { Directory.Delete(temp, true); } catch (IOException) { }
            }
        }

        private static void TestSaveAs(FalloutMapPlayEditor ed, string temp)
        {
            string a = Path.Combine(temp, "A.MAP"), b = Path.Combine(temp, "B.MAP"), sav = Path.Combine(temp, "C.SAV");
            byte[] old = { 1, 2, 3 };
            File.WriteAllBytes(a, Empty("A.MAP"));
            File.WriteAllBytes(b, old);
            Run(ed, "LoadMapData", File.ReadAllBytes(a), a);
            bool saved = (bool)Run(ed, "WriteCurrent", b, "B.MAP");
            var map = (FalloutMap)Field(ed, "map");
            Check(saved && File.Exists(b + ".bak") && File.ReadAllBytes(b + ".bak").SequenceEqual(old) && map.Name == "B.MAP" && (string)Field(ed, "currentPath") == b, "Save As over another map keeps that map as .bak");
            Check((bool)Run(ed, "WriteCurrent", b, "B.MAP") && File.ReadAllBytes(b + ".bak").SequenceEqual(old) && !File.Exists(a + ".bak"), "Saving the same map again leaves the .bak alone");
            string blocked = Path.Combine(b, "D.MAP"); // B.MAP is a file, so nothing can be written under it
            SetField(ed, "dirty", true);
            Check(!(bool)Run(ed, "WriteCurrent", blocked, "D.MAP") && map.Name == "B.MAP" && (string)Field(ed, "currentPath") == b && (bool)Field(ed, "dirty"), "A failed Save As keeps the old name, the old path and the unsaved mark");
            Run(ed, "LoadMapData", Empty("C.MAP"), sav);
            Check(Field(ed, "currentPath") == null, "A map opened from a .SAV has no file yet, so Save cannot write over a saved game");
        }

        private static void TestRecovery(FalloutMapPlayEditor ed, string dir)
        {
            var map = FalloutMap.CreateNew("NEWMAP.MAP", FalloutGame.Fallout2);
            map.Name = "MYVERYLONGTOWN";
            map.EnteringTile = 12345;
            SetField(ed, "map", map);
            SetField(ed, "edges", MapEdgeFile.CreateDefault(map));
            SetField(ed, "currentPath", null);
            SetField(ed, "dirty", true);
            Run(ed, "KeepUnsavedMap", dir);
            bool written = MapRecovery.Exists(dir) && map.Name == "MYVERYLONGTOWN";
            Run(ed, "RecoverUnsavedMap", dir);
            var back = (FalloutMap)Field(ed, "map");
            Check(written && !ReferenceEquals(back, map) && back.Name == "MYVERYLONGTOWN" && back.EnteringTile == 12345 && !MapRecovery.Exists(dir), "An unsaved map with a name the game cannot read comes back, name included");

            Run(ed, "KeepUnsavedMap", dir);
            string copy = Path.Combine(dir, "recovery.map");
            byte[] broken = File.ReadAllBytes(copy).Take(500).ToArray();
            File.WriteAllBytes(copy, broken);
            Run(ed, "RecoverUnsavedMap", dir);
            Check((bool)Field(ed, "recoveryFailed") && File.Exists(copy) && File.ReadAllBytes(copy).SequenceEqual(broken) && (bool)Field(ed, "hasPendingModal"), "A kept map that cannot be opened stays on disk, and the user is told");
            SetField(ed, "dirty", true);
            Run(ed, "KeepUnsavedMap", dir);
            string[] all = Directory.GetFiles(dir, "recovery.map", SearchOption.AllDirectories);
            Check(all.Length == 2 && all.Any(f => File.ReadAllBytes(f).SequenceEqual(broken)), "A newer unsaved map does not replace the copy that could not be opened");
            SetField(ed, "recoveryFailed", false);
            SetField(ed, "dirty", false);
        }

        private static void TestRestoreAfterSave(string game)
        {
            string maps = Path.Combine(game, "data", "maps"), path = Path.Combine(maps, "TOWN.MAP");
            Directory.CreateDirectory(maps);
            File.WriteAllBytes(path, new byte[] { 1 });
            var town = FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2);
            var fresh = FalloutMap.CreateNew("FRESH.MAP", FalloutGame.Fallout2);
            GameTestRunner.WriteTestMap(game, town, new byte[] { 2 }, new byte[] { 3 });
            string freshPath = GameTestRunner.WriteTestMap(game, fresh, new byte[] { 4 }, null);
            // The user saves both, unchanged since the test. The other kind of slash is the same file.
            GameTestRunner.Forget(game, path.Replace('\\', '/'));
            GameTestRunner.Forget(game, freshPath);
            GameTestRunner.RestoreTestMaps(game);
            Check(File.Exists(freshPath) && File.ReadAllBytes(path)[0] == 2 && !File.Exists(MapEdgeFile.GetEdgePath(path)), "Restore after a test leaves the maps the user saved, and still removes what only the test wrote");
        }

        private static void TestDialogueFiles(FalloutMapPlayEditor ed, string game)
        {
            Directory.CreateDirectory(game);
            DialogueGraph g = DialogueGraph.CreateNew("SAFETALK");
            g.ScriptIndex = 5;
            string ssl = Path.Combine(game, "scripts_src", "safetalk.ssl"), msg = Path.Combine(game, "data", "text", "english", "dialog", "SAFETALK.MSG");
            bool newFiles = DialogueExport.WouldReplace(g, game, "").Count == 0;
            DialogueExport.Export(g, game, "");
            bool again = DialogueExport.WouldReplace(g, game, "").Count == 0;
            File.WriteAllText(ssl, "// by hand");
            var asks = DialogueExport.WouldReplace(g, game, "");
            DialogueExport.Export(g, game, "");
            Check(newFiles && again && asks.Count == 1 && asks[0] == ssl && File.ReadAllText(ssl + ".bak") == "// by hand" && File.Exists(msg) && !File.Exists(msg + ".bak"), "Dialogue export asks before it replaces a script edited by hand, and keeps it as .bak");

            string one = Path.Combine(game, "one.json"), two = Path.Combine(game, "two.json");
            g.NpcName = "Jos\u00e9";
            SetField(ed, "graph", g);
            File.WriteAllText(two, "old");
            Run(ed, "SaveGraph", one);
            Run(ed, "SaveGraph", one);
            Run(ed, "SaveGraph", two);
            Check(!File.Exists(one + ".bak") && File.ReadAllText(two + ".bak") == "old" && DialogueGraph.FromJson(File.ReadAllText(two)).NpcName == "Jos\u00e9", "Saving a dialogue over another one keeps that one as .bak");

            int ran = 0;
            Action count = () => ran++;
            SetField(ed, "hasPendingModal", false);
            Run(ed, "ConfirmLose", false, "dialogue has", count);
            bool direct = ran == 1 && !(bool)Field(ed, "hasPendingModal");
            Run(ed, "ConfirmLose", true, "dialogue has", count);
            Check(direct && ran == 1 && (bool)Field(ed, "hasPendingModal"), "New, Open and Reload ask before they throw away unsaved work");
            Run(ed, "NewDialogue");
            bool clean = !(bool)Run(ed, "TextLinesUnsaved");
            ((DialogueDocument)Field(ed, "dialogueDoc")).Entries[0].Text = "Changed.";
            Check(clean && (bool)Run(ed, "TextLinesUnsaved"), "The .MSG text editor knows when its lines are not saved");
        }

        private static void TestCompilerLimit(string temp)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            string ssl = Path.Combine(temp, "x.ssl"), output = Path.Combine(temp, "x.int"), stuck = Path.Combine(temp, "stuck.bat"), loud = Path.Combine(temp, "loud.bat");
            File.WriteAllText(ssl, "");
            File.WriteAllText(stuck, "@ping -n 5 127.0.0.1 >nul 2>nul\r\n", Encoding.ASCII);
            File.WriteAllText(loud, "@echo off\r\nfor /L %%i in (1,1,1500) do echo problem %%i ................................................ 1>&2\r\necho x> %7\r\nexit /b 0\r\n", Encoding.ASCII);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string text = DialogueExport.RunCompiler(stuck, ssl, output, out bool ok, 1000);
            Check(!ok && clock.Elapsed.TotalSeconds < 3.5 && text.Contains("did not finish"), "A stuck script compiler is stopped at the time limit (" + clock.Elapsed.TotalSeconds.ToString("0.0") + " s)");
            text = DialogueExport.RunCompiler(loud, ssl, output, out ok, 20000);
            Check(ok && text.Contains("problem 1500"), "A compiler with a long error text finishes, and all of it is shown (" + text.Length + " letters)");
        }
    }
}
