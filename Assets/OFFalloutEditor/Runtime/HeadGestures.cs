using System;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What a talking head does while it waits: eight pictures that begin at its face and nearly end there.</summary>
    public static partial class HeadActs
    {
        /// <summary>Goes there, stays, and comes back.</summary>
        private static readonly float[] Slow = { 0, 0.3f, 0.7f, 1, 1, 0.8f, 0.45f, 0.15f };
        private static readonly float[] Late = { 0, 0.15f, 0.45f, 0.8f, 1, 0.95f, 0.6f, 0.2f };
        private static readonly float[] Sides = { 0, 0.6f, 1, 0.3f, -0.6f, -1, -0.5f, -0.1f };

        private static HeadPose[] Wait(HeadMesh head, HeadManner who, HeadManner.Gesture what, int mood, float much, float turn)
        {
            float far = turn;
            return Enumerable.Range(0, 8).Select(i =>
            {
                HeadPose p = Face(head, who, mood, much, turn);
                float t = Slow[i], late = Late[i];
                void Face2(string pose, float part) { Add(p, head, pose, part * much, 0); }
                void Eyes(float aside, float down) { Look(p, head, aside * Math.Min(1, turn), down * Math.Min(1, turn)); }
                switch (what)
                {
                    case HeadManner.Gesture.Glance:
                        Eyes(16 * t, 0);
                        p.Aside += 7 * late * far;
                        return i == 4 ? Blink(p, 1) : i == 5 ? Blink(p, 0.4f) : p;
                    case HeadManner.Gesture.Nod:
                        Face2("browInnerUp:0.5 browOuterUp:0.6", t);
                        p.Down += 5 * t * far;
                        p.Tilt += 1.5f * t * far;
                        Eyes(0, -4 * t);
                        return i == 3 ? Blink(p, 1) : p;
                    case HeadManner.Gesture.Stare:
                        // The head sinks, the eyes stay on the player and get narrow. No blink: that is what makes it hard.
                        Face2("browDown:0.45 eyeSquint:0.45 mouthPress:0.3", late);
                        p.Down += 5 * late * far;
                        Eyes(0, -5 * late * far);
                        return p;
                    case HeadManner.Gesture.Chin:
                        Face2("mouthShrugLower:0.45 mouthPress:0.2 browOuterUp:0.3", t);
                        p.Down -= 7 * late * far;
                        p.Aside -= 3 * late * far;
                        Eyes(3 * late * far, 7 * late * far);
                        return i == 1 ? Blink(p, 0.5f) : i == 2 ? Blink(p, 1) : i == 3 ? Blink(p, 0.6f) : p;
                    case HeadManner.Gesture.Smirk:
                        Face2("mouthSmileLeft:0.45 mouthDimpleLeft:0.4 cheekSquintLeft:0.4 browOuterUpRight:0.5", t);
                        p.Tilt += 3 * late * far;
                        p.Aside += 3 * late * far;
                        Eyes(-3 * late * far, 0);
                        return p;
                    case HeadManner.Gesture.Dart:
                        // The eyes jump, the head only trembles after them.
                        Eyes(15 * (i == 0 || i == 7 ? 0 : i < 3 ? 1 : i < 5 ? -1 : 0.3f), i == 5 ? 5 : 0);
                        p.Aside += 3 * Sides[i] * far;
                        Face2("eyeWide:0.3 mouthStretch:0.25 mouthPress:0.3", t);
                        return i == 3 || i == 6 ? Blink(p, 1) : p;
                    case HeadManner.Gesture.Sigh:
                        Face2("browInnerUp:0.4 mouthFunnel:0.25 jawOpen:0.08 cheekPuff:0.2", t);
                        p.Down += 8 * late * far;
                        Eyes(0, 4 * late);
                        return i > 1 && i < 6 ? Blink(p, i == 2 || i == 5 ? 0.6f : 1) : p;
                    case HeadManner.Gesture.Tilt:
                        Face2("browOuterUpLeft:0.5 browInnerUp:0.25", t);
                        p.Tilt += 6 * late * far;
                        p.Aside += 2 * late * far;
                        return i == 5 ? Blink(p, 1) : p;
                    case HeadManner.Gesture.Snarl:
                        Face2("noseSneer:0.6 mouthUpperUp:0.4 browDown:0.4 eyeSquint:0.35", t);
                        p.Down += 3 * late * far;
                        p.Aside -= 4 * late * far;
                        Eyes(4 * late * far, -3 * late * far);
                        return p;
                    default:
                        Face2("mouthPress:0.3 browInnerUp:0.3", t);
                        p.Aside += 6 * Sides[i] * far;
                        Eyes(-5 * Sides[i] * far, 0);
                        return i == 3 ? Blink(p, 1) : p;
                }
            }).ToArray();
        }
    }
}
