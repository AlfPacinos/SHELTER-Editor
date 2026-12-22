using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// How walking moves a critter. The game adds the move of each frame, and when the sum passes one hex to the side or up and
    /// down, the critter stands on the next hex and the rest is kept.
    /// </summary>
    public static class SheetTravel
    {
        /// <summary>One hex on screen: up-right, right, down-right, down-left, left, up-left.</summary>
        public static readonly Vector2Int[] Hex = { new Vector2Int(16, -12), new Vector2Int(32, 0), new Vector2Int(16, 12), new Vector2Int(-16, 12), new Vector2Int(-32, 0), new Vector2Int(-16, -12) };

        /// <summary>
        /// The moves of the frames for a step length. Every walk of the game goes along the line to the next hex. The sum so far is
        /// rounded, not each move, so nothing is lost on a long way.
        /// </summary>
        public static Vector2Int[] Moves(int direction, int step, int frames)
        {
            var moves = new Vector2Int[frames];
            Vector2Int before = Vector2Int.zero;
            for (int i = 0; i < frames; i++)
            {
                Vector2Int now = At(direction, step, i + 1, frames);
                moves[i] = now - before;
                before = now;
            }
            return moves;
        }

        private static Vector2Int At(int direction, int step, int part, int of)
        {
            int Share(int hex) { return (int)Math.Round(hex / 32.0 * step * part / of, MidpointRounding.AwayFromZero); }
            return new Vector2Int(Share(Hex[direction].x), Share(Hex[direction].y));
        }
    }

    /// <summary>A critter on its way, moved as the game does it.</summary>
    public struct WalkSim
    {
        public int X, Y, Hexes;

        public void Step(int direction, int dx, int dy)
        {
            Vector2Int hex = SheetTravel.Hex[direction];
            X += dx;
            Y += dy;
            if (!(hex.x > 0 && X >= hex.x || hex.x < 0 && X <= hex.x || hex.y > 0 && Y >= hex.y || hex.y < 0 && Y <= hex.y)) return;
            X -= hex.x;
            Y -= hex.y;
            Hexes++;
        }
    }
}
