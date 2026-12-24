using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Fix-Boy recipes: opening, saving, undo and the bar. The screen exists only when the game has the Fix-Boy.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool fixboyOpen, fixDirty;
        private FixboyBook fixBook;
        private int selRecipe = -1;
        private string fixSearch = "", fixAdd, fixTyping;
        private SnapshotUndo<FixboyBook> fixUndo = new SnapshotUndo<FixboyBook>(b => b.Clone());
        private Vector2 fixListScroll, fixEditScroll;
        private GameFileSystem fixAsked;
        private bool fixInstalled;

        /// <summary>Asked for on every frame, so the file is read once for each game folder.</summary>
        private bool FixboyInstalled
        {
            get
            {
                if (fixAsked != gameFs) { fixAsked = gameFs; fixInstalled = FixboyBook.Installed(gameFs); }
                return fixInstalled;
            }
        }

        private FixboyRecipe Recipe { get { return fixBook != null && selRecipe >= 0 && selRecipe < fixBook.Recipes.Count ? fixBook.Recipes[selRecipe] : null; } }

        private void DrawFixboyButton()
        {
            if (FixboyInstalled && GUILayout.Button(Tip("Fix-Boy recipes..."), GUILayout.Height(26))) { OpenFixboy(); GUIUtility.ExitGUI(); }
        }

        private void OpenFixboy()
        {
            try
            {
                if (fixBook == null) ReloadFixboy();
                fixboyOpen = true;
            }
            catch (Exception ex) { ShowMessage("Could not read the recipes", ex.Message); }
        }

        private void ReloadFixboy()
        {
            fixBook = FixboyBook.Load(gameFs);
            fixUndo.Clear();
            fixDirty = false;
            fixAdd = fixTyping = null;
            selRecipe = Mathf.Clamp(selRecipe, -1, fixBook.Recipes.Count - 1);
        }

        /// <summary>Every change goes through here, so that it can be undone. Typing on in one box is one step.</summary>
        private void EditFixboy(Action change, string typing = null)
        {
            if (typing == null || typing != fixTyping) fixUndo.Push(fixBook);
            fixTyping = typing;
            change();
            fixDirty = true;
        }

        private void UndoFixboy(bool redo)
        {
            FixboyBook back = redo ? fixUndo.Redo(fixBook) : fixUndo.Undo(fixBook);
            if (back == null) return;
            fixBook = back;
            fixDirty = true;
            fixAdd = fixTyping = null;
            GUIUtility.keyboardControl = 0;
            selRecipe = Mathf.Clamp(selRecipe, -1, fixBook.Recipes.Count - 1);
        }

        private string ItemNameOf(int pid) { return protos != null && PidUtil.TypeOf(pid) == (int)ObjectType.Item && protos.TryGet(pid, out ProtoInfo p) ? p.Name : null; }

        private List<string> NewFixboyProblems() { return fixBook.Validate(ItemNameOf).Except(FixboyBook.Load(gameFs).Validate(ItemNameOf)).ToList(); }

        private void SaveFixboy()
        {
            try
            {
                List<string> issues = NewFixboyProblems();
                if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues.Take(20))); return; }
                GameList.Write(gameFs, FixboyBook.File, fixBook.Write(), true, false);
                fixDirty = false;
                ShowMessage("Recipes saved", "Wrote " + GameList.PathOf(gameFs, FixboyBook.File) + ". A file that was already there is kept as .bak, .bak.2 and so on (up to 5 copies).\nThe game reads the recipes when it loads a saved game or starts a new one.");
            }
            catch (Exception ex) { ShowMessage("Could not save the recipes", ex.Message); }
        }

        private void DrawFixboy()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0)
            {
                if (e.keyCode == KeyCode.Z) { UndoFixboy(e.shift); e.Use(); }
                else if (e.keyCode == KeyCode.Y) { UndoFixboy(true); e.Use(); }
            }
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { fixboyOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("New recipe"))) { int category = Recipe != null ? Recipe.Number("category") : 1; AddRecipe(null, category); GUIUtility.ExitGUI(); }
            GUI.enabled = Recipe != null;
            if (GUILayout.Button(Tip("Duplicate recipe"))) { AddRecipe(Recipe, 0); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Delete recipe"))) { FixboyRecipe r = Recipe; EditFixboy(() => fixBook.Remove(r)); selRecipe = -1; GUIUtility.ExitGUI(); }
            GUI.enabled = fixUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo"))) { UndoFixboy(false); GUIUtility.ExitGUI(); }
            GUI.enabled = fixUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo"))) { UndoFixboy(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Save recipes"))) SaveFixboy();
            if (GUILayout.Button(Tip("Reload"))) ConfirmLose(fixDirty, "recipes have", ReloadFixboy);
            GUILayout.FlexibleSpace();
            OneLine(fixBook.Recipes.Count + " recipes" + (fixDirty ? ", unsaved" : ""), accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, listW = Mathf.Clamp(UiWidth * 0.34f, 280f, 460f), editW = UiWidth - listW - 4f;
            GUILayout.BeginArea(new Rect(0, top, listW, UiHeight - top));
            DrawRecipeList();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(listW + 4f, top, editW, UiHeight - top));
            fixEditScroll = GUILayout.BeginScrollView(fixEditScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(Mathf.Min(editW - 34f, 760f)));
            fieldLabelWidth = 170f;
            if (Recipe == null) DrawFixboyIntro(); else DrawRecipe(Recipe);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void AddRecipe(FixboyRecipe from, int category)
        {
            FixboyRecipe made = null;
            EditFixboy(() => made = fixBook.Add(from, category));
            selRecipe = fixBook.Recipes.IndexOf(made);
            fixAdd = null;
            fixEditScroll = Vector2.zero;
        }
    }
}
