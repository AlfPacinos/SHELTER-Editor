using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>One perk in the perk editor: its card, its rules and what it does.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] PerkLimits = { "does not matter", "at least", "less than" };
        private static readonly string[] PerkModes = { "Only the first rule", "One of the two rules", "Both rules" };
        private const string NoStat = "(nothing)", ByVariable = "Global variable";

        private void DrawPerk(int id)
        {
            bool own = PerkBook.IsNew(id);
            string key = "perk" + id;
            if (!perkBook.SwitchedOn) Box("This game does not read a perk file yet. Save perks asks to switch it on.");
            else if (!perkBook.Enabled) Box("The perk file is switched off (Enable=0). Save perks switches it on, with all changes in it.");
            if (!perkBook.KnowsRules && !own) Box("The program of the game was not found, so its own rules are not known. Values you do not change stay as the game has them.");
            DrawPerkCard(id);

            Section("Texts");
            string name = TextField("Perk name", perkBook.Name(id));
            if (name != perkBook.Name(id)) EditPerks(() => perkBook.SetName(id, name), key + "name");
            GUILayout.Label(Tip("Perk description"));
            string about = GUILayout.TextArea(perkBook.Description(id),
                wrapFieldStyle ?? (wrapFieldStyle = new GUIStyle(GUI.skin.textField) { wordWrap = true }), GUILayout.MinHeight(58f));
            if (about != perkBook.Description(id)) EditPerks(() => perkBook.SetDescription(id, about), key + "about");
            Mini(perkBook.Description(id).Length + " of " + PerkBook.LongestText + " letters");

            Section("When it can be picked");
            PerkNumber(id, "Perk level", "Level", 1, 999);
            PerkNumber(id, "Perk ranks", "Ranks", -1, 100);
            if (!own && perkBook.FromTheGame(id)) Mini("The game gives this one, through an item, a drug or a script. With ranks of 1 or more it is offered at a new level too.");
            else if (perkBook.Value(id, "Ranks", 1) == 0) Mini("With 0 ranks nobody can pick it.");
            GUILayout.Space(4);
            for (int i = 0; i < 7; i++) PerkSpecial(id, i);

            Section("Skills and variables it needs");
            PerkRule(id, "Skill1", "First rule");
            if (perkBook.Value(id, "Skill1", -1) != -1 || perkBook.Value(id, "Skill2", -1) != -1) PerkRule(id, "Skill2", "Second rule");
            if (perkBook.Value(id, "Skill2", -1) != -1)
            {
                int mode = Mathf.Clamp(perkBook.Value(id, "Type", 0), 0, 2), now = Choice(key + "mode", "What counts", mode, PerkModes);
                if (now != mode) EditPerks(() => perkBook.Set(id, "Type", now));
            }

            Section("What it does");
            if (!own) Wrap("The effect of a perk of the game is part of its program and stays. Here it can also change one stat.");
            PerkStat(id, "Stat", "StatMag", "Changes this stat");
            if (!own) return;
            PerkStat(id, "Stat1", "Stat1Mag", "And this stat");
            PerkStat(id, "Stat2", "Stat2Mag", "And a third one");
            for (int i = 3; i <= 5; i++) PerkSkill(id, "Skill" + i, "Skill" + i + "Mod");
            Mini("All of it is added again for each rank. Need more? Test for the perk in a dialogue or script: its number is " + id + ".");
            Mini("New perks work with sfall and only for the player. Fallout 2 CE does not know them.");
        }

        private GUIStyle wrapFieldStyle;

        /// <summary>The perk as the game shows it, with what it needs in words.</summary>
        private void DrawPerkCard(int id)
        {
            GUILayout.BeginHorizontal();
            Rect at = GUILayoutUtility.GetRect(150f, 124f, GUILayout.Width(150f));
            DrawRect(at, new Color(0f, 0f, 0f, 0.35f));
            Texture2D t = PerkPicture(perkBook.Value(id, "Image", -1));
            if (t != null) DrawPicture(t, new Rect(at.x + 4f, at.y + 4f, at.width - 8f, at.height - 8f));
            GUILayout.Space(8);
            GUILayout.BeginVertical();
            GUILayout.Label(perkBook.Name(id), accentStyle);
            Wrap(perkBook.Description(id));
            Mini("Needs: " + perkBook.Needs(id, gameNames));
            if (GUILayout.Button(Tip("Choose a perk picture..."), GUILayout.ExpandWidth(false))) { perkPicking = true; perkEditScroll = Vector2.zero; GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void PerkNumber(int id, string label, string key, int min, int max)
        {
            int was = perkBook.Value(id, key, 0), typed = IntField(label, was);
            if (typed != was) EditPerks(() => perkBook.Set(id, key, Mathf.Clamp(typed, min, max)), "perk" + id + key);
        }

        /// <summary>A limit as the game stores it: 5 is "at least 5", -5 is "less than 5", 0 does not matter.</summary>
        private void PerkLimit(string pick, int was, int usual, Action<int, string> set, bool mayBeNothing)
        {
            int kind = was > 0 || was == 0 && !mayBeNothing ? 1 : was < 0 ? 2 : 0;
            PickRow(pick, PerkLimits[kind], 130f);
            if (kind != 0)
            {
                int size = Mathf.Abs(was), typed = Mathf.Max(mayBeNothing ? 1 : 0, IntBox(size));
                if (typed != size) set(kind == 2 ? -typed : typed, pick + "n");
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            string[] options = mayBeNothing ? PerkLimits : PerkLimits.Skip(1).ToArray();
            int first = mayBeNothing ? 0 : 1, now = PickList(pick, kind - first, options) + first;
            if (now == kind) return;
            int keep = Mathf.Max(1, was == 0 ? usual : Mathf.Abs(was));
            set(now == 0 ? 0 : now == 1 ? keep : -keep, null);
        }

        private void PerkSpecial(int id, int stat)
        {
            string key = PerkTable.Keys[10 + stat];
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(GameNames.Special[stat], "Perk SPECIAL"), GUILayout.Width(fieldLabelWidth));
            PerkLimit("perk" + id + key, perkBook.Value(id, key, 0), 5, (v, typing) => EditPerks(() => perkBook.Set(id, key, Mathf.Clamp(v, -10, 10)),
                typing), true);
        }

        /// <summary>A skill or a global variable, and the value it must have.</summary>
        private void PerkRule(int id, string key, string label)
        {
            int what = perkBook.Value(id, key, -1), value = perkBook.Value(id, key + "Mag", 0);
            bool variable = what != -1 && (what & PerkBook.GlobalMark) != 0;
            string[] options = new[] { NoStat }.Concat(GameNames.Skills).Concat(new[] { ByVariable }).ToArray();
            int was = what == -1 ? 0 : variable ? options.Length - 1 : Mathf.Clamp(what + 1, 1, GameNames.Skills.Length);
            string pick = "perk" + id + key;
            int now = Choice(pick, label, was, options);
            if (now != was)
            {
                EditPerks(() =>
                {
                    perkBook.Set(id, key, now == 0 ? -1 : now == options.Length - 1 ? PerkBook.GlobalMark : now - 1);
                    if (now == 0) perkBook.Set(id, key + "Mag", 0);
                    else if (value == 0) perkBook.Set(id, key + "Mag", now == options.Length - 1 ? 1 : 50);
                    // The game looks at the second rule only when it is told to.
                    if (key == "Skill2") perkBook.Set(id, "Type", now == 0 ? 0 : Mathf.Max(1, perkBook.Value(id, "Type", 0) == 0 ? 2 : perkBook.Value(id, "Type", 0)));
                });
                GUIUtility.ExitGUI();
            }
            if (what == -1) return;
            GUILayout.BeginHorizontal();
            GUILayout.Space(fieldLabelWidth + 8f);
            if (variable)
            {
                int number = what & ~PerkBook.GlobalMark, typed = Mathf.Clamp(IntBox(number), 0, 99999);
                if (typed != number) EditPerks(() => perkBook.Set(id, key, PerkBook.GlobalMark | typed), pick + "var");
                GUILayout.Label(gameNames.Global(number), miniStyle);
            }
            PerkLimit(pick + "limit", value, 50, (v, typing) => EditPerks(() => perkBook.Set(id, key + "Mag", v), typing), false);
        }

        private void PerkStat(int id, string key, string amountKey, string label)
        {
            string[] options = new[] { NoStat }.Concat(gameNames.Stats.Values).ToArray();
            int[] numbers = new[] { -1 }.Concat(gameNames.Stats.Keys).ToArray();
            PerkEffect(id, key, amountKey, label, options, numbers, 1);
        }

        private void PerkSkill(int id, string key, string amountKey)
        {
            PerkEffect(id, key, amountKey, key == "Skill3" ? "Changes this skill" : "And this skill", new[] { NoStat }.Concat(GameNames.Skills).ToArray(),
                Enumerable.Range(-1, GameNames.Skills.Length + 1).ToArray(), 10);
        }

        private void PerkEffect(int id, string key, string amountKey, string label, string[] options, int[] numbers, int usual)
        {
            int was = Mathf.Max(0, Array.IndexOf(numbers, perkBook.Value(id, key, -1))), now = Choice("perk" + id + key, label, was, options);
            if (now != was)
            {
                EditPerks(() =>
                {
                    perkBook.Set(id, key, numbers[now]);
                    if (now == 0) perkBook.Set(id, amountKey, 0);
                    else if (perkBook.Value(id, amountKey, 0) == 0) perkBook.Set(id, amountKey, usual);
                });
                GUIUtility.ExitGUI();
            }
            if (was == 0) return;
            int amount = perkBook.Value(id, amountKey, 0), typed = IntField("By how much", amount);
            if (typed != amount) EditPerks(() => perkBook.Set(id, amountKey, typed), "perk" + id + amountKey);
        }
    }
}
