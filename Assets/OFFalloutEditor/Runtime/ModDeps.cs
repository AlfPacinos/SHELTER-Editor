using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Adds what a shared mod needs from other mods and which files of other mods it replaces or hides.</summary>
    public static class ModDeps
    {
        public static void Check(GameFileSystem fs, List<ModFinding> findings, bool all, ModScan scan)
        {
            if (fs == null || fs.IsFallout1) return;
            const string where = "Mods and load order";
            void Say(bool error, string text) { findings.Add(new ModFinding { Error = error, Where = where, Text = text }); }
            if (!all && scan != null)
            {
                foreach (var g in scan.Files.Where(f => !f.Foreign && f.Mod.Length > 0).GroupBy(f => f.Mod, StringComparer.OrdinalIgnoreCase))
                    Say(true, g.Count() + " of your file(s), such as " + g.First().Name + ", were made from files of the mod " + g.Key + ". Players need " + g.Key + " too. Name it in the text about your mod.");
                var onNames = new HashSet<string>(scan.Files.Where(f => f.On).Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
                var needed = scan.Files.Where(f => !f.On && !f.InGame && f.Kind == ModKind.OtherMod && f.UsedBy.Any(onNames.Contains));
                foreach (var g in needed.GroupBy(f => f.Mod.Length > 0 ? f.Mod : "another mod"))
                    Say(true, "Your files use " + g.Count() + " file(s) of " + g.Key + ", such as " + g.First().Rel + ". Players need that mod too.");
                foreach (ModFile f in scan.Files.Where(f => !f.Foreign && !f.AtRoot && f.Rel.Length > 0))
                {
                    List<string> owners = fs.Under(f.Rel).Where(c => c.Owner == FileOwner.Mod).Select(c => c.Name)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    if (owners.Count > 0 && !owners.Contains(fs.OpenModName ?? "", StringComparer.OrdinalIgnoreCase))
                        Say(false, f.Name + " also belongs to " + string.Join(", ", owners.Take(4).ToArray()) + ". Your copy in data is used first; with that mod alone the player sees its version.");
                }
            }
            if (fs.OpenModName != null)
            {
                List<KeyValuePair<string, string>> hidden = fs.HiddenFiles();
                foreach (var h in hidden.Take(12))
                    Say(true, "The game does not use " + h.Key + " from your mod because a copy in " + Path.GetFileName(Path.GetDirectoryName(h.Value) ?? h.Value) + " comes first. Use Set aside in Mods... or move your mod later.");
                if (hidden.Count > 12) Say(true, "And " + (hidden.Count - 12) + " more file(s) of your mod are hidden by the load order.");
            }
        }
    }
}
