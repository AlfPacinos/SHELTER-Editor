using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestModLoadOrder()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_modorder_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestDat(Path.Combine(temp, "master.dat"), "maps/tf2r.map", "MASTER", "maps/tdatawin.map", "MASTER");
                WriteTestDat(Path.Combine(temp, "critter.dat"), "maps/tcrit.map", "CRITTER", "maps/tsfall.map", "CRITTER");
                WriteTestDat(Path.Combine(temp, "sfall.dat"), "maps/tsfall.map", "SFALL");
                WriteTestText(Path.Combine(temp, "data", "maps", "tdatawin.map"), "DATA");
                WriteTestText(Path.Combine(temp, "mods", "folderA", "maps", "tmod.map"), "FOLDERA");
                WriteTestDat(Path.Combine(temp, "mods", "z.dat"), "maps/tmod.map", "ZDAT");
                WriteTestText(Path.Combine(temp, "mods", "mods_order.txt"), "folderA\nz.dat\n");
                WriteTestText(Path.Combine(temp, "extra3", "maps", "textra.map"), "EXTRA3");
                WriteTestText(Path.Combine(temp, "extra10", "maps", "textra.map"), "EXTRA10");
                WriteTestDat(Path.Combine(temp, "patch005.dat"), "maps/tpatch.map", "PATCH005");
                WriteTestDat(Path.Combine(temp, "patch010.dat"), "maps/tpatch.map", "PATCH010");
                WriteTestText(Path.Combine(temp, "mods", "f2respatches", "maps", "tf2p.map"), "F2PATCH");
                WriteTestDat(Path.Combine(temp, "mods", "f2res.dat"), "maps/tf2p.map", "F2DAT", "maps/tf2r.map", "F2DAT", "maps/tcrit.map", "F2DAT");
                WriteTestText(Path.Combine(temp, "ddraw.ini"), "[ExtraPatches]\r\nPatchFile3=extra3\r\nPatchFile10=extra10\r\n");
                WriteTestText(Path.Combine(temp, "fallout2.cfg"), "[system]\r\nmaster_patches=data\r\ncritter_patches=data\r\nf2_res_dat=mods\\f2res.dat\r\n");
                WriteTestText(Path.Combine(temp, "f2_res.ini"), "[MAIN]\r\nf2_res_patches=mods\\f2respatches\r\n");
                using (var vfs = GameFileSystem.Open(temp))
                {
                    Func<string, string> read = name =>
                    {
                        byte[] data = vfs.ReadMapForEdit(name);
                        return data == null ? "(missing)" : Encoding.ASCII.GetString(data);
                    };
                    Check(read("TDATAWIN.MAP") == "DATA", "master_patches loose files beat mods (got " + read("TDATAWIN.MAP") + ")");
                    Check(read("TMOD.MAP") == "ZDAT", "A later DAT mod in mods_order.txt beats an earlier folder mod (got " + read("TMOD.MAP") + ")");
                    Check(read("TEXTRA.MAP") == "EXTRA10", "ExtraPatches PatchFile10 beats PatchFile3 (got " + read("TEXTRA.MAP") + ")");
                    Check(read("TPATCH.MAP") == "PATCH010", "patch010.dat beats patch005.dat (got " + read("TPATCH.MAP") + ")");
                    Check(read("TSFALL.MAP") == "SFALL", "sfall.dat beats critter.dat (got " + read("TSFALL.MAP") + ")");
                    Check(read("TCRIT.MAP") == "CRITTER", "critter.dat beats f2_res_dat and master.dat (got " + read("TCRIT.MAP") + ")");
                    Check(read("TF2P.MAP") == "F2PATCH", "f2_res_patches beats f2_res_dat (got " + read("TF2P.MAP") + ")");
                    Check(read("TF2R.MAP") == "F2DAT", "f2_res_dat beats master.dat (got " + read("TF2R.MAP") + ")");
                }
            }
            finally
            {
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }

        private static void TestUserManual()
        {
            string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string path = Path.Combine(root ?? "", "USER_MANUAL.md");
            if (!File.Exists(path))
            {
                Lines.Add("SKIP user manual check: file not found: " + path);
                return;
            }
            string text = File.ReadAllText(path);
            string[] required =
            {
                "Open the editor", "Start screen", "Load the game folder", "Mods and load order", "Editor choices", "Map tab", "Tool tab", "Objects tab",
                "Storage containers", "Objects on this elevation", "Inventory sorter", "Variables tab", "Check tab", "Story tab",
                "From: all", "Main menu art...", "Choose picture...", "Put it in the game...", "Take it out again...", "Pieces from other games...", "Stamp files...", "Choose stamps folder...", "Add basement", "Add upper floor", "a mod that is started from its own folder", "Which game is this mod for?", "Pick from the map", "Recent", "Place another", "yellow light", "Test in Game", "Program that starts your game", "Start the mod", "Mods...", "Fix-Boy recipes...", "Change only the nodes I edited", "Take my changes out...", "Make this NPC a follower", "Tutorial", "Step back", "Its day...", "Let this NPC sell things...", "Make a quest to bring an item...", "Pip-Boy preview", "Give this square its own table", "Check my mod...", "Move old work into", "Levels and combat...", "Start where the map starts", "Start a new cave", "Use an item on it...", "Let the player give it fight orders", "On in the game", "Set aside...", "Play mode editor", "User manual update rule", "Undo", "Redo", "Unsaved changes", "Restore game files", "Sprite strip", "Wall blockers", "Rotate (R)", "Draw building", "Draw wall", "Add door", "Add window", "Show roofs", "Dialogue designer", "Quest editor", "Test / Simulate", "Export to game", "Add item", "Grid opacity", "2 rows", "Entrance list", "Undo plan", "Undo world map", "Map tools",
                    "Fill selection", "Road brush", "Exit grids", "More settings", "Help (F1)", "Index", "World Map", "Options...", "What's new...", "Known at the start of the game", "Add entrance", "Draw street", "Print ruin", "Cave planner", "Cave modules", "Edit module", "Save module", "Restore original", "Talking head", "Go back", "Stop talking for good", "Run script", "never talks to the player again", "Talk again",
                "Merge overlapping buildings", "Tilesets...", "New pictures...", "From game...", "Open its dialogue", "Only when...", "Add another wording", "Test from here", "Add to the game...", "Give it to",
                "Items and scenery...", "Edit its prototype...", "Duplicate...", "Restore the original", "Put in the selected container", "Update the objects on this map",
                "Paint the map", "Put the map in the game...", "Bring the old map back...", "Copied land", "Free brush", "New ground...", "Make a land", "Keep this piece", "Match the game's colours", "All six sides", "Change each part...",
                "Import all dialogues and quests", "Perks...", "New perk", "Copy as new perk", "Back to the original", "Choose a perk picture...", "Add my own picture...", "Save perks", "Save these models as files...", "Characters...", "Talking heads...", "Save talking head", "Personality", "Change this personality...", "Save as my own", "From a ready person...", "Show it where the face is", "Add a recording (.wav)...", "Choose its line...", "From the example person", "Find rows and frames", "Mark a part", "From a 3D model...", "From the example body", "Make the moves", "Change the 3D model...", "Attach the body anew", "Step length", "Update in the game...", "Block all scenery here", "Blockers of scenery and containers", "Show idle animation", "Fill the ground", "Ground template", "Rough patches, %", "Only where there is no floor", "Copy the ground of a game map...", "Save this ground as a template", "Pick on the map...", "Make the way back", "Open that map there", "Select area", "Leave floor behind", "Fix all simple problems", "What is missing", "Show next", "Export as a mod", "Recent files", "Cache...", "Report a problem...", "History", "Autosave", "Check moves...", "Fallout 1 world map", "Replace all", "Mods and load order"
            };
            string[] missing = required.Where(r => text.IndexOf(r, StringComparison.OrdinalIgnoreCase) < 0).ToArray();
            Check(missing.Length == 0, "User manual documents every current editor feature" + (missing.Length == 0 ? "" : " (missing: " + string.Join(", ", missing) + ")"));
        }

    }
}
