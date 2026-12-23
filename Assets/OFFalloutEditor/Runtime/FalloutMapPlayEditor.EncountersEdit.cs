using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The table and the group of the random encounters that are being edited.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] MeetDoes = { "Do nothing", "Attack the player", "Fight another group" };
        private EncounterBook.Table editTable;
        private EncounterBook.Group editGroup;
        private string encounterFind = "";
        private int openLine = -1;

        private void DrawTable()
        {
            EncounterBook.Table t = editTable;
            GUILayout.Space(8);
            Bold(t.Name + (t.About.Length > 0 ? ": " + t.About : ""));
            int squares = encounters.SquaresOf(t);
            Mini("Used by " + squares + " square" + (squares == 1 ? "" : "s") + ". A change here is for all of them.");
            if (squares > 1 && GUILayout.Button(Tip("Give this square its own table")))
            {
                EncounterBook.Square s = encounters.Squares[selSquare];
                editTable = encounters.CopyTable(t, encounters.FreeName("My_Table", encounters.Tables.Select(o => o.Name)));
                s.Table = editTable.Name;
                EncounterEdited();
                GUIUtility.ExitGUI();
            }
            float all = Mathf.Max(1, t.Lines.Where(l => l.Raw == null).Sum(l => l.Chance));
            for (int i = 0; i < t.Lines.Count; i++)
            {
                EncounterLine l = t.Lines[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                string title = l.Raw ?? l.Min + "-" + l.Max + " " + (l.Group.Length > 0 ? l.Group : "(nobody yet)") + (l.Does == 2 ? " against " + l.With : "") + "  " + l.Chance + "%";
                if (GUILayout.Button(Tip(title.Length > 58 ? title.Substring(0, 56) + "..." : title, "Encounter line"), GUILayout.MinWidth(60))) { openLine = openLine == i ? -1 : i; GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("x", "Delete encounter"), GUILayout.Width(24))) { t.Lines.RemoveAt(i); openLine = -1; EncounterEdited(); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                if (openLine == i) DrawLine(l);
                GUILayout.EndVertical();
            }
            GUI.enabled = t.Lines.Count < EncounterBook.MostLines;
            if (GUILayout.Button(Tip("Add encounter"))) { t.Lines.Add(new EncounterLine()); openLine = t.Lines.Count - 1; EncounterEdited(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Mini("The game picks one of the encounters whose rules fit. A higher chance is picked more often. How often anything happens at all is set for the square.");
        }

        private void DrawLine(EncounterLine l)
        {
            if (l.Raw != null)
            {
                Mini("This one says more than the fields here can. It is kept as text, in the words of the game's file.");
                string raw = TextBox("encraw", l.Raw, 48f).Replace("\n", " ");
                if (raw != l.Raw) { l.Raw = raw; EncounterEdited(); }
                return;
            }
            bool was = graphDirty;
            graphDirty = false;
            Number("Chance, %", ref l.Chance);
            Number("At least", ref l.Min); Number("At most", ref l.Max);
            string said = TextField("Player reads", l.Said ?? "");
            if (said != (l.Said ?? "")) { l.Said = said; EncounterEdited(); }
            if (l.Map.Length > 0) Mini("Always on the map " + l.Map + ".");
            string group = GroupPicker("Who", l.Group, "encwho");
            int does = Pick("encdoes", l.Does, MeetDoes, 0);
            string with = l.With;
            if (does == 2) { Number("At least", ref l.Min2); Number("At most", ref l.Max2); with = GroupPicker("Against", l.With, "encwith"); }
            Number("From level", ref l.LevelFrom); Number("To level", ref l.LevelTo);
            Mini("Level 0: no limit.");
            GUILayout.Label("Only when a variable is above or below a value: " + (l.Global < 0 ? "no" : l.Global + " " + gameNames?.Global(l.Global)));
            int global = RefEditor(CondKind.GlobalVar, l.Global, "encglobal");
            if (l.Global >= 0)
            {
                bool below = Pick("encbelow", l.Below ? 1 : 0, new[] { "Above", "Below" }, 0) == 1;
                if (below != l.Below) { l.Below = below; EncounterEdited(); }
                Number("This value", ref l.Above);
                if (GUILayout.Button(Tip("No variable"))) global = -1;
            }
            if (graphDirty || group != l.Group || with != l.With || does != l.Does || global != l.Global) { l.Group = group; l.With = with; l.Does = does; l.Global = global; EncounterEdited(); }
            graphDirty = was;
        }

        private string GroupPicker(string label, string now, string key)
        {
            string[] names = encounters.Groups.Select(g => g.Name).ToArray();
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(60));
            int at = Array.FindIndex(names, n => n.Equals(now, StringComparison.OrdinalIgnoreCase));
            string[] shown = new[] { now.Length == 0 ? "(choose)" : "(" + now + ")" }.Concat(names).ToArray();
            PickRow(key, shown[at + 1], 0);
            GUI.enabled = at >= 0;
            if (GUILayout.Button(Tip("Edit...", "Edit group"), GUILayout.Width(64))) { editGroup = encounters.Groups[at]; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            int to = PickList(key, at + 1, shown);
            if (GUILayout.Button(Tip("New group...", "New group")))
            {
                string name = encounters.FreeName("My_Group", names);
                encounters.Groups.Add(editGroup = new EncounterBook.Group { Name = name, Position = "huddle, spacing:3" });
                return name;
            }
            return to == 0 ? now : names[to - 1];
        }

        private void DrawGroup()
        {
            EncounterBook.Group g = editGroup;
            if (GUILayout.Button(worldMapOpen ? Tip("< Back to the table") : Tip("< Back to the encounter"))) { editGroup = null; GUIUtility.ExitGUI(); }
            Bold("Group " + g.Name);
            if (g.IsNew)
            {
                string name = TextField("Group name", g.Name).Replace(' ', '_');
                if (name != g.Name)
                {
                    foreach (EncounterLine l in encounters.Tables.SelectMany(t => t.Lines).Where(l => l.Raw == null)) { if (l.Group == g.Name) l.Group = name; if (l.With == g.Name) l.With = name; }
                    g.Name = name;
                    EncounterEdited();
                }
            }
            else Mini("A change here is for every table that has this group.");
            for (int i = 0; i < g.Critters.Count; i++)
            {
                EncounterCritter c = g.Critters[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label(c.Raw != null ? "As text" : c.Pid > 0 ? CritterNameOf(c.Pid) : "Type part of the critter's name", boldStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("x", "Delete critter of group"), GUILayout.Width(24))) { g.Critters.RemoveAt(i); EncounterEdited(); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                if (DrawGroupCritter(c, "encc" + i)) EncounterEdited();
                GUILayout.EndVertical();
            }
            GUI.enabled = g.Critters.Count < EncounterBook.MostCritters;
            if (GUILayout.Button(Tip("Add a critter"))) { g.Critters.Add(new EncounterCritter()); EncounterEdited(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
        }

        private string CritterNameOf(int pid) { return protos != null && protos.TryGet(pid, out ProtoInfo p) && !string.IsNullOrEmpty(p.Name) ? p.Name + "  [" + pid + "]" : "prototype " + pid; }

        /// <summary>True when something changed.</summary>
        private bool DrawGroupCritter(EncounterCritter c, string key)
        {
            string before = c.Write();
            if (c.Raw != null) { c.Raw = TextBox(key + "raw", c.Raw, 36f).Replace("\n", " "); return c.Write() != before; }
            bool was = graphDirty;
            ruleSearch.TryGetValue(key, out string search);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Find", GUILayout.Width(40));
            ruleSearch[key] = search = GUILayout.TextField(search ?? "");
            GUILayout.EndHorizontal();
            if (search.Trim().Length > 0 && protos != null)
                foreach (ProtoInfo p in protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && (p.Name ?? "").ToLowerInvariant().Contains(search.Trim().ToLowerInvariant())).Take(8))
                    if (GUILayout.Button(p.Name + "  [" + p.Pid + "]")) { ruleSearch[key] = ""; c.Pid = p.Pid; if (c.Script < 0) c.Script = encounters.UsualScript(p.Pid); }
            Number("Part of group, %", ref c.Ratio);
            c.Dead = GUILayout.Toggle(c.Dead, Tip(" Already dead"));
            GUILayout.Label("In the hand: " + (c.Weapon < 0 ? "nothing" : ItemNameOf(c.Weapon) ?? "item " + c.Weapon));
            c.Weapon = RefEditor(CondKind.Item, c.Weapon, key + "w");
            if (c.Weapon >= 0 && GUILayout.Button(Tip("Empty hands"))) c.Weapon = -1;
            for (int i = 0; i < c.Items.Count; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Carries " + (ItemNameOf(c.Items[i]) ?? "item " + c.Items[i]));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("x", "Delete carried item"), GUILayout.Width(24))) { c.Items.RemoveAt(i); EncounterEdited(); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            if (c.Items.Count < 9) { GUILayout.Label("Add an item it carries"); int item = RefEditor(CondKind.Item, -1, key + "i"); if (item > 0) c.Items.Add(item); }
            // The file counts the scripts from 1.
            int script = Mathf.Max(0, c.Script);
            Number("Script, 0 for none", ref script);
            c.Script = script == 0 ? -1 : script;
            if (script > 0) Mini(protos != null && protos.ScriptName(script - 1) is string s ? "Script: " + s : "There is no script with this number.");
            else if (!c.Dead && c.Pid > 0) Mini("Without a script it may only stand there. The script of a similar critter in another group is a good start.");
            graphDirty = was;
            return c.Write() != before;
        }
    }
}
