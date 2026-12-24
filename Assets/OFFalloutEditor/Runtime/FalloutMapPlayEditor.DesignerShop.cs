using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>In the dialogue designer: what the NPC sells, and the delivery quest made in one step.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool shopOpen, deliveryOpen, shopTrades;
        private int shopPid = -1, deliverPid = -1, deliverCount = 1, deliverXp = 250, deliverCaps = 100, deliverPlace;
        private GameFileSystem shopFor;
        private string deliverText = "";

        private void DrawShop()
        {
            GUILayout.Space(8);
            Bold("Shop");
            ShopStock s = graph.Shop ?? (graph.Shop = new ShopStock());
            if (GUILayout.Button(Tip(shopOpen ? "Hide shop" : graph.UsesShop ? "Shop: " + s.Goods.Count + " kinds of goods..." : "Let this NPC sell things...", "Shop"))) { shopOpen = !shopOpen; GUIUtility.ExitGUI(); }
            if (!shopOpen) return;
            GUILayout.BeginVertical(boxStyle);
            for (int i = 0; i < s.Goods.Count; i++)
            {
                ShopGood g = s.Goods[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label(g.Pid > 0 ? ItemNameOf(g.Pid) ?? "item " + g.Pid : "Type part of the item's name", boldStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("x", "Delete good"), GUILayout.Width(24))) { s.Goods.RemoveAt(i); graphDirty = true; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                int pid = RefEditor(CondKind.Item, g.Pid, "good" + i);
                if (pid != g.Pid) { g.Pid = pid; graphDirty = true; }
                Number("At least", ref g.Min); Number("At most", ref g.Max); Number("Chance, %", ref g.Chance);
                GUILayout.EndVertical();
            }
            if (GUILayout.Button(Tip("Add goods"))) { s.Goods.Add(new ShopGood()); graphDirty = true; GUIUtility.ExitGUI(); }
            Number("Money, at least", ref s.CapsMin); Number("Money, at most", ref s.CapsMax); Number("Filled up after days", ref s.Days);
            if (graph.UsesShop && !graph.CanTrade)
            {
                Warn("No reply opens the trade yet.");
                DialogueNode from = FollowerStart();
                if (from != null && GUILayout.Button(Tip("Add a reply to trade"))) { graph.AddTrade(from); graphDirty = true; GUIUtility.ExitGUI(); }
            }
            if (graph.UsesShop) DrawMayTrade();
            Mini("The goods are in the NPC's pockets. The player can steal them, and finds them when the NPC dies. For cheaper or dearer goods, add the result \"Change barter prices\" to a reply.");
            GUILayout.EndVertical();
        }

        /// <summary>The game opens the trade screen only with critters whose prototype allows it.</summary>
        private void DrawMayTrade()
        {
            MapObject npc = PickedCritter();
            if (npc == null || gameFs == null || protos == null || !protos.TryGet(npc.Pid, out ProtoInfo p)) { Mini("Select the NPC on the map to see if its kind may trade in the game."); return; }
            if (shopFor != gameFs || shopPid != npc.Pid) { shopFor = gameFs; shopPid = npc.Pid; shopTrades = TradeFlag.Has(gameFs, p); }
            if (shopTrades) return;
            Warn("The game does not let " + ObjectName(npc) + " trade: \"This person will not barter with you\".");
            if (!GUILayout.Button(Tip("Let this kind of critter trade..."))) return;
            ShowConfirm("Let " + ObjectName(npc) + " trade?", "This changes the critter's prototype in " + gameFs.WriteFolder + ". It is for every critter of this kind. Close the game first.", () =>
            {
                try { TradeFlag.Set(gameFs, p); statusMessage = ObjectName(npc) + " can trade now."; } catch (Exception ex) { ShowMessage("Could not change it", ex.Message); }
                shopPid = -1;
            });
            GUIUtility.ExitGUI();
        }

        private void DrawDelivery()
        {
            GUILayout.Space(8);
            Bold("Delivery quest");
            DialogueNode from = FollowerStart();
            if (gameFs == null || from == null) { Mini("Load the game and make a node with a line first."); return; }
            if (GUILayout.Button(Tip(deliveryOpen ? "Cancel the quest" : "Make a quest to bring an item...", "Delivery"))) { deliveryOpen = !deliveryOpen; GUIUtility.ExitGUI(); }
            if (questsDirty) { Warn("The quests are not saved yet. The game needs them."); if (GUILayout.Button(Tip("Save quests"))) { SaveQuests(); GUIUtility.ExitGUI(); } }
            if (!deliveryOpen) return;
            EnsureRuleData();
            GUILayout.BeginVertical(boxStyle);
            GUILayout.Label("Item: " + (deliverPid > 0 ? ItemNameOf(deliverPid) : "type part of its name"));
            bool dirty = graphDirty;
            deliverPid = RefEditor(CondKind.Item, deliverPid, "deliver");
            deliverCount = Mathf.Max(1, IntField("How many", deliverCount));
            deliverXp = Mathf.Max(0, IntField("Experience", deliverXp));
            deliverCaps = Mathf.Max(0, IntField("Money", deliverCaps));
            int[] places = questBook.Places.Keys.ToArray();
            if (places.Length > 0) { GUILayout.Label("Listed in the Pip-Boy under"); deliverPlace = Pick("deliverplace", Mathf.Clamp(deliverPlace, 0, places.Length - 1), questBook.Places.Values.ToArray(), 0); }
            GUILayout.Label("Text in the Pip-Boy");
            deliverText = TextBox("delivertext", deliverText, 36f);
            graphDirty = dirty;
            GUI.enabled = deliverPid > 0 && places.Length > 0;
            if (GUILayout.Button(Tip("Make the quest"), accentStyleButton)) { MakeDeliveryQuest(from, places[deliverPlace]); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Mini("Adds the quest, three nodes, and the replies to take the job and to hand the item over. Change the words afterwards.");
            GUILayout.EndVertical();
        }

        private void MakeDeliveryQuest(DialogueNode from, int place)
        {
            string item = ItemNameOf(deliverPid) ?? "item", who = string.IsNullOrWhiteSpace(graph.NpcName) ? "the NPC" : graph.NpcName;
            NewQuest();
            Quest q = questBook.Quests[selQuest];
            q.Location = place;
            q.Description = deliverText.Trim().Length > 0 ? deliverText.Trim() : "Bring " + (deliverCount > 1 ? deliverCount + " " : "") + item + " to " + who + ".";
            DialogueNode offer = graph.MakeDelivery(from, q.Gvar, deliverPid, deliverCount, item, deliverXp, deliverCaps);
            graphDirty = true;
            deliveryOpen = false;
            deliverText = "";
            deliverPid = -1;
            selNode = offer.Id;
            selReply = -1;
            statusMessage = "Added the quest and its dialogue. Click an empty place in the graph, then Save quests, so that the game knows it.";
        }
    }
}
