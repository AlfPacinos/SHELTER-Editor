using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What stands where on a new encounter map. Nothing is built yet, so it can be changed freely.</summary>
    public sealed class EncounterPlan
    {
        public const int Size = 100;

        /// <summary>A lot and the square its middle stands on.</summary>
        public sealed class Spot
        {
            public EncounterKit.Lot Lot;
            public int X, Y;
            public Spot Copy() { return new Spot { Lot = Lot, X = X, Y = Y }; }
            public IEnumerable<int> Squares() { return Lot.Shape.Select(s => (Y + s.y) * Size + X + s.x); }
            public bool Fits { get { return Lot.Shape.All(s => X + s.x >= 0 && Y + s.y >= 0 && X + s.x < Size && Y + s.y < Size); } }
        }

        /// <summary>Somebody who always stands at the same hex. Rotation -1: looks at the player.</summary>
        public sealed class Person
        {
            public EncounterFoe Foe;
            public int Tile, Rotation = -1;
        }

        public EncounterKit.Backdrop Backdrop;
        public readonly List<Person> People = new List<Person>();
        public int Seed = 1;
        /// <summary>Rough ground with grass, in percent of the map.</summary>
        public int Rough = 30;
        public int Start;
        public readonly List<(string kind, int from, int to)> Streets = new List<(string, int, int)>();
        public readonly List<Spot> Lots = new List<Spot>(), Small = new List<Spot>();
        /// <summary>Squares with forest.</summary>
        public readonly bool[] Woods = new bool[Size * Size];

        /// <summary>Squares of the streets, so ruins stand beside them.</summary>
        public HashSet<int> Paved;

        public EncounterPlan Clone()
        {
            var p = new EncounterPlan { Backdrop = Backdrop, Seed = Seed, Rough = Rough, Start = Start, Paved = Paved };
            p.Streets.AddRange(Streets);
            p.Lots.AddRange(Lots.Select(l => l.Copy()));
            p.Small.AddRange(Small.Select(l => l.Copy()));
            p.People.AddRange(People.Select(m => new Person { Foe = m.Foe, Tile = m.Tile, Rotation = m.Rotation }));
            Array.Copy(Woods, p.Woods, Woods.Length);
            return p;
        }

        /// <summary>Forest in a round spot; what is painted on lots, cliffs and around the start is left out when the map is built.</summary>
        public void PaintWoods(int square, int radius, bool on)
        {
            for (int y = Math.Max(0, square / Size - radius); y <= Math.Min(Size - 1, square / Size + radius); y++)
                for (int x = Math.Max(0, square % Size - radius); x <= Math.Min(Size - 1, square % Size + radius); x++)
                    if ((x - square % Size) * (x - square % Size) + (y - square / Size) * (y - square / Size) <= radius * radius + 1) Woods[y * Size + x] = on;
        }

        /// <summary>Why a lot cannot stand on a place, or null.</summary>
        public string Problem(EncounterKit.Lot lot, int x, int y, Spot except = null)
        {
            var spot = new Spot { Lot = lot, X = x, Y = y };
            if (!spot.Fits) return "It would stand outside the map.";
            var squares = new HashSet<int>(spot.Squares());
            if (squares.Any(s => !Backdrop.Ground.Contains(s) || BuildingGeometry.HexesOf(s).Any(h => !Backdrop.Open.Contains(h)))) return "It needs open ground inside the exits, away from cliffs and water.";
            if (squares.SelectMany(BuildingGeometry.HexesOf).Any(Backdrop.Solid.Contains)) return "A part of the land that stays is in the way.";
            if (HexLattice.Disc(Start, 2).Any(h => squares.Contains(HexShift.SquareOf(h)))) return "The player starts there.";
            if (lot.Ruin != null && Paved != null && squares.Any(Paved.Contains)) return "It would stand on the street.";
            var near = new HashSet<int>(squares.SelectMany(s => GroupGround.Near(s, true)).Concat(squares));
            if (Lots.Any(l => l != except && l.Squares().Any(near.Contains))) return "Another lot is too close.";
            return null;
        }
    }
}
