using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Another floor for a house: a basement or an upper floor on a free level, with stairs or ladders both ways. Rooms, ground
    /// and covers follow the game's own maps: basements lie in dark rock, upper floors in the black.
    /// </summary>
    public sealed partial class BuildingLevels
    {
        /// <summary>Room round a new floor that must be free of other things.</summary>
        private const int Margin = 6;

        private readonly FalloutMap map;
        private readonly ProtoDatabase db;
        private readonly GameArt art;
        private readonly Dictionary<string, ProtoInfo> byArt;
        private readonly int from, own;
        private readonly bool basement;
        private readonly BuildingFootprint house;

        /// <summary>The new level, and where the player arrives on it.</summary>
        public int Level = -1, Arrival = -1;
        public MapObject Here, There;
        public BuildingEdit Result = new BuildingEdit();

        private BuildingLevels(FalloutMap map, int from, ProtoDatabase db, GameArt art, Dictionary<string, ProtoInfo> byArt,
            BuildingFootprint house, bool basement, int own)
        {
            this.map = map; this.from = from; this.db = db; this.art = art;
            this.byArt = byArt; this.house = house; this.basement = basement; this.own = own;
        }

        /// <summary>Builds the floor for the house under a hex. When something does not fit, the map stays as it was.</summary>
        public static BuildingLevels Add(FalloutMap map, int from, ProtoDatabase db, GameArt art, IList<BuildingTemplate> styles,
            int tile, bool basement, int own)
        {
            BuildingFootprint house = BuildingFootprint.Find(map, from, db, styles, tile);
            Dictionary<string, ProtoInfo> byArt = house.Problem != null ? null : BuildingKit.IndexArt(db, art);
            var trial = new BuildingLevels(house.Problem != null ? map : map.Clone(), from, db, art, byArt, house, basement, own);
            if (!trial.Build()) return trial;
            var real = new BuildingLevels(map, from, db, art, byArt, house, basement, own);
            real.Build();
            return real;
        }

        private bool No(string why) { Result.Done = false; Result.Message = why; return false; }

        private string Noun { get { return basement ? "basement" : "upper floor"; } }

        private bool Build()
        {
            if (house.Problem != null) return No(house.Problem);

            foreach (MapObject o in map.Objects[from].Where(o => o.Tile >= 0 && InBox(o.Tile, 0)))
            {
                if (!MapLink.TryRead(o, db, map.Version, out MapLink l) || l.IsExit || l.Nowhere || !l.StaysOn(own)) continue;
                if (l.Level == from || Way(o) != (basement ? -1 : 1)) continue;
                return No("This house has a way " + (basement ? "down" : "up") + " already, to elevation " + l.Level + ". For one more floor "
                    + (basement ? "below" : "above") + " that one, go there and click.");
            }
            BuildingTemplate style = StyleFor(house.Style);
            style.Snap(house.X0, house.Y0, house.X1, house.Y1, out int x0, out int y0, out int w, out int h);
            Level = FreeLevel(x0, y0, w, h);
            if (Level < 0) return No("No level is free for " + (basement ? "a basement" : "an upper floor") + ". A map has three levels, and the others are in use at this place.");
            map.EnsureElevation(Level);
            Result = style.StampRoom(map, Level, db, x0, y0, w, h);
            if (basement && style.Kit.Key == Cellar) PaintCellar(x0, y0, w, h);
            Surround(style, x0, y0, w, h);
            if (!Connect(x0, y0, w, h, out string way)) return No("There is no room for stairs or a ladder in this room. Clear some floor at its back wall, or click another room of the house.");
            AddLights(x0, y0, w, h);
            Result.Done = true;
            Result.Message = "Added " + (basement ? "a basement" : "an upper floor") + " of " + w + " x " + h + " hexes on elevation " + Level + ", with " + way
                + " both ways. You see it now. Double click the " + (way == "ladders" ? "ladder" : way) + " to go back.";
            return true;
        }

        private bool InBox(int tile, int more)
        {
            int x = BuildingGeometry.Hx(tile), y = BuildingGeometry.Hy(tile);
            return x >= house.X0 - more && x <= house.X1 + more && y >= house.Y0 - more && y <= house.Y1 + more;
        }

        /// <summary>1 for a way up, -1 for a way down, 0 for stairs that do not tell.</summary>
        private int Way(MapObject o)
        {
            MapLink.LinkKind kind = MapLink.KindOf(o.Pid, db);
            if (kind == MapLink.LinkKind.Stairs) return o.Pid == StairsUp ? 1 : o.Pid == StairsDown ? -1 : 0;
            return kind == MapLink.LinkKind.LadderUp ? 1 : -1;
        }

        internal const string Cellar = "cellar", Upstairs = "upstairs";
        private const string Plaster = "nec094 nec096 nec095 nec098 nec097 nec099 nec100 nec096", PlasterSide = "nec102 nec103 nec106 nec109";

        /// <summary>
        /// The walls of the new floor. Under town houses the game has brick rooms with a plaster front, and above its brick and panel
        /// houses plaster rooms. Vaults, bases, ships and your own styles keep their walls.
        /// </summary>
        private BuildingTemplate StyleFor(BuildingTemplate style)
        {
            string key = style.Kit.Key;
            bool brick = key.StartsWith("brick") || key == "panel" || key == "dark" || key == "plaster";
            bool town = brick || key == "shack" || key == "patched" || key == "adobe" || key == "ware";
            BuildingKit kit = null;
            if (basement && town) kit = Kit(Cellar, "nec052 nec053 nec058 nec059", Plaster, PlasterSide, "nec060-062");
            else if (!basement && brick) kit = Kit(Upstairs, Plaster, Plaster, PlasterSide, PlasterSide);
            // The outer adobe walls show their outside, which an upper floor does not have.
            if (!basement && kit == null) kit = style.Inner.Kit;
            var made = new BuildingTemplate { Kit = kit ?? style.Kit, Family = style.Family, Label = style.Label };
            for (int i = 0; i < 4; i++) made.Floor[i] = style.Floor[i];
            return made;
        }

        private BuildingKit Kit(string key, string back, string front, string left, string right)
        {
            var kit = new BuildingKit { Key = key, Label = Noun, Corners = BuildingKit.Names(key == Cellar ? "nec120 nec152 nec123 nec118" : "nec120 nec101 nec123 nec118") };
            kit.Walls[BuildingKit.Back] = BuildingKit.Names(back);
            kit.Walls[BuildingKit.Front] = BuildingKit.Names(front);
            kit.Walls[BuildingKit.Left] = BuildingKit.Names(left);
            kit.Walls[BuildingKit.Right] = BuildingKit.Names(right);
            return kit.Resolve(byArt) ? kit : null;
        }

        /// <summary>A level of the same kind with free ground at this place, else one that is not used yet.</summary>
        private int FreeLevel(int x0, int y0, int w, int h)
        {
            var others = Enumerable.Range(0, MapConstants.ElevationCount).Where(e => e != from).ToList();
            foreach (int e in others) if (GroundOf(e) == Wanted && IsFree(e, x0, y0, w, h)) return e;
            foreach (int e in others) if (GroundOf(e) == LevelGround.None) return e;
            return -1;
        }

        private bool IsFree(int e, int x0, int y0, int w, int h)
        {
            bool Near(int tile)
            {
                int x = BuildingGeometry.Hx(tile), y = BuildingGeometry.Hy(tile);
                return x >= x0 - Margin && x < x0 + w + Margin && y >= y0 - Margin && y < y0 + h + Margin;
            }
            if (map.Objects[e].Any(o => o.Tile >= 0 && Near(o.Tile) && o.Pid != ScrollBlocker)) return false;
            for (int s = 0; s < MapConstants.SquareCount; s++)
            {
                int floor = (int)(map.Tiles[e][s] & 0x0FFF);
                if (floor > MapConstants.NoTile && !IsGround(floor) && BuildingGeometry.HexesOf(s).Any(Near)) return false;
            }
            return true;
        }
    }
}
