using System;

namespace OFFalloutEditor
{
    /// <summary>How a value of a prototype is shown and picked.</summary>
    public enum ProtoKind { Number, Tick, Choice, Item, Shot, Art, Script, Place, Letter, Hex }

    /// <summary>One value in a prototype file: where it is, which bits it has, and how to show it.</summary>
    public sealed class ProtoField
    {
        /// <summary>Key names the value for tooltips and tests; Label is what the user reads.</summary>
        public string Key, Label, Group;
        /// <summary>Set when several values share one row of a table (armor, drug): the name of the row and of the column.</summary>
        public string Row, Column;
        public ProtoKind Kind;
        public int Offset, Bytes = 4;
        public uint Mask = 0xFFFFFFFF;
        public int Min = int.MinValue, Max = int.MaxValue;
        /// <summary>The list of names a drop-down uses, see ProtoNames.</summary>
        public string List = "";
        /// <summary>For Art: the art type. For Item: the item kind to list, or -1.</summary>
        public int Type;
        /// <summary>The tick is on when the bit is off.</summary>
        public bool Not;
        /// <summary>Copied into an object when it is made, so objects already on maps keep their own value.</summary>
        public bool OnlyNew;

        private int Shift { get { int s = 0; while (((Mask >> s) & 1) == 0) s++; return s; } }

        public int Get(byte[] raw)
        {
            uint all = Read(raw, Offset, Bytes);
            int value = unchecked((int)((all & Mask) >> Shift));
            return Kind == ProtoKind.Tick ? (value != 0) != Not ? 1 : 0 : value;
        }

        /// <summary>Writes only the bits of this value; everything around it stays as it is.</summary>
        public void Set(byte[] raw, int value)
        {
            if (Kind == ProtoKind.Tick) value = (value != 0) != Not ? 1 : 0;
            uint all = Read(raw, Offset, Bytes) & ~Mask | (unchecked((uint)value) << Shift) & Mask;
            for (int i = 0; i < Bytes; i++) raw[Offset + i] = (byte)(all >> (8 * (Bytes - 1 - i)));
        }

        public static uint Read(byte[] raw, int offset, int bytes)
        {
            uint v = 0;
            for (int i = 0; i < bytes; i++) v = v << 8 | raw[offset + i];
            return v;
        }
    }

    /// <summary>One item or scenery prototype being edited: the bytes of its file, its name and its description.</summary>
    public sealed class ProtoRecord
    {
        public int Type, Subtype;
        public byte[] Raw;
        public string Name = "", Description = "";
        public bool Fallout1;

        /// <summary>Null when the file is not as long as its kind must be: then its values are not where we think.</summary>
        public static ProtoRecord Read(int type, byte[] raw, bool fallout1)
        {
            if (raw == null || raw.Length < 0x24) return null;
            int subtype = unchecked((int)ProtoField.Read(raw, 0x20, 4));
            return raw.Length == ProtoLayout.Length(type, subtype) ? new ProtoRecord { Type = type, Subtype = subtype, Raw = (byte[])raw.Clone(), Fallout1 = fallout1 } : null;
        }

        public ProtoField[] Fields { get { return ProtoLayout.For(Type, Subtype, Fallout1); } }
        public ProtoField Field(string key) { return Array.Find(Fields, f => f.Key == key); }
        public int Get(string key) { return Field(key).Get(Raw); }
        public void Set(string key, int value) { Field(key).Set(Raw, value); }
        public int Word(int offset) { return unchecked((int)ProtoField.Read(Raw, offset, 4)); }

        public ProtoRecord Clone() { var c = (ProtoRecord)MemberwiseClone(); c.Raw = (byte[])Raw.Clone(); return c; }
        public bool SameText(ProtoRecord o) { return Name == o.Name && Description == o.Description; }
        public bool SameBytes(ProtoRecord o) { return new ReadOnlySpan<byte>(Raw).SequenceEqual(o.Raw); }
        public bool Same(ProtoRecord o) { return o != null && SameText(o) && SameBytes(o); }
    }
}
