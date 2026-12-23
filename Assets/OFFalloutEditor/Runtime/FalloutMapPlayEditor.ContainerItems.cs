using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Container and critter contents: item weights, totals, and a search to add items.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string addItemSearch = "";
        private int addItemCount = 1;

        private int WeightOf(int pid) { return protos != null && protos.TryGet(pid, out ProtoInfo p) ? p.Weight : 0; }

        private string WeightText(int pid, int quantity)
        {
            int w = WeightOf(pid);
            return quantity > 1 ? "(" + w + " lb each, " + w * quantity + " lb)" : "(" + w + " lb)";
        }

        /// <summary>Total weight, value and, for containers, the volume used against what the container holds.</summary>
        private string InventoryTotals(MapObject owner)
        {
            int weight = 0, cost = 0, volume = 0;
            foreach (InventoryEntry e in owner.Inventory)
            {
                if (protos == null || !protos.TryGet(e.Item.Pid, out ProtoInfo p)) continue;
                weight += p.Weight * e.Quantity;
                cost += p.Cost * e.Quantity;
                volume += p.Size * e.Quantity;
            }
            string text = "Total: " + weight + " lb, worth " + cost;
            if (protos != null && protos.TryGet(owner.Pid, out ProtoInfo holder) && holder.Capacity > 0)
                text += ", volume " + volume + " of " + holder.Capacity + (volume > holder.Capacity ? " (too full: the game may not show it all)" : "");
            return text + ".";
        }

        /// <summary>Type part of an item name to list matching items with their weight and price; click one to add it.</summary>
        private void DrawAddItemSearch(MapObject owner)
        {
            if (protos == null) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Add item", GUILayout.Width(66));
            addItemSearch = GUILayout.TextField(addItemSearch ?? "");
            GUILayout.Label("x", GUILayout.Width(12));
            addItemCount = Mathf.Max(1, IntBox(addItemCount));
            GUILayout.EndHorizontal();
            string s = (addItemSearch ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) { Mini("Type part of an item name, for example stimpak or 10mm."); return; }
            foreach (ProtoInfo p in protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Item && (p.Name ?? "").ToLowerInvariant().Contains(s)).Take(10))
            {
                if (!GUILayout.Button(p.Name + "   " + p.Weight + " lb, value " + p.Cost + "  [" + p.SubtypeName + "]")) continue;
                MapObjectFactory.AddInventoryItem(map, owner, p, addItemCount);
                MarkDirtyAs("Inventory");
                statusMessage = "Added " + addItemCount + " x " + p.Name + " to " + ObjectName(owner) + " (id " + owner.Id + ").";
            }
        }
    }
}
