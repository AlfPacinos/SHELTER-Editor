using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Continue project and Continue map: a project comes back at the place where its last session ended.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static EditorHand StartedEditor()
        {
            var hand = new EditorHand(FalloutMap.CreateNew("NEWMAP.MAP", FalloutGame.Fallout2), null, null);
            hand.Call("AddActiveTab");
            return hand;
        }

        private static string TabNames(EditorHand h) { return string.Join(" ", h.Get<List<MapTab>>("mapTabs").Select(t => t.Name)); }

        private static void TestContinue(string game)
        {
            if (!Directory.Exists(game)) return;
            string root = Path.Combine(Path.GetTempPath(), "of_continue_" + Guid.NewGuid().ToString("N")), one = Path.Combine(root, "One"), two = Path.Combine(root, "Two");
            try
            {
                foreach (string p in new[] { one, two }) ProjectFile.Write(p, Path.GetFileName(p), new[] { game });
                using (EditorHand hand = StartedEditor())
                {
                    // A new project has no dialogues: this one gets the dialogue it is going to show.
                    using (GameFileSystem fs = GameFileSystem.Open(game))
                        foreach (string f in new[] { "scripts/acklint.int", "text/english/dialog/acklint.msg" })
                        {
                            string to = Path.Combine(one, "data", f);
                            Directory.CreateDirectory(Path.GetDirectoryName(to));
                            File.WriteAllBytes(to, fs.ReadFile(f));
                        }
                    hand.Call("TryLoadProjectFolder", one, false);
                    hand.Call("OpenFromGame", "ARTEMPLE.MAP"); hand.Call("OpenFromGame", "KLAMALL.MAP");
                    hand.Call("SwitchToTab", 0);
                    hand.Get<MapCanvasView>("canvas").Zoom = 0.37f;
                    string[] scripts = (string[])hand.Call("ScriptsLst");
                    hand.Call("OpenDesigner");
                    hand.Call("LoadGameDialogue", Array.FindIndex(scripts, s => s.StartsWith("ACKLINT", StringComparison.OrdinalIgnoreCase)));
                    hand.Set("placeLive", true);
                    // Going to another project keeps the place of the first one.
                    hand.Call("TryLoadProjectFolder", two, false);
                    hand.Call("OpenQuestEditor"); hand.Set("placeLive", true); hand.Call("SaveSession");
                }
                using (EditorHand hand = StartedEditor())
                {
                    hand.Call("FindLastWork");
                    Check(GameFileSystem.SameFolder(hand.Get<string>("lastProject"), two) && hand.Get<string>("lastProjectNote").Contains("the quest editor"),
                        "Continue: the start screen offers the last project and says where you were (" + hand.Get<string>("lastProjectNote") + ")");
                    // Closing on the start screen: the place kept before stays.
                    hand.Call("TryLoadProjectFolder", two, false); hand.Call("SaveSession"); hand.Call("FindLastWork");
                    Check(hand.Get<string>("lastProjectNote").Contains("the quest editor"), "Continue: closing the editor on the start screen does not lose the place");
                }
                using (EditorHand hand = StartedEditor())
                {
                    hand.Set("introOpen", true);
                    hand.Call("ContinueProject", one);
                    float zoom = hand.Get<MapCanvasView>("canvas").Zoom;
                    DialogueGraph g = hand.Get<DialogueGraph>("graph");
                    Check(TabNames(hand) == "ARTEMPLE.MAP KLAMALL.MAP" && hand.Map.Name == "ARTEMPLE.MAP" && Mathf.Abs(zoom - 0.37f) < 0.001f && !hand.Get<bool>("introOpen")
                        && hand.Get<bool>("designerOpen") && g != null && g.ScriptName.ToUpperInvariant() == "ACKLINT" && !hand.Get<bool>("graphDirty"),
                        "Continue project: the maps, the one in front, its zoom, the screen and the dialogue are back (" + TabNames(hand) + ", " + hand.Map.Name + ", " + zoom + ", "
                        + (g == null ? "no dialogue" : g.ScriptName) + ", " + hand.Status + ")");
                    hand.Call("ContinueProject", one);
                    Check(TabNames(hand) == "ARTEMPLE.MAP KLAMALL.MAP", "Continue project: a second click opens no map twice");
                    hand.Set("designerOpen", false);
                    hand.Call("SwitchToTab", 1);
                }
                using (EditorHand hand = StartedEditor())
                {
                    hand.Call("FindLastWork");
                    string offered = hand.Get<string>("lastGameMap");
                    hand.Call("ContinueMap");
                    Check(offered == "KLAMALL.MAP" && hand.Map.Name == "KLAMALL.MAP" && GameFileSystem.SameFolder(hand.Get<string>("gameFolder"), one),
                        "Continue map: the map you looked at last opens, also one of the game, with its own game folder (" + offered + ", " + hand.Map.Name + ")");
                    string file = Path.Combine(root, "own.map");
                    File.WriteAllBytes(file, FalloutMapIO.WriteBytes(FalloutMap.CreateNew("OWN.MAP", FalloutGame.Fallout2), hand.Get<ProtoDatabase>("protos").SubtypeOf));
                    hand.Call("TryLoadMapFile", file); hand.Call("FindLastWork");
                    bool isFile = hand.Get<string>("lastMapPath") == file && hand.Get<string>("lastGameMap") == "";
                    File.Delete(file); Directory.Delete(one, true); Directory.Delete(two, true); hand.Call("FindLastWork");
                    Check(isFile && hand.Get<string>("lastMapPath") == "" && !hand.Get<string>("lastProject").StartsWith(root, StringComparison.OrdinalIgnoreCase),
                        "Continue: a map file is offered too, and what is gone from the disk is not");
                }
            }
            finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { } }
        }
    }
}
