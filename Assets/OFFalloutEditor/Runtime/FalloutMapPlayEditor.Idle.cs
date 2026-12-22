using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Idle switch: critters on the map play their standing animation. It never changes the map.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefIdle = "OFFalloutEditor.Play.Idle";

        private void LoadIdleChoice() { canvas.ShowIdle = PlayerPrefs.GetInt(PrefIdle, 1) != 0; }

        private void SetIdle(bool on)
        {
            if (on == canvas.ShowIdle) return;
            canvas.ShowIdle = on;
            PlayerPrefs.SetInt(PrefIdle, on ? 1 : 0);
            statusMessage = !on ? "Critters stand still." : "Critters move now and then" + (canvas.Zoom < MapCanvasView.IdleMinZoom ? " (zoom in to see it)." : ".");
        }

        /// <summary>Critters stand still while the user moves the map or draws on it.</summary>
        private void DrawIdleCritters(Rect canvasRect)
        {
            canvas.DrawIdle(canvasRect, panning || painting || buildDragging || mapToolDragging);
        }
    }
}
