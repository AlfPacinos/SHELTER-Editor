using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    [Serializable]
    public sealed class ShopGood
    {
        public int Pid = -1, Min = 1, Max = 3;
        /// <summary>How often it is there at all, in percent.</summary>
        public int Chance = 100;
    }

    /// <summary>What a trader has to sell. It is filled up again after some days.</summary>
    [Serializable]
    public sealed class ShopStock
    {
        public List<ShopGood> Goods = new List<ShopGood>();
        public int CapsMin, CapsMax, Days = 3;
    }

    /// <summary>Trading, and the ready-made quest to bring something.</summary>
    public sealed partial class DialogueGraph
    {
        public ShopStock Shop = new ShopStock();
        public bool UsesShop { get { return Shop != null && (Shop.Goods.Count > 0 || Shop.CapsMax > 0); } }
        /// <summary>A local variable: the day the goods were filled up, counted from 1.</summary>
        public int ShopVar { get { return LocalVarCount() - (UsesFollower ? 3 : 1); } }
        public bool CanTrade { get { return AllActions().Any(a => a.Kind == ActionKind.Barter || a.Kind == ActionKind.BarterWith); } }

        public List<string> ShopProblems()
        {
            var list = new List<string>();
            if (!UsesShop) return list;
            if (Shop.Goods.Any(g => g.Pid <= 0)) list.Add("Shop: choose the item for every row.");
            if (Shop.Goods.Any(g => g.Min < 0 || g.Max < Math.Max(1, g.Min) || g.Chance < 1 || g.Chance > 100)) list.Add("Shop: the most must be 1 or more and not below the least, and the chance 1 to 100.");
            if (Shop.CapsMin < 0 || Shop.CapsMax < Shop.CapsMin) list.Add("Shop: the most money must not be below the least.");
            if (Shop.Days < 1) list.Add("Shop: it is filled up after 1 day or more.");
            return list;
        }

        /// <summary>A reply that opens the trade; the talk goes on at the same node after it.</summary>
        public DialogueReply AddTrade(DialogueNode from)
        {
            var r = new DialogueReply { Text = "Show me what you have.", Target = from.Id, MinIq = 0 };
            r.Actions.Add(new DialogueAction { Kind = ActionKind.Barter });
            from.Replies.Insert(0, r);
            return r;
        }

        /// <summary>
        /// The talk for a quest to bring an item: ask for work, take the job, bring it, be paid. The quest goes from 0 to 1 when the
        /// player takes it and to 2 when it is done.
        /// </summary>
        public DialogueNode MakeDelivery(DialogueNode from, int quest, int pid, int count, string item, int xp, int caps)
        {
            float x = from.X + 310f, y = Nodes.Max(n => n.Y) + 170f;
            string things = count == 1 ? "one " + item : count + " " + item;
            DialogueNode Add(string title, string says, float dx, float dy) { DialogueNode n = AddNode(x + dx, y + dy); n.Title = title; n.NpcText = says; return n; }
            DialogueNode offer = Add("Offers the job", "I need " + things + ". Bring it to me and I will pay you.", 0, 0), later = Add("Job taken", "Good. I'll be here.", 310f, 0), done = Add("Job done", "That's it. Here, you earned this.", 310f, 170f);
            DialogueCondition Stage(int at) { return new DialogueCondition { Kind = CondKind.Quest, Ref = quest, Op = CondOp.Equal, Value = at }; }
            DialogueCondition Has(bool yes) { return new DialogueCondition { Kind = CondKind.Item, Ref = pid, Op = yes ? CondOp.AtLeast : CondOp.LessThan, Value = count }; }
            DialogueReply Reply(DialogueNode n, string text, int to, params DialogueCondition[] when) { var r = new DialogueReply { Text = text, Target = to, MinIq = 0 }; r.Conditions.AddRange(when); n.Replies.Add(r); return r; }
            void Pay(DialogueReply r)
            {
                r.Actions.Add(new DialogueAction { Kind = ActionKind.TakeItem, Ref = pid, Value = count });
                if (xp > 0) r.Actions.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = xp });
                if (caps > 0) r.Actions.Add(new DialogueAction { Kind = ActionKind.Caps, Value = caps });
                r.Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = quest, Value = 2 });
            }
            Reply(from, "Do you need anything?", offer.Id, Stage(0));
            Pay(Reply(from, "I brought what you asked for.", done.Id, Stage(1), Has(true)));
            Reply(from, "What did you need again?", offer.Id, Stage(1), Has(false));
            Reply(offer, "I'll get it.", later.Id, Stage(0)).Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = quest, Value = 1 });
            Pay(Reply(offer, "I have it right here.", done.Id, Has(true)));
            Reply(offer, "I'm still looking.", -1, Stage(1));
            Reply(offer, "Not now.", -1, Stage(0));
            Reply(later, "See you.", -1);
            Reply(done, "Thanks.", -1);
            return offer;
        }
    }
}
