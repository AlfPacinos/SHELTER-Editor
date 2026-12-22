using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Where every value of an item or scenery prototype is, as the engine reads it (protoRead in proto.cc). Checked against all
    /// prototypes of both original games. This part has what all kinds share; the other part has what each kind adds.
    /// </summary>
    public static partial class ProtoLayout
    {
        public const string Looks = "Looks", Rules = "Rules", Trade = "Weight and price", Script = "Script", Raw = "Raw values";
        private const int FlagsAt = 0x14, ActionsAt = 0x18;
        private static readonly int[] ItemLengths = { 129, 65, 125, 122, 81, 69, 61 }, SceneryLengths = { 49, 49, 49, 45, 45, 45 };
        private static readonly Dictionary<int, ProtoField[]> made = new Dictionary<int, ProtoField[]>();

        /// <summary>How long the file must be; -1 for a kind the game does not have.</summary>
        public static int Length(int type, int subtype)
        {
            int[] all = type == (int)ObjectType.Item ? ItemLengths : type == (int)ObjectType.Scenery ? SceneryLengths : new int[0];
            return subtype >= 0 && subtype < all.Length ? all[subtype] : -1;
        }

        public static ProtoField[] For(int type, int subtype, bool fallout1 = false)
        {
            int key = type * 100 + subtype * 2 + (fallout1 ? 1 : 0);
            if (made.TryGetValue(key, out ProtoField[] f)) return f;
            bool item = type == (int)ObjectType.Item;
            var list = new List<ProtoField>();
            AddLooks(list, item);
            AddRules(list, item, subtype);
            if (item)
            {
                list.Add(Num(Trade, "Weight", 0x2C, 0, 100000));
                list.Add(Num(Trade, "Price", 0x30, 0, 1000000));
                list.Add(Num(Trade, "Size", 0x28, 0, 100000));
            }
            list.Add(Pick(item ? Trade : Rules, "Material", 0x24, "material"));
            list.Add(new ProtoField { Group = Script, Key = "Script", Label = "Script", Kind = ProtoKind.Script, Offset = 0x1C, OnlyNew = true });
            if (item) AddItem(list, subtype); else AddScenery(list, subtype, fallout1);
            AddRaw(list, item, subtype);
            return made[key] = list.ToArray();
        }

        /// <summary>The names of the groups in the order they are shown.</summary>
        public static string[] Groups(ProtoField[] fields) { return fields.Select(f => f.Group).Distinct().OrderBy(g => g == Raw ? 1 : 0).ToArray(); }

        private static void AddLooks(List<ProtoField> list, bool item)
        {
            list.Add(new ProtoField { Group = Looks, Key = "Picture", Label = item ? "Picture on the ground" : "Picture", Kind = ProtoKind.Art, Type = item ? 0 : 2, Offset = 0x08, OnlyNew = true });
            if (item) list.Add(new ProtoField { Group = Looks, Key = "Inventory picture", Label = "Picture in the inventory", Kind = ProtoKind.Art, Type = 7, Offset = 0x34 });
            list.Add(Tick(Looks, "Lies flat", FlagsAt, 0x8, true));
            list.Add(new ProtoField { Group = Looks, Key = "See-through", Label = "See-through", Kind = ProtoKind.Choice, List = "glass", Offset = FlagsAt, Mask = 0xFC000, OnlyNew = true });
            list.Add(Num(Looks, "Light reach", 0x0C, 0, 8, true));
            list.Add(Num(Looks, "Light strength", 0x10, 0, 65536, true));
            list.Add(Tick(Looks, "Never outlined", FlagsAt, 0x1000, true));
        }

        private static void AddRules(List<ProtoField> list, bool item, int subtype)
        {
            ProtoField blocks = Tick(Rules, "Blocks the way", FlagsAt, 0x10, true);
            blocks.Not = true;
            list.Add(blocks);
            list.Add(Tick(Rules, "Large", FlagsAt, 0x800, true));
            list.Add(Tick(Rules, "Light passes", FlagsAt, 0x20000000, true));
            list.Add(Tick(Rules, "Shots pass", FlagsAt, 0x80000000, true));
            if (!item)
            {
                list.Add(new ProtoField { Group = Rules, Key = "Direction", Label = "Direction", Kind = ProtoKind.Choice, List = "direction", Offset = ActionsAt, Mask = 0xF8000000 });
                list.Add(Tick(Rules, "Ends see-through walls", FlagsAt, 0x10000000, true));
                list.Add(Tick(Rules, "Use it low", ActionsAt, 0x1));
            }
            list.Add(Tick(Rules, "Can be used", ActionsAt, 0x800));
            list.Add(Tick(Rules, "Can be used on things", ActionsAt, 0x1000));
            if (!item) return;
            if (subtype == 1) list.Add(Tick(Rules, "Can be picked up", ActionsAt, 0x8000));
            list.Add(Tick(Rules, "Part of its owner", ActionsAt, 0x08000000));
        }

        /// <summary>Values without a name, or that the game reads and never uses. They are kept, and only change when the user changes them.</summary>
        private static void AddRaw(List<ProtoField> list, bool item, int subtype)
        {
            list.Add(new ProtoField { Group = Raw, Key = "Flags", Label = "All flags (hex)", Kind = ProtoKind.Hex, Offset = FlagsAt });
            list.Add(new ProtoField { Group = Raw, Key = "Actions", Label = "All action flags (hex)", Kind = ProtoKind.Hex, Offset = ActionsAt });
            if (item && subtype != 1) list.Add(Tick(Raw, "Can be picked up", ActionsAt, 0x8000));
            list.Add(Tick(Raw, "Can be looked at", ActionsAt, 0x2000));
            list.Add(Tick(Raw, "Can be talked to", ActionsAt, 0x4000));
            // Only containers and doors make a sound with this letter.
            if (!(item ? subtype == 1 : subtype == 0)) list.Add(new ProtoField { Group = Raw, Key = "Sound letter", Label = "Sound letter", Kind = ProtoKind.Letter, List = "any", Offset = item ? 0x38 : 0x28, Bytes = 1, Mask = 0xFF });
        }

        private static ProtoField Num(string group, string label, int offset, int min, int max, bool onlyNew = false) { return new ProtoField { Group = group, Key = label, Label = label, Kind = ProtoKind.Number, Offset = offset, Min = min, Max = max, OnlyNew = onlyNew }; }
        private static ProtoField Tick(string group, string label, int offset, uint bit, bool onlyNew = false) { return new ProtoField { Group = group, Key = label, Label = label, Kind = ProtoKind.Tick, Offset = offset, Mask = bit, OnlyNew = onlyNew }; }
        private static ProtoField Pick(string group, string label, int offset, string list) { return new ProtoField { Group = group, Key = label, Label = label, Kind = ProtoKind.Choice, List = list, Offset = offset }; }
    }
}
