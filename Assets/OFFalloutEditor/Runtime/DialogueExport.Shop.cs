using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The goods of a trader. They are in the NPC's own pockets, where the trade screen of the game looks for them.</summary>
    public static partial class DialogueExport
    {
        private const string FillShop = "FillShop";
        private const int TicksADay = 864000;

        private static void CallShop(DialogueGraph g, StringBuilder sb) { if (g.UsesShop) sb.Append("   call " + Own(g, FillShop) + ";\r\n"); }

        private static void ShopBody(DialogueGraph g, StringBuilder sb)
        {
            if (!g.UsesShop) return;
            string day = "((game_time / " + TicksADay + ") + 1)", last = "local_var(" + g.ShopVar + ")";
            sb.Append("\r\n// Fills up what the NPC sells, every " + g.Shop.Days + " day(s). What is still there stays.\r\nprocedure " + Own(g, FillShop) + " begin\r\n");
            sb.Append("   if ((" + last + " == 0) or (" + day + " >= (" + last + " + " + g.Shop.Days + "))) then begin\r\n      set_local_var(" + g.ShopVar + ", " + day + ");\r\n");
            foreach (var goods in g.Shop.Goods.GroupBy(x => x.Pid))
            {
                // Rows with the same item count together.
                sb.Append("      item_count := 0;\r\n");
                foreach (ShopGood s in goods)
                {
                    string add = "item_count := item_count + random(" + s.Min + ", " + s.Max + ");\r\n";
                    sb.Append("      ").Append(s.Chance >= 100 ? add : "if (random(1, 100) <= " + s.Chance + ") then " + add);
                }
                sb.Append("      item_count := item_count - obj_is_carrying_obj_pid(self_obj, " + goods.Key + ");\r\n");
                sb.Append("      if (item_count > 0) then begin\r\n         item_obj := create_object_sid(" + goods.Key + ", 0, 0, -1);\r\n         add_mult_objs_to_inven(self_obj, item_obj, item_count);\r\n      end\r\n");
            }
            if (g.Shop.CapsMax > 0)
            {
                sb.Append("      item_count := random(" + g.Shop.CapsMin + ", " + g.Shop.CapsMax + ") - item_caps_total(self_obj);\r\n");
                sb.Append("      if (item_count > 0) then item_count := item_caps_adjust(self_obj, item_count);\r\n");
            }
            sb.Append("   end\r\nend\r\n");
        }
    }
}
