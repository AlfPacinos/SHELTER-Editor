using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The perk editor: opening, saving, undo, the bar and the list.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool perksOpen, perksDirty;
        private PerkBook perkBook;
        private int selPerk;
        private string perkSearch = "", perkTyping;
        private readonly SnapshotUndo<PerkBook> perkUndo = new SnapshotUndo<PerkBook>(b => b.Clone());
        private Vector2 perkListScroll, perkEditScroll;

        private void OpenPerks()
        {
            if (gameFs == null) { ShowMessage("Perks", "Load the game folder first: the rules of the perks come from the game."); return; }
            if (gameFs.IsFallout1) { ShowMessage("Perks", "Perks can be changed for Fallout 2 only: Fallout 1 has no file for them."); return; }
            try
            {
                if (perkBook == null) ReloadPerks();
                perksOpen = true;
            }
            catch (Exception ex) { ShowMessage("Could not read the perks", ex.Message); }
        }

        private void ReloadPerks()
        {
            perkBook = PerkBook.Load(gameFs);
            gameNames = GameNames.Load(gameFs);
            perkUndo.Clear();
            perksDirty = false;
            perkTyping = null;
            perkPicking = false;
            if (!perkBook.Ids().Contains(selPerk)) selPerk = 0;
        }

        private void ForgetPerks()
        {
            perkBook = null;
            perksOpen = perksDirty = perkPicking = false;
            perkUndo.Clear();
            DropPerkPictures();
        }

        /// <summary>Every change goes through here, so that it can be undone. Typing on in one box is one step.</summary>
        private void EditPerks(Action change, string typing = null)
        {
            if (typing == null || typing != perkTyping) perkUndo.Push(perkBook);
            perkTyping = typing;
            change();
            perksDirty = true;
        }

        private void UndoPerks(bool redo)
        {
            PerkBook back = redo ? perkUndo.Redo(perkBook) : perkUndo.Undo(perkBook);
            if (back == null) return;
            back.StandsLike(perkBook);
            perkBook = back;
            perksDirty = true;
            perkTyping = null;
            GUIUtility.keyboardControl = 0;
            if (!perkBook.Ids().Contains(selPerk)) selPerk = 0;
        }

        private void AddPerk(int like)
        {
            int made = -1;
            EditPerks(() => made = perkBook.Add(like));
            if (made < 0) { ShowMessage("No number is free", "The game knows new perks from 119 to 255, and all of them are used."); return; }
            SelectPerk(made);
        }

        private void SelectPerk(int id)
        {
            selPerk = id;
            perkTyping = null;
            perkPicking = false;
            openChoiceKey = null;
            GUIUtility.keyboardControl = 0;
            perkEditScroll = Vector2.zero;
        }

        private void AskSavePerks()
        {
            List<string> bad = perkBook.Problems(PerkPictures.Count);
            if (bad.Count > 0) { ShowMessage("Fix these first", string.Join("\n", bad.Take(20))); return; }
            if (perkBook.SwitchedOn) { SavePerks(false); return; }
            int waiting = PerkBook.Load(gameFs).ChangedCount;
            ShowConfirm("Let the game use your perks?", "This game does not read a perk file yet. OK writes " + perkBook.File + " and sets PerksFile in ddraw.ini to it. "
                + "The old copies of both files are kept as .bak." + (waiting > 0 ? "\n\nThe file that is there changes " + waiting + (waiting == 1 ? " perk" : " perks")
                + " already. Those changes begin to work too: they have a dot in the list." : ""), () => SavePerks(true));
        }

        private void SavePerks(bool switchOn)
        {
            try
            {
                perkBook.Save(switchOn);
                perksDirty = false;
                gameNames = GameNames.Load(gameFs);
                ShowMessage("Perks saved", "Wrote " + perkBook.FullPath + "." + (InProject ? "\n\nTo play it, copy the file into the folder of the game and set PerksFile="
                    + perkBook.File + " in its ddraw.ini, under [Misc]." : " Start a new game or load one to see them.")
                    + (perkBook.Ids().Any(PerkBook.IsNew) ? "\n\nNew perks need sfall. Fallout 2 CE shows only the changes to the perks of the game." : ""));
            }
            catch (Exception ex) { ShowMessage("Could not save the perks", ex.Message); }
        }

        private void DrawPerks()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0)
            {
                if (e.keyCode == KeyCode.Z) { UndoPerks(e.shift); e.Use(); }
                else if (e.keyCode == KeyCode.Y) { UndoPerks(true); e.Use(); }
            }
            DrawPerkBar();
            float top = TopBarHeight - 24f, listW = Mathf.Clamp(UiWidth * 0.26f, 260f, 380f), editW = UiWidth - listW - 4f;
            GUILayout.BeginArea(new Rect(0, top, listW, UiHeight - top));
            DrawPerkList();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(listW + 4f, top, editW, UiHeight - top));
            perkEditScroll = GUILayout.BeginScrollView(perkEditScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle,
                GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(Mathf.Min(editW - 34f, perkPicking ? editW : 820f)));
            fieldLabelWidth = 170f;
            if (perkPicking) DrawPerkPictures(editW - 40f); else DrawPerk(selPerk);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawPerkBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { if (perkPicking) perkPicking = false; else perksOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("New perk"))) { AddPerk(-1); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Copy as new perk"))) { AddPerk(selPerk); GUIUtility.ExitGUI(); }
            bool own = PerkBook.IsNew(selPerk);
            GUI.enabled = own || perkBook.Changed(selPerk);
            if (GUILayout.Button(own ? Tip("Delete perk") : Tip("Back to the original")))
            {
                int id = selPerk;
                EditPerks(() => perkBook.Remove(id));
                if (own) SelectPerk(0);
                GUIUtility.ExitGUI();
            }
            Divider();
            GUI.enabled = perkUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo"))) { UndoPerks(false); GUIUtility.ExitGUI(); }
            GUI.enabled = perkUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo"))) { UndoPerks(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Save perks"), accentStyleButton)) { AskSavePerks(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Reload"))) { ConfirmLose(perksDirty, "perks have", ReloadPerks); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            OneLine(perkBook.Ids().Count(PerkBook.IsNew) + " new, " + perkBook.ChangedCount + " changed" + (perksDirty ? ", unsaved" : ""), accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawPerkList()
        {
            perkListScroll = GUILayout.BeginScrollView(perkListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle,
                GUILayout.ExpandHeight(true));
            fieldLabelWidth = 90f;
            perkSearch = TextField("Find perk", perkSearch);
            string s = perkSearch.Trim();
            List<int> shown = perkBook.Ids().Where(i => s.Length == 0 || PerkLabel(i).IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (shown.Count == 0) Mini("No perk has this text.");
            foreach (var group in shown.GroupBy(i => PerkBook.IsNew(i) ? 0 : perkBook.FromTheGame(i) ? 2 : 1).OrderBy(g => g.Key))
            {
                GUILayout.Label(group.Key == 0 ? "New perks" : group.Key == 1 ? "Chosen at a new level" : "Given by the game", accentStyle);
                foreach (int id in group)
                    if (GUILayout.Button(Tip(PerkLabel(id), "Perk in the list"), id == selPerk ? accentStyleButton : GUI.skin.button)) { SelectPerk(id); GUIUtility.ExitGUI(); }
            }
            GUILayout.EndScrollView();
        }

        private string PerkLabel(int id)
        {
            string name = perkBook.Name(id);
            return (perkBook.Changed(id) ? "\u2022 " : "") + (name.Length > 0 ? name : "Perk " + id) + "   " + id;
        }
    }
}
