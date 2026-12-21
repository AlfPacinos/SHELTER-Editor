using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static class MapConstants
    {
        /// <summary>Maps keep 12 bits for an art number: art on line 4096 or later of its .lst file cannot be used.</summary>
        public const int ArtLimit = 4096;
        public const int SquareWidth = 100;
        public const int SquareHeight = 100;
        public const int SquareCount = SquareWidth * SquareHeight;
        public const int HexWidth = 200;
        public const int HexHeight = 200;
        public const int HexCount = HexWidth * HexHeight;
        public const int ElevationCount = 3;
        public const int NoTile = 1;
        public const uint EmptySquare = (1u << 16) | 1u;

        public const int FlagSaved = 0x1;
        public const int FlagElevationAbsent0 = 0x2;
        public const int FlagElevationAbsent1 = 0x4;
        public const int FlagElevationAbsent2 = 0x8;
        public const int ElevationAbsentMask = 0xE;

        public const int ObjectNoSave = 0x4;
        public const int PlayerObjectId = 18000;
        public const int ExitGridFirstPid = 0x05000010;
        public const int ExitGridLastPid = 0x05000017;
        public const int DefaultTopEdge = 0;
        public const int DefaultLeftEdge = 199;
        public const int DefaultRightEdge = 39800;
        public const int DefaultBottomEdge = 39999;

        public static int ElevationAbsentBit(int elevation)
        {
            return FlagElevationAbsent0 << elevation;
        }

        public static string[] RotationNames = { "NE", "E", "SE", "SW", "W", "NW" };
        public static string[] ElevationNames = { "Elevation 0", "Elevation 1", "Elevation 2" };
    }

    public static class PidUtil
    {
        public static int TypeOf(int pid)
        {
            return (int)(((uint)pid >> 24) & 0xFF);
        }

        public static int Low24(int pid)
        {
            return pid & 0xFFFFFF;
        }

        public static bool IsExitGrid(int pid)
        {
            return pid >= MapConstants.ExitGridFirstPid && pid <= MapConstants.ExitGridLastPid;
        }

        public static bool IsKnownObjectPid(int pid)
        {
            int type = TypeOf(pid);
            return type >= 0 && type <= 5 && (pid & 0xFFFFFF) != 0;
        }

        public static int ScriptTypeOfSid(int sid)
        {
            return (int)(((uint)sid >> 24) & 0xFF);
        }

        public static int PackBuiltTile(int tile, int elevation, int rotation)
        {
            return (tile & 0x03FFFFFF) | ((rotation & 7) << 26) | ((elevation & 7) << 29);
        }

        public static string TypeName(int pid)
        {
            switch (TypeOf(pid))
            {
                case 0: return "Item";
                case 1: return "Critter";
                case 2: return "Scenery";
                case 3: return "Wall";
                case 4: return "Tile";
                case 5: return "Misc";
                default: return "Unknown";
            }
        }

        public static string ItemSubtypeName(int subtype)
        {
            switch (subtype)
            {
                case 0: return "Armor";
                case 1: return "Container";
                case 2: return "Drug";
                case 3: return "Weapon";
                case 4: return "Ammo";
                case 5: return "Misc item";
                case 6: return "Key";
                default: return "Item";
            }
        }

        public static string ScenerySubtypeName(int subtype)
        {
            switch (subtype)
            {
                case 0: return "Door";
                case 1: return "Stairs";
                case 2: return "Elevator";
                case 3: return "Ladder up";
                case 4: return "Ladder down";
                case 5: return "Scenery";
                default: return "Scenery";
            }
        }
    }

    public static class MapNaming
    {
        public static string Normalize(string name)
        {
            string value = (name ?? "").Trim().ToUpperInvariant();
            if (value.EndsWith(".SAV", StringComparison.Ordinal)) value = value.Substring(0, value.Length - 4) + ".MAP";
            if (!value.EndsWith(".MAP", StringComparison.Ordinal)) value += ".MAP";
            return value;
        }

        public static string BaseName(string mapName)
        {
            string normalized = Normalize(mapName);
            return normalized.Substring(0, normalized.Length - 4);
        }

        public static bool IsValidMapName(string name, out string error)
        {
            error = null;
            string value = (name ?? "").Trim().ToUpperInvariant();
            if (!value.EndsWith(".MAP", StringComparison.Ordinal))
            {
                error = "The name must end with .MAP.";
                return false;
            }
            string stem = value.Substring(0, value.Length - 4);
            if (stem.Length < 1 || stem.Length > 8)
            {
                error = "The name before .MAP must have 1 to 8 characters (DOS 8.3 limit).";
                return false;
            }
            foreach (char c in stem)
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '$' || c == '~';
                if (!ok)
                {
                    error = "The name may only use A-Z, 0-9, _, -, $ and ~.";
                    return false;
                }
            }
            return true;
        }
    }
    public enum FalloutGame
    {
        Fallout1 = 19,
        Fallout2 = 20
    }

    [Flags]
    public enum CompatibilityOptions
    {
        None = 0,
        Sfall = 1,
        HiResPatch = 2
    }

    public enum ObjectType
    {
        Item = 0,
        Critter = 1,
        Scenery = 2,
        Wall = 3,
        Tile = 4,
        Misc = 5
    }

    public enum ScriptType
    {
        System = 0,
        Spatial = 1,
        Timed = 2,
        Item = 3,
        Critter = 4
    }
}
