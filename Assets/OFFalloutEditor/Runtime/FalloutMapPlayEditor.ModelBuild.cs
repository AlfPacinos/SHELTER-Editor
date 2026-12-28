using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The build of a person made from a 3D model: strong, heavy or thin, and its colours beside those of the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool modelBuildOpen, modelSides;

        private void DrawModelBuild(ModelSetup m)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("As the model is"))) m.Form = new ModelForm { Skin = m.Form.Skin };
            if (GUILayout.Button(Tip("Strong"))) m.Form = ModelForm.Strong(m.Form.Skin);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Heavy"))) m.Form = ModelForm.Heavy(m.Form.Skin);
            if (GUILayout.Button(Tip("Thin"))) m.Form = ModelForm.Thin(m.Form.Skin);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip(modelBuildOpen ? "Close the parts" : "Change each part...", "Change each part..."))) { modelBuildOpen = !modelBuildOpen; GUIUtility.ExitGUI(); }
            if (!modelBuildOpen) return;
            ModelForm f = m.Form;
            GUILayout.BeginVertical(boxStyle);
            f.Head = IntSlider("Head", f.Head, 70, 150);
            f.Shoulders = IntSlider("Shoulders", f.Shoulders, 70, 150);
            f.Chest = IntSlider("Chest", f.Chest, 70, 150);
            f.Waist = IntSlider("Waist", f.Waist, 70, 160);
            f.Belly = IntSlider("Belly", f.Belly, 70, 200);
            f.Arms = IntSlider("Arms", f.Arms, 60, 180);
            f.Legs = IntSlider("Legs", f.Legs, 60, 160);
            f.Width = IntSlider("Whole width", f.Width, 80, 130);
            GUILayout.EndVertical();
        }

        /// <summary>Sets brightness, contrast and colour so that the model looks as if it came with the game.</summary>
        private void MatchModelColours(ModelSetup m)
        {
            if (modelBody == null || !modelBody.Stands) return;
            uint[] palette = canvas.Art.PaletteArgb;
            var actor = new ModelActor(modelBody, ModelMaker.Moves, m.Style);
            ModelTone.Match(m, ModelTone.OfGame(gameFs, palette), t => ModelMaker.Make(actor, ModelMaker.Render(t.Look(), palette), "aa"), palette);
        }

        /// <summary>All six sides at once: a person of the game above, the model below.</summary>
        private void DrawModelSides(Rect stage)
        {
            GUI.BeginGroup(stage);
            DrawRect(new Rect(0, 0, stage.width, stage.height), new Color(0.05f, 0.05f, 0.06f));
            int side = chrDirection, zoom = chrZoom;
            chrZoom = Mathf.Clamp(Mathf.Min((int)(stage.width / 210f), (int)(stage.height / 360f)), 1, zoom);
            float w = stage.width / chrZoom / 3f, row = stage.height / chrZoom / 4f;
            for (int d = 0; d < 6; d++)
            {
                chrDirection = d;
                float x = Mathf.Floor(w * (d % 3 + 0.5f)), y = Mathf.Floor(row * (d / 3 * 2 + 0.92f));
                DrawFigure(modelOther, x, y, false, 0);
                if (modelBody.Stands && modelFigure != null && modelFigure.Move.Dirs[d] != null) DrawFigure(modelFigure, x, y + row, false, 0);
            }
            chrDirection = side;
            chrZoom = zoom;
            GUI.EndGroup();
            GUI.Label(new Rect(stage.x + 6f, stage.y + 2f, stage.width - 12f, 20f), "Above: a person of the game. Below: your model.", miniStyle);
        }
    }
}
