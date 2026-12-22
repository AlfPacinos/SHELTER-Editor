using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Turning a group by 60 degrees, and places on the map that lead into it.</summary>
    public sealed partial class MapGroup
    {
        /// <summary>Why the group cannot turn, or null. Walls, tiles and exit grids have one picture, made for one direction.</summary>
        public string WhyNoTurn(FalloutMap map, GroupOptions options)
        {
            if (!options.Objects || Objects.Count == 0) return "There is nothing in the selection that can turn.";
            if (Objects.Any(o => o.ObjectType == ObjectType.Wall)) return "Walls have one fixed picture in this game, so a building cannot turn. Only critters, scenery and items can: select them without walls.";
            if (Objects.Any(o => o.ObjectType == ObjectType.Misc)) return "Exit grids and scroll blockers have one fixed picture, so they cannot turn. Select only critters, scenery and items.";
            bool floor = options.Floor && Squares.Any(s => !GroundFill.IsEmpty(map.Tiles[Level][s])), roof = options.Roof && Squares.Any(s => !GroundFill.IsEmpty(map.Tiles[Level][s] >> 16));
            if (floor || roof) return "Floors and roofs have fixed pictures in this game, so they cannot turn. Switch off Floor and Roof to turn only the critters, scenery and items.";
            return null;
        }

        /// <summary>Turns everything once to the right around the middle. False, with nothing changed, when a part would leave the map.</summary>
        internal bool Turn(FalloutMap map, ProtoDatabase db, GameArt art, bool moveStart)
        {
            int middle = Pivot;
            if (Objects.Any(o => HexShift.Turn(o.Tile, middle) < 0) || Zones.Any(z => HexShift.Turn(ZoneTile(z), middle) < 0)) return false;
            int start = HoldsStart ? HexShift.Turn(map.EnteringTile, middle) : -1;
            if (start >= 0 && moveStart) map.EnteringTile = start;
            else HoldsStart = false;
            // The picture of a table does not turn with its place, so its blockers are laid again in its own shape.
            var owned = new Dictionary<MapObject, List<MapObject>>();
            if (db != null && art != null)
                foreach (MapObject o in Objects.Where(o => !BuildingTemplate.IsBlocker(db, o.Pid) && o.ObjectType != ObjectType.Critter).ToList())
                {
                    List<MapObject> its = SceneryBlockers.Of(map, o, db, art, out _);
                    its.RemoveAll(b => !Objects.Contains(b));
                    if (its.Count > 0) owned[o] = its;
                    foreach (MapObject b in its) { map.RemoveObject(b); Objects.Remove(b); }
                }
            foreach (MapObject o in Objects)
            {
                o.Tile = HexShift.Turn(o.Tile, middle);
                o.Rotation = (o.Rotation + 1) % 6;
            }
            foreach (MapScriptRecord z in Zones) z.BuiltTile = ZoneAt(z, HexShift.Turn(ZoneTile(z), middle), Level);
            var now = new HashSet<MapObject>(Objects);
            var before = new HashSet<MapObject>(map.Objects[Level]);
            foreach (var pair in owned) SceneryBlockers.PutAgain(map, pair.Key, db, art, pair.Value);
            now.UnionWith(map.Objects[Level].Where(o => !before.Contains(o)));
            Objects.Clear();
            Objects.AddRange(map.Objects[Level].Where(now.Contains));
            Squares = new HashSet<int>(Objects.Select(o => HexShift.SquareOf(o.Tile)));
            Lift = null;
            return true;
        }

        /// <summary>Objects whose picture is the same in every direction.</summary>
        internal int SamePicture(GameArt art)
        {
            if (art == null) return 0;
            return Objects.Count(o => (o.Flags & 1) == 0 && o.ObjectType != ObjectType.Critter && art.GetObjectFrame(o.Fid, 0, 0) is FrmFrame a && art.GetObjectFrame(o.Fid, 1, 0) is FrmFrame b && (a == b || a.Width == b.Width && a.Height == b.Height && a.Pixels.SequenceEqual(b.Pixels)));
        }

        /// <summary>Exit grids, stairs and ladders of this map that lead to a place the group stood on when it was picked up.</summary>
        internal int LinksToOldPlace(FalloutMap map, ProtoDatabase db, System.Func<MapLink, bool> here)
        {
            if (Lift == null || Lift.Pasted || Lift.By == UnityEngine.Vector2Int.zero) return 0;
            bool Old(int tile, int level) { return level == Level && tile >= 0 && tile < MapConstants.HexCount && Lift.CoversHex(tile, UnityEngine.Vector2Int.zero); }
            int count = 0;
            foreach (MapObject o in map.AllTopLevelObjects())
            {
                if (MapLink.TryRead(o, db, map.Version, out MapLink l) && !l.Nowhere && !l.ToWorld && !l.ToTown && Old(l.Hex, l.Level) && here(l)) count++;
            }
            return count;
        }
    }
}
