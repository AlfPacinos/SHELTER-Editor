using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Work saved in the data folder moves into a mod: copied, compared, and the old file only renamed.</summary>
        private static void TestModMove(EditorHand hand, string root, string data)
        {
            hand.Call("SwitchMod", (object)null);
            byte[] talk = ModLatin.GetBytes("{100}{}{Hello.}"), map = Bytes(hand.Map, hand.Get<ProtoDatabase>("protos")), other = ModLatin.GetBytes("other");
            PutModFile(root, "data/maps/oldwork.map", map);
            PutModFile(root, "data/text/english/dialog/oldguy.msg", talk);
            PutModFile(root, "data/scripts/clash.int", other);
            PutModFile(root, "mods/my_mod/scripts/clash.int", talk);
            hand.Call("RefreshMods");
            hand.Call("StartModMove", "my_mod");
            for (int i = 0; i < 100000 && hand.Get<object>("modScanRun") != null; i++) hand.Call("StepModScan", 0.05f);
            ModScan scan = hand.Get<ModScan>("modScan");
            foreach (ModFile f in scan.Files) f.On = f.Rel == "maps/oldwork.map" || f.Rel.EndsWith("oldguy.msg") || f.Rel == "scripts/clash.int";
            string mod = Path.Combine(root, "mods", "my_mod");
            hand.Call("AskModMove");
            bool asked = File.Exists(Path.Combine(data, "maps", "oldwork.map")) && !File.Exists(Path.Combine(mod, "maps", "oldwork.map"));
            hand.Get<System.Action>("pendingModalYes")();
            var g = hand.Get<GameFileSystem>("gameFs");
            bool moved = g.OpenModName == "my_mod" && g.ReadFile("maps/oldwork.map").SequenceEqual(map) && File.ReadAllBytes(Path.Combine(mod, "text", "english", "dialog", "oldguy.msg")).SequenceEqual(talk)
                && !File.Exists(Path.Combine(data, "maps", "oldwork.map")) && File.ReadAllBytes(Path.Combine(data, "maps", "oldwork.map" + ModWork.AsideEnding)).SequenceEqual(map);
            bool kept = File.ReadAllBytes(Path.Combine(data, "scripts", "clash.int")).SequenceEqual(other) && File.ReadAllBytes(Path.Combine(mod, "scripts", "clash.int")).SequenceEqual(talk);
            List<string> aside = ModWork.Aside(data);
            hand.Call("MoveAside", aside, new System.Func<string, bool>(ModWork.PutBack), "Put back");
            bool back = File.ReadAllBytes(Path.Combine(data, "maps", "oldwork.map")).SequenceEqual(map);
            Check(asked && moved && kept && aside.Count == 2 && back, "Mods: old work moves into the open mod, another version there is never overwritten, and it can be put back (" + asked + moved + kept + aside.Count + back + ")");
            foreach (string f in new[] { "maps/oldwork.map", "text/english/dialog/oldguy.msg", "scripts/clash.int" }) File.Delete(Path.Combine(data, f));
            File.Delete(Path.Combine(mod, "maps", "oldwork.map"));
        }
    }
}
