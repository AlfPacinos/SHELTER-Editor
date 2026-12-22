using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class CaveLine
    {
        /// <summary>How far round a cliff piece the ground is learned, in squares.</summary>
        private const int Around = 5;
        /// <summary>For each kind and place in its square: how often each square round it is floor in the originals (0..1), or -1 when unknown.</summary>
        private readonly Dictionary<int, float[]> ground = new Dictionary<int, float[]>();

        private static int PlaceKey(int kind, int tile) { return kind * 4 + (tile / 200 & 1) * 2 + (tile % 200 & 1); }

        /// <summary>Kinds seen often enough, but never at this place in a square: laid bricks only fit the floor at their own place.</summary>
        private readonly HashSet<int> strange = new HashSet<int>();
        internal bool Strange(int kind, int tile) { return strange.Contains(PlaceKey(kind, tile)); }

        private void LearnGround(CaveGenerator.Kit kit, Dictionary<(int, int), int> walls)
        {
            const int W = 2 * Around + 1;
            var floor = new Dictionary<int, int[]>();
            var seen = new Dictionary<int, int[]>();
            foreach (var w in walls)
            {
                int key = PlaceKey(w.Value, w.Key.Item2), s = CaveBrush.SquareOf(w.Key.Item2);
                if (!seen.TryGetValue(key, out int[] n)) { seen[key] = n = new int[W * W]; floor[key] = new int[W * W]; }
                for (int dy = -Around; dy <= Around; dy++)
                    for (int dx = -Around; dx <= Around; dx++)
                    {
                        int x = s % 100 + dx, y = s / 100 + dy, i = (dy + Around) * W + dx + Around;
                        if (x < 0 || y < 0 || x > 99 || y > 99) continue;
                        n[i]++;
                        // Squares that were never learned are deep in the rock.
                        if (kit.Sample.TryGetValue((w.Key.Item1, y * 100 + x), out int q) && !kit.RockSet.Contains(kit.Style.Samples[q].Floor)) floor[key][i]++;
                    }
            }
            foreach (var kind in walls.Values.GroupBy(k => k).Where(g => g.Count() >= 8))
                for (int p = 0; p < 4; p++) if (!seen.ContainsKey(kind.Key * 4 + p)) strange.Add(kind.Key * 4 + p);
            foreach (var k in seen) ground[k.Key] = k.Value.Select((n, i) => n == 0 ? -1f : floor[k.Key][i] / (float)n).ToArray();
        }

        /// <summary>Which squares are floor beside a drawn line: every piece says what lies round it in the originals, the nearest pieces loudest.</summary>
        internal Dictionary<int, bool> Ground(IEnumerable<Step> row)
        {
            const int W = 2 * Around + 1;
            var sum = new Dictionary<int, (float yes, float all)>();
            foreach (Step p in row)
            {
                if (!ground.TryGetValue(PlaceKey(p.Kind, p.Tile), out float[] g)) continue;
                int s = CaveBrush.SquareOf(p.Tile);
                for (int i = 0; i < g.Length; i++)
                {
                    int dx = i % W - Around, dy = i / W - Around, x = s % 100 + dx, y = s / 100 + dy;
                    if (g[i] < 0 || x < 0 || y < 0 || x > 99 || y > 99) continue;
                    float d = dx * dx + dy * dy, weight = 1f / (0.3f + d * d);
                    // A piece that is always beside the same ground says more than one that is not.
                    weight *= 0.1f + Math.Abs(g[i] - 0.5f) * 2f;
                    sum.TryGetValue(y * 100 + x, out var t);
                    sum[y * 100 + x] = (t.yes + g[i] * weight, t.all + weight);
                }
            }
            return sum.ToDictionary(t => t.Key, t => t.Value.yes * 2f > t.Value.all);
        }
    }
}
