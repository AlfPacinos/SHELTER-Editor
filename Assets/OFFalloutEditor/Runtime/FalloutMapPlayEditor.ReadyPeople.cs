using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Where a 3D model comes from, for critters and for talking heads: a file, or one of the people the editor brings along.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Texture2D readyFaces;
        /// <summary>What to do with the person that is chosen; null while the list is closed.</summary>
        private Action<int> readyTake;

        private void ChooseReadyPerson(Action<int> take)
        {
            readyTake = take;
        }

        private void CloseReadyPeople()
        {
            readyTake = null;
            if (readyFaces != null) DestroyImmediate(readyFaces);
            readyFaces = null;
        }

        /// <summary>The faces to choose from, in place of the settings.</summary>
        private void DrawReadyPeople(Rect area)
        {
            GUILayout.BeginArea(area, panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Click a person", accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Cancel", "Cancel person"))) { CloseReadyPeople(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            DrawReadyFaces(area.width - 24f, area.height - 74f, i => { Action<int> take = readyTake; CloseReadyPeople(); take(i); });
            KeepTip(); GUILayout.EndArea();
        }

        /// <summary>The practice models on a start page: click one, or save them all as files.</summary>
        private void DrawPracticeModels(float across, float tall, Action<int> take)
        {
            Section("3D models to practise with");
            Wrap("Click a person to begin with it. No file is needed.");
            DrawReadyFaces(across, tall, take);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Save these models as files..."), GUILayout.ExpandWidth(false))) { SavePracticeModels(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void SavePracticeModels()
        {
            StartPicker(PickerMode.GameFolder, "Choose where to put the practice models", DefaultMapDir(), "", folder =>
            {
                try
                {
                    string at = ReadyPeople.SaveAll(folder, out int written);
                    PlayerPrefs.SetString(PrefLastDir, at);
                    ShowMessage("Practice models saved", (written == 0 ? "All of them were there already: " : "Wrote " + written + " models (.glb) to ") + at
                        + ".\n\nOpen one with From a 3D model..., or change it in Blender first.");
                }
                catch (Exception ex) { ShowMessage("Could not save the models", ex.Message); }
            });
        }

        private void DrawReadyFaces(float across, float tall, Action<int> take)
        {
            if (readyFaces == null) readyFaces = ReadyPeople.Faces();
            int n = ReadyPeople.Names.Length;
            // The number of columns that gives the largest faces.
            int columns = Enumerable.Range(1, n).OrderByDescending(c => Mathf.Min(across / c, tall / Mathf.Ceil(n / (float)c) - 28f)).First();
            float size = Mathf.Clamp(Mathf.Min(across / columns, tall / Mathf.Ceil(n / (float)columns) - 28f) - 6f, 60f, 200f);
            for (int i = 0; i < n; i++)
            {
                if (i % columns == 0) GUILayout.BeginHorizontal();
                Rect r = GUILayoutUtility.GetRect(size, size + 24f, GUILayout.Width(size), GUILayout.Height(size + 24f));
                if (GUI.Button(r, Tip("", "Ready person"))) { take(i); GUIUtility.ExitGUI(); }
                if (Event.current.type == EventType.Repaint)
                    GUI.DrawTextureWithTexCoords(new Rect(r.x + 4f, r.y + 4f, size - 8f, size - 8f), readyFaces, new Rect(i / (float)n, 0f, 1f / n, 1f));
                GUI.Label(new Rect(r.x + 2f, r.y + size - 3f, size - 4f, 22f), ReadyPeople.Names[i], readyNameStyle ?? (readyNameStyle =
                    new GUIStyle(miniStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip }));
                if (i % columns == columns - 1 || i == n - 1) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.Space(4f); }
            }
        }

        private void ReadyModel(int i, Action<byte[], ModelFile, string> take)
        {
            try
            {
                byte[] glb = ReadyPeople.Model(i);
                take(glb, ModelMaker.Read(glb), ReadyPeople.Names[i]);
            }
            catch (Exception ex) { ShowMessage("Could not open the person", ex.Message); }
        }

        private GUIStyle readyNameStyle;

        /// <summary>Lets the user choose a file, and gives it as .glb whatever its kind was.</summary>
        private void PickModelFile(string title, Action<byte[], ModelFile, string> take)
        {
            pickerExt = ModelFiles.Kinds;
            StartPicker(PickerMode.OpenFile, title + " (.glb, .fbx, .obj)", DefaultMapDir(), "", path =>
            {
                try
                {
                    byte[] glb = ModelFiles.Open(path, out System.Collections.Generic.List<string> missing);
                    ModelFile file = ModelMaker.Read(glb);
                    PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                    take(glb, file, Path.GetFileNameWithoutExtension(path));
                    var notes = file.Warnings.ToList();
                    if (missing.Count > 0)
                        notes.Add("These pictures were not found: " + string.Join(", ", missing.Take(6)) + (missing.Count > 6 ? " and more" : "")
                            + ". Put them into the folder of the model and open it again.");
                    if (notes.Count > 0) ShowMessage("The model opened, but", string.Join("\n", notes));
                }
                catch (Exception ex) { ShowMessage("Could not open the model", ex.Message); }
            });
        }
    }
}
