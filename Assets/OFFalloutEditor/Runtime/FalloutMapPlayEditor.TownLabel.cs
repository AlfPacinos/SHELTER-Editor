using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The name plate of a location: the list on the right of the world map in the game shows it, and a town without one has an empty line.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string LabelList = "art/intrface/intrface.lst", OwnLabel = "wml_";
        private WorldLocation labelFor;
        private string labelText = "", labelShown;
        private Texture2D labelNow, labelNew;
        private int labelsMade;

        private void DrawTownLabel(WorldLocation l)
        {
            if (labelFor != l) { labelFor = l; labelText = l.Name; labelShown = null; }
            labelText = TextField("Text on the label", labelText);
            string wrong = TownLabel.Problem(labelText);
            string key = l.TownmapLabelArt + "|" + (wrong == null ? TownLabel.Clean(labelText) : "");
            if (labelShown != key && Event.current.type == EventType.Repaint) MakeLabelPictures(l, wrong == null, key);
            if (l.TownmapLabelArt < 0) Mini("This location has no label: its line in the town list stays empty.");
            GUILayout.BeginHorizontal();
            LabelPicture("Now", labelNow);
            LabelPicture("New", wrong == null ? labelNew : null);
            GUILayout.EndHorizontal();
            if (wrong != null) Mini(wrong);
            GUI.enabled = wrong == null && gameFs != null;
            if (GUILayout.Button(Tip("Make label"))) { MakeTownLabel(l); GUI.enabled = true; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
        }

        private void LabelPicture(string title, Texture2D picture)
        {
            GUILayout.BeginVertical();
            GUILayout.Label(title, miniStyle);
            Rect at = GUILayoutUtility.GetRect(TownLabel.Width * 1.5f, TownLabel.Height * 1.5f, GUILayout.ExpandWidth(false));
            DrawRect(at, new Color(0f, 0f, 0f, 0.5f));
            if (picture != null) GUI.DrawTexture(at, picture);
            GUILayout.EndVertical();
        }

        private void MakeLabelPictures(WorldLocation l, bool good, string key)
        {
            labelShown = key;
            DropLabelPictures();
            if (canvas.Art == null || gameFs == null) return;
            byte[] frm = l.TownmapLabelArt < 0 ? null : LabelFile(l.TownmapLabelArt, out _);
            if (frm != null && FrmPicture.Problem(frm, false, out int w, out int h) == null) labelNow = LabelTexture(frm.Skip(0x4A)
                .Take(w * h).ToArray(), w, h);
            if (good) labelNew = LabelTexture(TownLabel.Draw(labelText, canvas.Art.PaletteArgb), TownLabel.Width, TownLabel.Height);
        }

        private Texture2D LabelTexture(byte[] pixels, int w, int h)
        {
            return SpriteThumbnails.FromFrame(new FrmFrame { Pixels = pixels, Width = w, Height = h }, canvas.Art.PaletteArgb);
        }

        private void DropLabelPictures()
        {
            if (labelNow != null) DestroyImmediate(labelNow);
            if (labelNew != null) DestroyImmediate(labelNew);
            labelNow = labelNew = null;
        }

        private byte[] LabelFile(int number, out string name)
        {
            byte[] list = gameFs.ReadFile(LabelList);
            string[] lines = list == null ? new string[0] : ProtoDatabase.SplitLines(list);
            name = number < lines.Length && number >= 0 ? lines[number].Trim().Split(' ', '\t', ',', ';')[0].ToLowerInvariant() : "";
            return name.Length == 0 ? null : gameFs.ReadFile("art/intrface/" + name);
        }

        /// <summary>A label made here before is drawn over; a label of the game is never changed, and a new one goes at the end of the list.</summary>
        private void MakeTownLabel(WorldLocation l)
        {
            try
            {
                byte[] frm = FrmPicture.Pack(TownLabel.Draw(labelText, canvas.Art.PaletteArgb), TownLabel.Width, TownLabel.Height, 0, 0, 0, 0);
                LabelFile(l.TownmapLabelArt, out string name);
                bool again = name.StartsWith(OwnLabel, StringComparison.Ordinal)
                    && worldLocations.Locations.Count(o => o.TownmapLabelArt == l.TownmapLabelArt) == 1;
                if (!again)
                {
                    byte[] list = gameFs.ReadFile(LabelList);
                    if (list == null) throw new FileNotFoundException("The game has no " + LabelList + ".");
                    string[] lines = ProtoDatabase.SplitLines(list);
                    if (lines.Length >= MapConstants.ArtLimit) throw new InvalidOperationException("The list of pictures is full.");
                    var used = new HashSet<string>(lines.Select(s => s.Trim().Split(' ', '\t', ',', ';')[0].ToLowerInvariant()));
                    int n = lines.Length;
                    while (used.Contains(name = OwnLabel + n.ToString("000") + ".frm") || gameFs.FileExists("art/intrface/" + name)) n++;
                    gameFs.NeedVisible(LabelList, "art/intrface/" + name);
                    GameList.Write(gameFs, "art/intrface/" + name, frm, false, false);
                    GameList.Append(gameFs, LabelList, new[] { name });
                    l.TownmapLabelArt = lines.Length;
                    worldDirty = true;
                }
                else GameList.Write(gameFs, "art/intrface/" + name, frm, true, false);
                labelShown = null;
                labelsMade++;
                statusMessage = "The label " + TownLabel.Clean(labelText) + " is in the game." + (again ? "" : " Click Save to game folder, so the location uses it.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                || ex is InvalidOperationException) { ShowMessage("The label was not made", ex.Message); }
        }
    }
}
