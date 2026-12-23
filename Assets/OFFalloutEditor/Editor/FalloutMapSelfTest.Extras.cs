using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Checks the smaller new tools: history names, session files, the error report, critter rules, Fallout 1 map names and cache text.</summary>
        private static void TestExtras()
        {
            var map = FalloutMap.CreateNew("UNDO.MAP", FalloutGame.Fallout2);
            var history = new MapHistory();
            history.Reset(map);
            map.EnteringTile = 100;
            history.Commit(map, null, "Paint");
            history.BreakGroup();
            map.EnteringTile = 200;
            history.Commit(map, null, "Build");
            List<string> labels = history.UndoLabels;
            history.Undo();
            List<string> redo = history.RedoLabels;
            Check(labels.SequenceEqual(new[] { "Paint", "Build" }) && redo.SequenceEqual(new[] { "Build" }),
                "History: steps keep their names for the undo and redo lists (" + string.Join(",", labels.ToArray()) + " / " + string.Join(",", redo.ToArray()) + ")");

            string dir = Path.Combine(Path.GetTempPath(), "of_session_" + Guid.NewGuid().ToString("N"));
            try
            {
                var data = new SessionStore.Data { Active = 1 };
                data.Tabs.Add(new SessionStore.Entry { Kind = "file", Path = "C:/a.map", Zoom = 1.5f, PanX = 12f, PanY = -3f, Elevation = 2 });
                data.Tabs.Add(new SessionStore.Entry { Kind = "game", MapName = "ARTEMPLE.MAP", Zoom = 0.5f, Elevation = 0 });
                string err;
                bool saved = SessionStore.Save(dir, data, out err);
                SessionStore.Data back = SessionStore.Load(dir);
                bool same = saved && back != null && back.Active == 1 && back.Tabs.Count == 2 && back.Tabs[0].Path == "C:/a.map" && back.Tabs[0].Zoom == 1.5f && back.Tabs[1].MapName == "ARTEMPLE.MAP";
                SessionStore.Clear(dir);
                Check(same && SessionStore.Load(dir) == null, "Session: tabs, view and active tab are saved, read back and cleared" + (err == null ? "" : " (" + err + ")"));
            }
            finally { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { } }

            string report = ErrorLog.Build("9.9.9", "C:/Games/Fallout 2", false, new[] { "RPU" }, new[] { "ARTEMPLE.MAP *" }, "Map editor", "Ready");
            Check(report.Contains("Version: 9.9.9") && report.Contains("Open maps: ARTEMPLE.MAP *") && report.Contains("Errors ("), "Error report: has the version, open maps and an error list");

            Check(CritterCheck.Core.Length >= 21 && CritterCheck.Core.Contains("aa") && CritterCheck.Core.Contains("ch") && CritterCheck.Core.Contains("cj") && CritterCheck.Core.Contains("bp"),
                "Critter check: lists the needed moves (" + CritterCheck.Core.Length + ")");
            string fo1 = Environment.GetEnvironmentVariable("OF_FALLOUT1_GAME") ?? "C:/Program Files (x86)/Steam/steamapps/common/Fallout";
            if (Directory.Exists(fo1))
            {
                using (GameFileSystem fs = GameFileSystem.Open(fo1))
                {
                    List<F1World.Place> places = F1World.Places(fs);
                    Check(places.Count > 0 && places.All(p => p.Map.EndsWith(".MAP", StringComparison.OrdinalIgnoreCase)) && places.Any(p => p.Map == "V13ENT.MAP"),
                        "Fallout 1 world map: reads the place names (" + places.Count + ")");
                }
            }
            Check(CacheTools.SizeText(512) == "512 bytes" && CacheTools.SizeText(2048) == "2 KB" && CacheTools.SizeText(2 * 1024 * 1024) == "2.0 MB",
                "Cache screen: shows sizes in bytes, KB and MB");
        }
    }
}
