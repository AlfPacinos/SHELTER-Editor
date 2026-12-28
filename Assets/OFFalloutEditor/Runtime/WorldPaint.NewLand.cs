using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A whole new land by chance, made of squares: a coast, mountains in chains, snow on some of them, and rivers down to the sea.</summary>
    public sealed partial class WorldPaint
    {
        /// <summary>The same number gives the same land. The grounds are places in Grounds, plus one.</summary>
        public void NewLand(int seed, int seaPart, int hillPart, int rivers, byte sea, byte plain, byte hills)
        {
            byte snow = NumberOf("snow"), river = NumberOf("river"), ready = NumberOf("hills");
            var high = new float[Squares.Length];
            All(() =>
            {
                Fill(Brush, Nothing);
                for (int y = 0; y < Down; y++)
                    for (int x = 0; x < Across; x++)
                    {
                        int i = y * Across + x;
                        float big = WorldNoise.At(x, y, 6.5f, seed), mid = WorldNoise.At(x, y, 2.6f, seed + 1), small = WorldNoise.At(x, y, 1.3f, seed + 2);
                        float coast = (x + 0.5f) / Across - seaPart / 100f + big * 0.15f + mid * 0.07f + small * 0.02f;
                        // Chains: high where a wide noise goes through zero.
                        float chain = 1 - Math.Abs(WorldNoise.At(x * 1.2f + mid, y * 0.8f, 4.4f, seed + 7)) * 2f;
                        high[i] = seaPart > 0 && coast < 0 ? -1 : chain * 0.6f + mid * 0.3f + small * 0.2f;
                    }
                float[] land = high.Where(v => v >= -0.99f).OrderBy(v => v).ToArray();
                if (land.Length == 0) land = new[] { 0f };
                float need = hillPart <= 0 ? float.MaxValue : land[Math.Min(land.Length - 1, land.Length * (100 - Math.Min(100, hillPart)) / 100)];
                float top = land[Math.Min(land.Length - 1, land.Length * (100 - hillPart / 8) / 100)];
                for (int i = 0; i < Squares.Length; i++)
                    Squares[i] = new Square { Ground = high[i] < -0.99f ? sea : high[i] < need ? plain : hills == ready && hillPart > 8
                        && high[i] >= top ? snow : hills };
                var dice = new Random(seed);
                for (int k = 0; k < rivers; k++) Flow(high, dice, sea, river);
            });
        }

        /// <summary>One river: from a high square the shortest way to water, rather through low land.</summary>
        private void Flow(float[] high, Random dice, byte sea, byte river)
        {
            var springs = Enumerable.Range(0, Squares.Length).Where(i => high[i] > 0.35f && Squares[i].Line == 0).ToList();
            if (springs.Count == 0) return;
            int start = springs[dice.Next(springs.Count)], end = -1;
            var cost = Enumerable.Repeat(float.MaxValue, Squares.Length).ToArray();
            var back = new int[Squares.Length];
            var open = new HashSet<int> { start };
            cost[start] = 0;
            back[start] = -1;
            while (open.Count > 0)
            {
                int at = open.OrderBy(i => cost[i]).ThenBy(i => i).First();
                open.Remove(at);
                int x = at % Across, y = at / Across;
                // Water, another river, or the edge of the map.
                if (at != start && (Squares[at].Ground == sea || Squares[at].Line == river || x == 0 || y == 0 || x == Across - 1
                    || y == Down - 1)) { end = at; break; }
                foreach (int next in new[] { x > 0 ? at - 1 : -1, x < Across - 1 ? at + 1 : -1, y > 0 ? at - Across : -1, y < Down - 1 ? at + Across : -1 })
                {
                    if (next < 0) continue;
                    float way = cost[at] + 1 + 3 * Math.Max(0, high[next]) + 1.5f * Math.Abs(WorldNoise.Dice(next, start, 5));
                    if (way >= cost[next]) continue;
                    cost[next] = way;
                    back[next] = at;
                    open.Add(next);
                }
            }
            for (int i = end; i >= 0; i = back[i]) if (Squares[i].Ground != sea) Squares[i].Line = river;
        }
    }
}
