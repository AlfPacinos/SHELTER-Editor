using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestPlayModeEditor()
        {
            Type t = typeof(FalloutMapPlayEditor);
            Check(typeof(MonoBehaviour).IsAssignableFrom(t), "Play mode editor is a MonoBehaviour");
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var bootstrap = t.GetMethod("Bootstrap", flags);
            bool hasAutoStart = bootstrap != null && bootstrap.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false).Length > 0;
            Check(hasAutoStart, "Play mode editor starts by itself when Play is pressed");
            string[] editorUsers = RuntimeFilesUsingUnityEditor();
            Check(editorUsers.Length == 0, "The runtime sources do not use UnityEditor APIs and run in Play mode" + (editorUsers.Length == 0 ? "" : " (found in: " + string.Join(", ", editorUsers) + ")"));
            string[] tooLong = ScriptsOverLineLimit();
            Check(tooLong.Length == 0, "Every script has at most " + MaxScriptLines + " lines" + (tooLong.Length == 0 ? "" : " (too long: " + string.Join(", ", tooLong) + ")"));
            var instanceFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Check(t.GetMethod("OnGUI", instanceFlags) != null && t.GetMethod("DrawToolbar", instanceFlags) != null && t.GetMethod("DrawCanvasArea", instanceFlags) != null && t.GetMethod("DrawSideTabs", instanceFlags) != null, "Play mode editor has the toolbar, side tabs and map canvas UI");
        }

        private static void TestCanvasControls()
        {
            var canvas = new MapCanvasView();
            var map = FalloutMap.CreateNew("CANVASTEST.MAP", FalloutGame.Fallout2);
            map.EnteringTile = 20100; // hex (100, 100)
            map.EnteringElevation = 0;
            map.Objects[0].Add(new MapObject { Id = 1, Pid = 0x02000063, Tile = 20099, Elevation = 0, Data = new int[1] }); // hex (110, 90)
            var rect = new Rect(100f, 50f, 800f, 600f);
            canvas.RequestFit();
            canvas.Redraw(rect, map, 0, -1, null, true);
            Check(canvas.Texture != null && canvas.Texture.width == 800 && canvas.Texture.height == 600, "Canvas makes a texture that matches the canvas rect");
            Check(canvas.Zoom >= 2.99f, "Fit zooms in on a small map (" + (canvas.Zoom * 100f).ToString("0") + "%)");
            int fitTile; int fitHx, fitHy;
            canvas.ScreenToHex(rect, new Vector2(rect.x + 400f, rect.y + 300f), out fitTile, out fitHx, out fitHy);
            Check(fitTile == 20100 || fitTile == 20099, "Fit centers the view on the map content (center hex " + fitTile + ")");
            TestFitOnContent();

            canvas.Zoom = 1f;
            canvas.Pan = Vector2.zero;
            canvas.ShowHex = false;
            canvas.ShowGrid = false;
            canvas.Redraw(rect, map, 0, -1, null, true);
            Color32 scenery = new Color32(78, 190, 245, 255);
            Color32 entrance = new Color32(60, 230, 120, 255);
            Color32[] px = canvas.Texture.GetPixels32();
            Func<int, int, Color32> at = (sx, sy) => px[(canvas.Texture.height - 1 - sy) * canvas.Texture.width + sx];
            Check(at(416, 333).Equals(scenery), "An object marker is drawn at its tile position in the GUI texture orientation");
            Check(at(400, 345).Equals(entrance), "The entrance marker is drawn at the entering tile");
            int clickTile; int clickHx, clickHy;
            bool hitObj = canvas.ScreenToHex(rect, new Vector2(rect.x + 416f, rect.y + 333f), out clickTile, out clickHx, out clickHy);
            Check(hitObj && clickTile == 20099, "Clicking a drawn object marker selects its tile");
            int sqX, sqY;
            bool hitSq = canvas.ScreenToSquare(rect, new Vector2(rect.x + 392f, rect.y + 355f), out sqX, out sqY);
            Check(hitSq && sqX == 50 && sqY == 50, "Clicking the center of a square hits square (50, 50)");
            canvas.Pan = new Vector2(50000f, 0f);
            int outTile, outHx, outHy;
            bool hitOutside = canvas.ScreenToHex(rect, new Vector2(rect.x + 10f, rect.y + 10f), out outTile, out outHx, out outHy);
            Check(!hitOutside, "A click outside the map area is rejected");
            canvas.Pan = Vector2.zero;

            map.EnsureElevation(1);
            canvas.Redraw(rect, map, 1, -1, null, true);
            px = canvas.Texture.GetPixels32();
            bool markerOnOtherElevation = false;
            for (int dy = -8; dy <= 8 && !markerOnOtherElevation; dy++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    int sx = 416 + dx, sy = 333 + dy;
                    if (sx < 0 || sy < 0 || sx >= 800 || sy >= 600) continue;
                    if (at(sx, sy).Equals(scenery) || at(sx, sy).Equals(entrance)) { markerOnOtherElevation = true; break; }
                }
            Check(!markerOnOtherElevation, "Entrance and object markers are drawn only on their own elevation");

            canvas.Zoom = 1f;
            canvas.Pan = Vector2.zero;
            Vector2 anchor = new Vector2(rect.x + 416f, rect.y + 333f);
            int before; int bx, by;
            canvas.ScreenToHex(rect, anchor, out before, out bx, out by);
            canvas.ZoomAt(rect, anchor, 2f);
            int after; int ax, ay;
            canvas.ScreenToHex(rect, anchor, out after, out ax, out ay);
            Check(before == 20099 && after == before && ax == bx && ay == by, "Zoom keeps the hex under the mouse pointer fixed");
            Vector2 delta = new Vector2(40f, -25f);
            canvas.PanByGui(rect, delta);
            int panned; int phx, phy;
            canvas.ScreenToHex(rect, anchor + delta, out panned, out phx, out phy);
            Check(panned == before, "Pan moves the map with the mouse drag delta");
            canvas.Redraw(rect, map, 0, -1, null, true);
            px = canvas.Texture.GetPixels32();
            Check(at(456, 308).Equals(scenery), "Canvas drawing follows zoom and pan");
            canvas.Dispose();
        }

        private static void TestFallout1Data(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                Lines.Add("SKIP Fallout 1 tests: folder not found: " + gameFolder);
                return;
            }
            using (var vfs = GameFileSystem.Open(gameFolder))
            {
                Lines.Add("INFO Fallout 1 folder: " + vfs.GameRoot + "; archives: " + vfs.ArchiveSummary + "; Fallout 1: " + vfs.IsFallout1);
                Check(vfs.IsFallout1 && vfs.HasArchives, "Fallout 1 DAT1 archives open (master.dat and critter.dat)");
                string engine = GameTestRunner.FindEngine(vfs.GameRoot);
                Lines.Add("INFO Fallout 1 engine: " + (engine ?? "(none)"));
                Check(engine != null && !GameTestRunner.IsFallout2Engine(engine), "Fallout 1 engine is found and is not selected for Test in Game (" + engine + ")");
                var db = ProtoDatabase.Load(vfs);
                Lines.Add("INFO FO1 prototypes loaded: " + db.LoadedFileCount + ", missing: " + db.MissingFileCount + ", scripts: " + db.ScriptNames.Length + ", tiles: " + db.TileNames.Length);
                foreach (ObjectType t in new[] { ObjectType.Item, ObjectType.Critter, ObjectType.Scenery, ObjectType.Wall, ObjectType.Misc })
                {
                    var sample = db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)t);
                    Lines.Add("INFO FO1 proto " + t + ": " + (sample == null ? "(none)" : sample.DisplayLabel + ", fid=0x" + ((uint)sample.Fid).ToString("X8") + ", subtype=" + sample.Subtype));
                }
                Check(db.LoadedFileCount > 200, "Fallout 1 prototype database loads from DAT1 archives");
                CheckMiscProtosHaveNoScript(db, "FO1 ");
                Check(db.MissingFileCount == 0, "All Fallout 1 prototype files listed in the prototype lists are found (missing: " + db.MissingFileCount + ")");
                Check(db.ScriptNames.Length > 100, "Fallout 1 scripts.lst loads from the DAT1 archives");
                Check(db.TileNames.Length > 100, "Fallout 1 tiles.lst loads from the DAT1 archives");
                List<string> dialogNames = vfs.ListDialogueNames();
                Lines.Add("INFO FO1 dialogue files: " + dialogNames.Count);
                Check(dialogNames.Count > 50, "Fallout 1 dialogue .MSG names are listed from the DAT1 archives");
                DialogueDocument dlg = null;
                foreach (string dn in dialogNames)
                {
                    byte[] dlgRaw = vfs.ReadFile(DialogueDocument.Folder + "/" + dn.ToLowerInvariant());
                    var parsed = DialogueDocument.Read(dn, dlgRaw);
                    if (parsed.Entries.Count > 0) { dlg = parsed; break; }
                }
                Check(dlg != null && dlg.Entries.Count > 0, "A real Fallout 1 dialogue file is read (" + (dlg == null ? 0 : dlg.Entries.Count) + " lines in " + (dlg == null ? "none" : dlg.Name) + ")");
                List<string> names = vfs.ListMapNames();
                Lines.Add("INFO FO1 map names found: " + names.Count + " (" + string.Join(", ", names.Take(20).ToArray()) + (names.Count > 20 ? ", ..." : "") + ")");
                Check(names.Count >= 20, "Fallout 1 map names are listed from the DAT1 archives");
                int tested = 0, failed = 0;
                foreach (string name in names)
                {
                    byte[] source = vfs.ReadMapForEdit(name);
                    if (source == null) { failed++; Lines.Add("FAIL FO1 map " + name + ": not readable"); continue; }
                    try
                    {
                        var m = FalloutMapIO.ReadBytes(source, db.SubtypeOf);
                        if (m.Version != 19) { failed++; Lines.Add("FAIL FO1 map " + name + ": version " + m.Version); continue; }
                        int objCount = m.AllTopLevelObjects().Count();
                        byte[] written = FalloutMapIO.WriteBytes(m, db.SubtypeOf);
                        var again = FalloutMapIO.ReadBytes(written, db.SubtypeOf);
                        ReportSourceMatch("FO1 " + name, source, written, db);
                        if (again.Version != 19 || again.Name != m.Name || again.EnteringTile != m.EnteringTile || again.AllTopLevelObjects().Count() != objCount)
                        { failed++; Lines.Add("FAIL FO1 map " + name + ": changed after read and write"); continue; }
                        if (!written.SequenceEqual(FalloutMapIO.WriteBytes(again, db.SubtypeOf)))
                        { failed++; Lines.Add("FAIL FO1 map " + name + ": not byte-stable"); continue; }
                        var issues = MapValidator.Validate(m, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, db, MapEdgeFile.CreateDefault(m));
                        var errs = issues.Where(i => i.Severity == IssueSeverity.Error).ToList();
                        if (errs.Count > 0)
                        {
                            failed++;
                            Lines.Add("FAIL FO1 map " + name + ": " + errs.Count + " validation error(s): " + string.Join(" | ", errs.Take(3).Select(i => i.Message).ToArray()));
                            continue;
                        }
                        if (tested < 8) Lines.Add("INFO FO1 map " + name + ": v" + m.Version + ", " + objCount + " objects, " + m.PresentElevations().Length + " elevation(s), " + issues.Count(i => i.Severity == IssueSeverity.Warning) + " warning(s)");
                        tested++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Lines.Add("FAIL FO1 map " + name + ": " + ex.Message);
                    }
                }
                Lines.Add("INFO FO1 maps rewritten and validated: " + tested + ", failed: " + failed);
                Check(failed == 0 && tested == names.Count && tested > 0, "All Fallout 1 maps parse, rewrite byte-stable and validate with no errors (" + tested + " maps)");
                List<ProtoInfo> containers = InventorySorter.ContainerProtos(db);
                Lines.Add("INFO FO1 storage container prototypes found: " + containers.Count + (containers.Count > 0 ? " (default: " + InventorySorter.PickDefaultContainer(db).DisplayLabel + ")" : ""));
                Check(containers.Count > 0 && InventorySorter.PickDefaultContainer(db) != null, "Storage container prototypes are found in the Fallout 1 game data");
            }
        }

    }
}
