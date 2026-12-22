using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The list of uses and the fields of one use.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] ChangeNames = { "Stays as it is", "Shows another picture", "Opens", "Is unlocked", "Is unlocked and opens", "Closes and is locked", "Is gone" };
        private static readonly string[] GoesNames = { "Stays where they are", "Goes to a hex on this map", "Goes to another map" };
        private static readonly string[] UseRolls = { "Always works", "Needs a skill roll", "Needs a SPECIAL roll" };
        private CondKind[] askKinds = DialogueKinds.CondOrder;
        private ActionKind[] doKinds = DialogueKinds.ActionOrder;
        private string useMapSearch = "";
        private readonly Dictionary<int, Texture2D> usePictures = new Dictionary<int, Texture2D>();
        private int usePicturesOf = -1;

        private string UsedName(SceneryRule r) { return r.BySkill ? GameNames.Skills[r.Skill] : r.Pid == 0 ? "bare hands" : ItemNameOf(r.Pid) ?? "item " + r.Pid; }

        private void DrawUseList()
        {
            usesListScroll = GUILayout.BeginScrollView(usesListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            Bold("What the player can do with it");
            Mini("The first one that fits is the one that happens.");
            for (int i = 0; i < uses.Rules.Count; i++)
            {
                SceneryRule r = uses.Rules[i];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip((i + 1) + ". " + (r.BySkill ? "Skill on it: " : r.ByHand ? "Use it with " : "Use on it: ") + UsedName(r), "Use row"), i == selUse ? accentStyleButton : GUI.skin.button)) { selUse = i; openChoiceKey = null; GUIUtility.keyboardControl = 0; GUIUtility.ExitGUI(); }
                GUI.enabled = i > 0;
                if (GUILayout.Button(Tip("Up", "Use up"), GUILayout.Width(44))) { uses.Rules.RemoveAt(i); uses.Rules.Insert(i - 1, r); selUse = i - 1; GUIUtility.ExitGUI(); }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);
            Bold("When the player looks at it");
            uses.Look = TextBox("uselook", uses.Look, 36f);
            Mini("Empty: the game's own description.");
            GUILayout.Space(8);
            Bold("Script");
            if (usesHad.Length > 0)
            {
                bool keep = GUILayout.Toggle(uses.BaseName.Length > 0, Tip(" Keep what its script " + usesHad + " does", "Keep old script"));
                uses.BaseName = keep ? usesHad : "";
                Mini(keep ? "The object gets a copy of " + usesHad + " with your uses in front. When none of them fits, the old script decides. Other objects with " + usesHad + " do not change." : "What " + usesHad + " did for this object no longer happens.");
            }
            bool known = uses.ScriptIndex >= 0;
            GUI.enabled = !known;
            uses.Name = TextField("Name (8 letters)", uses.Name).Trim().ToUpperInvariant();
            GUI.enabled = true;
            if (known) Mini("Line " + uses.ScriptIndex + " of the script list. Every object with this script does the same; each remembers for itself.");
            compilerPath = TextField("sslc.exe", compilerPath);
            if (GUILayout.Button(Tip("Find sslc.exe..."))) FindCompiler();
            if (usesFlagFor != gameFs || usesFlagPid != usesOn.Pid) { usesFlagFor = gameFs; usesFlagPid = usesOn.Pid; usesByHand = CanBeUsed(usesOn.Pid); }
            if (!usesByHand && uses.Rules.Any(r => r.ByHand)) Warn("The game does not let the player use this kind of object with bare hands. In the Objects tab, click Duplicate... or Edit its prototype... and tick \"Can be used\". Using items on it works without that.");
            GUILayout.EndScrollView();
        }

        private void Warn(string text) { GUILayout.Label(text, Mood(new GUIStyle(miniWrap), Reaction.Bad)); }

        /// <summary>The prototype's mark that the player can use it.</summary>
        private bool CanBeUsed(int pid)
        {
            if (!protos.TryGet(pid, out ProtoInfo p) || !ProtoWriter.CanEdit(pid)) return false;
            byte[] d = gameFs.ReadFile(ProtoWriter.FileOf(p));
            return d != null && d.Length > 0x1B && (ProtoField.Read(d, 0x18, 4) & 0x800) != 0;
        }

        private void DrawUse(SceneryRule r)
        {
            string k = "use" + r.Id;
            Bold("The player uses");
            int hand = Pick(k + "hand", r.BySkill ? 2 : r.ByHand ? 1 : 0, new[] { "An item on it", "It with bare hands", "A skill on it" }, 0);
            if (hand == 2 && !r.BySkill) { r.Skill = 13; r.Check = CheckKind.SkillRoll; r.CheckRef = 13; }
            else if (hand != 2) r.Skill = -1;
            if (hand == 1) r.Pid = 0;
            else if (hand == 0 && r.Pid == 0) r.Pid = -1;
            if (hand == 2)
            {
                int skill = RefEditor(CondKind.Skill, r.Skill, k + "skill");
                if (skill != r.Skill) { if (r.Check == CheckKind.SkillRoll && r.CheckRef == r.Skill) r.CheckRef = skill; r.Skill = skill; }
                Mini("The roll below decides if it works. A tool of the skill, such as a lockpick or a tool kit, used on the object counts as the skill.");
            }
            if (hand == 0)
            {
                Mini(r.Pid > 0 ? "Item: " + UsedName(r) : "Type part of the item's name and click it.");
                r.Pid = RefEditor(CondKind.Item, r.Pid, k + "item");
                r.UsedUp = GUILayout.Toggle(r.UsedUp, Tip(" The item is used up", "Use used up"));
            }
            r.Once = GUILayout.Toggle(r.Once, Tip(" Works only once", "Use once"));
            List<SceneryRule> others = uses.Rules.Where(o => o != r).ToList();
            if (others.Count > 0)
            {
                GUILayout.Label("Works");
                string[] names = new[] { "From the start" }.Concat(others.Select(o => "Only after: " + (uses.Rules.IndexOf(o) + 1) + ". " + UsedName(o))).ToArray();
                int after = Pick(k + "after", others.FindIndex(o => o.Id == r.After) + 1, names, 0);
                r.After = after == 0 ? 0 : others[after - 1].Id;
            }
            GUILayout.Space(8);
            Bold("Only when");
            DrawConditions(r.When, k);
            GUILayout.Space(8);
            Bold("Roll");
            int roll = Pick(k + "roll", (int)r.Check, UseRolls, 0);
            if (roll != (int)r.Check) { r.Check = (CheckKind)roll; r.CheckRef = 0; }
            if (r.Check != CheckKind.None)
            {
                r.CheckRef = RefEditor(r.Check == CheckKind.SkillRoll ? CondKind.Skill : CondKind.Stat, r.CheckRef, k + "check");
                Number("Modifier", ref r.CheckMod);
                GUILayout.Label("The player reads this when it fails");
                r.FailSays = TextBox(k + "fail", r.FailSays, 36f);
                Mini("Nothing is used up, and the player can try again.");
            }
            GUILayout.Space(8);
            Bold("What happens");
            GUILayout.Label("The player reads");
            r.Says = TextBox(k + "says", r.Says, 36f);
            GUILayout.Label("The object");
            r.Change = (ObjectChange)Pick(k + "change", (int)r.Change, ChangeNames, 0);
            if (r.Change == ObjectChange.Picture) DrawUsePictures(r);
            else if (r.Change == ObjectChange.Vanishes) Mini("Invisible blockers that you placed around it stay.");
            GUILayout.Label("The player");
            r.Goes = (PlayerGoes)Pick(k + "goes", (int)r.Goes, GoesNames, 0);
            if (r.Goes == PlayerGoes.Hex) { r.Hex = IntField("Hex", r.Hex); r.Level = Mathf.Clamp(IntField("Elevation (0-2)", r.Level), 0, 2); Mini("The hex number shows at the bottom of the map when the mouse is over it."); }
            else if (r.Goes == PlayerGoes.Map) DrawUseMap(r);
            GUILayout.Label("Also");
            DrawActions(r.Results, k + "r");
        }

        /// <summary>Every picture the object's art has, to click on.</summary>
        private void DrawUsePictures(SceneryRule r)
        {
            GameArt art = canvas.Art;
            if (art == null) { Number("Picture", ref r.Frame); return; }
            if (usePicturesOf != usesOn.Fid)
            {
                foreach (Texture2D t in usePictures.Values) if (t != null) Destroy(t);
                usePictures.Clear();
                usePicturesOf = usesOn.Fid;
                int count = art.FrameCount(usesOn.Fid);
                for (int i = 0; i < Mathf.Min(count, 24); i++) usePictures[i] = SpriteThumbnails.FromFrame(art.GetObjectFrame(usesOn.Fid, usesOn.Rotation, i), art.PaletteArgb);
            }
            if (usePictures.Count < 2) { Warn("This object has only one picture."); return; }
            Mini("Click the picture it shows from then on. It has " + usePictures.Count + ", counted from 0.");
            for (int i = 0; i < usePictures.Count; i += 6)
            {
                GUILayout.BeginHorizontal();
                for (int n = i; n < Mathf.Min(i + 6, usePictures.Count); n++)
                {
                    if (GUILayout.Button(Tip("", "Use picture"), n == r.Frame ? accentStyleButton : GUI.skin.button, GUILayout.Width(108), GUILayout.Height(92))) r.Frame = n;
                    Rect box = GUILayoutUtility.GetLastRect();
                    if (Event.current.type != EventType.Repaint) continue;
                    if (usePictures[n] != null) GUI.DrawTexture(new Rect(box.x + 5, box.y + 5, box.width - 10, box.height - 26), usePictures[n], ScaleMode.ScaleToFit);
                    GUI.Label(new Rect(box.x + 5, box.yMax - 21, 60, 20), n.ToString(), miniStyle);
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawUseMap(SceneryRule r)
        {
            Mini(r.Map >= 0 ? "Map: " + (Numbers().FileFor(r.Map) ?? "number " + r.Map) : "Type part of the map's name and click it.");
            useMapSearch = TextField("Find", useMapSearch);
            Mini("The player arrives at the start of that map: a script cannot choose the hex there.");
            if (string.IsNullOrWhiteSpace(useMapSearch)) return;
            foreach (string f in gameFs.ListMapNames().Where(f => f.IndexOf(useMapSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 && Numbers().NumberOf(f) >= 0).Take(8))
                if (GUILayout.Button(f)) { r.Map = Numbers().NumberOf(f); useMapSearch = ""; GUIUtility.ExitGUI(); }
        }
    }
}
