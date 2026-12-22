using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Critters that move while they stand. The map texture stays as it is: each playing critter has a small picture of its
    /// box over it, see-through where nothing changed, so walls, roofs and markers in front of it stay in front.
    /// </summary>
    public sealed partial class MapCanvasView
    {
        /// <summary>Under this zoom a critter is too small to see it move.</summary>
        public const float IdleMinZoom = 0.3f;
        /// <summary>Seconds without a zoom or a pan before critters move again.</summary>
        private const double IdleHold = 0.3;

        public bool ShowIdle = true;
        /// <summary>Pictures of critters made so far, for the tests.</summary>
        public int IdleSteps { get; private set; }

        private readonly MapScene scene = new MapScene();
        private readonly Stack<Texture2D> idlePool = new Stack<Texture2D>();
        private IdleCritters idle;
        private bool idleSceneNew;
        private Vector4 idleView;
        private double idleHeldUntil;
        private uint[] idleBuffer = new uint[0];
        private Color32[] idlePixels = new Color32[0];

        public IdleCritters Idle
        {
            get
            {
                if (idle == null) idle = new IdleCritters(new System.Random()) { Stopped = KeepIdlePatch };
                return idle;
            }
        }

        /// <summary>Draws the moving critters over the map texture. Call right after it. Busy: the user drags or paints.</summary>
        public void DrawIdle(Rect rect, bool busy)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || texture == null || IsDummyRect(rect)) return;
            StepIdle(Time.realtimeSinceStartupAsDouble, busy);
            if (Idle.Poses.Count == 0) return;
            // The boxes end at the edge of the view, so no clip is needed; it could round the place and make a critter jump.
            float sx = rect.width / texW, sy = rect.height / texH;
            foreach (IdleCritters.Actor a in Idle.Actors)
                if (a.Playing && a.Patch != null) GUI.DrawTexture(new Rect(rect.x + a.Box.x * sx, rect.y + a.Box.y * sy, a.Box.width * sx, a.Box.height * sy), a.Patch, ScaleMode.StretchToFill, true);
        }

        /// <summary>Moves the critters on to this time and makes the pictures that changed.</summary>
        public void StepIdle(double now, bool busy)
        {
            if (sceneBuffer == null) return;
            if (idleSceneNew)
            {
                idleSceneNew = false;
                var view = new Vector4(Zoom, viewCenterX, viewCenterY, texW);
                if (view != idleView) idleHeldUntil = now + IdleHold;
                idleView = view;
                Idle.SetScene(scene, Art, now);
            }
            if (!ShowIdle || busy || now < idleHeldUntil || Zoom < IdleMinZoom || Art == null || !Art.Ready) { Idle.StopAll(now); return; }
            Idle.Tick(now, scene, Art, sceneBuffer);
            foreach (IdleCritters.Actor a in Idle.Actors)
            {
                if (!a.Changed) continue;
                a.Changed = false;
                MakeIdlePatch(a);
            }
        }

        private void MakeIdlePatch(IdleCritters.Actor a)
        {
            IdleSteps++;
            int w = a.Box.width, h = a.Box.height, size = w * h;
            if (idleBuffer.Length < size) idleBuffer = new uint[size];
            // SetPixels32 needs an array of the exact size.
            if (idlePixels.Length != size) idlePixels = new Color32[size];
            scene.DrawBox(idleBuffer, a.Box.x, a.Box.y, w, h, Idle.Poses);
            for (int y = 0; y < h; y++)
            {
                int still = (a.Box.y + y) * texW + a.Box.x, shown = (texH - 1 - a.Box.y - y) * texW + a.Box.x, to = (h - 1 - y) * w;
                for (int x = 0; x < w; x++) idlePixels[to + x] = IdlePixel(idleBuffer[y * w + x], sceneBuffer[still + x], pixels[shown + x]);
            }
            if (a.Patch == null)
            {
                a.Patch = idlePool.Count > 0 ? idlePool.Pop() : new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            if (a.Patch.width != w || a.Patch.height != h) a.Patch.Reinitialize(w, h);
            a.Patch.SetPixels32(idlePixels);
            a.Patch.Apply(false, false);
        }

        /// <summary>
        /// The colour over one pixel of the map texture. The still picture's top byte says how much of the map shows through
        /// the grid and the markers there (SetPixel): none under the yellow outline, most of it under the grid.
        /// </summary>
        private static Color32 IdlePixel(uint moving, uint still, Color32 shown)
        {
            int through = (int)(still >> 24);
            if (through == 0 || ((moving ^ still) & 0xFFFFFFu) == 0) return new Color32(shown.r, shown.g, shown.b, 0);
            return new Color32(Mix(moving >> 16, still >> 16, shown.r, through), Mix(moving >> 8, still >> 8, shown.g, through), Mix(moving, still, shown.b, through), 255);
        }

        private static byte Mix(uint moving, uint still, byte shown, int through)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(shown + ((int)(moving & 0xFF) - (int)(still & 0xFF)) * through / 255f), 0, 255);
        }

        private void KeepIdlePatch(IdleCritters.Actor a)
        {
            if (a.Patch != null) idlePool.Push(a.Patch);
            a.Patch = null;
        }

        private void DisposeIdle()
        {
            if (idle != null) idle.SetScene(new MapScene(), null, 0);
            while (idlePool.Count > 0) Object.DestroyImmediate(idlePool.Pop());
        }
    }
}
