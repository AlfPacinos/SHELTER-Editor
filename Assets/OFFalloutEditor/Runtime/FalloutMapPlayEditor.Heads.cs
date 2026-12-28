using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Picking a talking head: for a dialogue in the designer, and for a critter on the map through its script.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private TalkingHeads heads;
        private GameFileSystem headsFor;
        private readonly Dictionary<string, Texture2D> headPictures = new Dictionary<string, Texture2D>();
        private string headSearch = "", openHeadKey;
        private Vector2 headScroll;
        private int headBudget;
        private int critterHeadScript = -1, critterHead = -1, critterBackground = -1;
        private byte[] critterHeadData;
        private List<ScriptHead.Call> critterHeadCalls = new List<ScriptHead.Call>();

        private void LoadHeads()
        {
            if (headsFor == gameFs && heads != null) return;
            ForgetHeadPictures();
            heads = TalkingHeads.Load(gameFs);
            headsFor = gameFs;
            critterHeadScript = -1;
        }

        private void ForgetHeadPictures()
        {
            foreach (Texture2D t in headPictures.Values) if (t != null) Destroy(t);
            headPictures.Clear();
        }

        /// <summary>Head, background and the pictures to choose from. Returns true when something changed.</summary>
        private bool DrawHeadPicker(string key, ref int head, ref int background, bool pickBackground = true)
        {
            LoadHeads();
            if (Event.current.type == EventType.Repaint) headBudget = 4;
            int oldHead = head, oldBack = background;
            if (heads.Heads.Count == 0) { Mini("Load the game folder to pick a talking head."); return false; }
            TalkingHeads.Entry h = heads.Head(head), b = heads.Background(background);
            Mini(head < 0 ? "No talking head: the window shows the map." : h == null ? "Head " + head + " has no pictures in this game folder." : "Head " + head + " (" + h.Name + ")" + (b != null && pickBackground ? ", background " + b.Name : ""));
            if (h != null)
            {
                Rect big = GUILayoutUtility.GetRect(194f, 100f, GUILayout.ExpandWidth(false));
                DrawHeadPicture(big, head, background, 1);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Choose head..."))) openHeadKey = openHeadKey == key ? null : key;
            GUI.enabled = head >= 0;
            if (GUILayout.Button(Tip("No head"))) head = -1;
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Make one...", "Talking heads..."))) { OpenHeadScreen(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (pickBackground && head >= 0 && heads.Backgrounds.Count > 0)
            {
                GUILayout.Label("Background");
                int at = Mathf.Max(0, heads.Backgrounds.FindIndex(x => x.Index == oldBack));
                int picked = Pick(key + "back", at, heads.Backgrounds.Select(x => x.Name).ToArray(), 0);
                if (picked != at) background = heads.Backgrounds[picked].Index;
            }
            if (openHeadKey == key) DrawHeadGrid(ref head);
            return head != oldHead || background != oldBack;
        }

        private void DrawHeadGrid(ref int head)
        {
            headSearch = TextField("Find head", headSearch);
            string s = headSearch.Trim().ToLowerInvariant();
            List<TalkingHeads.Entry> shown = heads.Heads.Where(x => s.Length == 0 || x.Name.Contains(s) || x.Index.ToString() == s).ToList();
            if (shown.Count == 0) { Mini("No head has that name."); return; }
            const float w = 97f, tall = 50f, row = 72f;
            const int perRow = 3;
            headScroll = GUILayout.BeginScrollView(headScroll, GUILayout.Height(260f));
            for (int i = 0; i < shown.Count; i += perRow)
            {
                GUILayout.BeginHorizontal(GUILayout.Height(row));
                foreach (TalkingHeads.Entry x in shown.Skip(i).Take(perRow))
                {
                    Rect r = GUILayoutUtility.GetRect(w, row, GUILayout.Width(w), GUILayout.Height(row));
                    if (Event.current.type == EventType.Repaint && r.yMax > headScroll.y && r.y < headScroll.y + 260f)
                    {
                        if (x.Index == head) DrawRect(new Rect(r.x, r.y, w, tall + 4f), ThemeAccent);
                        DrawHeadPicture(new Rect(r.x + 2f, r.y + 2f, w - 4f, tall), x.Index, -1, 4);
                    }
                    GUI.Label(new Rect(r.x + 2f, r.y + tall + 2f, w - 4f, row - tall - 2f), x.Index + " " + x.Name, miniStyle);
                    GUI.Label(r, Tip("", "Head picture"), GUIStyle.none);
                    if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition)) { head = x.Index; Event.current.Use(); }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        /// <summary>A few new pictures per frame, so opening the list does not stop the editor.</summary>
        private void DrawHeadPicture(Rect r, int head, int background, int step)
        {
            if (Event.current.type != EventType.Repaint || canvas.Art == null) return;
            string key = head + "|" + background + "|" + step;
            if (!headPictures.TryGetValue(key, out Texture2D tex))
            {
                if (headBudget-- <= 0) return;
                headPictures[key] = tex = heads.Picture(canvas.Art, head, background, step);
            }
            if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
        }

        /// <summary>The head of the selected critter. It belongs to the script, so every NPC with that script gets it.</summary>
        private void DrawCritterHead(MapObject critter)
        {
            GUILayout.Space(6);
            Section("Talking head");
            string name = protos != null && critter.ScriptIndex >= 0 ? protos.ScriptName(critter.ScriptIndex) : null;
            if (name == null || gameFs == null) { Mini("Give this critter a script with a dialogue first."); return; }
            LoadHeads();
            if (DialogueNamed(critter.ScriptIndex, name)) DrawOpenDialogue(critter);
            if (critterHeadScript != critter.ScriptIndex) ReadCritterHead(critter.ScriptIndex, name);
            if (critterHeadCalls.Count == 0) { Mini(name + ".int does not open the dialogue window (the critter only floats text, or says nothing). Make it a dialogue in the dialogue designer; the head is chosen there."); return; }
            if (!critterHeadCalls.Any(c => c.HeadFixed)) { Mini(name + ".int picks the head itself while the game runs, so it cannot be changed here."); return; }
            ScriptHead.Call now = critterHeadCalls.First(c => c.HeadFixed);
            if (DrawHeadPicker("critter", ref critterHead, ref critterBackground) && critterHead >= 0 && heads.Background(critterBackground) == null) critterBackground = DefaultBackground();
            int sharing = map.AllTopLevelObjects().Count(o => o.ScriptIndex == critter.ScriptIndex && o.ObjectType == ObjectType.Critter);
            Mini("The head belongs to the script " + name + ": every NPC that uses it gets it (" + sharing + " on this map).");
            GUI.enabled = critterHead != now.Head || (critterHead >= 0 && critterBackground != now.Background);
            if (GUILayout.Button(Tip("Save head to the script")))
            {
                string path = Path.Combine(gameFs.WriteFolder, "scripts", name + ".int");
                if (OpenMod != null) try { gameFs.NeedVisible("scripts/" + name + ".int"); } catch (IOException ex) { ShowMessage("Not saved", ex.Message); return; }
                ShowConfirm("Change the talking head?", "This writes " + path + "." + (File.Exists(path) ? " The file that is there is kept as .bak, .bak.2 and so on (up to 5 copies)." : " The original in the game's archives stays as it is; delete this file to go back to it."), () => SaveCritterHead(name, path));
            }
            GUI.enabled = true;
        }

        private int DefaultBackground() { return heads.Backgrounds.Count > 1 ? heads.Backgrounds[1].Index : heads.Backgrounds.Count > 0 ? heads.Backgrounds[0].Index : -1; }

        private void ReadCritterHead(int script, string name)
        {
            critterHeadScript = script;
            critterHeadData = gameFs.ReadFile("scripts/" + name + ".int");
            critterHeadCalls = ScriptHead.Find(critterHeadData);
            ScriptHead.Call c = critterHeadCalls.FirstOrDefault(x => x.HeadFixed);
            critterHead = c != null ? c.Head : -1;
            critterBackground = c != null ? c.Background : -1;
        }

        private void SaveCritterHead(string name, string path)
        {
            try
            {
                byte[] changed = ScriptHead.Set(critterHeadData, critterHead, critterHead < 0 ? -1 : critterBackground);
                if (changed == null) return;
                SafeFile.Write(path, changed, true);
                byte[] used = gameFs.ReadFile("scripts/" + name + ".int");
                critterHeadScript = -1;
                if (used == null || !used.SequenceEqual(changed)) ShowMessage("A mod has its own copy", "The file was written, but a mod's own " + name + ".int comes first in this game folder, so the game does not use the new one.");
                else statusMessage = "Talking head saved in " + path + ".";
            }
            catch (Exception ex) { ShowMessage("Could not save the talking head", ex.Message); }
        }
    }
}
