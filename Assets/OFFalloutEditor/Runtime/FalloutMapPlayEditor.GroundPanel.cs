using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Fill the ground panel, under the Ground tools of the Build tab.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool groundOpen, groundStale;
        private string groundName = "", groundMapSearch = "";
        private Vector2 groundMapScroll;

        private void DrawGroundPanel()
        {
            GUI.enabled = moduleEdit == null;
            if (GUILayout.Button(Tip(groundOpen ? "Close Fill the ground" : "Fill the ground...", "Fill the ground..."))) { groundOpen = !groundOpen; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (!groundOpen || moduleEdit != null) return;
            GUILayout.BeginVertical(panelStyle);
            GUILayout.Label("Fill the ground", accentStyle);
            Mini("(work in progress)");
            if (Names == null) Box("Load the game folder first: the grounds are made of the game's own tiles.");
            else
            {
                // A slider changes many times in one drag; the map follows when it is let go.
                if (groundStale && Event.current.type == EventType.Layout && GUIUtility.hotControl == 0) { groundStale = false; GroundChanged(); }
                DrawGroundTemplate();
                DrawGroundSettings();
                DrawGroundSave();
            }
            GUILayout.EndVertical();
        }

        /// <summary>The template list as the user sees it, with the pick each line stands for.</summary>
        private List<(string label, string pick)> GroundChoices()
        {
            var list = new List<(string label, string pick)> { ("Desert with rough patches", GroundDesert) };
            list.AddRange(GamePatterns.Select(p => (p.Name, GroundPattern + p.Name)));
            list.AddRange(OwnGrounds.Items.Select(g => ("* " + g.Name, GroundOwn + g.Name)));
            list.Add(("Copy the ground of a game map...", GroundOfMap));
            return list;
        }

        private void DrawGroundTemplate()
        {
            if (OwnGrounds.Problems.Count > 0) { ShowMessage("Some ground templates could not be read", string.Join("\n", OwnGrounds.Problems)); OwnGrounds.Problems.Clear(); }
            List<(string label, string pick)> choices = GroundChoices();
            int now = Mathf.Max(0, choices.FindIndex(c => c.pick == groundPick));
            GUILayout.Label(Tip("Ground template"));
            int at = Pick("groundtemplate", now, choices.Select(c => c.label).ToArray(), 0);
            if (at != now || groundPick != choices[at].pick)
            {
                groundPick = choices[at].pick;
                groundName = PickedGround != null ? PickedGround.Name : "";
                // A map has to be picked first; the last one picked is laid at once.
                groundStale = groundPick != GroundOfMap || groundSource != null;
                GUIUtility.ExitGUI();
            }
            if (groundPick == GroundDesert) Wrap("Desert sand with patches of stony ground, copied whole from the game's maps.");
            else if (groundPick == GroundOfMap) DrawGroundMaps();
            else if (groundPick.StartsWith(GroundPattern)) Wrap(GroundPatterns.About(groundPick.Substring(GroundPattern.Length)));
            else DrawOwnGround(PickedGround);
        }

        private void DrawOwnGround(SavedGround ground)
        {
            if (ground == null) return;
            GUILayout.BeginHorizontal();
            groundName = GUILayout.TextField(groundName ?? "", GUILayout.ExpandWidth(true));
            GUI.enabled = groundName.Trim().Length > 0 && groundName.Trim() != ground.Name;
            if (GUILayout.Button(Tip("Rename template"), GUILayout.ExpandWidth(false))) { RenameGround(ground, groundName); groundName = ground.Name; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Delete template"))) ShowConfirm("Delete the template?", "Delete " + ground.Name + "? Maps filled with it stay as they are.", () => DeleteGround(ground));
        }

        private void DrawGroundMaps()
        {
            Wrap("Only the floor is copied, each square in its own place.");
            groundMapSearch = TextField("Find map", groundMapSearch);
            string search = (groundMapSearch ?? "").Trim().ToUpperInvariant();
            groundMapScroll = GUILayout.BeginScrollView(groundMapScroll, GUILayout.Height(130));
            foreach (string name in gameMapNames.Where(n => n.ToUpperInvariant().Contains(search)))
            {
                if (!GUILayout.Button(name, name == groundSourceName ? accentStyleButton : GUI.skin.button)) continue;
                PickGroundMap(name);
                groundStale = groundSource != null;
                GUIUtility.ExitGUI();
            }
            GUILayout.EndScrollView();
            if (groundSource == null) return;
            float w = Mathf.Max(120f, sidePanelWidth - 66f);
            string picked = groundSourceName;
            DrawMapPreview("game:" + picked, () => gameFs.ReadMapForEdit(picked), w, w * 0.5f);
            int[] levels = groundSource.PresentElevations();
            if (levels.Length < 2) return;
            GUILayout.Label(Tip("Elevation to copy"));
            int level = levels[GUILayout.Toolbar(Mathf.Max(0, System.Array.IndexOf(levels, groundSourceLevel)), levels.Select(l => l.ToString()).ToArray())];
            if (level != groundSourceLevel) { groundSourceLevel = level; groundStale = true; }
        }

        private void DrawGroundSettings()
        {
            GUILayout.Space(4);
            bool desert = groundPick == GroundDesert;
            if (desert || (groundPick.StartsWith(GroundPattern) && GroundPatterns.IsMix(groundPick.Substring(GroundPattern.Length))))
            {
                int seed = IntField("Ground seed", groundSeed);
                if (GUILayout.Button(Tip("New seed"))) { seed = toolRandom.Next(1, 100000); GUIUtility.keyboardControl = 0; }
                if (seed != groundSeed) { groundSeed = seed; groundStale = true; }
            }
            if (desert)
            {
                int amount = IntSlider("Rough patches, %", groundAmount, 0, GroundFill.MaxAmount);
                if (amount != groundAmount) { groundAmount = amount; groundStale = true; }
            }
            bool only = GUILayout.Toggle(groundOnlyEmpty, Tip(" Only where there is no floor"));
            if (only != groundOnlyEmpty) { groundOnlyEmpty = only; groundStale = true; }
            GUI.enabled = !groundWaiting;
            if (GUILayout.Button(Tip("Fill"), accentStyleButton)) { groundStale = false; PressFillGround(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Wrap(groundWaiting ? "Reading the game's grounds..." : GroundLive ? "Change the settings and this fill changes too. Undo takes all of it back." : "Fills all of elevation " + activeElevation + ". Roofs, walls and objects stay.");
        }

        private void DrawGroundSave()
        {
            if (PickedGround != null) return;
            GUILayout.Space(6);
            Bold("Your own template");
            groundName = TextField("Template name", groundName);
            if (GUILayout.Button(Tip("Save this ground as a template"))) { SaveGround(groundName); groundName = PickedGround != null ? PickedGround.Name : groundName; GUIUtility.ExitGUI(); }
        }
    }
}
