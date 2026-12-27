using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Picture and facts of the map picked in the map lists, before it is opened.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly MapPreviewCache mapPreviews = new MapPreviewCache(24);
        private string previewInfo = "";

        /// <summary>Draws the preview of a map; read gives its bytes and runs only for a map that is not cached yet.</summary>
        private void DrawMapPreview(string key, Func<byte[]> read, float width, float height)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(width)), h = Mathf.Max(1, Mathf.RoundToInt(height));
            string art = canvas.Art != null && canvas.Art.Ready ? "art" : "noart";
            string cacheKey = art + "|" + key + "|" + w + "x" + h;
            if (!mapPreviews.TryGet(cacheKey, out Texture2D texture, out previewInfo))
            {
                previewInfo = "";
                try
                {
                    byte[] data = read();
                    if (data == null) previewInfo = "The map could not be read.";
                    else
                    {
                        FalloutMap m = FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                        if (canvas.Art != null) texture = MapPreview.Render(m, canvas.Art, w, h);
                        int[] elevations = m.PresentElevations();
                        previewInfo = m.Name + "   " + m.Game + "   elevations " + string.Join(", ", elevations) + "   " + elevations.Sum(e => m.Objects[e].Count) + " objects"
                            + (canvas.Art == null ? "   (load the game folder to see the picture)" : "");
                    }
                }
                catch (Exception ex)
                {
                    previewInfo = "The map could not be read: " + ex.Message;
                    texture = null;
                }
                mapPreviews.Put(cacheKey, texture, previewInfo);
            }
            Rect r = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(r, new Color(0.05f, 0.05f, 0.06f));
                if (texture != null) GUI.DrawTexture(r, texture, ScaleMode.ScaleToFit);
            }
            Mini(previewInfo);
        }

        private void ClearMapPreview()
        {
            mapPreviews.Clear();
            previewInfo = "";
        }
    }
}
