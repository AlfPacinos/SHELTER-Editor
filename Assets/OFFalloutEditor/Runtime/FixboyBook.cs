using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The recipes of the Fix-Boy, the crafting window of the EcCo mod: config/pbs_craft.ini. All that is not changed keeps its bytes.</summary>
    public sealed class FixboyBook
    {
        public const string File = "config/pbs_craft.ini", Texts = "text/english/game/pbs_craft.msg";
        public const int MostCategories = 12, FirstCategoryText = 40;
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        /// <summary>The lines before the first recipe: settings and notes.</summary>
        public List<string> Head = new List<string>();
        public List<FixboyRecipe> Recipes = new List<FixboyRecipe>();
        /// <summary>The lines after the last recipe.</summary>
        public List<string> Tail = new List<string>();
        public Dictionary<int, string> Categories = new Dictionary<int, string>();
        private string lineEnd = "\r\n";

        public static bool Installed(GameFileSystem fs)
        {
            if (fs == null) return false;
            byte[] data = fs.ReadFile(File);
            if (data == null || data.Length == 0) return false;
            // The file must hold at least one recipe section. A missing or empty file means the Fix-Boy mod is not there.
            for (int i = 0; i < data.Length; i++) if (data[i] == (byte)'[') return true;
            return false;
        }

        public static FixboyBook Load(GameFileSystem fs)
        {
            FixboyBook book = Read(fs.ReadFile(File));
            byte[] msg = fs.ReadFile(Texts);
            if (msg != null)
                foreach (KeyValuePair<int, string> t in MsgFile.Read(msg))
                    if (t.Key > FirstCategoryText && t.Key <= FirstCategoryText + MostCategories && t.Value.Trim().Length > 0) book.Categories[t.Key - FirstCategoryText] = t.Value.Trim();
            return book;
        }

        public static FixboyBook Read(byte[] data)
        {
            var book = new FixboyBook();
            string text = Latin.GetString(data ?? new byte[0]);
            if (!text.Contains("\r\n")) book.lineEnd = "\n";
            List<string> into = book.Head;
            FixboyRecipe now = null;
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
            {
                string t = line.Trim();
                if (t.StartsWith("[", StringComparison.Ordinal))
                {
                    string name = FixboyRecipe.NameIn(t);
                    if (name != null)
                    {
                        // Notes and empty lines after the last value belong to what comes next.
                        now = new FixboyRecipe { Name = name, Title = line, Before = now == null ? new List<string>() : now.TakeEnd() };
                        book.Recipes.Add(now);
                        into = now.Lines;
                        continue;
                    }
                    // Another section between the recipes stays where it is, before the next recipe.
                }
                into.Add(line);
            }
            if (now != null) book.Tail = now.TakeEnd();
            return book;
        }

        public byte[] Write()
        {
            IEnumerable<string> lines = Head.Concat(Recipes.SelectMany(r => r.Before.Concat(new[] { r.Title }).Concat(r.Lines))).Concat(Tail);
            return Latin.GetBytes(string.Join(lineEnd, lines));
        }

        public FixboyBook Clone()
        {
            return new FixboyBook { Head = Head, Tail = Tail.ToList(), Categories = Categories, lineEnd = lineEnd, Recipes = Recipes.Select(r => r.Clone()).ToList() };
        }

        public string Category(int number) { return number == 0 ? "No category" : Categories.TryGetValue(number, out string name) ? name : "Category " + number; }

        public string FreeName(string start)
        {
            string name = start;
            for (int i = 2; Recipes.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)); i++) name = start + "_" + i;
            return name;
        }

        /// <summary>A new recipe after the last one of its category.</summary>
        public FixboyRecipe Add(FixboyRecipe from, int category)
        {
            FixboyRecipe r = from != null ? from.Clone() : new FixboyRecipe();
            r.Before = new List<string> { "", "" };
            r.Rename(FreeName(from != null ? from.Name : "NEW_RECIPE"));
            if (from == null)
            {
                r.SetNumber("time", 30);
                if (category > 0) r.SetNumber("category", category);
            }
            int at = from != null ? Recipes.IndexOf(from) : Recipes.FindLastIndex(x => x.Number("category") == category);
            Recipes.Insert(at < 0 ? Recipes.Count : at + 1, r);
            return r;
        }

        /// <summary>Takes a recipe out. A heading above it stays, for the recipes after it.</summary>
        public void Remove(FixboyRecipe r)
        {
            int at = Recipes.IndexOf(r);
            if (at < 0) return;
            Recipes.RemoveAt(at);
            if (!r.Before.Any(l => l.Trim().Length > 0)) return;
            if (at < Recipes.Count) Recipes[at].Before = r.Before.Concat(Recipes[at].Before.SkipWhile(l => l.Trim().Length == 0)).ToList();
            else Tail = r.Before.Concat(Tail).ToList();
        }

        public List<string> Validate(Func<int, string> itemName)
        {
            var issues = new List<string>();
            foreach (FixboyRecipe r in Recipes)
            {
                string who = r.Name.Trim().Length == 0 ? "A recipe" : r.Name;
                if (r.Name.Trim().Length == 0) issues.Add("A recipe has no name.");
                else if (r.Name.IndexOfAny(new[] { ']', '[', ';' }) >= 0) issues.Add(who + ": the name cannot have [ ] or ;.");
                if (Recipes.Count(o => string.Equals(o.Name.Trim(), r.Name.Trim(), StringComparison.OrdinalIgnoreCase)) > 1) issues.Add(who + ": another recipe has the same name.");
                FixboyItem made = r.Output;
                if (made.Pid <= 0) issues.Add(who + ": choose the item it makes.");
                else if (itemName(made.Pid) == null) issues.Add(who + ": the item it makes (" + made.Pid + ") is not in the game.");
                List<List<FixboyItem>> inputs = r.Items("input");
                if (inputs.Count == 0) issues.Add(who + ": it needs at least one component.");
                foreach (FixboyItem i in inputs.Concat(r.Items("tool")).SelectMany(g => g).Where(i => itemName(i.Pid) == null)) issues.Add(who + ": item " + i.Pid + " is not in the game.");
                foreach (FixboyItem i in inputs.SelectMany(g => g).Append(made).Where(i => i.Count < 1)) issues.Add(who + ": an amount must be 1 or more.");
                foreach (FixboySkill s in r.Skills.Where(s => s.Skills.Count == 0 || s.Skills.Any(n => n < 0 || n >= GameNames.Skills.Length))) issues.Add(who + ": a skill rule has no skill of the game.");
                if (r.Number("category") < 0 || r.Number("category") > MostCategories) issues.Add(who + ": the category must be 1 to " + MostCategories + ".");
                string gvar = r.Get("gvar");
                if (gvar.Length > 0 && !int.TryParse(gvar, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) && gvar.Length != 8) issues.Add(who + ": the name of the variable that unlocks it must have exactly 8 letters.");
            }
            return issues.Distinct().ToList();
        }
    }
}
