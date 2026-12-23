using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Rows that edit dialogue conditions and results, with pickers for skills, items, perks, variables and quests.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] OpNames = { "at least", "at most", "is", "is not", "more than", "less than" };
        private readonly Dictionary<string, string> ruleSearch = new Dictionary<string, string>();

        /// <summary>A compact drop-down: a button showing the choice that opens a list under it. Width 0 fills the row.</summary>
        private int Pick(string key, int index, string[] options, float width)
        {
            if (options == null || options.Length == 0) { GUILayout.Label("(none)", miniStyle); return index; }
            index = Mathf.Clamp(index, 0, options.Length - 1);
            PickRow(key, options[index], width);
            return PickList(key, index, options);
        }

        /// <summary>The button of a list, for a row with other things in it. PickList then goes after the row: inside it, long names are cut off.</summary>
        private void PickRow(string key, string text, float width)
        {
            GUIContent shown = Tip(text, "Pick:" + (key.StartsWith("start") ? "start" : key.StartsWith("route") ? "route" : key.StartsWith("wm") ? "wm" : key.StartsWith("enc") ? "enc" : key));
            bool clicked = width > 0 ? GUILayout.Button(shown, GUILayout.Width(width)) : GUILayout.Button(shown);
            if (clicked) openChoiceKey = openChoiceKey == key ? null : key;
        }

        /// <summary>The first half of Pick, for a button in a narrow place: PickList draws its list on a row of its own.</summary>
        private void PickButton(string key, int index, string[] options, float width)
        {
            if (GUILayout.Button(options[Mathf.Clamp(index, 0, options.Length - 1)], GUILayout.Width(width))) openChoiceKey = openChoiceKey == key ? null : key;
        }

        private int PickList(string key, int index, string[] options)
        {
            if (openChoiceKey != key) return index;
            GUILayout.BeginVertical(boxStyle);
            ruleChoiceScroll = GUILayout.BeginScrollView(ruleChoiceScroll, GUILayout.Height(Mathf.Min(options.Length > 24 ? 320f : 200f, options.Length * 25f + 6f)));
            for (int i = 0; i < options.Length; i++)
                if (GUILayout.Button((i == index ? "> " : "") + options[i])) { index = i; openChoiceKey = null; }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            return index;
        }

        private void DrawConditions(List<DialogueCondition> list, string key)
        {
            for (int i = 0; i < list.Count; i++)
            {
                DialogueCondition c = list[i];
                string k = key + "c" + i;
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                string[] choices = askKinds == DialogueKinds.CondOrder ? DialogueKinds.CondChoices : askKinds.Select(DialogueKinds.NameOf).ToArray();
                int was = Array.IndexOf(askKinds, c.Kind);
                PickButton(k + "kind", was, choices, 190);
                GUILayout.Label(DialogueRules.Describe(c, gameNames, protos, questBook), miniWrap);
                if (GUILayout.Button(Tip("x"), GUILayout.Width(24))) { list.RemoveAt(i); graphDirty = true; GUILayout.EndHorizontal(); GUILayout.EndVertical(); GUIUtility.ExitGUI(); break; }
                GUILayout.EndHorizontal();
                int kind = PickList(k + "kind", was, choices);
                if (kind != was) { c.Kind = askKinds[kind]; c.Ref = 0; c.Extra = c.Kind == CondKind.Wears || c.Kind == CondKind.HoldsWeapon ? 0 : 1; c.Value = DefaultValue(c.Kind); if (c.Kind == CondKind.Variable && !DialogueAction.IsName(c.Text)) c.Text = "my_value"; c.Op = c.Kind == CondKind.Script || c.Kind == CondKind.Variable || DialogueTerms.Conditions.TryGetValue(c.Kind, out DialogueTerm t) && t.YesNo ? CondOp.NotEqual : CondOp.AtLeast; if (c.Kind == CondKind.Script && c.Text.Length == 0) c.Text = "local_var(0) == 1"; graphDirty = true; GUIUtility.ExitGUI(); }
                if (DrawTerm(c, k)) { }
                else if (c.Kind == CondKind.Script) DrawScriptCondition(c, k + "script");
                else if (c.Kind == CondKind.Gender)
                {
                    int g = Pick(k + "g", c.Value == 1 ? 1 : 0, new[] { "Male", "Female" }, 0);
                    if (g != c.Value || c.Op != CondOp.Equal) { c.Value = g; c.Op = CondOp.Equal; graphDirty = true; }
                }
                else if (c.Kind == CondKind.Perk || c.Kind == CondKind.Trait)
                {
                    int r = RefEditor(c.Kind, c.Ref, k);
                    if (r != c.Ref) { c.Ref = r; graphDirty = true; }
                    int has = Pick(k + "has", DialogueRules.Compare(1, c.Op, c.Value) ? 0 : 1, new[] { "Has it", "Does not have it" }, 0);
                    if ((has == 0) != DialogueRules.Compare(1, c.Op, c.Value)) { c.Op = CondOp.Equal; c.Value = has == 0 ? 1 : 0; graphDirty = true; }
                }
                else
                {
                    if (c.Kind != CondKind.Level && c.Kind != CondKind.Karma)
                    {
                        int r = RefEditor(c.Kind, c.Ref, k);
                        if (r != c.Ref) { c.Ref = r; graphDirty = true; }
                    }
                    GUILayout.BeginHorizontal();
                    int op = Pick(k + "op", (int)c.Op, OpNames, 100);
                    if (op != (int)c.Op) { c.Op = (CondOp)op; graphDirty = true; }
                    int v = IntBox(c.Value);
                    if (v != c.Value) { c.Value = v; graphDirty = true; }
                    if (c.Kind == CondKind.Quest) QuestStageHint(c.Ref);
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
                DrawJoin(c, i == list.Count - 1);
            }
            if (GUILayout.Button(Tip("Add condition"))) { list.Add(new DialogueCondition { Kind = CondKind.Skill, Ref = 14, Value = 50 }); graphDirty = true; }
        }

        private static int DefaultValue(CondKind k) { return k == CondKind.Skill ? 50 : k == CondKind.Stat ? 5 : k == CondKind.Item || k == CondKind.Level || k == CondKind.Perk || k == CondKind.Trait ? 1 : 0; }

        private void DrawActions(List<DialogueAction> list, string key)
        {
            for (int i = 0; i < list.Count; i++)
            {
                DialogueAction a = list[i];
                string k = key + "a" + i;
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                string[] choices = doKinds == DialogueKinds.ActionOrder ? DialogueKinds.ActionChoices : doKinds.Select(DialogueKinds.NameOf).ToArray();
                int was = Array.IndexOf(doKinds, a.Kind);
                PickButton(k + "kind", was, choices, 190);
                GUILayout.Label(DialogueRules.Describe(a, gameNames, protos, questBook), miniWrap);
                if (GUILayout.Button(Tip("x"), GUILayout.Width(24))) { list.RemoveAt(i); graphDirty = true; GUILayout.EndHorizontal(); GUILayout.EndVertical(); GUIUtility.ExitGUI(); break; }
                GUILayout.EndHorizontal();
                int kind = PickList(k + "kind", was, choices);
                if (kind != was) { list[i] = NewResult(doKinds[kind], a.When); graphDirty = true; GUIUtility.ExitGUI(); }
                CondKind refKind = a.Kind == ActionKind.GiveItem || a.Kind == ActionKind.TakeItem || a.Kind == ActionKind.HandOver ? CondKind.Item
                    : a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal ? CondKind.GlobalVar
                    : a.Kind == ActionKind.SetLocal || a.Kind == ActionKind.AddLocal ? CondKind.LocalVar
                    : a.Kind == ActionKind.SetQuest ? CondKind.Quest : CondKind.Level;
                bool drawn = DrawTerm(a, k);
                if (refKind != CondKind.Level)
                {
                    int r = RefEditor(refKind, a.Ref, k);
                    if (r != a.Ref) { a.Ref = r; graphDirty = true; }
                }
                if (drawn) { }
                else if (a.Kind == ActionKind.HandOver) Mini("The NPC gives away the one they carry. Put it in their inventory on the map; without it nothing happens.");
                else if (a.Kind == ActionKind.RunScript) DrawScriptResult(a);
                else if (a.Script.Length > 0) Words(k + "value", ref a.Script);
                else if (a.Kind != ActionKind.Barter && a.Kind != ActionKind.Combat && a.Kind != ActionKind.StopTalking)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(a.Kind == ActionKind.GiveItem || a.Kind == ActionKind.TakeItem ? "How many" : a.Kind == ActionKind.SetQuest ? "Stage" : "Value", GUILayout.Width(88));
                    int v = IntBox(a.Value);
                    if (v != a.Value) { a.Value = v; graphDirty = true; }
                    if (a.Kind == ActionKind.SetQuest) QuestStageHint(a.Ref);
                    GUILayout.EndHorizontal();
                }
                DrawWhen(a, k);
                GUILayout.EndVertical();
            }
            if (GUILayout.Button(Tip("Add result"))) { list.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = 100 }); graphDirty = true; }
        }

        private static DialogueAction NewResult(ActionKind kind, List<DialogueCondition> when)
        {
            var a = new DialogueAction { Kind = kind, When = when };
            if (kind == ActionKind.RunScript) a.Text = DialogueScript.Example;
            else if (a.HasWords) { a.Text = "..."; a.Value = kind == ActionKind.SayAndWait ? 50 : 0; }
            else if (a.HasVariable) a.Text = "my_value";
            else if (kind == ActionKind.SharedValue) { a.Text = "MY_VALUE"; a.Value = 1; }
            else if (kind == ActionKind.DebugNote) a.Script = "\"Hello\"";
            else if (kind == ActionKind.FadeIn || kind == ActionKind.FadeOut) a.Value = 600;
            else if (kind == ActionKind.PassTime) a.Value = 60;
            else if (kind == ActionKind.BecomeFollower || kind == ActionKind.FollowDistance) a.Value = DialogueGraph.Middle;
            if (DialogueTerms.Actions.TryGetValue(kind, out DialogueTerm t) && t.Extra == "Flag") a.Extra = 1;
            return a;
        }

        private static int IntBox(int value)
        {
            string s = GUILayout.TextField(value.ToString(CultureInfo.InvariantCulture), GUILayout.Width(77));
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : value;
        }

        private void QuestStageHint(int gvar)
        {
            Quest q = questBook != null ? questBook.ByGvar(gvar) : null;
            if (q != null) GUILayout.Label("shown at " + q.Display + ", done at " + q.Completed, miniStyle);
        }

        /// <summary>Picks what a condition or result is about: a skill, stat, item, perk, trait, variable or quest.</summary>
        private int RefEditor(CondKind kind, int value, string key)
        {
            switch (kind)
            {
                case CondKind.Skill: return Pick(key + "ref", value, GameNames.Skills, 0);
                case CondKind.Stat: return Pick(key + "ref", value, GameNames.Special, 0);
                case CondKind.LocalVar:
                    GUILayout.BeginHorizontal(); GUILayout.Label("Local variable", GUILayout.Width(110)); value = IntBox(value); GUILayout.EndHorizontal();
                    return value;
                case CondKind.Perk: case CondKind.Trait:
                {
                    SortedDictionary<int, string> names = kind == CondKind.Perk ? gameNames?.Perks : gameNames?.Traits;
                    if (names == null || names.Count == 0) { GUILayout.BeginHorizontal(); GUILayout.Label(kind + " number", GUILayout.Width(110)); value = IntBox(value); GUILayout.EndHorizontal(); return value; }
                    if (!names.ContainsKey(value)) names[value] = kind + " " + value;
                    int[] ids = names.Keys.ToArray();
                    int at = Pick(key + "ref", Math.Max(0, Array.IndexOf(ids, value)), names.Values.ToArray(), 0);
                    return ids[at];
                }
            }
            // Items, globals and quests: a search box with matching entries under it.
            GUILayout.BeginHorizontal();
            GUILayout.Label("Find", GUILayout.Width(40));
            ruleSearch.TryGetValue(key, out string search);
            string typed = GUILayout.TextField(search ?? "");
            ruleSearch[key] = typed;
            GUILayout.EndHorizontal();
            if (string.IsNullOrWhiteSpace(typed)) return value;
            string s = typed.Trim().ToLowerInvariant();
            if (kind == CondKind.Item && protos != null)
            {
                foreach (ProtoInfo p in protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Item && (p.Name ?? "").ToLowerInvariant().Contains(s)).Take(8))
                    if (GUILayout.Button(p.Name + "  [" + p.Pid + "]")) { ruleSearch[key] = ""; return p.Pid; }
            }
            else if (kind == CondKind.Quest && questBook != null)
            {
                foreach (Quest q in questBook.Quests.Where(q => (q.Description + " " + gameNames?.Global(q.Gvar)).ToLowerInvariant().Contains(s)).Take(8))
                    if (GUILayout.Button(questBook.NameOf(q.Gvar, gameNames))) { ruleSearch[key] = ""; return q.Gvar; }
            }
            else if (gameNames != null)
            {
                foreach (int g in gameNames.FindGlobals(typed, 8))
                    if (GUILayout.Button(g + "  " + gameNames.Global(g))) { ruleSearch[key] = ""; return g; }
            }
            return value;
        }
    }
}
