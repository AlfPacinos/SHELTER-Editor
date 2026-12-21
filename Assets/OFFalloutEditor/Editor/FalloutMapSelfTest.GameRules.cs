using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>What the game's own maps taught: the desert block, walking checks, and how many replies fit the dialogue window.</summary>
        private static void TestGameRules(GameFileSystem vfs, ProtoDatabase db, TileBlend blend)
        {
            FalloutMap desert = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("DESERT1.MAP"), db.SubtypeOf);
            uint[] tiles = desert.Tiles[desert.EnteringElevation];
            var offset = blend.Sand.OffsetOf(tiles, out float match);
            var sand = Enumerable.Range(0, 10000).Where(s => blend.Sand.IsSand((int)(tiles[s] & 0x0FFF))).ToList();
            Check(blend.Sand.Ready && match > 0.9f && sand.Count(s => blend.Sand.TileAt(s, offset) == (int)(tiles[s] & 0x0FFF)) > sand.Count * 0.9, "Desert sand: the learned 10 x 10 block gives back a game desert (" + (int)(match * 100) + "% of " + sand.Count + " squares)");
            FalloutMap moved = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("NCR2.MAP"), db.SubtypeOf);
            var there = blend.Sand.OffsetOf(moved.Tiles[0], out float movedMatch);
            Check(movedMatch > 0.85f && there != (0, 0), "Desert sand: a map whose block is moved is found out (NCR2 by " + there.x + ", " + there.y + ")");

            MapReach.Result r = MapReach.Check(desert, db);
            Check(!r.StartBlocked && r.ExitsReached > 0, "Walking check: a game map's exits can be reached (" + r.ExitsReached + " of " + r.Exits + ")");
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            foreach (int h in HexLattice.Ring1(desert.EnteringTile)) desert.Objects[desert.EnteringElevation].Add(MapObjectFactory.CreateFromProto(desert, blocker, h, desert.EnteringElevation, 0, false));
            Check(MapValidator.Validate(desert, CompatibilityOptions.None, db).Any(i => i.Category == "Walking" && i.Severity == IssueSeverity.Warning), "Walking check: a walled-in player start is reported");

            DialogueFit.UseFont(vfs.ReadFile("font1.aaf"));
            Check(DialogueFit.Hidden(Enumerable.Repeat("Yes.", 8)) == 0 && DialogueFit.Hidden(Enumerable.Repeat("Yes.", 9)) == 1, "Dialogue window: eight short replies fit, the ninth gets no button");
            string longReply = string.Join(" ", Enumerable.Repeat("caravan", 18));
            Check(DialogueFit.Lines(longReply) == 3 && DialogueFit.Hidden(Enumerable.Repeat(longReply, 3)) == 0 && DialogueFit.Hidden(Enumerable.Repeat(longReply, 4)) == 1, "Dialogue window: long replies count every line (" + DialogueFit.Lines(longReply) + ")");
            var g = DialogueGraph.CreateNew("TESTNPC");
            for (int i = 0; i < 9; i++) g.Nodes[0].Replies.Add(new DialogueReply { Text = "Tell me more.", MinIq = 4 });
            Check(g.Warnings().Any(w => w.Contains("cannot be picked")) && DialogueGraph.CreateNew("A").Nodes.Count > 0, "Dialogue designer: replies that do not fit are a warning");
            g.Nodes[0].Replies.RemoveAll(x => x.MinIq <= 3);
            Check(g.Warnings().Any(w => w.Contains("Intelligence 3 or less")), "Dialogue designer: a node with no reply for low Intelligence is a warning");
        }
    }
}
