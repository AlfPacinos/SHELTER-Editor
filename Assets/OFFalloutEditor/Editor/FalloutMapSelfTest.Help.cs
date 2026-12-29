using System.IO;
using System.Linq;
using System.Reflection;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestHelpAndTips()
        {
            string path = Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor", "Help", "HowToUse.md");
            HelpBook book = HelpBook.Load(path);
            var pages = book.Pages.ToList();
            var empty = pages.Where(p => p.Lines.Count(l => l.Trim().Length > 0) < 2).Select(p => p.Title).ToList();
            var dupes = pages.GroupBy(p => p.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Check(File.Exists(path) && book.Chapters.Count >= 8 && pages.Count >= 40 && empty.Count == 0 && dupes.Count == 0,
                "Help: " + book.Chapters.Count + " chapters, " + pages.Count + " pages, each with text and its own id" + (empty.Count > 0 ? " EMPTY: " + string.Join(", ", empty) : "") + (dupes.Count > 0 ? " DUPLICATE: " + string.Join(", ", dupes) : ""));
            string[] contextIds = { "perks", "paintworld", "models3d", "newheads", "menuart", "stampfiles", "pieces", "spray", "newscenery", "floors", "containers", "findtext", "maptabs", "encounterplanner", "start", "mods", "totalconversion", "fixboy", "useitem", "screen", "paint", "place", "delete", "entrance", "building", "walls", "doors", "fill", "road", "blockers", "exits", "street", "ruin", "caveplanner", "cavemodules", "select", "scripts", "check", "dialogue", "worldmap", "quests", "tilesets", "characters", "protos", "gamedialogue", "modexport", "tutorial", "critterday", "modcheck", "modmove", "encounters", "shop", "cavebrush", "cache", "fallout1world", "crittermoves", "handy", "options", "whatsnew" };
            var missing = contextIds.Where(id => book.Find(id) == null).ToList();
            Check(missing.Count == 0, "Help: F1 finds a page for every tool, tab and screen" + (missing.Count > 0 ? " MISSING: " + string.Join(", ", missing) : ""));
            Check(book.Search("exit grid").Any(p => p.Id == "exits") && HelpBook.Rich("**Save** `x`").Contains("<b>Save</b>"), "Help: search finds pages and **bold** turns into rich text");

            Check(FalloutMapPlayEditor.FitUiScale(120, 1920, 1080) == 1.2f && FalloutMapPlayEditor.FitUiScale(160, 1200, 700) < 1.2f && FalloutMapPlayEditor.FitUiScale(160, 640, 400) == 1f, "UI size: 120% on a normal window, less on a small one, never under 100%");
            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            string[] Field(string name) { return (string[])typeof(FalloutMapPlayEditor).GetField(name, flags).GetValue(null); }
            var keys = Field("ToolNames").Select(n => "Tool:" + n)
                .Concat(Field("TabNames").Select(n => "Tab:" + n))
                .Concat(Field("StripCategoryNames").Select(n => "Strip:" + n))
                .Concat(new[] { "Walls", "Roofs", "Objects", "Critters" }.Select(n => "Hide:" + n))
                .Concat(new[] { "Hex grid", "Scroll blockers", "Wall blockers", "Exit grids", "Lights", "Idle" }.Select(n => "Show:" + n));
            keys = keys.Concat(Field("MenuNames").Append("Show").Select(n => "Menu head:" + n)).Concat(HeadManner.All.Select(m => "Personality:" + m.Name))
                .Concat(HeadManner.PartNames).Concat(Field("MannerMoods").Select(n => "Personality mood:" + n));
            keys = keys.Concat(Field("ModuleFilters").Select(n => "Modules:" + n));
            var noTip = keys.Where(k => !UiTips.Text.ContainsKey(k)).ToList();
            // Every button and switch written with a fixed label.
            var labels = Directory.GetFiles(Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor", "Runtime"), "FalloutMapPlayEditor*.cs")
                .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "(?:Tip\\(\"([^\"]+)\"\\)|(?:IntSlider|IntField)\\(\"([^\"]+)\",)").Cast<System.Text.RegularExpressions.Match>()).Select(m => (m.Groups[1].Value + m.Groups[2].Value).Trim()).Distinct().Where(k => !UiTips.Text.ContainsKey(k)).ToList();
            Check(labels.Count == 0, "Tooltips: every button with a fixed label has one" + (labels.Count > 0 ? " MISSING: " + string.Join(", ", labels) : ""));
            Check(noTip.Count == 0, "Tooltips: every tool, tab, menu, strip category, personality and line of Show has one (" + UiTips.Text.Count + " tooltips)" + (noTip.Count > 0 ? " MISSING: " + string.Join(", ", noTip) : ""));
            var icon = UnityEngine.Resources.Load<UnityEngine.Texture2D>(FalloutMapPlayEditor.IconResource);
            Check(icon != null && icon.width == icon.height && icon.width >= 256, "Start screen: the program icon loads");
            string readme = Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).FullName, "README.md");
            TestReadmeIndex(File.ReadAllLines(readme));
            Check(File.ReadAllText(readme).Contains("**Version " + FalloutMapPlayEditor.Version + "**") && File.ReadAllText(path).Contains("version **" + FalloutMapPlayEditor.Version + "**"), "The README and the help name version " + FalloutMapPlayEditor.Version);
        }
    }
}
