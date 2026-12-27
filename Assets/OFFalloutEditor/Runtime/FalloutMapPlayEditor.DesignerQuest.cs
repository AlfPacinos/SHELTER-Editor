using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>In the dialogue designer: make or attach a quest entry from the selected node and its replies.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawNodeQuest(DialogueNode n)
        {
            GUILayout.Space(8);
            if (!Section("dlg.nodequest", "Quest from this node")) return;
            if (gameFs == null)
            {
                Mini("Load the game folder to make quests: quests live in the game data.");
                return;
            }
            EnsureStoryData();
            int gvar = QuestFromDialogue.QuestGvar(n, selReply);
            Quest existing = gvar >= 0 ? questBook.ByGvar(gvar) : null;
            bool replyOn = selReply >= 0 && selReply < n.Replies.Count;
            if (gvar >= 0) Mini("Quest variable: " + gvar + " (" + gameNames.Global(gvar) + ").");
            else if (replyOn) Mini("No reply sets or checks a quest variable. A new variable is made and set on the selected reply.");
            else Mini("No reply sets or checks a quest variable. Click a reply first: it gets the new variable.");
            if (existing != null) Mini("Quest entry: " + QuestInsights.Label(existing) + ". This node is attached to it.");
            else if (gvar >= 0) Mini("No quest entry uses this variable yet: a new quest entry is made.");
            if (replyOn)
            {
                string replyText = n.Replies[selReply].Text ?? "";
                if (replyText.Length > 50) replyText = replyText.Substring(0, 50) + "...";
                Mini("Selected reply: \"" + replyText + "\".");
            }
            GUI.enabled = gvar >= 0 || replyOn;
            if (GUILayout.Button(Tip("Make quest from this node")))
            {
                QuestFromDialogue.Result result = BuildQuestFromNode(n);
                if (result.Quest == null) { ShowMessage("Could not make quest", result.Message); GUIUtility.ExitGUI(); }
                if (result.Changed) questsDirty = true;
                if (result.AddedReplyAction) graphDirty = true;
                int at = questBook.Quests.IndexOf(result.Quest);
                if (at >= 0) { selQuest = at; selStage = -1; }
                statusMessage = result.Message;
                GUIUtility.ExitGUI();
            }
            GUI.enabled = true;
            Mini("Reads the quest variable, stage changes and reward results from this node's replies. If no reply sets a stage, the selected reply gets one. Edit the quest in Quests.");
        }

        private QuestFromDialogue.Result BuildQuestFromNode(DialogueNode n)
        {
            EnsureStoryData();
            int location = selQuest >= 0 && selQuest < questBook.Quests.Count ? questBook.Quests[selQuest].Location : -1;
            return QuestFromDialogue.CreateOrAttach(questBook, gameNames, addedGlobals, graph, n, selReply, location);
        }
    }
}
