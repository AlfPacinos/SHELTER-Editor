using System;

namespace OFFalloutEditor
{
    public enum DialogueTemplate { Greeting, Shop, QuestGiver, Follower }
    public enum DialogueTemplates { Greeting, Shop, QuestGiver, Follower }

    public partial class DialogueGraph
    {
        public static DialogueGraph FromTemplate(string name, string template) { return CreateNew(name, template); }
        public static DialogueGraph NewFromTemplate(string name, string template) { return CreateNew(name, template); }
        public static DialogueGraph CreateFromTemplate(string name, DialogueTemplate template) { return CreateNew(name, template.ToString()); }
        public static DialogueGraph CreateFromTemplate(string name, DialogueTemplates template) { return CreateNew(name, template.ToString()); }
        public static DialogueGraph CreateNew(string name, DialogueTemplate template) { return CreateNew(name, template.ToString()); }
        public static DialogueGraph CreateNew(string name, DialogueTemplates template) { return CreateNew(name, template.ToString()); }
        public void UseTemplate(string template) { ApplyTemplate(template); }
        public void LoadTemplate(string template) { ApplyTemplate(template); }
        public void ApplyTemplate(DialogueTemplate template) { ApplyTemplate(template.ToString()); }
        public void ApplyTemplate(DialogueTemplates template) { ApplyTemplate(template.ToString()); }
        public static DialogueGraph CreateTemplate(string name, string template) { return CreateNew(name, template); }
        public static DialogueGraph CreateFromTemplate(string name, string template) { return CreateNew(name, template); }
        public static DialogueGraph CreateGreeting(string name)
        {
            var g = new DialogueGraph { ScriptName = name, NpcName = "Stranger" };
            DialogueNode a = g.AddNode(40, 40);
            a.Title = "Greeting";
            a.NpcText = "Hello, stranger.";
            DialogueNode b = g.AddNode(360, 40);
            b.Title = "About";
            b.NpcText = "I am just a traveler.";
            a.Replies.Add(new DialogueReply { Text = "Who are you?", Target = b.Id });
            a.Replies.Add(new DialogueReply { Text = "Goodbye.", Target = -1 });
            b.Replies.Add(new DialogueReply { Text = "Goodbye.", Target = -1 });
            g.Starts.Add(new DialogueStart { Node = a.Id });
            return g;
        }

        public static DialogueGraph CreateShop(string name)
        {
            var g = new DialogueGraph { ScriptName = name, NpcName = "Merchant" };
            g.Shop.CapsMin = 10;
            g.Shop.CapsMax = 50;
            g.Shop.Days = 3;
            DialogueNode a = g.AddNode(40, 40);
            a.Title = "Greeting";
            a.NpcText = "What do you need?";
            g.AddTrade(a);
            a.Replies.Add(new DialogueReply { Text = "Goodbye.", Target = -1 });
            g.Starts.Add(new DialogueStart { Node = a.Id });
            return g;
        }

        public static DialogueGraph CreateQuestGiver(string name)
        {
            var g = new DialogueGraph { ScriptName = name, NpcName = "Quest giver" };
            DialogueNode from = g.AddNode(40, 40);
            from.Title = "Greeting";
            from.NpcText = "Hello. I have work for you.";
            from.Replies.Add(new DialogueReply { Text = "Goodbye.", Target = -1 });
            g.Starts.Add(new DialogueStart { Node = from.Id });
            g.MakeDelivery(from, 0, 40, 1, "the package", 100, 50);
            return g;
        }

        /// <summary>A talk for someone who can join the player: a greeting, and the replies to follow, wait and leave.</summary>
        public static DialogueGraph CreateFollower(string name)
        {
            var g = new DialogueGraph { ScriptName = name, NpcName = "Companion" };
            DialogueNode a = g.AddNode(40, 40);
            a.Title = "Greeting";
            a.NpcText = "Do you need something?";
            a.Replies.Add(new DialogueReply { Text = "Goodbye.", MinIq = 0 });
            g.Starts.Add(new DialogueStart { Node = a.Id });
            g.MakeFollower(a);
            return g;
        }

        public void ApplyTemplate(string template)
        {
            if (string.IsNullOrWhiteSpace(template)) return;
            string t = template.Trim().ToLowerInvariant();
            DialogueGraph ng = null;
            if (t == "greeting") ng = CreateGreeting(ScriptName);
            else if (t == "shop") ng = CreateShop(ScriptName);
            else if (t == "quest" || t == "questgiver" || t == "quest giver" || t == "quest-giver") ng = CreateQuestGiver(ScriptName);
            else if (t == "follower" || t == "companion") ng = CreateFollower(ScriptName);
            if (ng == null) return;
            ScriptName = ng.ScriptName;
            NpcName = ng.NpcName;
            Nodes = ng.Nodes;
            Starts = ng.Starts;
            Shop = ng.Shop;
            FollowNode = ng.FollowNode;
            WaitNode = ng.WaitNode;
        }
    }
}
