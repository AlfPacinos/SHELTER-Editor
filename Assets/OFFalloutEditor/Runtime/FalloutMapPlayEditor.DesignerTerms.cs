using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Rows for the conditions and results of DialogueTerms, for variables of the script, and for "or" and "only when".</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>A number with its name in front. Marks the dialogue as changed.</summary>
        private void Number(string label, ref int value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(110));
            int v = IntBox(value);
            GUILayout.EndHorizontal();
            if (v != value) { value = v; graphDirty = true; }
        }

        private void Words(string key, ref string value, float height = 24f)
        {
            string s = TextBox(key, value, height);
            if (s != value) { value = s; graphDirty = true; }
        }

        /// <summary>What a condition or result is about.</summary>
        private void DrawAbout(TermRef kind, ref int value, string key)
        {
            int was = value;
            switch (kind)
            {
                case TermRef.None: return;
                case TermRef.Global: value = RefEditor(CondKind.GlobalVar, value, key); break;
                case TermRef.Item: value = RefEditor(CondKind.Item, value, key); break;
                case TermRef.Perk: value = RefEditor(CondKind.Perk, value, key); break;
                case TermRef.Skill: value = RefEditor(CondKind.Skill, value, key); break;
                case TermRef.Local: value = RefEditor(CondKind.LocalVar, value, key); break;
                case TermRef.Critter: value = CritterEditor(value, key); break;
                case TermRef.Map: Number("Map number", ref value); break;
                case TermRef.Area when gameNames != null && gameNames.Areas.Count > 0:
                {
                    if (!gameNames.Areas.ContainsKey(value)) gameNames.Areas[value] = "Place " + value;
                    int[] ids = gameNames.Areas.Keys.ToArray();
                    value = ids[Pick(key + "area", Array.IndexOf(ids, value), gameNames.Areas.Select(a => a.Key + "  " + a.Value).ToArray(), 0)];
                    break;
                }
                default: Number("Number", ref value); break;
            }
            if (was != value) graphDirty = true;
        }

        private int CritterEditor(int value, string key)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Find", GUILayout.Width(40));
            ruleSearch.TryGetValue(key, out string typed);
            ruleSearch[key] = typed = GUILayout.TextField(typed ?? "");
            GUILayout.EndHorizontal();
            if (string.IsNullOrWhiteSpace(typed) || protos == null) return value;
            foreach (ProtoInfo p in protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && (p.Name ?? "").IndexOf(typed.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).Take(8))
                if (GUILayout.Button(p.Name + "  [" + (p.Pid & 0xFFFFFF) + "]")) { ruleSearch[key] = ""; return p.Pid; }
            return value;
        }

        private void DrawExtra(DialogueTerm t, ref int extra, string key)
        {
            if (t.Extra == null) return;
            if (t.Extra != "Slot") { Number(t.Extra, ref extra); return; }
            int slot = Pick(key + "slot", extra, DialogueTerms.Slots, 0);
            if (slot != extra) { extra = slot; graphDirty = true; }
        }

        /// <summary>True when it drew the row of this condition.</summary>
        private bool DrawTerm(DialogueCondition c, string k)
        {
            DialogueTerms.Conditions.TryGetValue(c.Kind, out DialogueTerm t);
            if (t == null && c.Kind != CondKind.Variable) return false;
            if (t == null) DrawVariableName(ref c.Text, k);
            else { DrawAbout(t.Ref, ref c.Ref, k); DrawExtra(t, ref c.Extra, k); }
            if (t != null && t.YesNo)
            {
                bool yes = DialogueRules.Compare(1, c.Op, c.Value);
                int is_ = Pick(k + "yes", yes ? 0 : 1, new[] { "Yes", "No" }, 0);
                if (is_ == 0 != yes) { c.Op = is_ == 0 ? CondOp.NotEqual : CondOp.Equal; c.Value = 0; graphDirty = true; }
                return true;
            }
            GUILayout.BeginHorizontal();
            int op = Pick(k + "op", (int)c.Op, OpNames, 100);
            if (op != (int)c.Op) { c.Op = (CondOp)op; graphDirty = true; }
            int v = IntBox(c.Value);
            if (v != c.Value) { c.Value = v; graphDirty = true; }
            GUILayout.EndHorizontal();
            return true;
        }

        private void DrawVariableName(ref string name, string k)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Variable", GUILayout.Width(110));
            string s = GUILayout.TextField(name);
            GUILayout.EndHorizontal();
            if (s != name) { name = s; graphDirty = true; }
        }

        /// <summary>True when it drew the row of this result.</summary>
        private bool DrawTerm(DialogueAction a, string k)
        {
            if (DialogueTerms.Actions.TryGetValue(a.Kind, out DialogueTerm t))
            {
                DrawAbout(t.Ref, ref a.Ref, k);
                DrawExtra(t, ref a.Extra, k);
                if (t.Value != null) Number(t.Value, ref a.Value);
                if (a.Kind == ActionKind.PlaySound) Words(k + "sound", ref a.Text);
                if (a.Kind == ActionKind.SharedValue) DrawVariableName(ref a.Text, k);
                return true;
            }
            if (a.HasWords)
            {
                Words(k + "words", ref a.Text, 36f);
                if (a.Kind != ActionKind.SayAndWait) return true;
                int mood = a.Value < 50 ? 0 : a.Value > 50 ? 2 : 1, pick = Pick(k + "mood", mood, new[] { "The NPC looks pleased", "Neutral", "The NPC looks angry" }, 0);
                if (pick != mood) { a.Value = 49 + pick; graphDirty = true; }
                return true;
            }
            if (a.Kind >= ActionKind.SetVariable && a.Kind <= ActionKind.RollVariable) DrawVariableName(ref a.Text, k);
            switch (a.Kind)
            {
                case ActionKind.BecomeFollower: case ActionKind.FollowDistance: DrawDistance(a, k); return true;
                case ActionKind.FollowerWaits: case ActionKind.FollowerLeaves: return true;
                case ActionKind.SetVariable: if (a.Script.Length > 0) Words(k + "value", ref a.Script); else Number("Value", ref a.Value); return true;
                case ActionKind.AddVariable: Number("Add", ref a.Value); return true;
                case ActionKind.Remember: Mini("1 when these pass, 0 when not:"); DrawConditions(a.Tests, k + "t"); return true;
                case ActionKind.RandomVariable: Number("From", ref a.Extra); Number("To", ref a.Value); return true;
                case ActionKind.RollVariable: DrawAbout(TermRef.Skill, ref a.Ref, k); Number("Modifier", ref a.Extra); return true;
                case ActionKind.DebugNote: Words(k + "note", ref a.Script); return true;
                case ActionKind.CallPart:
                {
                    string[] parts = PartsOfScript();
                    int at = Array.FindIndex(parts, p => p.Equals(a.Text, StringComparison.OrdinalIgnoreCase)), to = Pick(k + "part", at, parts, 0);
                    if (parts.Length > 0 && to != at) { a.Text = parts[to]; graphDirty = true; }
                    if (parts.Length == 0) Mini("Only for dialogues opened from the game: they have more parts of script.");
                    return true;
                }
            }
            return false;
        }

        private string partsOf;
        private string[] parts = new string[0];

        /// <summary>Procedures of the game's script that a result can run.</summary>
        private string[] PartsOfScript()
        {
            if (ReferenceEquals(partsOf, graph.Rest)) return parts;
            partsOf = graph.Rest;
            return parts = Regex.Matches(graph.Rest, @"^(critical )?procedure (\w+) begin", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[2].Value).ToArray();
        }

        /// <summary>"and" or "or" between this condition and the next.</summary>
        private void DrawJoin(DialogueCondition c, bool last)
        {
            if (last || !GUILayout.Button(Tip(c.Or ? "or" : "and", "And or"), GUILayout.Width(60))) return;
            c.Or = !c.Or;
            graphDirty = true;
        }

        private void DrawWhen(DialogueAction a, string k)
        {
            if (a.When.Count > 0) { Mini("Only when:"); DrawConditions(a.When, k + "w"); }
            else if (GUILayout.Button(Tip("Only when..."))) { a.When.Add(new DialogueCondition { Kind = CondKind.GlobalVar }); graphDirty = true; GUIUtility.ExitGUI(); }
        }

        /// <summary>Other wordings of a reply, of which the game takes one by chance.</summary>
        private void DrawWordings(DialogueReply r)
        {
            for (int i = 0; i < r.Others.Count; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Or, by chance:");
                bool gone = GUILayout.Button(Tip("x", "Delete wording"), GUILayout.Width(24));
                GUILayout.EndHorizontal();
                if (gone) { r.Others.RemoveAt(i); graphDirty = true; GUIUtility.ExitGUI(); }
                Words("wording" + i, ref r.Others[i].Text, 36f);
            }
            if (GUILayout.Button(Tip("Add another wording"))) { r.Others.Add(new DialogueLine { Text = "..." }); graphDirty = true; GUIUtility.ExitGUI(); }
        }

        /// <summary>A value of the test character that a condition of the table asks for.</summary>
        private void EditTestTerm(DialogueCondition c)
        {
            if (c.Kind == CondKind.GlobalFlag || c.Kind == CondKind.LocalFlag)
            {
                Dictionary<int, int> from = c.Kind == CondKind.GlobalFlag ? testCharacter.Globals : testCharacter.Locals;
                from.TryGetValue(c.Ref, out int bits);
                bool was = (bits & c.Extra) != 0;
                if (GUILayout.Toggle(was, " " + Question(c)) != was) from[c.Ref] = bits ^ c.Extra;
                return;
            }
            if (c.Kind == CondKind.Caps) { testCharacter.Items[DialogueRules.ProtoCaps] = IntField("Caps", testCharacter.Item(DialogueRules.ProtoCaps)); return; }
            string key = DialogueRules.Key(c);
            testCharacter.Other.TryGetValue(key, out int now);
            if (DialogueTerms.Conditions.TryGetValue(c.Kind, out DialogueTerm t) && t.YesNo) testCharacter.Other[key] = GUILayout.Toggle(now != 0, " " + Question(c)) ? 1 : 0;
            else testCharacter.Other[key] = IntField(c.Kind == CondKind.Variable ? c.Text : Regex.Replace(DialogueRules.Describe(c, gameNames, protos, questBook), " (" + string.Join("|", DialogueRules.OpWords.OrderByDescending(o => o.Length)) + ") -?[0-9]+$", ""), now);
        }

        private string Question(DialogueCondition c) { return DialogueRules.Describe(new DialogueCondition { Kind = c.Kind, Ref = c.Ref, Extra = c.Extra, Op = CondOp.NotEqual }, gameNames, protos, questBook); }
    }
}
