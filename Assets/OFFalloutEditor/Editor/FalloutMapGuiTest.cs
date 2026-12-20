using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// GUI smoke test in the real Unity editor (not batch mode). It sends mouse and key events to the
    /// editor window, reloads scripts, enters Play mode and saves screenshots.
    /// Run: Unity.exe -projectPath "<project>" -executeMethod OFFalloutEditor.FalloutMapGuiTest.Run
    /// Report and screenshots: %TEMP%\of_gui_test\
    /// </summary>
    [InitializeOnLoad]
    public static class FalloutMapGuiTest
    {
        private const string StepKey = "OFGuiTest.Step";
        private const string LinesKey = "OFGuiTest.Lines";
        private const string MapName = "ARTEMPLE.MAP";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static double waitUntil;

        static FalloutMapGuiTest()
        {
            if (SessionState.GetInt(StepKey, -1) >= 0) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            foreach (string f in Directory.GetFiles(OutDir)) File.Delete(f);
            SessionState.SetString(LinesKey, "");
            SessionState.SetInt(StepKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static string OutDir { get { return Path.Combine(Path.GetTempPath(), "of_gui_test"); } }

        private static void Log(string line)
        {
            SessionState.SetString(LinesKey, SessionState.GetString(LinesKey, "") + line + "\n");
            File.WriteAllText(Path.Combine(OutDir, "report.txt"), SessionState.GetString(LinesKey, ""));
            Debug.Log("OF GUI test: " + line);
        }

        private static void Check(bool ok, string name) { Log((ok ? "PASS " : "FAIL ") + name); }

        private static void Next(int step, double delaySeconds)
        {
            SessionState.SetInt(StepKey, step);
            waitUntil = EditorApplication.timeSinceStartup + delaySeconds;
        }

        private static FalloutMapEditorWindow Window
        {
            get { return Resources.FindObjectsOfTypeAll<FalloutMapEditorWindow>().FirstOrDefault(); }
        }

        private static object Get(object o, string field) { return o.GetType().GetField(field, Any).GetValue(o); }
        private static void Set(object o, string field, object value) { o.GetType().GetField(field, Any).SetValue(o, value); }
        private static object Call(object o, string method, params object[] args) { return o.GetType().GetMethod(method, Any).Invoke(o, args); }
        private static void SetEnum(object o, string field, string name)
        {
            FieldInfo fi = o.GetType().GetField(field, Any);
            fi.SetValue(o, Enum.Parse(fi.FieldType, name));
        }

        private static void Shot(EditorWindow w, string name)
        {
            try
            {
                // Read the window's own back buffer (never the screen), so other apps are not captured.
                float scale = EditorGUIUtility.pixelsPerPoint;
                Rect r = w.position;
                int width = (int)(r.width * scale), height = (int)(r.height * scale);
                object parent = typeof(EditorWindow).GetField("m_Parent", Any).GetValue(w);
                MethodInfo grab = parent.GetType().GetMethod("GrabPixels", Any);
                if (grab == null) { Log("SHOT SKIPPED " + name + ": GrabPixels is not available"); return; }
                var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                grab.Invoke(parent, new object[] { rt, new Rect(0, 0, width, height) });
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                Color[] px = tex.GetPixels();
                var flipped = new Color[px.Length];
                for (int y = 0; y < height; y++) Array.Copy(px, y * width, flipped, (height - 1 - y) * width, width);
                tex.SetPixels(flipped);
                tex.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                Log("SHOT " + name + ".png");
            }
            catch (Exception ex) { Log("SHOT FAILED " + name + ": " + ex.Message); }
        }

        private static void Send(EditorWindow w, Event e)
        {
            w.SendEvent(e);
            w.Repaint();
        }

        private static Vector2 CanvasCenter(EditorWindow w)
        {
            Rect canvas = (Rect)Get(w, "lastCanvasRect");
            return canvas.center;
        }

        private static void Tick()
        {
            // After a script reload the static wait is 0: give Unity a moment to settle.
            if (waitUntil == 0) { waitUntil = EditorApplication.timeSinceStartup + 3; return; }
            if (EditorApplication.timeSinceStartup < waitUntil) return;
            int step = SessionState.GetInt(StepKey, -1);
            if (step < 0) { EditorApplication.update -= Tick; return; }
            try { RunStep(step); }
            catch (Exception ex)
            {
                Log("FAIL step " + step + ": " + ex);
                Finish();
            }
        }

        private static void RunStep(int step)
        {
            FalloutMapEditorWindow w = Window;
            switch (step)
            {
                case 0:
                    FalloutMapEditorWindow.OpenWindow();
                    w = Window;
                    w.position = new Rect(60, 60, 1500, 900);
                    Next(1, 4);
                    break;
                case 1:
                    Check(w != null && Get(w, "protos") != null, "Editor window opens and loads the game folder: " + Get(w, "gameStatus"));
                    Check(Get(Get(w, "canvas"), "Art") != null, "Editor window canvas has game art");
                    Shot(w, "01_new_map");
                    Call(w, "OpenFromGame", MapName);
                    Next(2, 4);
                    break;
                case 2:
                {
                    var map = (FalloutMap)Get(w, "map");
                    Check(map.Name == MapName && map.AllTopLevelObjects().Any(), "Open from Game loads " + MapName + " (" + map.AllTopLevelObjects().Count() + " objects): " + Get(w, "statusMessage"));
                    Shot(w, "02_artemple");
                    // Paint one floor square with a real mouse click on the canvas.
                    SetEnum(w, "tab", "Build");
                    SetEnum(w, "tool", "Floor");
                    Set(w, "brushArtId", 3);
                    uint[] before = (uint[])map.Tiles[(int)Get(w, "activeElevation")].Clone();
                    SessionState.SetString("OFGuiTest.Tiles", string.Join(",", before.Select(t => t.ToString()).ToArray()));
                    Vector2 c = CanvasCenter(w);
                    Send(w, new Event { type = EventType.MouseDown, button = 0, mousePosition = c, clickCount = 1 });
                    Send(w, new Event { type = EventType.MouseUp, button = 0, mousePosition = c });
                    Next(3, 1.5);
                    break;
                }
                case 3:
                {
                    var map = (FalloutMap)Get(w, "map");
                    uint[] before = SessionState.GetString("OFGuiTest.Tiles", "").Split(',').Select(uint.Parse).ToArray();
                    uint[] now = map.Tiles[(int)Get(w, "activeElevation")];
                    Check((bool)Get(w, "dirty") && !now.SequenceEqual(before), "A mouse click with Paint floor changes a tile and marks the map unsaved");
                    Shot(w, "03_painted");
                    Send(w, new Event { type = EventType.KeyDown, keyCode = KeyCode.Z, modifiers = EventModifiers.Control });
                    Next(4, 1);
                    break;
                }
                case 4:
                {
                    var map = (FalloutMap)Get(w, "map");
                    uint[] before = SessionState.GetString("OFGuiTest.Tiles", "").Split(',').Select(uint.Parse).ToArray();
                    Check(map.Tiles[(int)Get(w, "activeElevation")].SequenceEqual(before), "Ctrl+Z in the editor window undoes the paint: " + Get(w, "statusMessage"));
                    Send(w, new Event { type = EventType.KeyDown, keyCode = KeyCode.Y, modifiers = EventModifiers.Control });
                    Next(5, 1);
                    break;
                }
                case 5:
                {
                    var map = (FalloutMap)Get(w, "map");
                    uint[] before = SessionState.GetString("OFGuiTest.Tiles", "").Split(',').Select(uint.Parse).ToArray();
                    Check(!map.Tiles[(int)Get(w, "activeElevation")].SequenceEqual(before), "Ctrl+Y redoes the paint");
                    // A Select click finds the hex under the click point.
                    SetEnum(w, "tool", "Select");
                    Rect selRect = (Rect)Get(w, "lastCanvasRect");
                    Send(w, new Event { type = EventType.MouseDown, button = 0, mousePosition = selRect.center, clickCount = 1 });
                    Send(w, new Event { type = EventType.MouseUp, button = 0, mousePosition = selRect.center });
                    Next(51, 1);
                    break;
                }
                case 51:
                {
                    // Delete the object on that hex with a real click of the Delete object tool, then undo.
                    var map = (FalloutMap)Get(w, "map");
                    int elev = (int)Get(w, "activeElevation");
                    Rect rect = (Rect)Get(w, "lastCanvasRect");
                    string selStatus = (string)Get(w, "statusMessage");
                    Log("INFO Select click status: " + selStatus);
                    MapObject victim = (MapObject)Get(w, "selectedObject");
                    int tile = victim != null ? victim.Tile : int.Parse(System.Text.RegularExpressions.Regex.Match(selStatus, @"hex (\d+)").Groups[1].Value);
                    if (victim == null)
                    {
                        victim = map.Objects[elev].FirstOrDefault(o => o.Sid != -1) ?? map.Objects[elev].First();
                        victim.Tile = tile; // test setup: put a known object under the click
                        map.Objects[elev].Remove(victim);
                        map.Objects[elev].Add(victim);
                    }
                    SessionState.SetInt("OFGuiTest.Victim", victim.Id);
                    SessionState.SetInt("OFGuiTest.VictimSid", victim.Sid);
                    SessionState.SetInt("OFGuiTest.Count", map.Objects[elev].Count);
                    SetEnum(w, "tool", "Delete");
                    Send(w, new Event { type = EventType.MouseDown, button = 0, mousePosition = rect.center, clickCount = 1 });
                    Send(w, new Event { type = EventType.MouseUp, button = 0, mousePosition = rect.center });
                    Next(6, 1);
                    break;
                }
                case 6:
                {
                    var map = (FalloutMap)Get(w, "map");
                    int elev = (int)Get(w, "activeElevation");
                    int id = SessionState.GetInt("OFGuiTest.Victim", -1), sid = SessionState.GetInt("OFGuiTest.VictimSid", -1);
                    bool gone = map.Objects[elev].Count == SessionState.GetInt("OFGuiTest.Count", -1) - 1;
                    Check(gone && (sid == -1 || map.FindScriptBySid(sid) == null), "A click with the Delete object tool deletes the object and its script record (object " + id + ", SID 0x" + sid.ToString("X8") + "): " + Get(w, "statusMessage"));
                    Send(w, new Event { type = EventType.KeyDown, keyCode = KeyCode.Z, modifiers = EventModifiers.Control });
                    Next(7, 1);
                    break;
                }
                case 7:
                {
                    var map = (FalloutMap)Get(w, "map");
                    int elev = (int)Get(w, "activeElevation");
                    int id = SessionState.GetInt("OFGuiTest.Victim", -1), sid = SessionState.GetInt("OFGuiTest.VictimSid", -1);
                    Check(map.Objects[elev].Count == SessionState.GetInt("OFGuiTest.Count", -1) && map.Objects[elev].Any(o => o.Id == id) && (sid == -1 || map.FindScriptBySid(sid) != null), "Undo brings the deleted object and its script back");
                    // Flags edit marks the map unsaved (the inspector field path).
                    Set(w, "dirty", false);
                    Set(w, "selectedObject", map.Objects[elev].First(o => o.Id == id));
                    SetEnum(w, "tab", "Objects");
                    w.Repaint();
                    Next(8, 1);
                    break;
                }
                case 8:
                    Shot(w, "04_objects_tab");
                    Set(w, "dirty", true);
                    SessionState.SetInt("OFGuiTest.Count", ((FalloutMap)Get(w, "map")).AllTopLevelObjects().Count());
                    Log("INFO requesting a script reload with unsaved changes");
                    Next(9, 3);
                    EditorUtility.RequestScriptReload();
                    break;
                case 9:
                {
                    var map = (FalloutMap)Get(w, "map");
                    string status = (string)Get(w, "statusMessage");
                    Check(status.StartsWith("Recovered", StringComparison.Ordinal) && map.Name == MapName && map.AllTopLevelObjects().Count() == SessionState.GetInt("OFGuiTest.Count", -1) && (bool)Get(w, "dirty"),
                        "After a script reload the unsaved map comes back: " + status);
                    Shot(w, "05_recovered");
                    Log("INFO entering Play mode");
                    Next(10, 6);
                    EditorApplication.EnterPlaymode();
                    break;
                }
                case 10:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    Check(EditorApplication.isPlaying && play != null, "Play mode starts the Play mode editor");
                    if (play == null) { Next(13, 1); break; }
                    Check(Get(play, "protos") != null, "Play mode editor loads the game folder: " + Get(play, "gameStatus"));
                    Call(play, "OpenFromGame", MapName);
                    var map = (FalloutMap)Get(play, "map");
                    Check(map.Name == MapName, "Play mode editor opens " + MapName);
                    SetEnum(play, "tool", "Floor");
                    Set(play, "brushArtId", 3);
                    uint before = map.Tiles[0][5050];
                    SessionState.SetString("OFGuiTest.PlayTile", before.ToString());
                    Call(play, "PaintAt", 50, 50);
                    Call(play, "CommitPendingEdit");
                    Check(((FalloutMap)Get(play, "map")).Tiles[0][5050] != before, "Play mode paint changes the tile");
                    Call(play, "UndoEdit", false);
                    Check(((FalloutMap)Get(play, "map")).Tiles[0][5050] == before, "Play mode Undo button action restores the tile");
                    Call(play, "UndoEdit", true);
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "06_play_mode.png"));
                    Log("SHOT 06_play_mode.png");
                    Next(11, 3);
                    break;
                }
                case 11:
                    Log("INFO leaving Play mode with unsaved changes");
                    Next(12, 6);
                    EditorApplication.ExitPlaymode();
                    break;
                case 12:
                {
                    string dir = Path.Combine(Application.persistentDataPath, "Recovery");
                    Check(MapRecovery.Exists(dir), "Leaving Play mode keeps a copy of the unsaved Play mode map");
                    MapRecovery.Clear(dir);
                    Next(13, 1);
                    break;
                }
                default:
                    Finish();
                    break;
            }
        }

        private static void Finish()
        {
            FalloutMapEditorWindow w = Window;
            if (w != null)
            {
                Set(w, "dirty", false);
                w.Close();
            }
            MapRecovery.Clear(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Library", "OFFalloutEditor"));
            string lines = SessionState.GetString(LinesKey, "");
            int fails = lines.Split('\n').Count(l => l.StartsWith("FAIL", StringComparison.Ordinal));
            Log("GUI TEST RESULT: " + (fails == 0 ? "ALL PASSED" : fails + " FAILURE(S)"));
            SessionState.SetInt(StepKey, -1);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(fails == 0 ? 0 : 1);
        }
    }
}
