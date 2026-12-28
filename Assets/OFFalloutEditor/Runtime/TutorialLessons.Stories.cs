namespace OFFalloutEditor
{
    /// <summary>The lessons about quests, critters, the world and mods.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Stories()
        {
            return new[]
            {
                new TutorialLesson("quest", "Quests and trade", "A quest for the Pip-Boy, an item to bring, and a trader.", "delivery",
                    Folder(),
                    new TutorialStep("Open the story editor", "Quests are given and finished in a dialogue.", "designer", "owntalk", StepRule.On).Do(
                        "Click *Show me*.",
                        "Is a dialogue of the game open? Click *New* at the top, or *Open...* for a dialogue of your own."),
                    new TutorialStep("Make a quest to bring an item", "The editor writes the quest and the dialogue for it.", "designer", "quests", StepRule.Up).Do(
                        "Click *Show me* if needed, then click an empty place between the boxes.",
                        "On the right, scroll to *Delivery quest* and click *Make a quest to bring an item...*.",
                        "At *Find* type a part of the item's name and click it in the list. *How many*, *Experience* and *Money* are below.",
                        "Under *Text in the Pip-Boy* type what the player reads there.",
                        "Click *Make the quest*."),
                    new TutorialStep("Change the words", "New boxes stand in the dialogue: taking the job, bringing the item, being paid.", "designer", "words", StepRule.Change).Do(
                        TalkClosed,
                        "Click *Fit* at the top to see all boxes. Click one of the new ones.",
                        "On the right, change the words under *NPC says*, so that they fit your NPC."),
                    new TutorialStep("Try the quest", "Take the job first, then come back with the item.", "designer").Do(
                        "Click *Show me* if needed, then *Test / Simulate* at the top. On the right, click the replies that take the job.",
                        "Tick *Test character (changes apply on Restart)*. Find the line that begins with Carries and set it to the number needed.",
                        "Click *Restart*, ask for the job again and choose the reply that hands the item over.",
                        "Click *Stop test* at the top."),
                    new TutorialStep("See the quest list", "Every quest of the Pip-Boy stands here.", "quests").Do(
                        "Click *Show me*. On the map, click the *Story* tab and *Open story editor*, then *Quests* at the top.",
                        "Click a quest on the left. In the middle you see its stages, joined in order. Click a stage to select it.",
                        "On the right you change its text, place, stages, objectives and rewards. The next steps show what else the editor can do.",
                        "To keep your new quest, click *Save to game folder* at the top. If you only practise, leave it."),
                    new TutorialStep("Find the boxes that use a stage", "The editor shows which boxes of the open dialogue check or set a stage.",
                        "quests", "qstage", StepRule.On).Do(
                        "Click *Show me*. Click the quest you made on the left.",
                        "Click a stage node in the middle, for example *Shown* or *Done*. The node says how many boxes use it.",
                        "On the right under *Selected stage* you see those boxes. *Who uses this quest* lists every dialogue that uses the variable."),
                    new TutorialStep("Add up the rewards", "The editor sums all rewards of the quest, so you see what the player gets.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then scroll the right panel to *Rewards*.",
                        "Below the reward rows a line adds up the XP, the caps and the items. Each row sets *XP*, *Caps*, an item or a global variable.",
                        "Click *Add reward* for another row. *Reward script (paste into dialogue)* copies script lines for a dialogue result."),
                    new TutorialStep("See what comes first", "A quest can wait for other quests. The chain shows what must be done first.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then scroll the right panel to *Dependencies*.",
                        "The lines name the quests that must be done first. To add one, type its variable number under *Prerequisites*.",
                        "The word loop in a line means that two quests wait for each other. Then neither of them can ever start.",
                        "This is your plan. For the game, give the reply that offers the quest the condition *Quest stage* of the other quest."),
                    new TutorialStep("Read the Pip-Boy preview", "The place and the quest text as the Pip-Boy shows them, with your own notes for each stage.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then scroll the right panel down to *Pip-Boy preview*.",
                        "Under *Journal per stage* you type a note for a stage. The game itself shows only the place and the quest text.",
                        "*Save to game folder* keeps your notes, goals and rewards with the quests."),
                    new TutorialStep("Reuse the quest as a template", "A template keeps the stages and rewards of a quest for another quest.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then scroll the right panel to *Quest templates*.",
                        "Type a name at *Template name* and click *Save as template*. The template stays on this computer, not in the game.",
                        "To use it, click another quest on the left and click *Use template* beside the template name. The *x* beside it deletes it."),
                    new TutorialStep("Make a dialogue from the quest", "The editor writes the boxes that offer, take and finish the quest.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then scroll the right panel up and click *Make dialogue for this quest*.",
                        "The editor adds boxes for offering the quest, taking it and paying the rewards. It opens the dialogue designer.",
                        "Change the words to fit your NPC. Then put the dialogue in the game as in the lesson Put a dialogue in the game."),
                    new TutorialStep("Let the NPC trade", "The goods are what the NPC has in the pockets.", "designer", "goods", StepRule.Up).Do(
                        "Click *Show me*, then click an empty place between the boxes.",
                        "On the right, scroll to *Shop* and click *Let this NPC sell things...*. If it has goods already, that button says how many.",
                        "Click *Add goods*."),
                    new TutorialStep("Choose the goods", "Each row is one kind of goods.", "designer").Do(
                        "Stay in the same panel. If it is gone, click *Show me* and an empty place, and open *Shop* again.",
                        "In the new row, type a part of a name at *Find* and click the item in the list.",
                        "*At least* and *At most* say how many the NPC has. Below the goods you set the money."),
                    new TutorialStep("Open the trade screen", "A reply has to open it.", "designer", "results", StepRule.Up).Do(
                        "Stay in the same panel. If it is gone, click *Show me* and an empty place, and open *Shop* again.",
                        "Click *Add a reply to trade*. If there is no such button, the dialogue can trade already: click Skip.")),

                new TutorialLesson("life", "Bring the map to life", "Daily plans, guards, companions, and things to use an item on.", "critterday",
                    Folder(), Practice(),
                    new TutorialStep("Give somebody a day", "A person can do different things by the hour. These need Fallout 2. With Fallout 1, click Skip.", "select", "day", StepRule.On).Do(
                        "Click *Show me*, then click a person on the map.",
                        "In the *Objects* tab on the right, scroll down and click *Its day...*. The plan opens there, too."),
                    new TutorialStep("Walk a round", "The person walks from hex to hex, again and again.", "", "dayhexes", StepRule.AtLeast, 3).Do(
                        "On the left, click *Add a part of the day*.",
                        "In the frame below, click *Stands at a hex* and choose *Walks a round*.",
                        "Click *Choose on the map*.",
                        "Click two or more places on the map, one after the other. Each gets a number."),
                    new TutorialStep("Night and guard", "A second part says what the person does at night. You can leave out what you do not need.", "").Do(
                        "If that button is still lit, click *Click the map, then here to stop*.",
                        "Click *Add a part of the day* again. At *From hour (0-23)* type 20.",
                        "Click *Choose on the map* and click the place where the person stands at night.",
                        "To make a guard, tick *It guards a place* further down, and write the warning."),
                    new TutorialStep("Put the day in the game", "This writes a script for the person. If you only practise, just read this.", "").Do(
                        "If you have no compiler yet, click *Find sslc.exe...* at the bottom left. It is in sfall's modders pack.",
                        "Click *Put it in the game* at the top left, read what it writes and click *OK*.",
                        "Afterwards click *Save* at the top, so that the map keeps the script."),
                    new TutorialStep("Use an item on something", "For example a rope on a well, or a tool on a machine.", "select", "uses", StepRule.On).Do(
                        "Click *Show me*, then click a piece of scenery on the map, such as a well, a machine or a rock.",
                        "In the *Objects* tab on the right, scroll down and click *Use an item on it...*.",
                        "If you are asked about unsaved changes, *OK* throws away the day that you did not put in the game."),
                    new TutorialStep("Say what happens", "One use is one thing the player can do with it.", "").Do(
                        "If there is no use yet, click *Add a use*.",
                        "Under *The player uses*, type a part of the item's name at *Find* and click the item. Or choose *A skill on it*.",
                        "Under *What happens*, type what the player reads in the field *The player reads*.",
                        "Click the button under *The object* and choose what it does, for example *Opens* or *Is gone*.",
                        "*Put it in the game* at the top writes it. If you only practise, leave it."),
                    new TutorialStep("Make a companion", "The dialogue for joining, waiting and leaving is written for you.", "designer", "follower", StepRule.On).Do(
                        "Click *Show me*, then click an empty place between the boxes.",
                        "On the right, scroll to *Follower* and click *Make this NPC a follower*.",
                        "Put the dialogue in the game as in the lesson Put a dialogue in the game.")),

                new TutorialLesson("world", "The world map", "Places to travel to, and whom the player meets on the way.", "worldmap",
                    Folder(),
                    new TutorialStep("Open the world map", "The circles are the places of the game. This lesson needs Fallout 2: with Fallout 1, click Lessons and choose another one.", "world", "world", StepRule.On).Do(
                        "Click *Show me*. You also find it in the *Create* menu at the top: *World Map*.",
                        "Drag with the right button to move the view. The mouse wheel zooms."),
                    new TutorialStep("Pick a place", "A place is a circle with one or more maps behind it.", "world", "place", StepRule.On).Do(
                        "Click *Show me* if needed.",
                        "Click a circle on the map, or a name in the list on the right."),
                    new TutorialStep("Open the map of a place", "A place is one or more maps. Open one straight from the world map.", "world", "worldopened", StepRule.Up).Do(
                        "Click *Show me* if needed.",
                        "Double-click a circle on the map, or a name in the list on the right. The map of its first entrance opens.",
                        "If that map has unsaved changes, the editor asks first."),
                    new TutorialStep("Look at the place", "Nothing changes in the game until you save.", "world").Do(
                        "On the right you see the *Name*, the *Circle size* and the *Entrances*: the maps behind the place.",
                        "Hold the left button on the circle and drag it to move the place.",
                        "Click *Undo world map* at the top to put it back. If the screen is closed, click *Show me*."),
                    new TutorialStep("Add a place", "A new circle for a map of yours.", "world", "places", StepRule.Up).Do(
                        "Click *Show me* if needed.",
                        "Click *New location* at the top. A new circle comes up, and it is selected."),
                    new TutorialStep("Name it and give it a map", "Your own map is in the list only when the game knows it. Choosing its music in the Map tab does that.", "world").Do(
                        "On the right, type a name at *Name*. If the panel is empty, click *Show me* and then your circle.",
                        "Under *Entrances*, click the button with the name of a map and choose another map.",
                        "Drag the circle to where the place should be."),
                    new TutorialStep("Give it a label", "The strip with the name beside the world map. This writes a picture to your game folder, so skip it if you only practise.", "world", "labels", StepRule.Up).Do(
                        "Click *Show me* if needed, then click your circle.",
                        "On the right, type a name at *Text on the label*. The new label shows under New.",
                        "Click *Make label*, then *OK* if the editor asks. Save the world map to use it in the game."),
                    new TutorialStep("Switch on Encounters", "Encounters are the people and animals one meets while travelling.", "world", "encounters", StepRule.On).Do(
                        "Click *Show me* if needed.",
                        "Tick or click *Encounters* at the top. The map shows its squares."),
                    new TutorialStep("Pick a square", "Every square says whom one can meet there, and how often.", "encounters", "square", StepRule.On).Do(
                        "Click *Show me* if needed.",
                        "Click a square on the map. The panel on the right shows what is in it."),
                    new TutorialStep("Give it encounters of its own", "Many squares share one table. With its own table, your changes are only for this square.", "encounters", "tables", StepRule.Up).Do(
                        "Click *Show me* if needed, then click a square.",
                        "On the right, click *Give this square its own table*. If there is no such button, it has one already: click another square."),
                    new TutorialStep("Change whom one meets", "Each line is one encounter.", "encounters").Do(
                        "Click a line in the panel on the right to open it. If the panel is empty, click *Show me* and a square.",
                        "Choose who it is, how many, and what they do, for example *Attack the player*.",
                        "*Add encounter* puts in a new one. The *x* beside a line takes it out.",
                        "*Edit...* changes a group everywhere it is used. *New group...* makes one of your own."),
                    new TutorialStep("Save, or leave it", "The game shows the change in a new game, not in old saved games.", "world").Do(
                        "Click *Show me* if needed.",
                        "To keep it, click *Save to game folder* at the top.",
                        "If you only practised, click *Reload* and then *OK*. Nothing changes in the game.")),

                new TutorialLesson("own", "Your own items and looks", "New items, new building styles, and new people.", "protos",
                    Folder(),
                    new TutorialStep("Open an item", "Every item has a page with its values.", "items", "protos", StepRule.On).Do(
                        "Click *Show me*. The *Objects* tab opens and lists only items.",
                        "Scroll down in that tab. At *Search* type a part of a name, for example knife.",
                        "Click the item in the list below.",
                        "Under the list click *Edit...*. A new screen opens."),
                    new TutorialStep("Make a new one from it", "A copy is a new item. This cannot be undone here, so if you only want to look, just read this.", "").Do(
                        "Click *Duplicate...* at the top, type a name for the copy and click *Make the copy...*, then *OK*.",
                        "Change its price, damage, weight or picture in the middle.",
                        "Click *Save to game...* at the top and *OK*.",
                        "*Place on map* at the right puts it on your map. *< Back* at the top left closes the screen."),
                    new TutorialStep("Make a building style", "Your own walls, doors and floors for the Building tool.", "tilesets").Do(
                        "Click *Show me*. On the left, under NEW, click *Building*.",
                        "Under *Start from a style of the game* choose a style and click *Copy this style*.",
                        "Click a picture under *Sprites of the game*, then click the place of a wall, a door or the floor where it goes.",
                        "Click *Save tileset* at the top, then *Draw with it* to draw a house on the map."),
                    new TutorialStep("Bring in a new person", "You need pictures of the person: PNG or FRM. Fallout 2 only: with Fallout 1, click Skip.", "characters").Do(
                        "If another screen is open, click *< Back* at its top left. Then click *Show me*. You also find it in the *Create* menu: *Characters...*.",
                        "On the left click *From sprite sheets...* for a PNG, or *From FRM files...*. Choose your file.",
                        "The editor finds the pictures in your sheet and puts boxes round them. One standing pose is enough: it makes the other moves the game needs.",
                        "Are the boxes wrong, or does the sheet hold several moves? Click *Mark a part* and drag a box over the standing pose.",
                        "Type a name at *Character name*. Under Fights and behaves like, click *Choose...* and take a person of the game.",
                        "Click *Save character* at the top, then *Add to the game...*. Next time you find it under *Your characters* on the left."),
                    new TutorialStep("Your own main menu", "The first thing a player sees of your mod. You need a PNG or JPG picture; without one, just look.", "menuart").Do(
                        "Click *Show me*. You also find it in the *Create* menu under *Main menu art...*.",
                        "Click *Choose picture...*, go to your picture and click it, then click *Open*.",
                        "Drag *Zoom %*, *Left to right* and *Top to bottom* until nothing important lies under the buttons.",
                        "Click *Hi-Res Patch* on the left to see the large picture too.",
                        "Click *Put it in the game...* and *OK* if you want to keep it. *Take it out again...* brings the old menu back.")),

                new TutorialLesson("mod", "Your own mod", "Keep your work apart from the game, check it and share it.", "mods",
                    Folder(),
                    new TutorialStep("Start a mod", "From then on you save into the folder of the mod, and the game plays it at once. Mods need Fallout 2: with Fallout 1, click Skip.", "mods", "openmod", StepRule.On).Do(
                        "Click *Show me*. On the map you find it in the *Map* tab: *Mods...*.",
                        "On the left, at *Mod name*, type a name with small letters, for example my_town.",
                        "Click *Start the mod*. If a message comes up, read it and click *OK*."),
                    new TutorialStep("Save your map into it", "The editor suggests the maps folder of the mod.", "saveas", "inmod", StepRule.On).Do(
                        "Is no map of yours open? Click *< Back*, then *File*, then *Open Map...*, and choose it. Or click Skip.",
                        "Click *Show me*. Leave the folder as it is.",
                        "Type a name at *File name* and click *Save* at the bottom right.",
                        "A box lists what will be written. Click *OK*."),
                    new TutorialStep("Move old work", "Only if you saved maps or dialogues before you had a mod.", "mods").Do(
                        "Click *Show me*. On the left, under *Work from before*, click the button that begins with Move old work into.",
                        "On the right, tick your own files.",
                        "Click *Move the ticked files...* and *OK*. The old files are kept under another name."),
                    new TutorialStep("Check everything", "The editor looks through all your maps, scripts, texts and quests.", "modcheck", "modcheck", StepRule.On).Do(
                        "Click *Show me*. Open the *Mods* screen and click *Check my mod...*.",
                        "Wait until the check has gone through all files."),
                    new TutorialStep("Read what it found", "Not everything in the list is a mistake.", "modcheck").Do(
                        "What stands under *Fix these* breaks something in the game. If the screen is closed, click *Show me*.",
                        "*Open map* and *Show* take you to the place.",
                        "When you have repaired something, come back and click *Check again*."),
                    new TutorialStep("Find a word", "Who talks about a place, a person or an item? The editor looks in all dialogues, scripts and maps.", "findtext", "found", StepRule.Up).Do(
                        "Click *Show me*. On the map you find it in the *Check* tab: *Find text...*.",
                        "At *Text to find* type a word, for example Klamath. At *Look in* choose where to look, also *Maps*.",
                        "Click *Find now*. The lines come up on the right. A click on a file name that ends in .MSG opens that dialogue. A click on a map name opens the map at the object."),
                    new TutorialStep("Share it", "You get a folder or a .zip with a readme for players.", "modexport", "modexport", StepRule.On).Do(
                        "Click *Show me* and wait until the list of files is there.",
                        "On the right, tick what belongs to your mod. Share only your own work.",
                        "On the left, tick *Folder* or *.zip file*.",
                        "Click *Write the mod...* at the top and *OK*. *Show in Explorer* opens the place where it is."),
                    new TutorialStep("Find help later", "You do not have to remember all this.", "").Do(
                        "Press F1 on any screen. It opens the page about that screen.",
                        "Hold the mouse still over a button to read what it does.")),
            };
        }
    }
}
