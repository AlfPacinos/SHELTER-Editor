using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What to ask of a new plan.</summary>
    public sealed class EncounterWish
    {
        public string Terrain = "Desert";
        /// <summary>The map that gives the frame; empty takes any of the terrain.</summary>
        public string Map = "";
        public int Seed = 1, Lots = 2, Small = 8, Woods = 0, Rough = 30, Streets = 2, Ruins = 18;
    }

    /// <summary>Makes a plan for an encounter map: a camp of lots close together, forest around it and open ways between.</summary>
    public static class EncounterPlanner
    {
        private const int Tries = 60;
        /// <summary>Too little to be the middle of a camp. They can still be picked by hand.</summary>
        private static readonly string[] Plain = { "Junk", "Rocks and bones", "Graves" };

        public static EncounterPlan Make(EncounterKit kit, EncounterWish wish)
        {
            var random = new Random(wish.Seed);
            List<EncounterKit.Backdrop> backs = kit.Backdrops.Where(b => b.Terrain == wish.Terrain && (wish.Map.Length == 0 || b.Map == wish.Map)).ToList();
            if (backs.Count == 0) return null;
            var plan = new EncounterPlan { Backdrop = backs[random.Next(backs.Count)], Seed = wish.Seed, Rough = wish.Rough };
            EncounterKit.Backdrop back = plan.Backdrop;
            plan.Start = back.Start;
            List<int> places = back.Ground.Where(s => BuildingGeometry.HexesOf(s).All(h => back.Open.Contains(h) && !back.Solid.Contains(h))).OrderBy(s => s).ToList();
            if (places.Count == 0) return plan;

            // The middle of the camp: away from the player, but on the same screen.
            int start = HexShift.SquareOf(plan.Start), camp = places.Where(s => Far(s, start) >= 7 && Far(s, start) <= 14).DefaultIfEmpty(places[random.Next(places.Count)]).OrderBy(s => random.Next()).First();
            var used = new HashSet<EncounterKit.Lot>();
            if (wish.Terrain == "City") Build(plan, kit, wish, places, random);
            List<EncounterKit.Lot> homes = kit.Lots.Where(l => !Plain.Contains(l.Kind)).ToList();
            for (int i = 0; i < wish.Lots; i++) AddLot(plan, homes, used, places, camp, i == 0 ? 6 : 14 + i * 3, random);
            Grow(plan, wish.Woods, camp, random);
            var taken = new HashSet<int>(plan.Lots.SelectMany(l => l.Squares()).SelectMany(s => GroupGround.Near(s, true).Concat(new[] { s })));
            for (int i = 0; i < wish.Small && kit.Small.Count > 0; i++) AddSmall(plan, kit.Small, places, taken, random);
            return plan;
        }

        /// <summary>Old streets that cross the map, and ruins along them.</summary>
        private static void Build(EncounterPlan plan, EncounterKit kit, EncounterWish wish, List<int> places, Random random)
        {
            plan.Paved = new HashSet<int>();
            List<string> kinds = kit.Streets == null ? new List<string>() : kit.Streets.Kinds().Where(k => kit.Streets.Best(k, 0).Worn).ToList();
            int left = places.Min(s => s % 100), right = places.Max(s => s % 100), top = places.Min(s => s / 100), bottom = places.Max(s => s / 100);
            var across = new List<int>();
            for (int i = 0; i < wish.Streets && kinds.Count > 0; i++)
            {
                bool row = i % 2 == 0;
                int middle = row ? (top + bottom) / 2 : (left + right) / 2, at = middle + random.Next(-7, 8);
                // Streets that run the same way keep a block of houses between them.
                if (i >= 2) at = across[i - 2] + (across[i - 2] > middle ? -18 : 18) + random.Next(-2, 3);
                across.Add(at);
                string kind = kinds[i == 0 ? 0 : random.Next(kinds.Count)];
                int from = row ? at * 100 + Math.Max(0, left - 2) : Math.Max(0, top - 2) * 100 + at, to = row ? at * 100 + Math.Min(99, right + 2) : Math.Min(99, bottom + 2) * 100 + at;
                plan.Streets.Add((kind, from, to));
                plan.Paved.UnionWith(kit.Streets.Squares(kind, from, to));
            }
            var beside = new HashSet<int>(plan.Paved);
            for (int i = 0; i < 6; i++) beside.UnionWith(beside.ToList().SelectMany(s => GroupGround.Near(s, false)));
            var used = new HashSet<EncounterKit.Lot>();
            for (int n = 0, t = 0; n < wish.Ruins && t < Tries * 20 && kit.Ruins.Count > 0; t++)
            {
                if (used.Count == kit.Ruins.Count) used.Clear();
                List<EncounterKit.Lot> free = kit.Ruins.Where(r => !used.Contains(r)).ToList();
                EncounterKit.Lot ruin = free[random.Next(free.Count)];
                int at = places[random.Next(places.Count)];
                // Most ruins stand along a street, a few behind them.
                if (beside.Count > 0 && n % 4 != 3 && !beside.Contains(at) || plan.Problem(ruin, at % 100, at / 100) != null) continue;
                plan.Lots.Add(new EncounterPlan.Spot { Lot = ruin, X = at % 100, Y = at / 100 });
                used.Add(ruin);
                n++;
            }
        }

        private static double Far(int a, int b)
        {
            // On screen a row is steeper than a column, but close enough to round.
            int x = a % 100 - b % 100, y = a / 100 - b / 100;
            return Math.Sqrt(x * x + y * y);
        }

        /// <summary>One more lot of the plan; another kind than the last ones when there is one. False when no place was found.</summary>
        public static bool AddLot(EncounterPlan plan, List<EncounterKit.Lot> all, HashSet<EncounterKit.Lot> used, List<int> places, int around, int reach, Random random)
        {
            for (int t = 0; t < Tries; t++)
            {
                List<EncounterKit.Lot> free = all.Where(l => !used.Contains(l)).ToList();
                if (free.Count == 0) return false;
                // By kind first: there are many tents and only two corrals.
                List<string> kinds = free.Select(l => l.Kind).Distinct().ToList();
                List<string> fresh = kinds.Where(k => plan.Lots.All(l => l.Lot.Kind != k)).ToList();
                if (fresh.Count > 0 && random.Next(3) > 0) kinds = fresh;
                string kind = kinds[random.Next(kinds.Count)];
                List<EncounterKit.Lot> list = free.Where(l => l.Kind == kind).ToList();
                EncounterKit.Lot lot = list[random.Next(list.Count)];
                List<int> near = places.Where(s => Far(s, around) <= reach + t / 4).ToList();
                if (near.Count == 0) continue;
                int at = near[random.Next(near.Count)];
                if (plan.Problem(lot, at % 100, at / 100) != null) continue;
                plan.Lots.Add(new EncounterPlan.Spot { Lot = lot, X = at % 100, Y = at / 100 });
                used.Add(lot);
                return true;
            }
            return false;
        }

        private static void AddSmall(EncounterPlan plan, List<EncounterKit.Lot> all, List<int> places, HashSet<int> taken, Random random)
        {
            for (int t = 0; t < Tries; t++)
            {
                // Bones and plants lie around everywhere; a wreck or a grave is rare.
                int roll = random.Next(100);
                string kind = roll < 60 ? "Rocks and bones" : roll < 80 ? "Garden" : roll < 90 ? "Junk" : roll < 95 ? "Wreck" : "Graves";
                if (roll >= 90 && plan.Small.Any(l => l.Lot.Kind == kind)) continue;
                List<EncounterKit.Lot> list = all.Where(l => l.Kind == kind).ToList();
                if (list.Count == 0) continue;
                int at = places[random.Next(places.Count)];
                var spot = new EncounterPlan.Spot { Lot = list[random.Next(list.Count)], X = at % 100, Y = at / 100 };
                if (plan.Problem(spot.Lot, spot.X, spot.Y) != null || spot.Squares().Any(taken.Contains)) continue;
                plan.Small.Add(spot);
                foreach (int s in spot.Squares()) for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) taken.Add(s + y * 100 + x);
                return;
            }
        }

        /// <summary>Forest in clumps of different sizes, with ways from the camp and the player to the sides.</summary>
        private static void Grow(EncounterPlan plan, int percent, int camp, Random random)
        {
            if (percent <= 0) return;
            EncounterKit.Backdrop back = plan.Backdrop;
            List<int> open = back.Ground.Where(s => BuildingGeometry.HexesOf(s).Any(h => back.Open.Contains(h) || back.Exits.Contains(h))).OrderBy(s => s).ToList();
            if (open.Count == 0) return;
            var ways = new HashSet<int>();
            int start = HexShift.SquareOf(plan.Start);
            Way(ways, camp, start, 2, random);
            double turn = random.NextDouble() * Math.PI * 2;
            int arms = 3 + random.Next(2);
            for (int i = 0; i < arms; i++)
            {
                double a = turn + Math.PI * 2 * i / arms + (random.NextDouble() - 0.5) * 0.7;
                int from = i % 2 == 0 ? camp : start;
                Way(ways, from, Clamp(from % 100 + 60 * Math.Cos(a)) + 100 * Clamp(from / 100 + 60 * Math.Sin(a)), 1, random);
            }
            foreach (EncounterPlan.Spot l in plan.Lots) foreach (int s in l.Squares()) foreach (int n in GroupGround.Near(s, true)) { ways.Add(n); ways.Add(s); }
            int want = open.Count * percent / 100, have = 0;
            var inside = new HashSet<int>(open);
            for (int t = 0; t < 400 && have < want; t++)
            {
                int at = open[random.Next(open.Count)], radius = 3 + random.Next(5);
                double stretch = 0.6 + random.NextDouble() * 0.8, wave = random.NextDouble() * 6;
                for (int y = -radius * 2; y <= radius * 2; y++)
                    for (int x = -radius * 2; x <= radius * 2; x++)
                    {
                        int px = at % 100 + x, py = at / 100 + y;
                        if (px < 0 || py < 0 || px > 99 || py > 99) continue;
                        double d = Math.Sqrt(x * x * stretch + y * y / stretch) + Math.Sin(Math.Atan2(y, x) * 3 + wave);
                        int s = py * 100 + px;
                        if (d > radius || !inside.Contains(s) || ways.Contains(s) || plan.Woods[s]) continue;
                        plan.Woods[s] = true;
                        have++;
                    }
            }
        }

        private static int Clamp(double v) { return Math.Max(0, Math.Min(99, (int)Math.Round(v))); }

        /// <summary>A way that wanders a little from one square to another.</summary>
        private static void Way(HashSet<int> ways, int from, int to, int half, Random random)
        {
            double x = from % 100, y = from / 100, bend = 0;
            for (int i = 0; i < 160 && Math.Abs(x - to % 100) + Math.Abs(y - to / 100) > 1.5; i++)
            {
                bend = Math.Max(-0.7, Math.Min(0.7, bend + (random.NextDouble() - 0.5) * 0.35));
                double a = Math.Atan2(to / 100 - y, to % 100 - x) + bend;
                x += Math.Cos(a); y += Math.Sin(a);
                for (int dy = -half; dy <= half; dy++) for (int dx = -half; dx <= half; dx++) ways.Add(Clamp(y + dy) * 100 + Clamp(x + dx));
            }
        }
    }
}
