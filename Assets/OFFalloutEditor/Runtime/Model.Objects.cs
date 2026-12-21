using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed class MapObject
    {
        public int Id;
        public int Tile = -1;
        public int X;
        public int Y;
        public int Sx;
        public int Sy;
        public int Frame;
        public int Rotation;
        public int Fid;
        public int Flags;
        public int Elevation;
        public int Pid;
        public int Cid = -1;
        public int LightDistance;
        public int LightIntensity;
        public int Outline;
        public int Sid = -1;
        public int ScriptIndex = -1;
        public int InventoryCapacity;
        public int InventoryPointer;
        public readonly List<InventoryEntry> Inventory = new List<InventoryEntry>();
        public int[] Data = new int[0];

        public ObjectType ObjectType
        {
            get { return (ObjectType)PidUtil.TypeOf(Pid); }
        }

        /// <summary>Deep copy with the same IDs and script links.</summary>
        public MapObject Clone()
        {
            var copy = new MapObject
            {
                Id = Id, Tile = Tile, X = X, Y = Y, Sx = Sx, Sy = Sy, Frame = Frame, Rotation = Rotation,
                Fid = Fid, Flags = Flags, Elevation = Elevation, Pid = Pid, Cid = Cid,
                LightDistance = LightDistance, LightIntensity = LightIntensity, Outline = Outline,
                Sid = Sid, ScriptIndex = ScriptIndex, InventoryCapacity = InventoryCapacity, InventoryPointer = InventoryPointer,
                Data = Data == null ? new int[0] : (int[])Data.Clone()
            };
            foreach (InventoryEntry entry in Inventory)
                copy.Inventory.Add(new InventoryEntry { Quantity = entry.Quantity, Item = entry.Item == null ? null : entry.Item.Clone() });
            return copy;
        }
    }

    public sealed class InventoryEntry
    {
        public int Quantity = 1;
        public MapObject Item;
    }

    /// <summary>One record in one of the five MAP script lists.</summary>
    public sealed class MapScriptRecord
    {
        public int Sid;
        public int Field4 = -1;
        public int BuiltTile;
        public int Radius;
        public int Time;
        public int Flags;
        public int Index;
        public int Program;
        public int OwnerId = -1;
        public int LocalVarsOffset = -1;
        public int LocalVarsCount;
        public int ReturnValue;
        public int Action;
        public int FixedParam;
        public int ActionBeingUsed = -1;
        public int ScriptOverrides;
        public int Field48;
        public int HowMuch;
        public int Field50;

        public MapScriptRecord Clone()
        {
            return (MapScriptRecord)MemberwiseClone();
        }
    }

    public sealed class EdgeBlock
    {
        public int Elevation;
        public int Left = MapConstants.DefaultLeftEdge;
        public int Top = MapConstants.DefaultTopEdge;
        public int Right = MapConstants.DefaultRightEdge;
        public int Bottom = MapConstants.DefaultBottomEdge;
        /// <summary>Version 2 .edg data (angled edges and flags, 5 words) of the first block of a level; null for version 1.</summary>
        public int[] Version2Data;
    }

    /// <summary>Complete editable representation of one Fallout MAP file.</summary>
}
