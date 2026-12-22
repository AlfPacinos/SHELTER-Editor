using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Cave modules screen: every piece Generate cave can use, with a picture. Edit, copy, hide or restore them, or make new ones.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool caveModulesOpen;
        private CaveModuleLibrary moduleLibrary;
        private int moduleFilter;
        private Vector2 moduleScroll, modulePanelScroll;
        private CaveModules.Module selectedModule;
        private readonly Dictionary<CaveModules.Module, Texture2D> modulePictures = new Dictionary<CaveModules.Module, Texture2D>();
        private static readonly string[] ModuleFilters = { "All", "Rooms", "Tunnels", "Dead ends", "Junctions", "Mine", "Hidden" };

        /// <summary>Modules hold tile and prototype numbers of one game, so each game folder has its own library.</summary>
        private string ModuleFolder()
        {
            string path = Path.GetFullPath(gameFolder).TrimEnd('\\', '/').ToLowerInvariant();
            uint hash = 2166136261;
            foreach (char c in path) hash = unchecked((hash ^ c) * 16777619);
            string name = new string(Path.GetFileName(path).Where(c => char.IsLetterOrDigit(c)).ToArray());
            return Path.Combine(Application.persistentDataPath, "CaveModules", name + "_" + hash.ToString("x8"));
        }

        private CaveBrush.Style SelectedCaveStyle()
        {
            if (caveBrushData == null || caveBrushData.Styles.Count == 0) return null;
            return caveBrushData.Styles[Mathf.Clamp(caveStyleIndex, 0, caveBrushData.Styles.Count - 1)];
        }

        /// <summary>The modules of the style picked, with the user's changes. Null when no game caves are loaded.</summary>
        private CaveGenerator.Kit CaveKit()
        {
            CaveBrush.Style style = SelectedCaveStyle();
            if (style == null) return null;
            if (moduleLibrary == null) moduleLibrary = CaveModuleLibrary.Load(ModuleFolder(), SubtypeResolver);
            if (!caveKits.TryGetValue(style, out CaveGenerator.Kit kit)) caveKits[style] = kit = CaveGenerator.PrepareModules(caveBrushData, style, protos, moduleLibrary);
            return kit;
        }

        private void ResetCaveModules()
        {
            moduleLibrary = null;
            ModulesChanged();
        }

        private void ModulesChanged()
        {
            caveKits.Clear();
            selectedModule = null;
            // Pieces of the originals stay the same objects while their pictures stay right; edited ones are read again.
            foreach (CaveModules.Module m in modulePictures.Keys.Where(m => m.Entry != null || moduleLibrary == null).ToList())
            {
                if (modulePictures[m] != null) Destroy(modulePictures[m]);
                modulePictures.Remove(m);
            }
        }

        private bool ShowsModule(CaveModules.Module m)
        {
            int sides = Enumerable.Range(0, 4).Count(m.Open);
            switch (moduleFilter)
            {
                case 1: return m.Corners != 0;
                case 2: return m.Corners == 0 && sides == 2;
                case 3: return m.Corners == 0 && sides == 1;
                case 4: return m.Corners == 0 && sides > 2;
                case 5: return m.Entry != null;
                case 6: return m.Hidden;
                default: return true;
            }
        }

        private void DrawCaveModules()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Back to planner"))) { caveModulesOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Show", miniStyle);
            int filter = GUILayout.Toolbar(moduleFilter, UiTips.Tips(ModuleFilters, "Modules:"));
            if (filter != moduleFilter) { moduleFilter = filter; moduleScroll = Vector2.zero; }
            GUILayout.FlexibleSpace();
            CaveGenerator.Kit kit = CaveKit();
            GUI.enabled = kit != null;
            if (GUILayout.Button(Tip("New module"), accentStyleButton)) StartModuleEdit(CaveModuleLibrary.Blank(kit), new CaveModuleLibrary.Entry { Family = kit.Style.Family }, "new module");
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = Mathf.Clamp(UiWidth * 0.28f, 280f, 420f);
            var view = new Rect(0, top, UiWidth - sideW - 4f, UiHeight - top);
            DrawRect(view, new Color(0.05f, 0.05f, 0.06f));
            if (kit != null) DrawModuleGrid(view, kit, kit.AllModules.Where(ShowsModule).OrderBy(m => m.Entry == null).ThenBy(m => !kit.IsOwn(m)).ThenBy(m => m.Sides).ToList());
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, UiHeight - top), panelStyle);
            modulePanelScroll = GUILayout.BeginScrollView(modulePanelScroll);
            DrawModulePanel(kit);
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawModuleGrid(Rect view, CaveGenerator.Kit kit, List<CaveModules.Module> list)
        {
            const float w = 168f, h = 153f, pictureH = 112f;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((view.width - 24f) / w));
            var inner = new Rect(0, 0, view.width - 20f, Mathf.CeilToInt(list.Count / (float)perRow) * h + 8f);
            moduleScroll = GUI.BeginScrollView(view, moduleScroll, inner);
            // Two new pictures a frame, so opening the screen never stops the editor.
            int budget = 2;
            for (int i = Mathf.Max(0, Mathf.FloorToInt(moduleScroll.y / h)) * perRow; i < list.Count; i++)
            {
                var cell = new Rect(8f + i % perRow * w, 6f + i / perRow * h, w - 8f, h - 8f);
                if (cell.y > moduleScroll.y + view.height) break;
                CaveModules.Module m = list[i];
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && cell.Contains(Event.current.mousePosition))
                {
                    selectedModule = m;
                    if (Event.current.clickCount == 2) { Event.current.Use(); EditModule(kit, m); GUIUtility.ExitGUI(); }
                    Event.current.Use();
                }
                if (Event.current.type != EventType.Repaint) continue;
                DrawRect(cell, m == selectedModule ? ThemeAccent : new Color(0.13f, 0.12f, 0.11f));
                if (m == selectedModule) DrawRect(new Rect(cell.x + 2f, cell.y + 2f, cell.width - 4f, cell.height - 4f), new Color(0.13f, 0.12f, 0.11f));
                Texture2D picture = ModulePicture(kit, m, ref budget);
                if (picture != null)
                {
                    Color old = GUI.color;
                    if (m.Hidden) GUI.color = new Color(1f, 1f, 1f, 0.3f);
                    GUI.DrawTexture(new Rect(cell.x + 2f, cell.y + 2f, cell.width - 4f, pictureH), picture, ScaleMode.ScaleToFit);
                    GUI.color = old;
                }
                GUI.Label(cell, Tip("", "Module picture"), GUIStyle.none);
                GUI.Label(new Rect(cell.x + 4f, cell.y + pictureH + 2f, cell.width - 8f, 31f), (m.Entry != null ? "* " : "") + CaveModules.Describe(m) + (m.Hidden ? " (hidden)" : ""), miniStyle);
            }
            GUI.EndScrollView();
        }

        private Texture2D ModulePicture(CaveGenerator.Kit kit, CaveModules.Module m, ref int budget)
        {
            if (modulePictures.TryGetValue(m, out Texture2D cached)) return cached;
            if (budget <= 0 || canvas.Art == null) return null;
            budget--;
            return modulePictures[m] = MapPreview.Render(CaveModuleLibrary.ToMap(kit, m, protos), canvas.Art, 240, 168);
        }

        private void DrawModulePanel(CaveGenerator.Kit kit)
        {
            Section("Cave style");
            if (kit == null) { Wrap("Load the game folder: the modules are cut from the game's own cave maps."); return; }
            int style = Pick("modulestyle", Mathf.Clamp(caveStyleIndex, 0, caveBrushData.Styles.Count - 1), caveBrushData.Styles.Select(k => k.Label).ToArray(), 0);
            if (style != caveStyleIndex) { caveStyleIndex = style; selectedModule = null; moduleScroll = Vector2.zero; GUIUtility.ExitGUI(); }
            Wrap(kit.AllModules.Count + " modules, " + kit.AllModules.Count(m => m.Entry != null) + " of them yours, " + kit.AllModules.Count(m => m.Hidden) + " hidden.");
            if (!kit.UsesModules) Box("This cave art has too few shapes for modules (it needs 13 of the 15 ways to open), so Generate cave uses small blocks for this style. Add modules to change that.");
            foreach (string p in moduleLibrary.Problems) Box(p);
            Section("Selected module");
            CaveModules.Module m = selectedModule;
            if (m == null) Wrap("Click a module to select it. Double click to edit it.");
            else
            {
                Wrap(CaveModules.Describe(m) + ". " + Mathf.RoundToInt(m.Fill * 100f) + "% floor.");
                Wrap(m.Entry == null ? "Cut from " + m.Origin + "." : m.Origin.Length > 0 ? "Your version of the piece from " + m.Origin + "." : "Made by you.");
                if (GUILayout.Button(Tip("Edit module"), accentStyleButton)) { EditModule(kit, m); GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("Edit a copy"))) { StartModuleEdit(CaveModuleLibrary.ToMap(kit, m, protos), new CaveModuleLibrary.Entry { Family = kit.Style.Family }, "copy of a module"); GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip(m.Hidden ? "Use again" : "Do not use"))) { ChangeModules(() => moduleLibrary.SetHidden(m.Origin, kit.Style.Family, m.Entry ?? moduleLibrary.ForOrigin(m.Origin), !m.Hidden)); GUIUtility.ExitGUI(); }
                if (m.Entry != null && GUILayout.Button(Tip(m.Origin.Length > 0 ? "Restore original" : "Delete module")))
                    ShowConfirm(m.Origin.Length > 0 ? "Restore the original piece?" : "Delete this module?", "Your version of this module is deleted for good." + (m.Origin.Length > 0 ? " Generate cave uses the piece from " + m.Origin + " again." : "") + " Maps already made do not change.", () => ChangeModules(() => moduleLibrary.Delete(m.Entry)));
            }
            Section("How it works");
            Wrap("Modules are used when Cave walls is set to Cave modules in the planner. Generate cave then puts one module of 10 x 10 floor squares in every painted block of the grid: the one that opens towards the painted cells around it. A module is a tunnel, bend, junction, dead end or part of a room.");
            Wrap("Edit opens the module as a small map, with every tool of the editor. Modules marked * are yours. They are kept on this computer for this game folder; the game files never change.");
        }

        private void ChangeModules(Action change)
        {
            try { change(); }
            catch (Exception ex) { ShowMessage("Could not change the module", ex.Message); }
            ModulesChanged();
        }

        private void EditModule(CaveGenerator.Kit kit, CaveModules.Module m)
        {
            StartModuleEdit(CaveModuleLibrary.ToMap(kit, m, protos), m.Entry ?? moduleLibrary.ForOrigin(m.Origin) ?? new CaveModuleLibrary.Entry { Family = kit.Style.Family, Origin = m.Origin }, CaveModules.Describe(m));
        }
    }
}
