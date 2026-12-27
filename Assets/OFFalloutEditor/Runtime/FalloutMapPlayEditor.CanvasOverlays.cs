using System;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawCanvasOverlays(Rect canvasRect)
        {
            DrawSelectOverlay(canvasRect);
            DrawMiniMap(canvasRect);

            // Ruler overlay: line between the two picked hexes and their distance.
            if (rulerActive && rulerA >= 0)
            {
                MapScenePainter.HexCenter(rulerA, out float ax, out float ay);
                Vector2 pa = canvas.WorldToGui(canvasRect, ax, ay);
                if (rulerB >= 0)
                {
                    MapScenePainter.HexCenter(rulerB, out float bx, out float by);
                    Vector2 pb = canvas.WorldToGui(canvasRect, bx, by);
                    float len = Vector2.Distance(pa, pb);
                    float ang = Mathf.Atan2(pb.y - pa.y, pb.x - pa.x) * Mathf.Rad2Deg;
                    Matrix4x4 old = GUI.matrix;
                    GUIUtility.RotateAroundPivot(ang, pa);
                    GUI.DrawTexture(new Rect(pa.x, pa.y - 1f, len, 2f), Texture2D.whiteTexture);
                    GUI.matrix = old;
                }
                GUI.Label(new Rect(pa.x + 4, pa.y + 4, 120, 18), rulerB >= 0 ? (HexDistance(rulerA, rulerB) + " hexes") : "start", miniStyle);
            }
        }

        private static int HexDistance(int a, int b)
        {
            int ax = 199 - (a % 200), ay = a / 200;
            int bx = 199 - (b % 200), by = b / 200;
            int aq = ax, ar = ay - ((ax - (ax & 1)) / 2);
            int bq = bx, br = by - ((bx - (bx & 1)) / 2);
            int dq = aq - bq, dr = ar - br;
            return (Mathf.Abs(dq) + Mathf.Abs(dr) + Mathf.Abs(dq + dr)) / 2;
        }
    }
}