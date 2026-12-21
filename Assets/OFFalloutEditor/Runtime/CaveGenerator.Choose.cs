using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Picks a module for every cell of the plan, so that openings and walls line up with all four neighbours.</summary>
    public static partial class CaveGenerator
    {
        private const int M = CaveModules.Size, MG = 100 / M, Sweeps = 6;

        /// <summary>What a cell needs: open sides, open corners (inside a room), and about how much floor.</summary>
        private struct Need { public int Sides, Corners; public float Fill; }

        private static Need NeedOf(Func<int, int, bool> on, int gx, int gy)
        {
            bool n = on(gx, gy - 1), e = on(gx + 1, gy), s = on(gx, gy + 1), w = on(gx - 1, gy);
            var need = new Need
            {
                Sides = (n ? CaveModules.N : 0) | (e ? CaveModules.E : 0) | (s ? CaveModules.S : 0) | (w ? CaveModules.W : 0),
                // Four cells that meet are one room: the corner between them is floor.
                Corners = (n && w && on(gx - 1, gy - 1) ? 1 : 0) | (n && e && on(gx + 1, gy - 1) ? 2 : 0) | (s && e && on(gx + 1, gy + 1) ? 4 : 0) | (s && w && on(gx - 1, gy + 1) ? 8 : 0)
            };
            // Cells of a room take open modules; tunnel cells take narrow ones.
            need.Fill = need.Corners == 0 ? 0.35f : 0.55f + 0.1f * Bits((ulong)need.Corners);
            return need;
        }

        /// <summary>
        /// The first sweep fills the cells; the next ones choose each cell again with all its neighbours known, until the
        /// modules fit together as well as they can.
        /// </summary>
        private static CaveModules.Module[,] ChooseModules(Kit kit, Func<int, int, bool> on, Random random, out int exact)
        {
            var placed = new CaveModules.Module[MG, MG];
            var used = new Dictionary<CaveModules.Module, int>();
            // The same small luck for a module in every sweep, so the choice settles; another seed gives another cave.
            var luck = new Dictionary<CaveModules.Module, double>();
            foreach (CaveModules.Module m in kit.Modules) luck[m] = 3 * random.NextDouble();
            exact = 0;
            for (int sweep = 0; sweep < Sweeps; sweep++)
            {
                bool changed = false;
                exact = 0;
                for (int gy = 0; gy < MG; gy++)
                    for (int gx = 0; gx < MG; gx++)
                    {
                        if (!on(gx, gy)) continue;
                        Need need = NeedOf(on, gx, gy);
                        CaveModules.Module old = placed[gx, gy], best = null;
                        if (need.Corners == 15) best = Interior;
                        else
                        {
                            if (old != null) used[old]--;
                            double bestScore = double.MaxValue;
                            foreach (CaveModules.Module m in kit.Modules)
                            {
                                double score = 40 * Bits((ulong)(m.Sides ^ need.Sides)) + 25 * Bits((ulong)(m.Corners ^ need.Corners)) + 5 * Math.Abs(m.Fill - need.Fill) + luck[m];
                                if (score >= bestScore) continue;
                                // Pieces of other caves with the same art come after the picked cave's own.
                                if (!kit.Own.Contains(m.Source)) score += 4;
                                if (used.TryGetValue(m, out int times)) score += 3 * times;
                                if (gy > 0) score += Seam(m, 0, placed[gx, gy - 1], 2);
                                if (gx < MG - 1) score += Seam(m, 1, placed[gx + 1, gy], 3);
                                if (gy < MG - 1) score += Seam(m, 2, placed[gx, gy + 1], 0);
                                if (gx > 0) score += Seam(m, 3, placed[gx - 1, gy], 1);
                                if (score < bestScore) { bestScore = score; best = m; }
                            }
                            if (best == null) continue;
                            used[best] = used.TryGetValue(best, out int n) ? n + 1 : 1;
                        }
                        if (best != old) changed = true;
                        placed[gx, gy] = best;
                        if (best.Sides == need.Sides && best.Corners == need.Corners) exact++;
                    }
                if (!changed) break;
            }
            return placed;
        }

        /// <summary>
        /// How badly two facing openings miss each other. Walls run on over the seam when both ends of the openings are at the
        /// same squares, so each square of difference counts; openings that do not meet at all count much more.
        /// </summary>
        private static double Seam(CaveModules.Module a, int sideA, CaveModules.Module b, int sideB)
        {
            if (b == null || !a.Open(sideA) || !b.Open(sideB)) return 0;
            int overlap = Math.Min(a.To[sideA], b.To[sideB]) - Math.Max(a.From[sideA], b.From[sideB]) + 1;
            return 4 * (Math.Abs(a.From[sideA] - b.From[sideB]) + Math.Abs(a.To[sideA] - b.To[sideB])) + (overlap < 3 ? 30 : 0);
        }
    }
}
