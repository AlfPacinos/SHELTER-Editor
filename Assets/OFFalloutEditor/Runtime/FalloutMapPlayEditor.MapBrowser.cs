using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Picture and facts of the map picked in the map lists, before it is opened.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string previewKey = "";
        private Texture2D previewTexture;
        private string previewInfo = "";

        /// <summary>Draws the preview of a map; read gives its bytes and runs only when the map changes.</summary>
        private void DrawMapPreview(string key, Func<byte[]> read, float width, float height)
        {
            if (key != previewKey)
            {
                previewKey = key;
                if (previewTexture != null) Destroy(previewTexture);
                previewTexture = null;
                previewInfo = "";
                try
                {
                    byte[] data = read();
                    if (data == null) previewInfo = "The map could not be read.";
                    else
                    {
                        FalloutMap m = FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                        if (canvas.Art != null) previewTexture = MapPreview.Render(m, canvas.Art, Mathf.RoundToInt(width), Mathf.RoundToInt(height));
                        int[] elevations = m.PresentElevations();
                        previewInfo = m.Name + "   " + m.Game + "   elevations " + string.Join(", ", elevations) + "   " + elevations.Sum(e => m.Objects[e].Count) + " objects"
                            + (canvas.Art == null ? "   (load the game folder to see the picture)" : "");
                    }
                }
                catch (Exception ex) { previewInfo = "The map could not be read: " + ex.Message; }
            }
            Rect r = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(r, new Color(0.05f, 0.05f, 0.06f));
                if (previewTexture != null) GUI.DrawTexture(r, previewTexture, ScaleMode.ScaleToFit);
            }
            Mini(previewInfo);
        }

        private void ClearMapPreview()
        {
            if (previewTexture != null) Destroy(previewTexture);
            previewTexture = null;
            previewKey = "";
        }
    }
}
