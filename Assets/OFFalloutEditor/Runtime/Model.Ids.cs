using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMap
    {
        // Cache of used object ids. Ids are never dropped from it, so removed objects can come back (undo, inventory moves) safely.
        private HashSet<int> usedIds;
        private int usedIdsTopCount, usedIdsAllocated, nextId = 1;

        /// <summary>Forgets the id cache; the next AllocateObjectId scans the map again.</summary>
        public void InvalidateObjectIds() { usedIds = null; }

        public int AllocateObjectId(HashSet<int> alsoUsed = null)
        {
            int top = TopLevelCount();
            // More objects than we gave ids to: someone added objects another way, so scan again.
            if (usedIds == null || top > usedIdsTopCount + usedIdsAllocated) RebuildUsedIds(top);
            else { usedIdsTopCount = top; usedIdsAllocated = 0; }
            int range = MapConstants.PlayerObjectId - 1;
            for (int i = 0; i < range; i++)
            {
                int candidate = ((nextId - 1 + i) % range) + 1;
                if (usedIds.Contains(candidate) || (alsoUsed != null && alsoUsed.Contains(candidate))) continue;
                usedIds.Add(candidate);
                usedIdsAllocated++;
                nextId = (candidate % range) + 1;
                return candidate;
            }
            throw new InvalidOperationException("No free object id below the party range (18000).");
        }

        private int TopLevelCount()
        {
            int n = 0;
            foreach (var list in Objects) n += list.Count;
            return n;
        }

        private void RebuildUsedIds(int top)
        {
            usedIds = new HashSet<int>();
            int max = 0;
            foreach (var list in Objects)
            {
                foreach (var obj in list) CollectIds(obj, usedIds);
            }
            foreach (int id in usedIds) max = Math.Max(max, id);
            nextId = (max % (MapConstants.PlayerObjectId - 1)) + 1;
            usedIdsTopCount = top;
            usedIdsAllocated = 0;
        }

        private static void CollectIds(MapObject obj, HashSet<int> ids)
        {
            ids.Add(obj.Id);
            foreach (var entry in obj.Inventory)
            {
                if (entry.Item != null) CollectIds(entry.Item, ids);
            }
        }
    }
}
