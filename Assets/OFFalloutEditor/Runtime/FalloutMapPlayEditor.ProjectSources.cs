using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The list of source folders of a project: order, on and off, and which kinds of files each one gives.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly Dictionary<string, string> sourceKinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private List<string> draggedSources;
        private int draggedSourceIndex = -1;

        private void DrawAddSource(List<string> sources)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Add source folder..."), GUILayout.Width(170)))
                StartPicker(PickerMode.GameFolder, "Choose a source folder: a game, a mod, or loose files of a mod", "", "", folder => AddSource(sources, folder));
            // An open project is no source itself: it has no game files of its own.
            if (gameFs != null && gameFs.HasMaster && !ProjectFile.IsProjectFolder(gameFs.GameRoot)
                && GUILayout.Button(Tip("Add current game folder"), GUILayout.Width(200))) { AddSource(sources, gameFs.GameRoot); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
        }

        private void AddSource(List<string> sources, string folder)
        {
            string root = GameFolder.Meant(folder, true, out string problem);
            if (root == null) { ShowMessage("No source folder", problem); return; }
            sourceKinds.Remove(root);
            if (sources.Any(s => GameFileSystem.SameFolder(s, root))) { ShowMessage("Already in the list", root + " is one of the sources."); return; }
            sources.Add(root);
            List<string> order = ProjectOrder.Repaired(sources);
            sources.Clear();
            sources.AddRange(order);
            if (!sources.Any(GameFolder.Holds) && AskModGame(root, (mod, game) => { if (!sources.Contains(game)) sources.Add(game); })) return;
            if (!GameFileSystem.SameFolder(root, folder)) ShowMessage("Source added", "The game of the folder you chose lies here, so this one was added:\n\n" + root);
            else if (!GameFolder.Holds(root) && !sources.Any(GameFolder.Holds))
                ShowMessage("Source added", "This folder holds the loose files of a mod, without a game. Add the folder of its game as well, below it in the list.");
        }

        private void DrawSourceList(List<string> sources, HashSet<string> disabled, Dictionary<string, string> filters, ref string search, List<string> removed)
        {
            if (sources.Count == 0) Mini("No source folders yet.");
            if (sources.Count > 3) search = TextField("Search sources", search); else search = "";
            string query = search.Trim();
            GUILayout.BeginHorizontal();
            if (sources.Count > 1 && GUILayout.Button(Tip("Enable all"), GUILayout.Width(100))) { disabled.Clear(); GUIUtility.ExitGUI(); }
            if (sources.Count > 1 && GUILayout.Button(Tip("Disable all"), GUILayout.Width(100))) { disabled.UnionWith(sources); GUIUtility.ExitGUI(); }
            if (disabled.Count > 0 && GUILayout.Button(Tip("Remove disabled"), GUILayout.Width(130)))
            {
                removed.AddRange(sources.Where(disabled.Contains));
                sources.RemoveAll(disabled.Contains);
                disabled.Clear();
                GUIUtility.ExitGUI();
            }
            if (removed.Count > 0 && GUILayout.Button(Tip("Undo remove"), GUILayout.Width(110)))
            {
                AddBack(sources, removed);
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();

            var rows = new List<(int index, Rect rect)>();
            for (int i = 0; i < sources.Count; i++)
            {
                if (query.Length > 0 && sources[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                DrawSourceRow(sources, i, disabled, filters, removed);
                rows.Add((i, GUILayoutUtility.GetLastRect()));
            }
            DragSources(sources, rows);
        }

        private static void AddBack(List<string> sources, List<string> removed)
        {
            string last = removed[removed.Count - 1];
            removed.RemoveAt(removed.Count - 1);
            if (!sources.Contains(last, StringComparer.OrdinalIgnoreCase)) sources.Add(last);
        }

        private void DrawSourceRow(List<string> sources, int i, HashSet<string> disabled, Dictionary<string, string> filters, List<string> removed)
        {
            string src = sources[i];
            string kind = SourceKind(src);
            bool off = disabled.Contains(src);
            Color plain = GUI.color;
            if (off) GUI.color = new Color(0.65f, 0.65f, 0.65f);
            else if (kind == "missing") GUI.color = new Color(1f, 0.45f, 0.45f);
            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            bool on = GUILayout.Toggle(!off, Tip(" " + (i + 1) + ".", "Source on"), GUILayout.Width(52));
            if (on == off) { if (on) disabled.Remove(src); else disabled.Add(src); }
            GUILayout.Label((draggedSources == sources && draggedSourceIndex == i ? ">> " : "") + src + "   (" + kind + ")", wrapStyle);
            GUI.enabled = i > 0;
            if (GUILayout.Button(Tip("Top", "Top:source"), GUILayout.Width(46))) { MoveProjectSource(sources, i, 0); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Up", "Up:source"), GUILayout.Width(42))) { MoveProjectSource(sources, i, i - 1); GUIUtility.ExitGUI(); }
            GUI.enabled = i < sources.Count - 1;
            if (GUILayout.Button(Tip("Down"), GUILayout.Width(54))) { MoveProjectSource(sources, i, i + 1); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Bottom"), GUILayout.Width(64))) { MoveProjectSource(sources, i, sources.Count - 1); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Remove", "Remove source"), GUILayout.Width(68)))
            {
                removed.Add(src);
                sources.RemoveAt(i);
                disabled.Remove(src);
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Gives:", miniStyle, GUILayout.Width(52));
            filters.TryGetValue(src, out string filter);
            HashSet<string> allowed = ProjectFile.Allowed(filter);
            foreach (string category in ProjectFile.Categories)
            {
                bool has = allowed.Contains(category);
                if (GUILayout.Toggle(has, Tip(" " + category, "Source gives")) == has) continue;
                if (has) allowed.Remove(category); else allowed.Add(category);
                string text = ProjectFile.FilterText(allowed);
                if (text.Length == 0) filters.Remove(src); else filters[src] = text;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUI.color = plain;
        }

        /// <summary>Drag a row onto another one to put it there. The buttons of a row take their own clicks first.</summary>
        private void DragSources(List<string> sources, List<(int index, Rect rect)> rows)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                foreach (var row in rows)
                    if (row.rect.Contains(e.mousePosition)) { draggedSources = sources; draggedSourceIndex = row.index; e.Use(); return; }
            }
            else if (e.type == EventType.MouseUp && draggedSources == sources)
            {
                int from = draggedSourceIndex;
                draggedSources = null;
                draggedSourceIndex = -1;
                foreach (var row in rows)
                    if (row.rect.Contains(e.mousePosition) && row.index != from) { MoveProjectSource(sources, from, row.index); e.Use(); return; }
            }
        }

        /// <summary>Which game a source folder holds. Looked up once per folder, not in every frame.</summary>
        private string SourceKind(string folder)
        {
            if (sourceKinds.TryGetValue(folder, out string kind)) return kind;
            return sourceKinds[folder] = GameFolder.KindOf(folder);
        }
    }
}
