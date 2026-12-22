using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>What each kind of item and scenery adds to the shared values.</summary>
    public static partial class ProtoLayout
    {
        private static readonly string[] Damages = { "Normal", "Laser", "Fire", "Plasma", "Electrical", "EMP", "Explosion" };

        private static ProtoField Cell(string group, string row, string column, int offset, int min, int max)
        {
            ProtoField f = Num(group, row + ": " + column, offset, min, max);
            f.Row = row; f.Column = column;
            return f;
        }

        private static void AddItem(List<ProtoField> list, int subtype)
        {
            const int at = 0x39;
            switch (subtype)
            {
                case 0:
                    list.Add(Num("Armor", "Armor class", at, -1000, 1000));
                    for (int i = 0; i < 7; i++)
                    {
                        list.Add(Cell("Armor", Damages[i], "Stops", 0x59 + i * 4, -1000, 1000));
                        list.Add(Cell("Armor", Damages[i], "Weakens %", 0x3D + i * 4, -1000, 1000));
                    }
                    list.Add(Pick("Armor", "Perk of the armor", 0x75, "perk"));
                    list.Add(new ProtoField { Group = "Armor", Key = "Worn by a man", Label = "Worn by a man", Kind = ProtoKind.Art, Type = 1, Offset = 0x79 });
                    list.Add(new ProtoField { Group = "Armor", Key = "Worn by a woman", Label = "Worn by a woman", Kind = ProtoKind.Art, Type = 1, Offset = 0x7D });
                    break;
                case 1:
                    list.Add(Num("Container", "Room inside", at, 0, 1000000));
                    list.Add(Tick("Container", "Open it low", 0x3D, 0x1));
                    list.Add(new ProtoField { Group = "Container", Key = "Sound", Label = "Sound", Kind = ProtoKind.Letter, List = "container", Offset = 0x38, Bytes = 1, Mask = 0xFF });
                    list.Add(new ProtoField { Group = Raw, Key = "Container flags", Label = "Container flags (hex)", Kind = ProtoKind.Hex, Offset = 0x3D });
                    break;
                case 2: AddDrug(list); break;
                case 3: AddWeapon(list); break;
                case 4:
                    list.Add(Pick("Ammo", "Caliber", at, "caliber"));
                    list.Add(Num("Ammo", "Rounds in a box", 0x3D, 0, 100000, true));
                    list.Add(Num("Ammo", "Armor class change", 0x41, -1000, 1000));
                    list.Add(Num("Ammo", "Resistance change %", 0x45, -1000, 1000));
                    list.Add(Num("Ammo", "Damage times", 0x49, 0, 1000));
                    list.Add(Num("Ammo", "Damage divided by", 0x4D, 1, 1000));
                    break;
                case 5:
                    list.Add(new ProtoField { Group = "Power", Key = "Runs on", Label = "Runs on", Kind = ProtoKind.Item, Type = 4, Offset = at });
                    list.Add(Pick("Power", "Kind of cell", 0x3D, "cell"));
                    list.Add(Num("Power", "Charges", 0x41, 0, 1000000, true));
                    break;
                case 6: list.Add(Num("Key", "Key code", at, -1, int.MaxValue, true)); break;
            }
        }

        private static void AddDrug(List<ProtoField> list)
        {
            for (int i = 0; i < 3; i++)
            {
                string row = "Effect " + (i + 1);
                ProtoField stat = Pick("Drug", row + ": Changes", 0x39 + i * 4, i == 0 ? "stat1" : "stat");
                stat.Row = row; stat.Column = "Changes";
                list.Add(stat);
                list.Add(Cell("Drug", row, "At once", 0x45 + i * 4, -100000, 100000));
                list.Add(Cell("Drug", row, "Later", 0x55 + i * 4, -100000, 100000));
                list.Add(Cell("Drug", row, "At the end", 0x65 + i * 4, -100000, 100000));
            }
            list.Add(Num("Drug", "Minutes until later", 0x51, 0, 1000000));
            list.Add(Num("Drug", "Minutes until the end", 0x61, 0, 1000000));
            list.Add(Num("Drug", "Addiction chance %", 0x71, 0, 100));
            list.Add(Pick("Drug", "Addiction effect", 0x75, "perk"));
            list.Add(Num("Drug", "Minutes until addiction shows", 0x79, 0, 1000000));
        }

        private static void AddWeapon(List<ProtoField> list)
        {
            void Mode(string label, uint mask) { list.Add(new ProtoField { Group = "Weapon", Key = label, Label = label, Kind = ProtoKind.Choice, List = "attack", Offset = ActionsAt, Mask = mask }); }
            Mode("First attack", 0xF);
            list.Add(Num("Weapon", "First attack: range", 0x49, 0, 1000));
            list.Add(Num("Weapon", "First attack: action points", 0x59, 0, 100));
            Mode("Second attack", 0xF0);
            list.Add(Num("Weapon", "Second attack: range", 0x4D, 0, 1000));
            list.Add(Num("Weapon", "Second attack: action points", 0x5D, 0, 100));
            list.Add(Num("Weapon", "Damage, least", 0x3D, 0, 100000));
            list.Add(Num("Weapon", "Damage, most", 0x41, 0, 100000));
            list.Add(Pick("Weapon", "Damage type", 0x45, "damage"));
            list.Add(Num("Weapon", "Strength needed", 0x55, 0, 100));
            list.Add(Tick("Weapon", "Two hands", ActionsAt, 0x200));
            list.Add(Tick("Weapon", "Big gun", ActionsAt, 0x100));
            list.Add(Tick("Weapon", "Energy weapon", ActionsAt, 0x400));
            list.Add(Pick("Weapon", "Caliber", 0x6D, "caliber"));
            list.Add(new ProtoField { Group = "Weapon", Key = "Loaded with", Label = "Loaded with", Kind = ProtoKind.Item, Type = 4, Offset = 0x71, OnlyNew = true });
            list.Add(Num("Weapon", "Rounds it holds", 0x75, 0, 100000));
            list.Add(Num("Weapon", "Rounds in a burst", 0x69, 0, 1000));
            list.Add(new ProtoField { Group = "Weapon", Key = "Flying shot", Label = "Flying shot", Kind = ProtoKind.Shot, Offset = 0x51 });
            list.Add(Pick("Weapon", "Held like", 0x39, "hold"));
            list.Add(Pick("Weapon", "Perk of the weapon", 0x65, "perk"));
            list.Add(Pick("Weapon", "Critical miss", 0x61, "miss"));
            list.Add(new ProtoField { Group = "Weapon", Key = "Weapon sound", Label = "Sound", Kind = ProtoKind.Letter, List = "weapon", Offset = 0x79, Bytes = 1, Mask = 0xFF });
        }

        private static void AddScenery(List<ProtoField> list, int subtype, bool fallout1)
        {
            const int at = 0x29;
            ProtoField Place(string group) { return new ProtoField { Group = group, Key = "Leads to hex", Label = "Leads to hex", Kind = ProtoKind.Place, Offset = at, OnlyNew = true }; }
            switch (subtype)
            {
                case 0:
                    list.Add(Tick("Door", "Starts open", at, 0x1, true));
                    list.Add(Tick("Door", "Locked", at, 0x02000000, true));
                    list.Add(Tick("Door", "Lock is jammed", at, 0x04000000, true));
                    list.Add(Tick("Door", "Opens when you walk into it", at, 0x4));
                    list.Add(new ProtoField { Group = "Door", Key = "Sound", Label = "Sound", Kind = ProtoKind.Letter, List = "door", Offset = 0x28, Bytes = 1, Mask = 0xFF });
                    list.Add(new ProtoField { Group = Raw, Key = "Door flags", Label = "Door flags (hex)", Kind = ProtoKind.Hex, Offset = at });
                    list.Add(new ProtoField { Group = Raw, Key = "Door key code", Label = "Key code (hex)", Kind = ProtoKind.Hex, Offset = 0x2D });
                    break;
                case 1:
                    // Fallout 1 has the map first.
                    ProtoField hex = Place("Stairs"), map = Num("Stairs", "Leads to map", fallout1 ? at : 0x2D, -2, 100000, true);
                    if (fallout1) hex.Offset = 0x2D;
                    list.Add(map);
                    list.Add(hex);
                    break;
                case 2:
                    list.Add(Num("Elevator", "Elevator kind", at, -1, 1000, true));
                    list.Add(Num("Elevator", "Starts on level", 0x2D, -1, 100, true));
                    break;
                case 3:
                case 4: list.Add(Place("Ladder")); break;
                default: list.Add(new ProtoField { Group = Raw, Key = "Scenery flags", Label = "Scenery flags (hex)", Kind = ProtoKind.Hex, Offset = at }); break;
            }
        }
    }
}
