using System;
using System.Collections.Generic;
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
            switch (step)
            {
                case 0:
                    // The editor only runs in Play mode.
                    Log("INFO entering Play mode");
                    Next(10, 6);
                    EditorApplication.EnterPlaymode();
                    break;
                case 10:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    Check(EditorApplication.isPlaying && play != null, "Play mode starts the Play mode editor");
                    if (play == null) { Next(13, 1); break; }
                    Set(play, "introOpen", false);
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
                    if (play != null)
                    {
                        Rect r = (Rect)Get(play, "lastCanvasRect");
                        SessionState.SetString("OFGuiTest.CanvasRect", r.width + "x" + r.height);
                        SetEnum(play, "tab", "Objects");
                    }
                    if (play != null) { SetEnum(play, "stripCategory", "Buildings"); Set(play, "stylesRequested", true); }
                    Next(22, 3);
                    break;
                }
                case 22:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        Rect r = (Rect)Get(play, "lastCanvasRect");
                        string before = SessionState.GetString("OFGuiTest.CanvasRect", "");
                        Check(before == r.width + "x" + r.height, "The map keeps its size when the side tab changes (" + before + " before, " + r.width + "x" + r.height + " on Objects)");
                        SetEnum(play, "tab", "Build");
                    }
                    DrawBuildingInPlayMode();
                    Next(23, 4);
                    break;
                }
                case 23:
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "08_building.png"));
                    Log("SHOT 08_building.png");
                    Next(24, 4);
                    break;
                }
                case 24:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        var map = (FalloutMap)Get(play, "map");
                        int before = map.Objects[0].Count;
                        Call(play, "UndoEdit", false);
                        var after = (FalloutMap)Get(play, "map");
                        Check(after.Objects[0].Count != before && after.Objects[0].Count > 0, "Undo takes back the door and keeps the building (" + before + " -> " + after.Objects[0].Count + " objects)");
                    }
                    // Open the dialogue designer with a sample dialogue and start a test talk.
                    if (play != null)
                    {
                        Call(play, "OpenDesigner");
                        var g = (DialogueGraph)Get(play, "graph");
                        DialogueNode second = g.AddNode(330, 60);
                        second.Title = "Speech check";
                        second.NpcText = "Why should I trust you?";
                        second.Replies.Add(new DialogueReply { Text = "Because I said so." });
                        g.Nodes[0].Replies[0].Target = second.Id;
                        g.Nodes[0].Replies[0].Check = CheckKind.SkillRoll;
                        g.Nodes[0].Replies[0].CheckRef = 14;
                        var hidden = new DialogueReply { Text = "Show the pass." };
                        hidden.Conditions.Add(new DialogueCondition { Kind = CondKind.Item, Ref = 41, Value = 1 });
                        g.Nodes[0].Replies.Add(hidden);
                        Set(play, "selNode", g.Nodes[0].Id);
                        Set(play, "selReply", 1);
                    }
                    Next(25, 4);
                    break;
                }
                case 25:
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "09_dialogue_designer.png"));
                    Log("SHOT 09_dialogue_designer.png");
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        Check((bool)Get(play, "designerOpen"), "The story editor opens in the dialogue view");
                        Call(play, "ToggleSim");
                        var sim = (DialogueSim)Get(play, "sim");
                        Check(sim != null && sim.Current != null && sim.Options().Any(o => !o.Visible), "Test / Simulate starts the talk and hides the reply that needs an item");
                    }
                    Next(26, 4);
                    break;
                }
                case 26:
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "10_dialogue_simulate.png"));
                    Log("SHOT 10_dialogue_simulate.png");
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        Set(play, "designerOpen", false);
                        Call(play, "OpenQuestEditor");
                        Set(play, "selQuest", 0);
                        Check((bool)Get(play, "questEditorOpen") && ((QuestBook)Get(play, "questBook")).Quests.Count > 0, "The quest editor opens with the game's quests (" + ((QuestBook)Get(play, "questBook")).Quests.Count + ")");
                    }
                    Next(27, 4);
                    break;
                }
                case 27:
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "11_quest_editor.png"));
                    Log("SHOT 11_quest_editor.png");
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null) { Set(play, "questEditorOpen", false); Set(play, "menuWanted", "Show"); }
                    Next(271, 4);
                    break;
                }
                case 271:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null) wallsRow = ((Rect)Call(play, "MenuPlace", "Walls")).center;
                    ClickBarSwitch(play, "Walls");
                    Next(28, 4);
                    break;
                }
                case 28:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        // The first press measures where clicks land; undo what it hit and click the switch again.
                        Vector2 seen = (Vector2)Get(play, "lastMouseDown");
                        clickCorrection = wallsRow - seen;
                        Log("INFO click correction " + clickCorrection);
                        var canvasNow = (MapCanvasView)Get(play, "canvas");
                        canvasNow.ShowWalls = true;
                        // A press beside the menu has closed it.
                        Set(play, "menuWanted", "Show");
                        Next(280, 4);
                    }
                    break;
                }
                case 280:
                {
                    ClickBarSwitch(UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>(), "Walls");
                    Next(281, 4);
                    break;
                }
                case 281:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null)
                    {
                        var canvas = (MapCanvasView)Get(play, "canvas");
                        Log("INFO game saw " + Get(play, "mouseDowns") + " mouse press(es), last at " + Get(play, "lastMouseDown"));
                        Check(!canvas.ShowWalls, "A real click on Hide: Walls hides the walls");
                        ClickBarSwitch(play, "Walls");
                    }
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, "12_hide_walls.png"));
                    Log("SHOT 12_hide_walls.png");
                    Next(29, 4);
                    break;
                }
                case 29:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null) Check(((MapCanvasView)Get(play, "canvas")).ShowWalls, "A second click shows the walls again");
                    if (play != null) SessionState.SetString("OFGuiTest.Pixels", PixelSum(play).ToString());
                    // A click as a person makes it: press, a few frames, release.
                    SendBarSwitch(play, "Roofs", true, false);
                    Next(291, 1);
                    break;
                }
                case 291:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    SendBarSwitch(play, "Roofs", false, true);
                    Next(292, 2);
                    break;
                }
                case 292:
                {
                    var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
                    if (play != null) Check(!((MapCanvasView)Get(play, "canvas")).ShowRoofs, "A slow click (press, frames, release) on Hide: Roofs hides the roofs (status: " + Get(play, "statusMessage") + ")");
                    if (play != null)
                    {
                        long before = long.Parse(SessionState.GetString("OFGuiTest.Pixels", "0")), after = PixelSum(play);
                        var cv = (MapCanvasView)Get(play, "canvas");
                        Check(before != after, "Hiding the roofs changes the map picture (pixel sum " + before + " -> " + after + "; redraw calls " + cv.RedrawCalls + ", done " + cv.RedrawsDone + ", zoom " + cv.Zoom + ", elevation " + Get(play, "activeElevation") + ", roof squares " + ((FalloutMap)Get(play, "map")).Tiles[0].Count(v => ((v >> 16) & 0x0FFF) > 1) + ")");
                    }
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

    }
}
