using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Critter check: all six facings of every move, and what to fix before the character goes into the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool chrCheckOpen;
        private string chrCheckCode = "aa";
        private int chrCheckFrame;
        private CritterCheck.Result chrCheckResult;
        private Vector2 chrCheckListScroll, chrCheckTextScroll;
        private readonly Dictionary<string, Texture2D> chrCheckTextures = new Dictionary<string, Texture2D>();

        private void OpenCharacterCheck()
        {
            if (chr == null || chrSet == null) return;
            DropCheckTextures();
            chrCheckResult = CritterCheck.Run(chr, chrSet);
            int likeArt = protos != null && protos.TryGet(chr.Like, out ProtoInfo like) ? like.Fid & 0xFFF : -1;
            int alias = CharacterImport.AliasLine(gameFs, likeArt);
            if (chr.BorrowFrom.Length > 0 && alias >= 0)
                chrCheckResult.Fallback = "Fallback critter in critters.lst: line " + alias + " (art of the critter it copies). Targeting body-part names also come from that number in combat.msg.";
            else if (chr.BorrowFrom.Length > 0)
                chrCheckResult.Fallback = "Choose the critter it copies (Fights and behaves like) to set the fallback critter in critters.lst.";
            chrCheckCode = "aa";
            chrCheckFrame = 0;
            chrCheckOpen = true;
        }

        private void CloseCharacterCheck()
        {
            chrCheckOpen = false;
            DropCheckTextures();
        }

        private void DropCheckTextures()
        {
            foreach (Texture2D t in chrCheckTextures.Values) if (t != null) DestroyImmediate(t);
            chrCheckTextures.Clear();
        }

        private Texture2D CheckTexture(FrmAnimation a, int dir, int frame)
        {
            if (a == null || a.Dirs[dir] == null || a.Count == 0) return null;
            int f = Mathf.Clamp(frame, 0, a.Dirs[dir].Length - 1);
            string key = chrCheckCode + ":" + dir + ":" + f;
            if (chrCheckTextures.TryGetValue(key, out Texture2D tex) && tex != null) return tex;
            tex = SpriteThumbnails.FromFrame(a.Dirs[dir][f], canvas.Art.PaletteArgb);
            if (tex != null) tex.filterMode = FilterMode.Point;
            return chrCheckTextures[key] = tex;
        }

        private void DrawCharacterCheck()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { CloseCharacterCheck(); e.Use(); return; }
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to character", "Check moves back"))) { CloseCharacterCheck(); GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Check moves: " + chr.Name, accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Check again", "Check moves again"))) { OpenCharacterCheck(); GUIUtility.ExitGUI(); }
            CritterCheck.Result r = chrCheckResult;
            GUILayout.Label(r.Errors + (r.Errors == 1 ? " fault, " : " faults, ") + r.Warnings + " to look at", r.Errors > 0 ? accentStyle : miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, listW = 230f;
            GUILayout.BeginArea(new Rect(0, top, listW, UiHeight - top), panelStyle);
            Mini("! wrong   ? look at it   - not there");
            chrCheckListScroll = GUILayout.BeginScrollView(chrCheckListScroll);
            foreach (string code in CritterCheck.Core.Concat(new[] { "ra", "rb", "rd" }))
            {
                CritterMove m = CritterCodes.Find(code);
                bool err = r.HasError(code), warn = r.HasWarn(code);
                string mark = err ? "!" : warn ? "?" : chrSet.Find(code) == null ? "-" : "ok";
                GUIContent row = Tip(mark + "  " + m.Name + " (" + code.ToUpperInvariant() + ")", "Check move row");
                if (GUILayout.Button(row, code == chrCheckCode ? accentStyleButton : GUI.skin.button, GUILayout.Height(22)))
                {
                    chrCheckCode = code;
                    chrCheckFrame = 0;
                    DropCheckTextures();
                    GUIUtility.ExitGUI();
                }
            }
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(listW + 6f, top, UiWidth - listW - 6f, UiHeight - top), panelStyle);
            chrCheckTextScroll = GUILayout.BeginScrollView(chrCheckTextScroll);
            FrmAnimation a = chrSet.Find(chrCheckCode);
            CritterMove move = CritterCodes.Find(chrCheckCode);
            string source = chrSet.Moves.TryGetValue(chrCheckCode, out CharacterSet.Move mm) ? mm.Source.ToString() : "Missing";
            if (a == null) Wrap(move.Name + " (" + chrCheckCode.ToUpperInvariant() + "): missing. Add a sprite sheet or FRM files for it on the character screen.");
            else
            {
                Bold(move.Name + " (" + chrCheckCode.ToUpperInvariant() + ")  " + source + "  " + a.Count + " frames, " + a.Fps + " per second");
                float cellW = Mathf.Max(120f, (UiWidth - listW - 40f) / 3f), cellH = 150f;
                int frame = Mathf.Clamp(chrCheckFrame, 0, Mathf.Max(0, a.Count - 1));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Frame -", "Check frame back"), GUILayout.Width(70f)))
                {
                    chrCheckFrame = (frame + a.Count - 1) % Mathf.Max(1, a.Count);
                    GUIUtility.ExitGUI();
                }
                GUILayout.Label("Frame " + (frame + 1) + " of " + a.Count + "   (all six facings)", miniStyle);
                if (GUILayout.Button(Tip("Frame +", "Check frame forward"), GUILayout.Width(70f))) { chrCheckFrame = (frame + 1) % Mathf.Max(1, a.Count); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                for (int row = 0; row < 2; row++)
                {
                    GUILayout.BeginHorizontal();
                    for (int col = 0; col < 3; col++)
                    {
                        int d = row * 3 + col;
                        Rect cell = GUILayoutUtility.GetRect(cellW, cellH, GUILayout.Width(cellW), GUILayout.Height(cellH));
                        if (Event.current.type == EventType.Repaint)
                        {
                            DrawRect(cell, new Color(0.05f, 0.05f, 0.06f));
                            Texture2D t = CheckTexture(a, d, frame);
                            if (t != null)
                            {
                                float scale = Mathf.Min(2f, Mathf.Min((cell.width - 10f) / t.width, (cell.height - 22f) / t.height));
                                float w = t.width * scale, h = t.height * scale;
                                GUI.DrawTexture(new Rect(cell.x + (cell.width - w) * 0.5f, cell.y + 4f + (cell.height - 24f - h) * 0.5f, w, h), t);
                            }
                            GUI.Label(new Rect(cell.x + 4f, cell.yMax - 19f, cell.width - 8f, 18f), SpriteSheet.DirectionNames[d], overlaySmallStyle);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.Space(8);
            Section("What to fix");
            if (r.Fallback.Length > 0) Wrap(r.Fallback);
            var mine = r.Lines.Where(l => l.Code == chrCheckCode).ToList();
            var rest = r.Lines.Where(l => l.Code != chrCheckCode).ToList();
            if (mine.Count == 0) Mini("No problems found for this move.");
            foreach (CritterCheckLine l in mine) Wrap((l.Error ? "Fault: " : l.Warn ? "Look at it: " : "") + l.Text);
            if (rest.Count > 0)
            {
                Section("Other moves (" + rest.Count + ")");
                foreach (CritterCheckLine l in rest.Take(80))
                    Wrap((l.Error ? "Fault: " : l.Warn ? "Look at it: " : "") + CritterCodes.Find(l.Code).Name + " (" + l.Code.ToUpperInvariant() + "): " + l.Text);
                if (rest.Count > 80) Mini("... and " + (rest.Count - 80) + " more.");
            }
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }
    }
}
