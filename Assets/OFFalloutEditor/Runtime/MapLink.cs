namespace OFFalloutEditor
{
    /// <summary>Where an exit grid, a ladder or stairs lead, read from and written to the object's data words.</summary>
    public struct MapLink
    {
        public enum LinkKind { None, ExitGrid, Stairs, LadderUp, LadderDown }

        /// <summary>Map numbers of an exit grid with a meaning of their own. The game reads 0 as the world map too.</summary>
        public const int WorldMap = -2, TownMap = -1;
        /// <summary>Nearly every ladder and stairs of the original maps turn the player to the viewer.</summary>
        public const int UsualTurn = 3;

        public LinkKind Kind;
        public int Map, Hex, Level, Turn;
        /// <summary>False for a Fallout 1 ladder: it has no map and stays on its own.</summary>
        public bool HasMap;

        public bool IsExit { get { return Kind == LinkKind.ExitGrid; } }
        public bool ToWorld { get { return IsExit && (Map == WorldMap || Map == 0); } }
        public bool ToTown { get { return IsExit && Map == TownMap; } }
        public bool Nowhere { get { return !IsExit && Hex < 0; } }

        /// <summary>own: the number of the map the object is on, or less than 1 when it has none.</summary>
        public bool StaysOn(int own)
        {
            if (own > 0 && Map == own) return true;
            return !IsExit && (!HasMap || Map <= 0);
        }

        public static LinkKind KindOf(int pid, ProtoDatabase db)
        {
            if (PidUtil.IsExitGrid(pid)) return LinkKind.ExitGrid;
            if (db == null || PidUtil.TypeOf(pid) != (int)ObjectType.Scenery) return LinkKind.None;
            switch (db.SubtypeOf(pid) ?? -1)
            {
                case 1: return LinkKind.Stairs;
                case 3: return LinkKind.LadderUp;
                case 4: return LinkKind.LadderDown;
                default: return LinkKind.None;
            }
        }

        private static void Places(LinkKind kind, int version, out int map, out int place)
        {
            if (kind == LinkKind.Stairs) { map = version == 19 ? 1 : 2; place = version == 19 ? 2 : 1; }
            else { map = version == 19 ? -1 : 1; place = version == 19 ? 1 : 2; }
        }

        public static bool TryRead(MapObject o, ProtoDatabase db, int version, out MapLink link)
        {
            link = default;
            if (o == null || o.Data == null) return false;
            LinkKind kind = KindOf(o.Pid, db);
            if (kind == LinkKind.None) return false;
            if (kind == LinkKind.ExitGrid)
            {
                if (o.Data.Length < 5) return false;
                link = new MapLink { Kind = kind, HasMap = true, Map = o.Data[1], Hex = o.Data[2], Level = o.Data[3], Turn = o.Data[4] };
                return true;
            }
            Places(kind, version, out int map, out int place);
            if (o.Data.Length <= place || o.Data.Length <= map) return false;
            int p = o.Data[place];
            link = new MapLink { Kind = kind, HasMap = map > 0, Map = map > 0 ? o.Data[map] : 0, Hex = -1 };
            if (p != -1) { link.Hex = p & 0x03FFFFFF; link.Turn = (p >> 26) & 7; link.Level = (p >> 29) & 7; }
            return true;
        }

        /// <summary>Writes the target into an object of the same kind. The map number is taken as it is.</summary>
        public void Write(MapObject o, int version)
        {
            if (IsExit) { o.Data[1] = Map; o.Data[2] = Hex; o.Data[3] = Level; o.Data[4] = Turn; return; }
            Places(Kind, version, out int map, out int place);
            if (map > 0) o.Data[map] = Map;
            o.Data[place] = Hex < 0 ? -1 : PidUtil.PackBuiltTile(Hex, Level, Turn);
        }

        /// <summary>The map number for "this map": the original stairs hold -1 there, the ladders 0, an exit grid needs the real one.</summary>
        public static int NumberHere(LinkKind kind, int own)
        {
            return kind == LinkKind.ExitGrid ? own : kind == LinkKind.Stairs ? -1 : 0;
        }
    }
}
