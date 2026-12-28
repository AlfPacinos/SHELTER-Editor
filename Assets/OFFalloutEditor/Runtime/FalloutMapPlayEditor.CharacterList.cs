using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Characters screen, left side: first the characters the user worked on, then the ways to begin a new one.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawCharacterList()
        {
            GUILayout.Label("Your characters", accentStyle);
            float tall = Mathf.Clamp(Characters.Items.Count * 30f + 34f, 100f, UiHeight * 0.42f);
            chrListScroll = GUILayout.BeginScrollView(chrListScroll, GUILayout.Height(tall));
            if (chr != null && chrSaved == null) GUILayout.Label("> " + chr.Name + " (new)", accentStyle);
            foreach (CharacterProject c in Characters.Items)
                if (GUILayout.Button(Tip(c.Name, "Character row"), c == chrSaved ? accentStyleButton : GUI.skin.button) && c != chrSaved)
                {
                    ConfirmLose(chrDirty, "character has", () => EditCharacter(c));
                    GUIUtility.ExitGUI();
                }
            if (Characters.Items.Count == 0) Mini("None saved yet. What you save with Save character stands here, and you can change it any time.");
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
            GUI.enabled = chr != null;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Duplicate", "Duplicate character"), GUILayout.Width(92f))) { DuplicateCharacter(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Delete", "Delete character"))) { DeleteCharacter(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Save a copy...", "Copy character"))) { ExportCharacter(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Load a file...", "Load character"))) { LoadCharacterFile(); GUIUtility.ExitGUI(); }
            Section("Make a new one");
            DrawCharacterStarts();
        }

        private void DrawCharacterStarts()
        {
            if (GUILayout.Button(Tip("From a 3D model..."))) { NewCharacterFromModel(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From a ready person..."))) { NewCharacterFromPerson(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From the example body"))) { NewCharacterFromExample(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From sprite sheets..."))) { NewCharacterFromSheets(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("From FRM files..."))) { NewCharacterFromFrm(); GUIUtility.ExitGUI(); }
        }

        /// <summary>What the screen says while no character is open.</summary>
        private void DrawCharacterWelcome()
        {
            GUILayout.Label("Characters", accentStyle);
            Wrap(Characters.Items.Count > 0 ? "Click one of your characters on the left to go on with it, or make a new one."
                : "Make your own critter for the game. How do you want to begin?");
            GUILayout.Space(6);
            Wrap("From a 3D model: the editor makes all moves from a model of a person (.glb, .fbx or .obj).");
            Wrap("From a ready person: nine people come with the editor. The example body is a plain one.");
            Wrap("From sprite sheets: a PNG with the standing pose. Even a single picture is enough; the editor makes the other moves the game needs.");
            Wrap("From FRM files: a folder with ready pictures of a critter.");
        }

        private bool chrMarkPart;
        /// <summary>What the editor found or did, shown until another character is opened.</summary>
        private string chrSaid = "";
        private Vector2 chrMarkFrom, chrMarkTo;

        /// <summary>The buttons that let the editor look at the picture itself.</summary>
        private void DrawSheetFinder(CharacterSheet s)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Find rows and frames"))) { FindInSheet(s); GUIUtility.ExitGUI(); }
            bool mark = GUILayout.Toggle(chrMarkPart, Tip("Mark a part"), GUI.skin.button);
            if (mark != chrMarkPart) { chrMarkPart = mark; chrPickColour = false; chrMarkFrom = chrMarkTo = Vector2.zero; }
            GUILayout.EndHorizontal();
            if (s.PartW > 0 && GUILayout.Button(Tip("Use the whole picture"))) { s.PartX = s.PartY = s.PartW = s.PartH = 0; FindInSheet(s); GUIUtility.ExitGUI(); }
            if (chrSaid.Length > 0) Mini(chrSaid);
        }

        private void FindInSheet(CharacterSheet s)
        {
            SheetPicture p = PictureOf(s.Picture);
            if (p == null) return;
            int frames = s.Frames;
            CharacterSource.LookAt(s, p);
            if (s.Frames != frames || s.Action >= s.Frames) CharacterSource.SetTime(s);
            Cutter.GuessFoot(s, p);
            SayWhatWasFound(s);
        }

        private void SayWhatWasFound(CharacterSheet s)
        {
            int rows = s.RowOf.Distinct().Count();
            chrSaid = rows == 1 ? "Found one direction with " + s.Frames + (s.Frames == 1 ? " frame" : " frames") + ". It is shown for all six sides."
                : "Found " + rows + " directions with " + s.Frames + (s.Frames == 1 ? " frame" : " frames") + ". Check the boxes in the picture.";
        }

        /// <summary>Dragging a box over the picture: only what is inside belongs to this move. Places are pixels of the picture.</summary>
        private void MarkSheetPart(CharacterSheet s, Rect r, float scale, Texture2D tex)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(9321, FocusType.Passive, r);
            Vector2 at = (e.mousePosition - r.position) / scale;
            at = new Vector2(Mathf.Clamp(at.x, 0, tex.width), Mathf.Clamp(at.y, 0, tex.height));
            if (e.type == EventType.MouseDown && e.button == 0
                && r.Contains(e.mousePosition)) { GUIUtility.hotControl = id; chrMarkFrom = chrMarkTo = at; e.Use(); }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id) { chrMarkTo = at; e.Use(); }
            else if (e.rawType == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
                Vector2 low = Vector2.Min(chrMarkFrom, chrMarkTo), size = Vector2.Max(chrMarkFrom, chrMarkTo) - low;
                chrMarkFrom = chrMarkTo = Vector2.zero;
                if (size.x < 8 || size.y < 8) return;
                s.PartX = Mathf.FloorToInt(low.x);
                s.PartY = Mathf.FloorToInt(low.y);
                s.PartW = Mathf.Min(tex.width - s.PartX, Mathf.CeilToInt(size.x));
                s.PartH = Mathf.Min(tex.height - s.PartY, Mathf.CeilToInt(size.y));
                chrMarkPart = false;
                FindInSheet(s);
            }
            if (e.type != EventType.Repaint || chrMarkFrom == chrMarkTo) return;
            Vector2 a = Vector2.Min(chrMarkFrom, chrMarkTo) * scale + r.position, b = Vector2.Max(chrMarkFrom, chrMarkTo) * scale + r.position;
            Outline(new Rect(a.x, a.y, b.x - a.x, b.y - a.y), Color.white);
        }
    }
}
