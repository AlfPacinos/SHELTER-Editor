using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Size of the whole interface. Everything is laid out in interface units and drawn bigger; UiWidth and UiHeight are the
    /// size of the window in those units. The map itself keeps the resolution of the screen.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefUiSize = "OFFalloutEditor.Play.UiSize";
        private const int UiSizeDefault = 120, UiSizeMin = 100, UiSizeMax = 160;
        private static int uiSize = UiSizeDefault;
        private static float uiScale = 1f;

        private static float UiWidth { get { return Screen.width / uiScale; } }
        private static float UiHeight { get { return Screen.height / uiScale - stripHeight; } }

        /// <summary>The scale for a window: a small window gets a smaller one, so the bars still fit.</summary>
        public static float FitUiScale(int size, float width, float height)
        {
            return Mathf.Max(1f, Mathf.Min(size / 100f, Mathf.Min(width / 1190f, height / 640f)));
        }

        /// <summary>Runs first in every GUI event. The scale changes only at Layout, so one frame never mixes two sizes.</summary>
        private void ApplyUiSize()
        {
            if (Event.current.type == EventType.Layout) uiScale = FitUiScale(uiSize, Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            if (canvas.PixelScale != uiScale) { canvas.PixelScale = uiScale; canvasDirty = true; }
        }

        private void SetUiSize(int size)
        {
            uiSize = Mathf.Clamp(size, UiSizeMin, UiSizeMax);
            PlayerPrefs.SetInt(PrefUiSize, uiSize);
        }

        private void DrawUiSize()
        {
            OneLine("UI size", miniStyle);
            GUI.enabled = uiSize > UiSizeMin;
            if (GUILayout.Button(Tip("-", "UI smaller"), GUILayout.Width(24))) SetUiSize(uiSize - 10);
            GUI.enabled = true;
            GUILayout.Label(uiSize + "%", miniStyle, GUILayout.Width(37));
            GUI.enabled = uiSize < UiSizeMax;
            if (GUILayout.Button(Tip("+", "UI bigger"), GUILayout.Width(24))) SetUiSize(uiSize + 10);
            GUI.enabled = true;
        }
    }
}
