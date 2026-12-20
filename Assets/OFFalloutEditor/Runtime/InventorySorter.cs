using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Sorts item stacks, moves items between holders and stores loose map items in a storage container.</summary>
    public static class InventorySorter
    {
        private const int EquipFlags = 0x01000000 | 0x02000000 | 0x04000000;

        /// <summary>True for a Fallout container object: Item prototype with subtype Container (1).</summary>
        public static bool IsStorage(MapObject obj, ProtoDatabase protos)
        {
            if (obj == null || protos == null) return false;
            return obj.ObjectType == ObjectType.Item && protos.SubtypeOf(obj.Pid) == 1;
        }

        /// <summary>Critters and storage containers can hold an inventory.</summary>
        public static bool CanHold(MapObject obj, ProtoDatabase protos)
        {
            if (obj == null) return false;
            if (obj.ObjectType == ObjectType.Critter) return true;
            return IsStorage(obj, protos);
        }

        /// <summary>All container prototypes in the loaded game data, sorted by name.</summary>
        public static List<ProtoInfo> ContainerProtos(ProtoDatabase protos)
        {
            var list = new List<ProtoInfo>();
            if (protos == null) return list;
            foreach (ProtoInfo info in protos.Catalog)
            {
                if (PidUtil.TypeOf(info.Pid) == (int)ObjectType.Item && info.Subtype == 1) list.Add(info);
            }
            list.Sort((a, b) =>
            {
                int byName = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName : a.Pid.CompareTo(b.Pid);
            });
            return list;
        }

        /// <summary>Chooses a common container prototype for the storage asset default.</summary>
        public static ProtoInfo PickDefaultContainer(ProtoDatabase protos)
        {
            List<ProtoInfo> containers = ContainerProtos(protos);
            if (containers.Count == 0) return null;
            string[] preferred = { "locker", "footlocker", "trunk", "chest", "cabinet", "filing", "box", "crate", "desk" };
            foreach (string word in preferred)
            {
                ProtoInfo found = containers.FirstOrDefault(p => (p.Name ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
                if (found != null) return found;
            }
            return containers[0];
        }

        /// <summary>Sorts an inventory by item kind, name and PID. Merges identical stackable ammo and misc items. Returns the merge count.</summary>
        public static int Sort(MapObject owner, ProtoDatabase protos)
        {
            if (owner == null) return 0;
            List<InventoryEntry> sorted = owner.Inventory
                .OrderBy(e => e.Item == null ? 99 : ItemRank(e.Item, protos))
                .ThenBy(e => ItemName(e.Item, protos), StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Item == null ? 0 : e.Item.Pid)
                .ThenBy(e => e.Item == null ? 0 : e.Item.Id)
                .ToList();
            int merged = 0;
            var result = new List<InventoryEntry>();
            foreach (InventoryEntry entry in sorted)
            {
                if (result.Count > 0 && CanMerge(result[result.Count - 1].Item, entry.Item, protos))
                {
                    result[result.Count - 1].Quantity += entry.Quantity;
                    merged++;
                }
                else
                {
                    result.Add(entry);
                }
            }
            owner.Inventory.Clear();
            owner.Inventory.AddRange(result);
            return merged;
        }

        /// <summary>Moves part or all of one stack to another holder. A split stack makes a new item object with a new ID.</summary>
        public static bool MoveItem(FalloutMap map, ProtoDatabase protos, MapObject from, MapObject to, int index, int quantity)
        {
            if (map == null || from == null || to == null || from == to) return false;
            if (index < 0 || index >= from.Inventory.Count) return false;
            InventoryEntry entry = from.Inventory[index];
            if (entry.Item == null) return false;
            quantity = Math.Max(1, Math.Min(quantity, Math.Max(1, entry.Quantity)));
            MapObject item;
            if (quantity >= entry.Quantity)
            {
                item = entry.Item;
                from.Inventory.RemoveAt(index);
            }
            else
            {
                entry.Quantity -= quantity;
                item = CloneItem(entry.Item);
                item.Id = map.AllocateObjectId();
            }
            item.Elevation = Math.Max(0, Math.Min(2, to.Elevation));
            if (IsStorage(to, protos)) item.Flags &= ~EquipFlags;
            to.Inventory.Add(new InventoryEntry { Quantity = quantity, Item = item });
            if (to.InventoryCapacity < to.Inventory.Count) to.InventoryCapacity = to.Inventory.Count;
            return true;
        }

        /// <summary>Moves every stack from one holder to another. Returns the number of stacks moved.</summary>
        public static int MoveAll(FalloutMap map, ProtoDatabase protos, MapObject from, MapObject to)
        {
            if (map == null || from == null || to == null || from == to) return 0;
            int moved = 0;
            while (from.Inventory.Count > 0 && from.Inventory.Count < 10000)
            {
                if (!MoveItem(map, protos, from, to, 0, from.Inventory[0].Quantity)) break;
                moved++;
            }
            return moved;
        }

        /// <summary>Moves loose item objects on the storage elevation into the storage container and sorts the result.</summary>
        public static int CollectLooseItems(FalloutMap map, ProtoDatabase protos, MapObject storage)
        {
            if (map == null || !IsStorage(storage, protos)) return 0;
            int elevation = storage.Elevation;
            if (elevation < 0 || elevation >= map.Objects.Length) return 0;
            List<MapObject> loose = map.Objects[elevation]
                .Where(o => o != storage && o.ObjectType == ObjectType.Item && !IsStorage(o, protos) && (o.Flags & MapConstants.ObjectNoSave) == 0)
                .ToList();
            int count = 0;
            foreach (MapObject obj in loose)
            {
                map.RemoveObject(obj);
                obj.Tile = -1;
                obj.Elevation = Math.Max(0, Math.Min(2, elevation));
                obj.Flags &= ~EquipFlags;
                storage.Inventory.Add(new InventoryEntry { Quantity = 1, Item = obj });
                count++;
            }
            if (storage.InventoryCapacity < storage.Inventory.Count) storage.InventoryCapacity = storage.Inventory.Count;
            Sort(storage, protos);
            return count;
        }

        public static MapObject CloneItem(MapObject item)
        {
            if (item == null) return null;
            var copy = new MapObject
            {
                Id = item.Id,
                Tile = item.Tile,
                X = item.X,
                Y = item.Y,
                Sx = item.Sx,
                Sy = item.Sy,
                Frame = item.Frame,
                Rotation = item.Rotation,
                Fid = item.Fid,
                Flags = item.Flags,
                Elevation = item.Elevation,
                Pid = item.Pid,
                Cid = item.Cid,
                LightDistance = item.LightDistance,
                LightIntensity = item.LightIntensity,
                Outline = item.Outline,
                Sid = item.Sid,
                ScriptIndex = item.ScriptIndex,
                InventoryCapacity = item.InventoryCapacity,
                InventoryPointer = item.InventoryPointer,
                Data = item.Data == null ? new int[0] : (int[])item.Data.Clone()
            };
            foreach (InventoryEntry entry in item.Inventory)
                copy.Inventory.Add(new InventoryEntry { Quantity = entry.Quantity, Item = CloneItem(entry.Item) });
            return copy;
        }

        private static bool CanMerge(MapObject a, MapObject b, ProtoDatabase protos)
        {
            if (a == null || b == null || protos == null) return false;
            if (a.Pid != b.Pid || a.Flags != b.Flags) return false;
            if ((a.Flags & EquipFlags) != 0) return false;
            if (a.Sid != -1 || b.Sid != -1 || a.Inventory.Count != 0 || b.Inventory.Count != 0) return false;
            int? subtype = protos.SubtypeOf(a.Pid);
            if (subtype != 4 && subtype != 5) return false;
            if (a.Data == null || b.Data == null || a.Data.Length != b.Data.Length) return false;
            for (int i = 0; i < a.Data.Length; i++)
            {
                if (a.Data[i] != b.Data[i]) return false;
            }
            return true;
        }

        private static int ItemRank(MapObject item, ProtoDatabase protos)
        {
            if (item == null) return 99;
            if (item.ObjectType != ObjectType.Item) return 98;
            int? subtype = protos == null ? (int?)null : protos.SubtypeOf(item.Pid);
            if (!subtype.HasValue) return 50;
            switch (subtype.Value)
            {
                case 3: return 0; // weapon
                case 4: return 1; // ammo
                case 0: return 2; // armor
                case 2: return 3; // drug
                case 5: return 4; // misc item
                case 6: return 5; // key
                case 1: return 6; // container
                default: return 7;
            }
        }

        private static string ItemName(MapObject item, ProtoDatabase protos)
        {
            if (item != null && protos != null && protos.TryGet(item.Pid, out ProtoInfo info)) return info.Name ?? "";
            return "";
        }
    }
}
