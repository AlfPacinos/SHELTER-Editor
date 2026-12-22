using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for shops and for the delivery quest made in one step.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestShop()
        {
            DialogueGraph g = DialogueGraph.CreateNew("TRADER");
            g.ScriptIndex = 900;
            DialogueNode from = g.Find(g.Starts[0].Node);
            g.MakeDelivery(from, 5, 127, 2, "Rope", 250, 100);
            Check(g.Validate().Count == 0, "Delivery quest: the finished talk has no problems (" + string.Join("; ", g.Validate()) + ")");
            var sim = new DialogueSim(g, new TestCharacter());
            void Say(string text) { int i = sim.Options().FindIndex(o => o.Visible && o.Reply.Text == text); if (i < 0) throw new InvalidDataException("no reply: " + text); sim.Choose(i); }
            bool Can(string text) { return sim.Options().Any(o => o.Visible && o.Reply.Text == text); }
            sim.Start();
            bool fresh = Can("Do you need anything?") && !Can("I brought what you asked for.");
            Say("Do you need anything?"); Say("I'll get it."); Say("See you.");
            sim.Player.Items[127] = 1; sim.Start();
            bool early = !Can("Do you need anything?") && !Can("I brought what you asked for.") && Can("What did you need again?") && sim.Player.Global(5) == 1;
            sim.Player.Items[127] = 3; sim.Start();
            Say("I brought what you asked for.");
            bool paid = sim.Player.Item(127) == 1 && sim.Player.Global(5) == 2 && sim.Player.Xp == 250 && sim.Player.Item(DialogueRules.ProtoCaps) == 100;
            Say("Thanks."); sim.Start();
            Check(fresh && early && paid && !Can("Do you need anything?") && !Can("I brought what you asked for."), "Delivery quest: played through, it is taken, brought, paid once and over (" + fresh + early + paid + ")");

            g.Shop.Goods.Add(new ShopGood());
            g.Shop.CapsMax = -1;
            Check(g.ShopProblems().Count == 2, "Shop: a row without an item and wrong money are found");
            g.Shop = new ShopStock { CapsMin = 200, CapsMax = 200, Days = 3, Goods = { new ShopGood { Pid = 40, Min = 5, Max = 5 }, new ShopGood { Pid = 41, Min = 2, Max = 2, Chance = 50 } } };
            g.AddTrade(from);
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) return;
            foreach (bool more in new[] { false, true })
            {
                if (more) { g.MakeFollower(from); g.QuietWhenAttacked = true; }
                byte[] made = DialogueExport.CompileWhole(g, Path.Combine(Path.GetTempPath(), "of_shop"), sslc, out string log);
                if (made == null) { Check(false, "Shop: the script compiles: " + log); return; }
                var locals = new Dictionary<int, int>();
                var pockets = new Dictionary<int, int> { { 40, 1 } };
                int days = 0, caps = 50, roll = 90, last = 0;
                object World(string name, List<object> a)
                {
                    int I(int i) { return a[i] is int n ? n : 0; }
                    switch (name)
                    {
                        case "game_time": return days * 864000 + 5;
                        case "local_var": return locals.TryGetValue(I(0), out int v) ? v : 0;
                        case "set_local_var": locals[I(0)] = I(1); return 0;
                        case "random": return I(0) == I(1) ? I(0) : roll;
                        case "obj_is_carrying_obj_pid": return pockets.TryGetValue(I(1), out int had) ? had : 0;
                        case "create_object_sid": last = I(0); return "<item>";
                        case "add_mult_objs_to_inven": pockets.TryGetValue(last, out int now); pockets[last] = now + I(2); return 0;
                        case "item_caps_total": return caps;
                        case "item_caps_adjust": caps += I(1); return 0;
                        default: return name == "self_obj" || name == "dude_obj" ? (object)("<" + name + ">") : null;
                    }
                }
                var play = new ScriptPlayer(ScriptCode.Read(made), 1, 1, n => "") { World = World };
                string Now() { play.Do("FillShop"); return pockets[40] + "," + (pockets.TryGetValue(41, out int x) ? x : 0) + "," + caps; }
                string first = Now();
                pockets[40] = 0; caps = 0; roll = 10;
                days = 2; string soon = Now();
                days = 3; string late = Now();
                pockets[40] = 9; days = 6; string full = Now();
                bool own = locals.Count == 1 && locals.ContainsKey(g.ShopVar) && (!more || new[] { g.ShopVar, g.QuietVar, g.FollowVar, g.TeamVar }.Distinct().Count() == 4 && g.TeamVar == g.LocalVarCount() - 1);
                Check(first == "5,0,200" && soon == "0,0,0" && late == "5,2,200" && full == "9,2,200" && own && DialogueExport.WriteSsl(g).Contains("call FillShop"), "Shop: " + (more ? "beside a follower, " : "") + "goods and money are filled up at first and after three days, and never doubled (" + first + " | " + soon + " | " + late + " | " + full + ")");
            }
        }
    }
}
