using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Characters screen, middle part: who it is, whom it copies, and the list of its moves.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] CharacterSorts = { "Man", "Woman", "Creature" };
        /// <summary>What the chooser picks a critter for: "like", "borrow", or nothing.</summary>
        private string chrChoosing = "", chrFind = "";
        private Vector2 chrChooseScroll;
        private readonly HashSet<string> chrOpenGroups = new HashSet<string> { CritterCodes.Basic, CritterCodes.Useful };
        private string[] chrArtNames;
        private List<ProtoInfo> chrFound;
        private string chrFoundFor;

        /// <summary>File name of a critter's pictures, from its line in the game's list.</summary>
        private string CritterArtName(int fid)
        {
            if (chrArtNames == null) chrArtNames = ProtoDatabase.SplitLines(gameFs.ReadFile(CharacterImport.ArtList)).Select(l => l.Split(',')[0].Trim().ToLowerInvariant()).ToArray();
            int line = fid & 0xFFF;
            return line < chrArtNames.Length ? chrArtNames[line] : "";
        }

        private void DrawCharacterPanel()
        {
            chrScroll = GUILayout.BeginScrollView(chrScroll);
            if (chrProblems.Count > 0)
            {
                GUILayout.BeginVertical(boxStyle);
                GUILayout.Label("Not ready yet", accentStyle);
                foreach (string p in chrProblems.Take(6)) Wrap("- " + p);
                if (chrProblems.Count > 6) Mini("and " + (chrProblems.Count - 6) + " more.");
                GUILayout.EndVertical();
            }
            if (chr.Model.Model.Length > 0 && GUILayout.Button(Tip("Change the 3D model..."))) { OpenModel(); GUIUtility.ExitGUI(); }
            Section("Who it is");
            chr.Name = TextField("Character name", chr.Name);
            chr.Description = TextField("What you see", chr.Description);
            GUI.enabled = chrStanding == CharacterImport.Standing.New;
            int sort = GUILayout.SelectionGrid(chr.Sort, UiTips.Tips(CharacterSorts, "Character:"), 3);
            GUI.enabled = true;
            if (sort != chr.Sort) { chr.Sort = sort; chr.ArtName = CharacterProject.ArtNameFor(sort, ArtTail()); GUIUtility.ExitGUI(); }
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip("File name"), GUILayout.Width(fieldLabelWidth));
            GUI.enabled = chrStanding == CharacterImport.Standing.New;
            GUILayout.Label(CharacterProject.Prefixes[chr.Sort], boldStyle, GUILayout.Width(26f));
            string tail = CharacterProject.CleanTail(GUILayout.TextField(ArtTail(), 4, GUILayout.Width(70f)));
            chr.ArtName = CharacterProject.Prefixes[chr.Sort] + tail;
            GUI.enabled = true;
            if (chrStanding != CharacterImport.Standing.New) Mini("fixed: it is in the game");
            else if (GUILayout.Button(Tip("From its name"), GUILayout.Width(110f))) chr.ArtName = CharacterProject.ArtNameFor(chr.Sort, chr.Name);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            DrawCharacterSounds();

            Section("Fights and behaves like");
            DrawChosenCritter();
            chr.KeepScript = GUILayout.Toggle(chr.KeepScript, Tip("Keep its script too"));
            if (chrSet != null && !chrSet.HasWeapon) GUILayout.Label("It fights with bare hands: without weapon pictures the game does not let it take out a weapon.", miniWrap);

            Section("Moves");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Borrow from: " + (chr.BorrowFrom.Length > 0 ? chr.BorrowFrom : "nobody"));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Choose...", "Choose borrow"))) { chrChoosing = "borrow"; GUIUtility.ExitGUI(); }
            GUI.enabled = chr.BorrowFrom.Length > 0;
            if (GUILayout.Button(Tip("Borrow all missing"))) { BorrowMissing(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            foreach (string group in CritterCodes.Groups) DrawMoveGroup(group);
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
        }

        private string ArtTail() { return chr.ArtName.Length > 2 ? chr.ArtName.Substring(2) : ""; }

        private void DrawChosenCritter()
        {
            GUILayout.BeginHorizontal();
            Rect r = GUILayoutUtility.GetRect(60f, 70f, GUILayout.ExpandWidth(false));
            protos.TryGet(chr.Like, out ProtoInfo like);
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(r, new Color(1f, 1f, 1f, 0.06f));
                if (like != null) DrawSprite(r, thumbs.ForObject(canvas.Art, like.Fid, 2));
            }
            GUILayout.BeginVertical();
            GUILayout.Label(like == null ? "Nobody chosen yet." : like.Name, boldStyle);
            if (like != null) Mini(like.MaxHp + " hit points, " + like.MaxAp + " action points");
            if (GUILayout.Button(Tip("Choose...", "Choose like"), GUILayout.Width(100f))) { chrChoosing = "like"; GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void BorrowMissing()
        {
            foreach (CritterMove m in CritterCodes.All.Where(m => m.Group == CritterCodes.Basic || m.Group == CritterCodes.Useful))
                if (chr.Sheet(m.Code) == null && !chr.Files.Any(f => f.Name.StartsWith(m.Code)) && !chr.Borrowed.Contains(m.Code) && m.Code != "aa" && BorrowMove(m.Code) != null) chr.Borrowed.Add(m.Code);
        }

        private void DrawMoveGroup(string group)
        {
            List<CritterMove> moves = CritterCodes.All.Where(m => m.Group == group).ToList();
            bool open = chrOpenGroups.Contains(group);
            int yours = chrSet == null ? 0 : moves.Count(m => chrSet.Moves[m.Code].Source == MoveSource.Yours);
            if (GUILayout.Button(Tip((open ? "v  " : ">  ") + group + (yours > 0 ? "  (" + yours + " of " + moves.Count + " yours)" : ""), "Move group"), accentStyle))
            {
                if (!chrOpenGroups.Remove(group)) chrOpenGroups.Add(group);
                GUIUtility.ExitGUI();
            }
            if (!open || chrSet == null) return;
            foreach (CritterMove m in moves) DrawMoveRow(m);
            GUILayout.Space(4);
        }

        private void DrawMoveRow(CritterMove m)
        {
            CharacterSet.Move move = chrSet.Moves[m.Code];
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip(m.Name, "Move row"), chrCode == m.Code ? accentStyleButton : GUI.skin.button, GUILayout.Width(168f))) { ShowMove(m.Code); GUIUtility.ExitGUI(); }
            string state = move.Problem.Length > 0 ? "wrong" : move.Source == MoveSource.Yours ? "yours" : move.Source == MoveSource.Made ? "made" : move.Source == MoveSource.Borrowed ? "borrowed" : move.Source == MoveSource.Missing ? "MISSING" : "-";
            GUILayout.Label(Tip(state, "State:" + state), move.Problem.Length > 0 || move.Source == MoveSource.Missing ? accentStyle : miniStyle, GUILayout.Width(74f));
            if (GUILayout.Button(Tip("PNG..."), GUILayout.Width(52f))) { PickCharacterSheet(m.Code); GUIUtility.ExitGUI(); }
            if (move.Source == MoveSource.Yours) { if (GUILayout.Button(Tip("x", "Remove move"), GUILayout.Width(24f))) { CharacterSource.Remove(chr, m.Code); GUIUtility.ExitGUI(); } }
            else if (m.Code != "aa")
            {
                GUI.enabled = chr.BorrowFrom.Length > 0;
                bool on = chr.Borrowed.Contains(m.Code), now = GUILayout.Toggle(on, Tip("borrow"), GUILayout.Width(66f));
                if (now != on) { if (now) chr.Borrowed.Add(m.Code); else chr.Borrowed.Remove(m.Code); }
                GUI.enabled = true;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        /// <summary>"first" runs once a file is chosen, before its picture is taken in.</summary>
        private void PickCharacterSheet(string code, Action<string> first = null)
        {
            pickerExt = ".PNG";
            StartPicker(PickerMode.OpenFile, "Add a sprite sheet (PNG): " + CritterCodes.Find(code).Name, DefaultMapDir(), "", path =>
            {
                try
                {
                    byte[] png = File.ReadAllBytes(path);
                    SheetPicture.Decode(png);
                    first?.Invoke(path);
                    SayWhatWasFound(CharacterSource.AddSheet(chr, code, png, Path.GetFileName(path), Cutter));
                    PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                    ShowMove(code);
                }
                catch (Exception ex) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        /// <summary>All critters of the game with their picture: click one to copy its behaviour or borrow its pictures.</summary>
        private void DrawCritterChooser(float width)
        {
            bool borrow = chrChoosing == "borrow";
            Section(borrow ? "Borrow pictures from" : "Fights and behaves like");
            Wrap(borrow ? "The moves you choose show this critter for a moment, so take one of the same size and clothes." : "The new character gets a copy of its strength, skills, team and way to fight.");
            chrFind = TextField("Find critter", chrFind);
            string find = chrFind.Trim().ToLowerInvariant();
            if (chrFound == null || chrFoundFor != find)
            {
                chrFoundFor = find;
                chrFound = protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && (p.Name.ToLowerInvariant().Contains(find) || CritterArtName(p.Fid).Contains(find))).ToList();
                chrChooseScroll = Vector2.zero;
            }
            const float cellW = 92f, cellH = 104f;
            int cols = Mathf.Max(1, (int)(width / cellW)), rows = (chrFound.Count + cols - 1) / cols;
            Mini(chrFound.Count + " critters. Click one.");
            chrChooseScroll = GUILayout.BeginScrollView(chrChooseScroll);
            Rect all = GUILayoutUtility.GetRect(cols * cellW, rows * cellH, GUILayout.ExpandWidth(false));
            int first = Mathf.Max(0, (int)(chrChooseScroll.y / cellH) - 1), last = Mathf.Min(rows - 1, first + (int)(UiHeight / cellH) + 3);
            for (int i = first * cols; i < Mathf.Min(chrFound.Count, (last + 1) * cols); i++)
            {
                ProtoInfo p = chrFound[i];
                var r = new Rect(all.x + i % cols * cellW, all.y + i / cols * cellH, cellW - 4f, cellH - 4f);
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(r, r.Contains(Event.current.mousePosition) ? new Color(0.87f, 0.62f, 0.2f, 0.4f) : new Color(1f, 1f, 1f, 0.05f));
                    DrawSprite(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 22f), thumbs.ForObject(canvas.Art, p.Fid, 2));
                    GUI.Label(new Rect(r.x + 2f, r.yMax - 19f, r.width - 4f, 18f), p.Name, overlaySmallStyle);
                }
                if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !r.Contains(Event.current.mousePosition)) continue;
                if (borrow) chr.BorrowFrom = CritterArtName(p.Fid); else chr.Like = p.Pid;
                chrChoosing = "";
                GUIUtility.keyboardControl = 0;
                Event.current.Use();
                GUIUtility.ExitGUI();
            }
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
        }
    }
}
