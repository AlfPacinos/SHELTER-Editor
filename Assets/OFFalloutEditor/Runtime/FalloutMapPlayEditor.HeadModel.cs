using UnityEngine;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>Talking heads screen: the 3D model, large, with the dots of its face to drag. When the editor did not find the face, the
    /// whole model stands here and three clicks show where it is.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int ThdViewW = 460, ThdViewH = 300;
        private static readonly string[] HeadPointNames =
        {
            "", "Click the middle of its eye on the right side of this picture.", "Now the middle of its other eye.", "Now the lowest point of its chin."
        };
        private Texture2D thdModel;
        private HeadRender thdModelRender;
        private string thdModelFor = "";
        private int thdTurn, thdDot = -1, thdDragDot = -1;
        private bool thdTwins = true;
        private V3 thdDragTo;
        /// <summary>Which of the three clicks is next; 0 when the face is not being shown.</summary>
        private int thdPoint;
        private int thdPointTurns, thdPointTips;
        private float thdPointZoom = 1f;
        private Vector2 thdPointAt;
        private readonly V3[] thdClicks = new V3[3];
        private HeadPlace thdWhole;
        private HeadMesh thdWholeMesh;

        private HeadLook HeadModelLook()
        {
            if (thdPoint > 0)
                return new HeadLook { Size = ThdViewH * 0.47f * thdPointZoom, EyesX = ThdViewW / 2f + thdPointAt.x,
                    EyesY = ThdViewH / 2f + thdPointAt.y, Soft = 0.7f, Brightness = 1.2f };
            return new HeadLook { Size = 128, EyesX = ThdViewW / 2f, EyesY = 112, Soft = 0.7f, Brightness = 1.2f, Turn = thdTurn };
        }

        private void StartHeadPointing()
        {
            if (thdFile == null) return;
            CommitHeadStep();
            thdPoint = 1;
            thdPointTurns = thdPointTips = 0;
            thdPointZoom = 1f;
            thdPointAt = Vector2.zero;
            TurnWholeHead();
        }

        private void TurnWholeHead()
        {
            thdWhole = HeadBuild.Whole(thdFile, thdPointTurns, thdPointTips);
            thdWholeMesh = HeadRig.Still(thdFile, thdWhole, false);
            thdPoint = 1;
            thdModelFor = "";
        }

        private void LeaveHeadPointing()
        {
            thdPoint = 0;
            thdWholeMesh = null;
            thdDot = thdDragDot = -1;
            thdModelFor = "";
        }

        private void DrawHeadModel(Rect area)
        {
            GUILayout.BeginArea(area, panelStyle);
            GUILayout.BeginHorizontal();
            OneLine("The model", accentStyle);
            GUILayout.Space(10f);
            if (thdPoint > 0)
            {
                if (GUILayout.Button(Tip("Turn it", "Turn head model"), GUILayout.Width(80f))) { thdPointTurns = (thdPointTurns + 1) % 4; TurnWholeHead(); }
                if (GUILayout.Button(Tip("Tip it over"), GUILayout.Width(100f))) { thdPointTips = (thdPointTips + 1) % 4; TurnWholeHead(); }
                Mini("Wheel: nearer. Right button: move.");
            }
            else
            {
                GUILayout.Label(Tip("Look from the side"), GUILayout.Width(130f));
                thdTurn = Mathf.RoundToInt(GUILayout.HorizontalSlider(thdTurn, -80f, 80f, GUILayout.MinWidth(80f), GUILayout.MaxWidth(200f)));
                if (Mathf.Abs(thdTurn) < 4) thdTurn = 0;
                if (thd != null && !thd.IsExample) thdTwins = GUILayout.Toggle(thdTwins, Tip("Both sides together"));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            string say = thdPoint > 0 ? HeadPointNames[thdPoint] : thdBuild == null ? "" : thd.IsExample ? "The example person has its dots in the right places."
                : thdDot >= 0 ? HeadDots.Name(thdDot) : "Each dot has to sit on its place of the face. Drag the ones that are wrong.";
            GUILayout.Label(say, thdPoint > 0 ? accentStyle : miniStyle);
            Rect r = GUILayoutUtility.GetRect(100f, 80f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            KeepTip();
            HeadMesh m = thdPoint > 0 ? thdWholeMesh : thdBuild?.Still;
            if (m != null)
            {
                float k = Mathf.Min(r.width / ThdViewW, r.height / ThdViewH);
                var at = new Rect(Mathf.Round(r.x + (r.width - ThdViewW * k) / 2f), r.y, ThdViewW * k, ThdViewH * k);
                HeadLook look = HeadModelLook();
                if (Event.current.type == EventType.Repaint) PaintHeadModel(at, m, look);
                MarkArea(GuideTarget.Boxes, at);
                if (thdPoint > 0) PointAtHead(at, k, look);
                else if (!thd.IsExample && thdTask == null) DragHeadDot(at, k, look);
                if (Event.current.type == EventType.Repaint && thdPoint == 0) DrawHeadDots(at, k, look);
            }
            GUILayout.EndArea();
        }

        private void PaintHeadModel(Rect at, HeadMesh m, HeadLook look)
        {
            string key = (thdPoint > 0 ? "whole" : thdBuild.Key) + "|" + look.Size + look.Turn + "|" + look.EyesX + "|" + look.EyesY;
            if (key != thdModelFor)
            {
                thdModelFor = key;
                if (thdModelRender == null) thdModelRender = new HeadRender(ThdViewW, ThdViewH);
                thdModelRender.Use(look, null);
                uint[] px = thdModelRender.View(m, m.Points, m.Normals);
                if (thdModel == null) thdModel = new Texture2D(ThdViewW, ThdViewH, TextureFormat.RGBA32,
                    false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                var c = new Color32[px.Length];
                for (int y = 0; y < ThdViewH; y++)
                    for (int x = 0; x < ThdViewW; x++)
                    {
                        uint p = px[y * ThdViewW + x];
                        c[(ThdViewH - 1 - y) * ThdViewW + x] = new Color32((byte)(p >> 16), (byte)(p >> 8), (byte)p, (byte)(p >> 24));
                    }
                thdModel.SetPixels32(c);
                thdModel.Apply(false, false);
            }
            DrawRect(at, new Color(0.2f, 0.19f, 0.17f));
            GUI.DrawTexture(at, thdModel, ScaleMode.StretchToFill, true);
        }

        private V3[] ShownHeadDots()
        {
            var d = (V3[])thdBuild.Dots.Clone();
            if (thdDragDot < 0) return d;
            d[thdDragDot] = thdDragTo;
            int twin = HeadDots.Twin(thdDragDot);
            if (thdTwins && twin != thdDragDot) d[twin] = new V3(-thdDragTo.X, thdDragTo.Y, thdDragTo.Z);
            return d;
        }

        private void DrawHeadDots(Rect r, float k, HeadLook look)
        {
            V3[] d = ShownHeadDots();
            for (int i = 0; i < d.Length; i++)
            {
                V3 s = HeadRender.Spot(look, d[i]);
                var p = new Vector2(r.x + s.X * k, r.y + s.Y * k);
                if (!r.Contains(p)) continue;
                bool on = i == thdDot || thdTwins && thdDot >= 0 && i == HeadDots.Twin(thdDot);
                float size = on ? 5f : 3f;
                DrawRect(new Rect(p.x - size - 1f, p.y - size - 1f, size * 2f + 2f, size * 2f + 2f), Color.black);
                DrawRect(new Rect(p.x - size, p.y - size, size * 2f, size * 2f), on ? Color.white : ThemeAccent);
            }
        }

        private int HeadDotNear(Rect r, float k, HeadLook look, Vector2 mouse)
        {
            int best = -1;
            float near = 14f;
            for (int i = 0; i < HeadDots.Count; i++)
            {
                V3 s = HeadRender.Spot(look, thdBuild.Dots[i]);
                float far = (new Vector2(r.x + s.X * k, r.y + s.Y * k) - mouse).magnitude;
                if (far < near) { near = far; best = i; }
            }
            return best;
        }

        private void DragHeadDot(Rect r, float k, HeadLook look)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(9331, FocusType.Passive, r);
            if (e.type == EventType.Repaint && GUIUtility.hotControl == 0) thdDot = r.Contains(e.mousePosition) ? HeadDotNear(r, k, look, e.mousePosition) : -1;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                thdDot = HeadDotNear(r, k, look, e.mousePosition);
                if (thdDot < 0) return;
                GUIUtility.hotControl = id;
                GUIUtility.keyboardControl = 0;
                thdDragDot = thdDot;
                thdDragTo = thdBuild.Dots[thdDot];
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                // The dot slides over the skin, wherever the mouse is on the model.
                Vector2 m = (e.mousePosition - r.position) / k;
                if (HeadRender.Pick(thdBuild.Still, look, m.x, m.y, out V3 place)) thdDragTo = place;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
                int dot = thdDragDot, twin = HeadDots.Twin(dot);
                bool moved = (thdDragTo - thdBuild.Dots[dot]).Length() > 0.001f;
                V3 to = thdDragTo;
                thdDragDot = -1;
                if (!moved) return;
                if (thdTwins && twin != dot) thdBuild.SetDots(thd, (dot, to), (twin, new V3(-to.X, to.Y, to.Z)));
                else thdBuild.SetDots(thd, (dot, to));
            }
        }

        /// <summary>Three clicks on the whole model: both eyes and the chin.</summary>
        private void PointAtHead(Rect r, float k, HeadLook look)
        {
            Event e = Event.current;
            if (!r.Contains(e.mousePosition)) return;
            Vector2 m = (e.mousePosition - r.position) / k;
            if (e.type == EventType.ScrollWheel)
            {
                // What is under the mouse stays there.
                float zoom = Mathf.Clamp(thdPointZoom * (e.delta.y < 0f ? 1.25f : 0.8f), 1f, 14f), grow = zoom / thdPointZoom;
                var middle = new Vector2(ThdViewW / 2f, ThdViewH / 2f);
                thdPointAt = zoom <= 1f ? Vector2.zero : m - middle - (m - middle - thdPointAt) * grow;
                thdPointZoom = zoom;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && e.button == 1) { thdPointAt += e.delta / k; e.Use(); }
            else if (e.type == EventType.MouseDown && e.button == 0)
            {
                e.Use();
                if (!HeadRender.Pick(thdWholeMesh, look, m.x, m.y, out V3 place)) return;
                thdClicks[thdPoint - 1] = place;
                if (thdPoint < 3) { thdPoint++; return; }
                HeadPlace whole = thdWhole;
                bool wrong = (thdClicks[0] - thdClicks[1]).Length() < 1e-4f || (thdClicks[2] - (thdClicks[0] + thdClicks[1]) / 2).Length() < 1e-4f;
                // Whoever clicks the other eye first gets the same face.
                bool crossed = HeadRender.Spot(look, thdClicks[0]).X < HeadRender.Spot(look, thdClicks[1]).X;
                V3 first = thdClicks[crossed ? 1 : 0], second = thdClicks[crossed ? 0 : 1];
                LeaveHeadPointing();
                if (wrong) { ShowMessage("Those places are too near to each other", "Click the two eyes and the chin. With the mouse wheel you come nearer."); return; }
                thd.ByHand = null;
                thd.At = HeadBuild.FromClicks(whole, first, second, thdClicks[2]);
            }
        }
    }
}
