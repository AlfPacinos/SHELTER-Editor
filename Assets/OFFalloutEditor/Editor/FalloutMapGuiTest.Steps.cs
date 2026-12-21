using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapGuiTest
    {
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
                {
                    // Several frames (Layout and Repaint passes) have run since the map opened.
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        var canvas = (MapCanvasView)Get(play, "canvas");
                        Rect rect = (Rect)Get(play, "lastCanvasRect");
                        int expectW = Mathf.Clamp(Mathf.RoundToInt(rect.width), 64, 1800), expectH = Mathf.Clamp(Mathf.RoundToInt(rect.height), 64, 1200);
                        Check(rect.width > 100f && canvas.Texture != null && canvas.Texture.width == expectW && canvas.Texture.height == expectH,
                            "Play mode canvas keeps its real size between frames (rect " + rect.width + " x " + rect.height + ", texture " + (canvas.Texture == null ? "none" : canvas.Texture.width + " x " + canvas.Texture.height) + ")");
                        var point = new Vector2(rect.x + rect.width * 0.8f, rect.y + rect.height * 0.75f);
                        int tile, hx, hy, back;
                        Vector2 center, half;
                        bool hit = canvas.ScreenToHex(rect, point, out tile, out hx, out hy);
                        bool shown = canvas.HexToGui(rect, tile, out center, out half);
                        canvas.ScreenToHex(rect, center, out back, out hx, out hy);
                        Check(!hit || (shown && back == tile && Vector2.Distance(center, point) < half.x * 2f + 2f),
                            "Play mode hover outline sits on the hex under an off-center mouse point (tile " + tile + ")");
                    }
                    Next(20, 1);
                    break;
                }
                case 20:
                    PlaceWallFromStrip();
                    Next(21, 4);
                    break;
                case 21:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null) Check(((SpriteThumbnails)Get(play, "thumbs")).Count > 0, "The sprite strip under the map draws real sprites (" + ((SpriteThumbnails)Get(play, "thumbs")).Count + " loaded)");
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "07_sprite_strip.png"));
                    Log("SHOT 07_sprite_strip.png");
                    Log("INFO leaving Play mode with unsaved changes");
                    Next(12, 6);
                    EditorApplication.ExitPlaymode();
                    break;
                }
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

        /// <summary>Picks a wide wall in the sprite strip, rotates, places it and checks the blocking hexes.</summary>
        private static void PlaceWallFromStrip()
        {
            var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
            if (play == null) return;
            var canvas = (MapCanvasView)Get(play, "canvas");
            var map = (FalloutMap)Get(play, "map");
            SetEnum(play, "stripCategory", "Walls");
            Call(play, "RefreshStripList");
            var walls = (System.Collections.Generic.List<ProtoInfo>)Get(play, "stripProtos");
            Check(walls.Count > 0, "The sprite strip lists wall sprites (" + walls.Count + ")");
            int pick = walls.FindIndex(p => { var f = canvas.Art.GetObjectFrame(p.Fid, 0, 0); return f != null && WallBlockers.WantsBlockers(p) && WallBlockers.CoveredHexes(f, 20100).Count >= 2; });
            Check(pick >= 0, "A wide wall sprite is in the strip");
            if (pick < 0) return;
            Call(play, "PickStripEntry", pick);
            ProtoInfo chosen = (ProtoInfo)Get(play, "selectedProto");
            Check(chosen != null && chosen.Pid == walls[pick].Pid && Get(play, "tool").ToString() == "Object", "Clicking a strip sprite picks it for placing (" + walls[pick].Name + ")");
            int rotation = (int)Get(play, "placeRotation");
            Call(play, "RotatePlacement");
            Check((int)Get(play, "placeRotation") == (rotation + 1) % 6, "Rotate turns the object to place");
            Set(play, "placeRotation", 0);
            int tile = Enumerable.Range(0, MapConstants.HexCount).Select(i => (i * 7919) % MapConstants.HexCount)
                .First(t => t % MapConstants.HexWidth > 20 && t % MapConstants.HexWidth < 180 && t / MapConstants.HexWidth > 20 && t / MapConstants.HexWidth < 180
                    && WallBlockers.CoveredHexes(canvas.Art.GetObjectFrame(chosen.Fid, 0, 0), t).All(h => map.FindObjectByTile(0, h) == null));
            int before = map.Objects[0].Count;
            Set(play, "activeElevation", 0);
            Call(play, "PlaceObjectAt", tile);
            var placed = map.Objects[0].Skip(before).ToList();
            int expected = WallBlockers.CoveredHexes(canvas.Art.GetObjectFrame(chosen.Fid, 0, 0), tile).Count;
            Check(placed.Count == expected && placed.Count(o => o.ObjectType == ObjectType.Wall) == 1 && placed.Where(o => o.ObjectType != ObjectType.Wall).All(o => o.ObjectType == ObjectType.Scenery),
                "Placing a wide wall adds its blocking hexes (" + (placed.Count - 1) + " added): " + Get(play, "statusMessage"));
            int door = walls.FindIndex(p => (p.Name ?? "").ToLowerInvariant().Contains("door"));
            if (door >= 0)
            {
                Call(play, "PickStripEntry", door);
                int doorTile = tile + 8 * MapConstants.HexWidth;
                before = map.Objects[0].Count;
                Call(play, "PlaceObjectAt", doorTile);
                Check(map.Objects[0].Count == before + 1, "Placing a doorway adds no blocking hexes, so the way stays open (" + walls[door].Name + ")");
            }
        }

    }
}
