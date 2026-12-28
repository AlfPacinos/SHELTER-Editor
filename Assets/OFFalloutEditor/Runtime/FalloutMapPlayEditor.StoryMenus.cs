using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>File, Edit and View of the story editor. They work like those of the main screen, with lines for dialogues or for quests.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] StoryMenuNames = { "File", "Edit", "View" };

        private bool StoryOpen { get { return designerOpen || questEditorOpen; } }

        private void DrawStoryMenuHeads()
        {
            foreach (string name in StoryMenuNames) MenuHead(name, (questEditorOpen ? "Quest head:" : "Story head:") + name);
        }

        private List<MenuLine> StoryLines(string menu)
        {
            if (questEditorOpen) return menu == "File" ? QuestFileMenu() : menu == "Edit" ? QuestEditMenu() : QuestViewMenu();
            return menu == "File" ? StoryFileMenu() : menu == "Edit" ? StoryEditMenu() : StoryViewMenu();
        }

        private List<MenuLine> StoryFileMenu()
        {
            return new List<MenuLine>
            {
                Title("New dialogue"),
                Line(Tip("New"), () => NewFrom(DialogueGraph.CreateNew, true)),
                Line(Tip("Greeting", "New dialogue from the greeting template"), () => NewFrom(DialogueGraph.CreateGreeting)),
                Line(Tip("Shop", "New dialogue from the shop template"), () => NewFrom(DialogueGraph.CreateShop)),
                Line(Tip("Quest giver", "New dialogue from the quest giver template"), () => NewFrom(QuestGiverWithQuest)),
                Line(Tip("Follower", "New dialogue from the follower template"), () => NewFrom(DialogueGraph.CreateFollower)),
                Title("Open"),
                Line(Tip("Open..."), AskOpenGraph),
                Line(Tip("From game..."), OpenGameDialogues),
                Title("Save"),
                Line(Tip("Save"), () => SaveGraph(graphPath), "Ctrl+S"),
                Line(Tip("Save As..."), () => SaveGraph(null), "Ctrl+Shift+S"),
                Line(Tip("Duplicate"), DuplicateGraph, "Ctrl+D"),
                Title("Into the game"),
                Line(Tip("Export to game"), () => ExportGraph(false)),
                Line(Tip("Export all"), () => ExportAllStory())
            };
        }

        private List<MenuLine> StoryEditMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("Undo", "Undo dialogue"), () => UndoGraph(false), "Ctrl+Z", graphUndo.CanUndo),
                Line(Tip("Redo", "Redo dialogue"), () => UndoGraph(true), "Ctrl+Y", graphUndo.CanRedo),
                Title("Boxes"),
                Line(Tip("Add node"), () => AddNodeAt(new Vector2(graphArea.width * 0.4f, graphArea.height * 0.3f) / graphZoom)),
                Line(Tip("Delete node"), () => DeleteNode(selNode), "Del", graph.Find(selNode) != null),
                Title("Words"),
                Line(Tip("Replace...", "Replace in dialogue"), () => graphReplaceOpen = !graphReplaceOpen)
            };
        }

        private List<MenuLine> StoryViewMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("Arrange", "Arrange dialogue"), () => { graph.Arrange(NodeHeight); graphDirty = true; FitGraph(); }),
                Line(Tip("Fit", "Fit dialogue"), FitGraph),
                Title("Look for mistakes"),
                Line(Tip("Problems", "Problems in dialogue"), () => graphProblemsOpen = !graphProblemsOpen),
                Line(Tip("Check story"), CheckStory)
            };
        }

        private List<MenuLine> QuestFileMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("Save to game folder"), () => SaveQuests()),
                Line(Tip("Export all"), () => ExportAllStory()),
                Line(Tip("Reload"), ReloadQuests)
            };
        }

        private List<MenuLine> QuestEditMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("New quest"), NewQuest),
                Line(Tip("Delete quest"), AskDeleteQuest, "", selQuest >= 0 && selQuest < questBook.Quests.Count)
            };
        }

        private List<MenuLine> QuestViewMenu()
        {
            return new List<MenuLine>
            {
                Line(Tip("Find stages"), FindQuestStages),
                Line(Tip("Check story"), CheckStory)
            };
        }

        private void AskOpenGraph()
        {
            ConfirmLose(graphDirty, "dialogue has", () =>
            {
                pickerExt = ".JSON";
                StartPicker(PickerMode.OpenFile, "Open dialogue (.json)", DesignerDir(), "", LoadGraph);
            });
        }

        // The panel on the right: the box, or one of three pages about the whole dialogue.
        private const string NodeTab = "Node", TalkTab = "Dialogue", NpcTab = "NPC", GameTab = "In the game";
        private static readonly string[] StoryTabNames = { NodeTab, TalkTab, NpcTab, GameTab };
        private string storyTab = TalkTab;
        private int storyTabFor = -1;

        /// <summary>Picking a box shows the box; letting it go shows the dialogue.</summary>
        private void FollowNode()
        {
            int now = graph.Find(selNode) != null ? selNode : -1;
            if (now == storyTabFor) return;
            storyTabFor = now;
            if (now >= 0) storyTab = NodeTab; else if (storyTab == NodeTab) storyTab = TalkTab;
        }

        private void DrawStoryTabs()
        {
            GUILayout.BeginHorizontal();
            foreach (string name in StoryTabNames)
            {
                if (!GUILayout.Button(Tip(name, "Story tab:" + name), storyTab == name ? accentStyleButton : GUI.skin.button)) continue;
                storyTab = name;
                inspectorScroll = Vector2.zero;
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
        }
    }
}
