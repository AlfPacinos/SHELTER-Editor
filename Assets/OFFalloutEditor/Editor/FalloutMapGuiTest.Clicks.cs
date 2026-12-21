using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Real mouse clicks into the Game view, at a Play mode control's place.</summary>
    public static partial class FalloutMapGuiTest
    {
        /// <summary>Measured gap between where the test aims in the Game view and where the game gets the press.</summary>
        private static Vector2 clickCorrection;

        private static void ClickBarSwitch(FalloutMapPlayEditor play, string label)
        {
            if (play == null) return;
            var rects = (Dictionary<string, Rect>)Get(play, "barRects");
            if (!rects.TryGetValue(label, out Rect r)) { Log("INFO no rect for switch " + label); return; }
            Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var gameView = Resources.FindObjectsOfTypeAll(gameViewType).OfType<EditorWindow>().FirstOrDefault();
            if (gameView == null) { Log("INFO no Game view"); return; }
            // The Game view draws the game below its toolbar, scaled to fit and centred.
            const float toolbar = 21f;
            float viewW = gameView.position.width, viewH = gameView.position.height - toolbar;
            float scale = Mathf.Min(viewW / Screen.width, viewH / Screen.height);
            float offX = (viewW - Screen.width * scale) * 0.5f, offY = toolbar + (viewH - Screen.height * scale) * 0.5f;
            Vector2 p = new Vector2(offX + r.center.x * scale, offY + r.center.y * scale) + clickCorrection;
            Log("INFO click " + label + " at " + p + " (switch " + r + ", screen " + Screen.width + "x" + Screen.height + ", view " + gameView.position.size + ")");
            gameView.Focus();
            gameView.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = p, clickCount = 1 });
            gameView.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = p });
            gameView.Repaint();
        }
    }
}
