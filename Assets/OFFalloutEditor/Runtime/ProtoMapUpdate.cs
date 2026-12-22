using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// An object keeps its own picture, light and flags from the day it was placed. This brings the ones that were never changed
    /// by hand up to date with their prototype. The rest of the object, such as ammo, locks and where stairs lead, is never touched.
    /// </summary>
    public static class ProtoMapUpdate
    {
        private const int HasLight = 0x20;

        public static IEnumerable<MapObject> Of(FalloutMap map, int pid) { return map.AllObjectsRecursive().Where(o => o.Pid == pid); }

        /// <summary>
        /// Updates every object of the prototype and returns how many change; with apply off it only counts. "before" are the
        /// versions the objects can come from: what is equal to one of them was not changed by hand.
        /// </summary>
        public static int Run(FalloutMap map, int pid, IList<ProtoRecord> before, ProtoRecord now, bool apply)
        {
            int changed = 0, light = Light(now);
            foreach (MapObject o in Of(map, pid).ToList())
            {
                int fid = o.Fid, reach = o.LightDistance, strength = o.LightIntensity, flags = o.Flags;
                if (before.Any(b => b.Word(8) == o.Fid)) fid = now.Word(8);
                if (before.Any(b => Light(b) == o.LightIntensity && Reach(b) == o.LightDistance))
                {
                    strength = light;
                    reach = Reach(now);
                    flags = light != 0 ? flags | HasLight : flags & ~HasLight;
                }
                // Only the bits an object gets from its prototype, and of those only the ones that changed.
                int bits = 0;
                foreach (ProtoRecord b in before) bits |= Flags(b) ^ Flags(now);
                flags = flags & ~bits | Flags(now) & bits;
                if (fid == o.Fid && reach == o.LightDistance && strength == o.LightIntensity && flags == o.Flags) continue;
                changed++;
                if (!apply) continue;
                o.Fid = fid;
                o.LightDistance = reach;
                o.LightIntensity = strength;
                o.Flags = flags;
            }
            return changed;
        }

        // The same rules as for a new object, see MapObjectFactory.
        private static int Light(ProtoRecord r) { return System.Math.Max(r.Word(0x10), 0); }
        private static int Reach(ProtoRecord r) { return Light(r) != 0 ? System.Math.Min(r.Word(0x0C), 8) : 0; }
        private static int Flags(ProtoRecord r) { return ObjectLayouts.FlagsFromProto(r.Word(0x14), false); }
    }
}
