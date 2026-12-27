using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Caches used by the map browser and the Objects tab, checked without the editor window.</summary>
        private static void TestPerformanceCaches()
        {
            var previews = new MapPreviewCache(2);
            Texture2D a = new Texture2D(1, 1), b = new Texture2D(1, 1), c = new Texture2D(1, 1);
            previews.Put("a", a, "Map A");
            previews.Put("b", b, "Map B");
            bool kept = previews.TryGet("a", out Texture2D got, out string info) && got == a && info == "Map A";
            Check(kept, "Map preview cache keeps a rendered picture and its facts");
            previews.Put("c", c, "Map C");
            bool droppedB = !previews.TryGet("b", out Texture2D goneB, out string goneInfo);
            bool keptA = previews.TryGet("a", out Texture2D stillA, out string stillInfo) && stillA == a;
            bool keptC = previews.TryGet("c", out Texture2D stillC, out string stillCInfo) && stillC == c;
            Check(droppedB && keptA && keptC, "Map preview cache drops the oldest map and keeps the most used ones");
            previews.Clear();
            Check(previews.Count == 0, "Map preview cache clears its pictures");

            var db = new ProtoDatabase();
            var rope = new ProtoInfo { Pid = 2, Name = "Rope", TypeName = "Item", Subtype = 4 };
            var locker = new ProtoInfo { Pid = 3, Name = "Locker", TypeName = "Item", Subtype = 1 };
            var chair = new ProtoInfo { Pid = 0x02000001, Name = "Chair", TypeName = "Scenery", Subtype = 0 };
            db.Catalog.Add(rope);
            db.Catalog.Add(locker);
            db.Catalog.Add(chair);
            var palette = new ProtoPalette();
            var all = palette.Matches(db, "", -1);
            Check(all.Count == 3, "Prototype palette lists every prototype for the Objects tab");
            var searched = palette.Matches(db, "rop", -1);
            Check(searched.Count == 1 && searched[0] == rope, "Prototype palette filters by search text");
            Check(ReferenceEquals(searched, palette.Matches(db, "rop", -1)), "Prototype palette keeps its list until the search changes");
            var storage = palette.Matches(db, "", ProtoPalette.StorageType);
            Check(storage.Count == 1 && storage[0] == locker, "Prototype palette filters storage containers");
            var scenery = palette.Matches(db, "", (int)ObjectType.Scenery);
            Check(scenery.Count == 1 && scenery[0] == chair, "Prototype palette filters by object type");
        }
    }
}
