using System.Linq;
using UnityEngine;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>The two large pictures of a 3D model, from the front and from the side, with its joints as dots to drag.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int ModelViewW = 420, ModelSideW = 240, ModelViewH = 440, ModelViewFoot = 420, ModelViewTall = 400;
        private Texture2D modelFront, modelSide;
        private ModelRender modelViewer;
        private string modelFrontFor = "", modelSideFor = "";
        private bool modelTwins = true;
        private int modelDot = -1;
        /// <summary>How far the user turned the left picture, in degrees, and for which turn it was painted.</summary>
        private float modelTurn;

        private void DrawModelViews(Rect area)
        {
            if (Event.current.type == EventType.Repaint && modelFrontFor != modelBodyKey + modelTurn) PaintModelViews();
            float w = Mathf.Round((area.width - 6f) * (ModelViewW + 16f) / (ModelViewW + ModelSideW + 32f));
            DrawModelView(new Rect(area.x, area.y, w, area.height), "From the front", modelFront, true);
            DrawModelView(new Rect(area.x + w + 6f, area.y, area.width - w - 6f, area.height), "From the side", modelSide, false);
        }

        private void PaintModelViews()
        {
            string bodyBefore = modelSideFor;
            modelFrontFor = modelBodyKey + modelTurn;
            modelSideFor = modelBodyKey;
            var look = new ModelLook { Height = ModelViewTall, Down = 0, Shadow = false, Brightness = 1.35f };
            if (modelViewer == null) modelViewer = new ModelRender(look, ModelViewW, ModelViewH, ModelViewW / 2, ModelViewFoot);
            ModelFile f = modelFile;
            var shape = new ModelShape
            {
                Points = modelBody.Points, Normals = modelBody.Normals, Uvs = f.Uvs, Tints = f.Tints, Triangles = f.Triangles,
                TriangleMaterial = f.TriangleMaterial, Materials = f.Materials
            };
            modelFront = ModelTexture(modelFront, modelViewer.View(-90 + modelTurn, shape));
            if (modelSide == null || bodyBefore != modelBodyKey) modelSide = ModelTexture(modelSide, modelViewer.View(0, shape));
        }

        private static Texture2D ModelTexture(Texture2D t, uint[] px)
        {
            if (t == null) t = new Texture2D(ModelViewW, ModelViewH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var c = new Color32[px.Length];
            for (int y = 0; y < ModelViewH; y++)
                for (int x = 0; x < ModelViewW; x++)
                {
                    uint p = px[y * ModelViewW + x];
                    c[(ModelViewH - 1 - y) * ModelViewW + x] = new Color32((byte)(p >> 16), (byte)(p >> 8), (byte)p, (byte)(p >> 24));
                }
            t.SetPixels32(c);
            t.Apply(false, false);
            return t;
        }

        private void DrawModelView(Rect area, string title, Texture2D picture, bool front)
        {
            GUI.Box(area, GUIContent.none, panelStyle);
            GUI.Label(new Rect(area.x + 10f, area.y + 6f, area.width - 20f, 22f), title, accentStyle);
            int wide = front ? ModelViewW : ModelSideW;
            float k = Mathf.Min((area.width - 16f) / wide, (area.height - 60f) / ModelViewH);
            var r = new Rect(area.center.x - wide * k / 2f, area.y + 30f, wide * k, ModelViewH * k);
            DrawRect(r, new Color(0.2f, 0.19f, 0.17f));
            if (picture != null && Event.current.type == EventType.Repaint)
                GUI.DrawTextureWithTexCoords(r, picture, new Rect(0.5f - wide * 0.5f / ModelViewW, 0f, (float)wide / ModelViewW, 1f));
            if (front) MarkArea(GuideTarget.Boxes, r);
            // Which way of the body goes to the right in this picture.
            float turn = (front ? -90f + modelTurn : 0f) * Mathf.Deg2Rad;
            var right = new V3(-Mathf.Sin(turn), 0, Mathf.Cos(turn));
            if (front && modelTurn != 0f && GUI.Button(new Rect(area.xMax - 118f, area.y + 5f, 108f, 22f), Tip("Back to the front"))) modelTurn = 0f;
            Vector2 At(V3 p) { return new Vector2(r.x + (wide / 2 + 0.5f + V3.Dot(p, right) * ModelViewTall) * k,
                r.y + (ModelViewFoot + 0.5f - p.Y * ModelViewTall) * k); }
            if (modelBody.Stands)
            {
                DragModelDot(r, k, wide, right, At);
                if (Event.current.type == EventType.Repaint) DrawModelBones(r, front, At);
            }
            string name = !modelBody.Stands ? "The joints show when it stands." : modelDot < 0 ? front ? "Drag a dot to move it. Drag beside the dots to turn the body." : "Drag the dots here too." : ModelBones.Name(modelDot) + ModelSideName(modelDot);
            GUI.Label(new Rect(area.x + 10f, r.yMax + 4f, area.width - 20f, 22f), name, miniStyle);
        }

        private static string ModelSideName(int dot)
        {
            int twin = ModelBones.Twin(dot);
            return twin == dot ? "" : twin > dot ? ", its left" : ", its right";
        }

        private void DragModelDot(Rect r, float k, int wide, V3 right, System.Func<V3, Vector2> at)
        {
            Event e = Event.current;
            bool front = wide == ModelViewW;
            int id = GUIUtility.GetControlID(front ? 9311 : 9312, FocusType.Passive, r);
            V3[] j = modelBody.Joints;
            int Near()
            {
                // From the side the left and right joints lie on each other: the one in front counts.
                int best = ModelBones.Dots.OrderBy(d => Mathf.Round((at(j[d]) - e.mousePosition).magnitude / 4f)).ThenBy(d => j[d].X * right.Z -
                    j[d].Z * right.X).First();
                return r.Contains(e.mousePosition) && (at(j[best]) - e.mousePosition).magnitude < 14f ? best : -1;
            }
            if (e.type == EventType.MouseMove || e.type == EventType.Repaint && GUIUtility.hotControl == 0 && r.Contains(e.mousePosition)) modelDot = Near();
            if (e.type == EventType.MouseDown && e.button == 0 && GUI.enabled)
            {
                modelDot = Near();
                if (modelDot < 0 && !(front && r.Contains(e.mousePosition))) return;
                GUIUtility.hotControl = id;
                GUIUtility.keyboardControl = 0;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id && modelDot < 0)
            {
                modelTurn = Mathf.Repeat(Mathf.Round(modelTurn + e.delta.x) + 180f, 360f) - 180f;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                Vector2 m = e.mousePosition;
                V3 p = j[modelDot];
                float across = Mathf.Clamp(((m.x - r.x) / k - wide / 2 - 0.5f) / ModelViewTall, -0.52f, 0.52f);
                p.Y = Mathf.Clamp((ModelViewFoot + 0.5f - (m.y - r.y) / k) / ModelViewTall, 0f, 1.02f);
                p += right * (across - V3.Dot(p, right));
                ModelForm form = chr.Model.Form;
                modelRaw.Move(modelDot, form.Bare(p, modelDot, modelRaw.Joints), modelTwins && ModelBones.Twin(modelDot) != modelDot);
                modelBody.Joints = form.Places(modelRaw.Joints);
                chr.Model.Keep(modelRaw);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
        }

        private void DrawModelBones(Rect r, bool front, System.Func<V3, Vector2> at)
        {
            V3[] j = modelBody.Joints;
            for (int b = 0; b < ModelBones.Count; b++)
            {
                Vector2 from = at(j[b]), to = at(j[ModelBones.End[b]]);
                int steps = Mathf.Max(1, (int)((to - from).magnitude / 2f));
                for (int i = 0; i <= steps; i++) 
                {
                    Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
                    if (r.Contains(p)) DrawRect(new Rect(p.x - 1f, p.y - 1f, 2f, 2f), new Color(1f, 1f, 1f, 0.45f));
                }
            }
            foreach (int d in ModelBones.Dots)
            {
                Vector2 p = at(j[d]);
                if (!r.Contains(p)) continue;
                bool on = d == modelDot || modelTwins && modelDot >= 0 && d == ModelBones.Twin(modelDot);
                float s = on ? 7f : 5f;
                DrawRect(new Rect(p.x - s - 1f, p.y - s - 1f, s * 2f + 2f, s * 2f + 2f), Color.black);
                DrawRect(new Rect(p.x - s, p.y - s, s * 2f, s * 2f), on ? Color.white : ThemeAccent);
            }
        }
    }
}
