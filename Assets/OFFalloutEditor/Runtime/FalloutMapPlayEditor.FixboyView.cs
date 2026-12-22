using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Fix-Boy recipes: the list and the fields of one recipe.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawFixboyIntro()
        {
            Section("Fix-Boy recipes");
            Wrap("The Fix-Boy is the crafting window of the EcCo mod (Ctrl+C in the game). Click a recipe on the left to change it, or make a new one.");
            List<string> issues = fixBook.Validate(ItemNameOf);
            Bold(issues.Count == 0 ? "No problems found." : issues.Count + " problem(s):");
            foreach (string issue in issues.Take(40)) Mini("- " + issue);
        }

        private string RecipeLabel(FixboyRecipe r)
        {
            FixboyItem made = r.Output;
            return (ItemNameOf(made.Pid) ?? r.Name) + (made.Count > 1 ? " x" + made.Count : "");
        }

        private void DrawRecipeList()
        {
            fixListScroll = GUILayout.BeginScrollView(fixListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            fieldLabelWidth = 90f;
            fixSearch = TextField("Find recipe", fixSearch);
            string s = fixSearch.Trim();
            foreach (var group in fixBook.Recipes.Select((r, i) => (r, i)).GroupBy(p => p.r.Number("category")).OrderBy(g => g.Key))
            {
                var shown = group.Where(p => s.Length == 0 || (RecipeLabel(p.r) + " " + p.r.Name).IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                if (shown.Count == 0) continue;
                GUILayout.Label(fixBook.Category(group.Key), accentStyle);
                foreach (var (r, i) in shown)
                    if (GUILayout.Button(Tip(RecipeLabel(r) + "   " + r.Name, "Recipe in the list"), i == selRecipe ? accentStyleButton : GUI.skin.button))
                    {
                        selRecipe = i;
                        fixAdd = fixTyping = null;
                        GUIUtility.keyboardControl = 0;
                        fixEditScroll = Vector2.zero;
                        GUIUtility.ExitGUI();
                    }
            }
            GUILayout.EndScrollView();
        }

        private void DrawRecipe(FixboyRecipe r)
        {
            string key = "fix" + selRecipe;
            Section("Makes");
            FixboyItem made = r.Output;
            GUILayout.BeginHorizontal();
            Rect pic = GUILayoutUtility.GetRect(84f, 66f, GUILayout.Width(84f));
            if (Event.current.type == EventType.Repaint) { DrawRect(pic, new Color(0f, 0f, 0f, 0.35f)); DrawSprite(pic, ItemPicture(made.Pid)); }
            GUILayout.BeginVertical();
            Wrap(ItemNameOf(made.Pid) ?? "No item yet");
            if (GUILayout.Button(Tip("Choose item..."), GUILayout.Width(130f))) { fixAdd = fixAdd == key + "out" ? null : key + "out"; GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            int pid = PickFixItem(key + "out");
            if (pid > 0) { SetMade(r, pid); GUIUtility.ExitGUI(); }
            int count = IntField("How many it makes", made.Count);
            if (count != made.Count) EditFixboy(() => r.Output = new FixboyItem { Pid = made.Pid, Count = count }, key + "count");
            string name = TextField("Recipe name", r.Name);
            if (name != r.Name) EditFixboy(() => r.Rename(name), key + "name");

            Section("Rules");
            int category = r.Number("category");
            string[] names = Enumerable.Range(0, FixboyBook.MostCategories + 1).Select(fixBook.Category).ToArray();
            int picked = Choice(key + "category", "Fix-Boy category", category, names);
            if (picked != category) { EditFixboy(() => r.Set("category", picked == 0 ? "" : picked.ToString())); GUIUtility.ExitGUI(); }
            int time = r.Number("time"), newTime = IntField("Minutes it takes", time);
            if (newTime != time) EditFixboy(() => r.SetNumber("time", newTime), key + "time");
            string gvar = r.Get("gvar"), newGvar = TextField("Unlocked by variable", gvar).Trim();
            if (newGvar != gvar) EditFixboy(() => r.Set("gvar", newGvar), key + "gvar");
            Mini(gvar.Length == 0 ? "Empty: the player knows this recipe from the start." : "The player knows it once this variable is not 0. In a dialogue, use the result \"Set a shared value (sfall)\" with " + gvar + " and 1.");
            FixFlag(r, "schema", "Needs a schematic");
            FixFlag(r, "undo", "Can be taken apart again");

            DrawFixItems(r, key, "input", "Components", "Used up. Each line is needed; of the items joined by \"or\", one is enough.", "Add component");
            DrawFixItems(r, key, "tool", "Tools", "Must be carried, and are kept.", "Add tool");
            DrawFixSkills(r, key);
        }

        private void FixFlag(FixboyRecipe r, string field, string label)
        {
            bool on = r.Number(field) != 0;
            if (GUILayout.Toggle(on, Tip(" " + label, label)) != on) { EditFixboy(() => r.Set(field, on ? "" : "1")); GUIUtility.ExitGUI(); }
        }

        /// <summary>Another item has another picture: the sizes of the old one go, and those of the new one are written.</summary>
        private void SetMade(FixboyRecipe r, int pid)
        {
            FixboyItem made = r.Output;
            Texture2D tex = ItemPicture(pid);
            EditFixboy(() =>
            {
                r.Output = new FixboyItem { Pid = pid, Count = Math.Max(1, made.Count) };
                Vector2Int size = tex == null ? Vector2Int.zero : FixPictureSize(tex.width, tex.height);
                r.Set("pic_w", size.x > 0 ? size.x.ToString() : "");
                r.Set("pic_h", size.y > 0 ? size.y.ToString() : "");
                if (r.Name.StartsWith("NEW_RECIPE", StringComparison.Ordinal)) r.Rename(fixBook.FreeName(new string((ItemNameOf(pid) ?? "RECIPE").ToUpperInvariant().Select(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' ? c : '_').ToArray())));
            });
            fixAdd = null;
        }

        private static Vector2Int FixPictureSize(int w, int h)
        {
            float scale = Mathf.Min(1f, Mathf.Min(160f / w, 70f / h));
            return new Vector2Int(Mathf.RoundToInt(w * scale), Mathf.RoundToInt(h * scale));
        }

        private readonly Dictionary<int, int> itemPictures = new Dictionary<int, int>();
        private GameFileSystem itemPicturesOf;

        private Texture2D ItemPicture(int pid)
        {
            if (canvas.Art == null || ItemNameOf(pid) == null) return null;
            if (itemPicturesOf != gameFs) { itemPicturesOf = gameFs; itemPictures.Clear(); }
            if (!itemPictures.TryGetValue(pid, out int fid)) itemPictures[pid] = fid = ProtoWriter.Load(gameFs, protos.ByPid[pid])?.Get("Inventory picture") ?? -1;
            return ProtoPicture(fid);
        }

        /// <summary>The search box of the button that was clicked. Returns the item that was picked, or 0.</summary>
        private int PickFixItem(string key)
        {
            if (fixAdd != key) return 0;
            GUILayout.BeginVertical(boxStyle);
            int pid = RefEditor(CondKind.Item, 0, key);
            Mini("Type a part of the item's name.");
            GUILayout.EndVertical();
            return pid;
        }

        private void DrawFixItems(FixboyRecipe r, string key, string field, string title, string about, string add)
        {
            Section(title);
            Mini(about);
            List<List<FixboyItem>> groups = r.Items(field);
            for (int g = 0; g < groups.Count; g++)
            {
                List<FixboyItem> group = groups[g];
                string k = key + field + g;
                GUILayout.BeginVertical(boxStyle);
                for (int i = 0; i < group.Count; i++)
                {
                    int at = i;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label((i > 0 ? "or  " : "") + (ItemNameOf(group[i].Pid) ?? "Unknown item " + group[i].Pid), wrapStyle);
                    if (field == "input")
                    {
                        int n = IntBox(group[i].Count);
                        if (n != group[i].Count) EditFixboy(() => { group[at] = new FixboyItem { Pid = group[at].Pid, Count = n }; r.SetItems(field, groups); }, k + "n" + i);
                    }
                    if (GUILayout.Button(Tip("x", "Take item out of recipe"), GUILayout.Width(24)))
                    {
                        EditFixboy(() => { group.RemoveAt(at); if (group.Count == 0) groups.Remove(group); r.SetItems(field, groups); });
                        GUIUtility.ExitGUI();
                    }
                    GUILayout.EndHorizontal();
                }
                if (GUILayout.Button(Tip("Or another item..."), GUILayout.Width(150f))) { fixAdd = fixAdd == k ? null : k; GUIUtility.ExitGUI(); }
                int other = PickFixItem(k);
                if (other > 0) { EditFixboy(() => { group.Add(new FixboyItem { Pid = other, Count = 1 }); r.SetItems(field, groups); }); fixAdd = null; GUIUtility.ExitGUI(); }
                GUILayout.EndVertical();
            }
            if (GUILayout.Button(Tip(add + "..."), GUILayout.Width(150f))) { fixAdd = fixAdd == key + field ? null : key + field; GUIUtility.ExitGUI(); }
            int pid = PickFixItem(key + field);
            if (pid <= 0) return;
            EditFixboy(() => { groups.Add(new List<FixboyItem> { new FixboyItem { Pid = pid, Count = 1 } }); r.SetItems(field, groups); });
            fixAdd = null;
            GUIUtility.ExitGUI();
        }

        private void DrawFixSkills(FixboyRecipe r, string key)
        {
            Section("Skills");
            Mini("The skills of one line are added up, and must reach the number.");
            List<FixboySkill> rules = r.Skills;
            for (int i = 0; i < rules.Count; i++)
            {
                FixboySkill rule = rules[i];
                string k = key + "skill" + i;
                GUILayout.BeginVertical(boxStyle);
                for (int j = 0; j < rule.Skills.Count; j++)
                {
                    int at = j, now = rule.Skills[j];
                    GUILayout.BeginHorizontal();
                    PickButton(k + "s" + j, now, GameNames.Skills, 160f);
                    if (GUILayout.Button(Tip("x", "Take skill out of recipe"), GUILayout.Width(24)))
                    {
                        EditFixboy(() => { rule.Skills.RemoveAt(at); if (rule.Skills.Count == 0) rules.Remove(rule); r.Skills = rules; });
                        GUIUtility.ExitGUI();
                    }
                    GUILayout.EndHorizontal();
                    int other = PickList(k + "s" + j, now, GameNames.Skills);
                    if (other != now) { EditFixboy(() => { rule.Skills[at] = other; r.Skills = rules; }); GUIUtility.ExitGUI(); }
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Plus another skill"), GUILayout.Width(150f))) { EditFixboy(() => { rule.Skills.Add(rule.Skills.Contains(13) ? 12 : 13); r.Skills = rules; }); GUIUtility.ExitGUI(); }
                GUILayout.Label("at least", GUILayout.Width(66f));
                int least = IntBox(rule.Least);
                if (least != rule.Least) EditFixboy(() => { rule.Least = least; r.Skills = rules; }, k + "least");
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            if (!GUILayout.Button(Tip("Add skill rule"), GUILayout.Width(150f))) return;
            EditFixboy(() => { rules.Add(new FixboySkill { Skills = { 13 }, Least = 50 }); r.Skills = rules; });
            GUIUtility.ExitGUI();
        }
    }
}
