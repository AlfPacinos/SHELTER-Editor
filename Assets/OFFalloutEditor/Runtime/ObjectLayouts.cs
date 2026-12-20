namespace OFFalloutEditor
{
    /// <summary>
    /// Names and sizes of the per-object words that follow the common object data.
    /// These match Fallout 2 CE's objectDataRead / objectDataWrite.
    /// </summary>
    public static class ObjectLayouts
    {
        private static readonly string[] CritterLabels =
        {
            "Reaction", "Damage last turn", "Maneuver", "Action points", "Combat results",
            "AI packet", "Team", "Who hit me", "Hit points", "Radiation", "Poison"
        };

        public static string[] Labels(int pid, int? subtype, int version)
        {
            int type = PidUtil.TypeOf(pid);
            if (type == (int)ObjectType.Critter) return CritterLabels;

            if (type == (int)ObjectType.Item)
            {
                switch (subtype ?? -1)
                {
                    case 3: return new[] { "Data flags", "Ammo in weapon", "Ammo type PID" };
                    case 4: return new[] { "Data flags", "Quantity" };
                    case 5: return new[] { "Data flags", "Charges" };
                    case 6: return new[] { "Data flags", "Key code" };
                    default: return new[] { "Data flags" };
                }
            }

            if (type == (int)ObjectType.Scenery)
            {
                switch (subtype ?? -1)
                {
                    case 0: return new[] { "Data flags", "Door open flags" };
                    case 1:
                        // Fallout 1 stores stairs as destination map, then destination built tile.
                        return version == 19
                            ? new[] { "Data flags", "Destination map", "Destination built tile" }
                            : new[] { "Data flags", "Destination built tile", "Destination map" };
                    case 2: return new[] { "Data flags", "Elevator type", "Elevator level" };
                    case 3:
                    case 4:
                        return version == 19
                            ? new[] { "Data flags", "Destination built tile" }
                            : new[] { "Data flags", "Destination map", "Destination built tile" };
                    default: return new[] { "Data flags" };
                }
            }

            if (PidUtil.IsExitGrid(pid))
            {
                return new[] { "Data flags", "Destination map", "Destination tile", "Destination elevation", "Destination rotation" };
            }

            return new[] { "Data flags" };
        }

        public static int WordCount(int pid, int? subtype, int version)
        {
            return Labels(pid, subtype, version).Length;
        }

        public static int FlagsFromProto(int protoFlags, bool hasLight)
        {
            const uint copied = 0x08u | 0x10u | 0x800u | 0x1000u | 0x10000000u | 0x20000000u | 0x80000000u;
            uint flags = ((uint)protoFlags) & copied;
            uint[] trans = { 0x8000u, 0x10000u, 0x20000u, 0x40000u, 0x80000u, 0x4000u };
            foreach (uint bit in trans)
            {
                if ((((uint)protoFlags) & bit) != 0)
                {
                    flags |= bit;
                    break;
                }
            }
            if (hasLight) flags |= 0x20u;
            return unchecked((int)flags);
        }
    }
}
