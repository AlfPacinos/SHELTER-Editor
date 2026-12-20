using System;

namespace OFFalloutEditor
{
    /// <summary>Creates MAP objects from real PRO records and keeps their data words consistent.</summary>
    public static class MapObjectFactory
    {
        public static MapObject CreateFromProto(FalloutMap map, ProtoInfo proto, int tile, int elevation, int rotation = 0, bool attachProtoScript = true)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (proto == null) throw new ArgumentNullException(nameof(proto));
            if (elevation < 0 || elevation >= MapConstants.ElevationCount) throw new ArgumentOutOfRangeException(nameof(elevation));
            if (tile < 0 || tile >= MapConstants.HexCount) throw new ArgumentOutOfRangeException(nameof(tile));

            var obj = new MapObject();
            obj.Id = map.AllocateObjectId();
            obj.Tile = tile;
            obj.Rotation = rotation;
            obj.Elevation = elevation;
            obj.Pid = proto.Pid;
            obj.Fid = proto.Fid;
            obj.Cid = -1;
            obj.LightIntensity = Math.Max(proto.LightIntensity, 0);
            obj.LightDistance = obj.LightIntensity != 0 ? Math.Min(proto.LightDistance, 8) : 0;
            obj.Flags = ObjectLayouts.FlagsFromProto(proto.Flags, obj.LightIntensity != 0);
            obj.Data = BuildDefaultData(proto, map.Version);

            if (attachProtoScript && proto.Sid >= 0)
            {
                int type = PidUtil.ScriptTypeOfSid(proto.Sid);
                int index = PidUtil.Low24(proto.Sid);
                if (type >= 0 && type <= 4 && map.Scripts[type] != null)
                {
                    map.AttachObjectScript(obj, index, type);
                }
            }
            return obj;
        }

        public static MapObject CreateInventoryItem(FalloutMap map, ProtoInfo proto, int elevation, int equip = 0)
        {
            if (PidUtil.TypeOf(proto.Pid) != (int)ObjectType.Item) throw new InvalidOperationException("Only items can be put in an inventory.");
            int clampedElevation = Math.Max(0, Math.Min(2, elevation));
            var item = CreateFromProto(map, proto, 10000, clampedElevation, 0, false);
            item.Tile = -1;
            item.Flags &= ~(0x01000000 | 0x02000000 | 0x04000000);
            if (equip == 1) item.Flags |= 0x01000000;
            else if (equip == 2) item.Flags |= 0x02000000;
            else if (equip == 3) item.Flags |= 0x04000000;
            return item;
        }

        public static void AddInventoryItem(FalloutMap map, MapObject owner, ProtoInfo proto, int quantity, int equip = 0)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            var item = CreateInventoryItem(map, proto, owner.Elevation, equip);
            owner.Inventory.Add(new InventoryEntry { Quantity = Math.Max(1, quantity), Item = item });
            owner.InventoryCapacity = Math.Max(owner.InventoryCapacity, Math.Max(10, owner.Inventory.Count));
        }

        private static int[] BuildDefaultData(ProtoInfo proto, int version)
        {
            int? subtype = proto.Subtype;
            string[] labels = ObjectLayouts.Labels(proto.Pid, subtype, version);
            int[] data = new int[labels.Length];
            int type = PidUtil.TypeOf(proto.Pid);
            if (type == (int)ObjectType.Critter)
            {
                // reaction, damage, maneuver, ap, results, ai, team, who_hit_me, hp, rad, poison
                if (data.Length >= 11)
                {
                    data[3] = Math.Max(proto.MaxAp, 0);
                    data[5] = proto.AiPacket;
                    data[6] = proto.Team;
                    data[7] = -1;
                    data[8] = Math.Max(proto.MaxHp, 0);
                }
            }
            else if (type == (int)ObjectType.Item)
            {
                if (subtype == 3 && data.Length >= 3)
                {
                    data[1] = Math.Max(proto.AmmoCapacity, 0);
                    data[2] = proto.AmmoTypePid;
                }
                else if (subtype == 4 && data.Length >= 2) data[1] = Math.Max(proto.Quantity, 0);
                else if (subtype == 5 && data.Length >= 2) data[1] = proto.Charges;
                else if (subtype == 6 && data.Length >= 2) data[1] = proto.KeyCode;
            }
            else if (type == (int)ObjectType.Scenery)
            {
                int? sub = subtype ?? 5;
                if (sub == 0 && data.Length >= 2) data[1] = proto.OpenFlags;
                else if (sub == 1)
                {
                    if (version == 19 && data.Length >= 3)
                    {
                        // Fallout 1 order: destination map, then destination built tile.
                        data[1] = proto.DestMap == 0 ? -1 : proto.DestMap;
                        data[2] = proto.DestBuiltTile;
                    }
                    else if (version != 19 && data.Length >= 3)
                    {
                        data[1] = proto.DestBuiltTile;
                        data[2] = proto.DestMap == 0 ? -1 : proto.DestMap;
                    }
                }
                else if (sub == 2 && data.Length >= 3)
                {
                    data[1] = proto.DestBuiltTile;
                    data[2] = proto.DestMap;
                }
                else if ((sub == 3 || sub == 4) && data.Length >= 2)
                {
                    // Retail ladder protos hold -1; keep them unusable until a destination is set.
                    if (version == 19) data[1] = -1;
                    else if (data.Length >= 3)
                    {
                        data[1] = 0;
                        data[2] = -1;
                    }
                }
            }
            else if (PidUtil.IsExitGrid(proto.Pid) && data.Length >= 5)
            {
                data[1] = -2; // world map
                data[2] = -1;
                data[3] = 0;
                data[4] = 0;
            }
            return data;
        }
    }
}
