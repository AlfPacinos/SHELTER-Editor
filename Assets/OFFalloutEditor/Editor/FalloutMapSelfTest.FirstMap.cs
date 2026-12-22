using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The guided first map sees each step in the map itself, and never before it is done.</summary>
        private static void TestFirstMap(string game)
        {
            if (!System.IO.Directory.Exists(game)) { Lines.Add("SKIP: guided first map, no game"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game)) TestFirstMap(fs, ProtoDatabase.Load(fs));
        }

        private static void TestFirstMap(GameFileSystem fs, ProtoDatabase db)
        {
            var guide = new FirstMapGuide();
            FalloutMap map = FalloutMap.CreateNew("OLD.MAP", FalloutGame.Fallout2);
            bool ok = true;
            string at = "";
            void Is(FirstMapGuide.Step want, bool folder = true, bool saved = false, bool tested = false)
            {
                guide.Update(FirstMapGuide.LookAt(map, 0, db, folder, saved, tested));
                if (guide.Now != want) { ok = false; at += " " + want + "/" + guide.Now; }
            }
            void Add(ProtoInfo p, int n) { for (int i = 0; i < n; i++) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, p, 10000 + 2 * i, 0, 0, false)); }
            Is(FirstMapGuide.Step.Folder, false);
            Is(FirstMapGuide.Step.NewMap);
            map = FalloutMap.CreateNew("NEW.MAP", FalloutGame.Fallout2);
            Is(FirstMapGuide.Step.Ground);
            for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, 100, 0, true);
            Is(FirstMapGuide.Step.House);
            Add(db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall), 12);
            Is(FirstMapGuide.Step.Door);
            Add(db.Catalog.First(p => BuildingTemplate.IsDoor(db, p.Pid)), 1);
            Is(FirstMapGuide.Step.Person);
            Add(db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter), 1);
            Is(FirstMapGuide.Step.Start);
            map.EnteringTile = 12345;
            Is(FirstMapGuide.Step.Save);
            Is(FirstMapGuide.Step.Test, true, true);
            Is(FirstMapGuide.Step.End, true, true, true);
            Check(ok && FirstMapGuide.Titles.Length == FirstMapGuide.Texts.Length && FirstMapGuide.Titles.Length == (int)FirstMapGuide.Step.End + 1, "Guided first map: every step is seen when it is done, and not before" + at);

            using (var hand = new EditorHand(FalloutMap.CreateNew("OLD.MAP", FalloutGame.Fallout2), db, null))
            {
                hand.Set("gameFs", fs);
                hand.Call("StartFirstMap");
                bool opens = true;
                foreach (var pair in new[] { (FirstMapGuide.Step.NewMap, "Select"), (FirstMapGuide.Step.House, "Building"), (FirstMapGuide.Step.Door, "Door"), (FirstMapGuide.Step.Start, "Entrance") })
                {
                    hand.Call("ShowGuideStep", pair.Item1);
                    opens &= hand.Get<object>("tool").ToString() == pair.Item2 && hand.Get<object>("pendingTab").ToString() == "Build";
                }
                hand.Call("ShowGuideStep", FirstMapGuide.Step.Person);
                opens &= hand.Get<object>("pendingTab").ToString() == "Objects" && hand.Get<int>("protoTypeFilter") > 0;
                Check(opens, "Guided first map: Show me opens the right tool for each step");
                hand.Set("gameFs", null);
            }
        }
    }
}
