using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The screen edges (.edg) that a game has for its maps.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A map opened from the game keeps the edges the game has for it, wherever they lie, also after saving.</summary>
        private static void TestGameEdges(ProtoDatabase db, GameArt art)
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_edg_" + Guid.NewGuid().ToString("N").Substring(0, 8)), game = Path.Combine(temp, "Game");
            var numbers = new BigEndianWriter();
            foreach (int n in new[] { 1, 0, 50, 60, 70, 80 }) numbers.Int32(n);
            byte[] own = System.Text.Encoding.ASCII.GetBytes("EDGE").Concat(numbers.ToArray()).ToArray();
            try
            {
                Directory.CreateDirectory(game);
                WriteTestDat(Path.Combine(game, "master.dat"), "maps/roomy.edg", System.Text.Encoding.ASCII.GetString(own));
                byte[] room = FalloutMapIO.WriteBytes(FalloutMap.CreateNew("ROOMY.MAP", FalloutGame.Fallout2), db.SubtypeOf);
                Directory.CreateDirectory(Path.Combine(game, "data", "maps"));
                string file = Path.Combine(game, "data", "maps", "roomy.map"), saved = Path.ChangeExtension(file, ".edg"), away = Path.Combine(temp, "roomy.map");
                File.WriteAllBytes(file, room);
                File.WriteAllBytes(away, room);
                using (GameFileSystem fs = GameFileSystem.Open(game))
                using (var hand = new EditorHand(FalloutMap.CreateNew("OTHER.MAP", FalloutGame.Fallout2), db, art))
                {
                    hand.Set("gameFs", fs);
                    hand.Set("gameFolder", fs.GameRoot);
                    string Edges() { return string.Join(",", hand.Get<System.Collections.Generic.List<EdgeBlock>>("edges").Select(b => b.Left + "/" + b.Top + "/" + b.Right + "/" + b.Bottom)); }
                    hand.Call("OpenFromGame", "ROOMY.MAP");
                    string fromGame = Edges();
                    hand.Call("LoadMapFile", file);
                    string fromFile = Edges();
                    hand.SetEnum("compat", "HiResPatch");
                    object ok = hand.Call("WriteCurrent", file, "ROOMY.MAP");
                    Check(fromGame == "50/60/70/80" && fromFile == fromGame && Equals(ok, true) && File.Exists(saved) && File.ReadAllBytes(saved).SequenceEqual(own),
                        "Map edges: the ones in the game's archives are read and survive saving (" + fromGame + ", " + fromFile + ", saved " + ok + ")");
                    hand.Call("LoadMapFile", away);
                    Check(Edges() != fromGame, "Map edges: a map outside the game does not take the edges of a map with the same name");
                    hand.Set("gameFs", null);
                }
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }
    }
}
