using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the user's mods; UiTips adds them to its list.</summary>
    internal static class UiTipsMods
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Start new project..."] = "Start a total-conversion project in a folder of its own. It can read files from more than one source game folder.",
            ["Open project..."] = "Your projects: open one, or change the sources of the open one. Your work is saved into the folder of the project.",
            ["Mods..."] = "Your mods: open or close one, and switch them on or off in the game. Not for projects: their work is saved in the project.",
            ["Start the mod"] = "Make the folder in the game's mods folder, add its line to mods_order.txt, and open the mod.",
            ["Open mod"] = "Save your work into this mod from now on. It is switched on in the game too.",
            ["Close mod"] = "Save your work in the data folder again. The mod stays on in the game.",
            ["On in the game"] = "Ticked: the game loads this mod, after all others. Without the tick its files stay, but the game does not use them.",
            ["Set aside..."] = "Rename the copies in the data folder, so that the game uses the files of your mod.",
            ["Move old work"] = "Choose files of your data folder and move them into this mod. The old ones are renamed, not deleted.",
            ["Move the ticked files..."] = "Copy them into the mod, compare the copies, then set the old files aside. Asks first.",
            ["Put back"] = "Give these files of the data folder their names back. The game then reads them before your mod's files.",
            ["Report conflicts"] = "List files that more than one mod changes.",
            ["Project name"] = "A name for the project. The project folder gets this name.",
            ["Search sources"] = "Type part of a folder path to find it in the source list.",
            ["Relative path"] = "The file's path inside the game data, such as data/quests.txt or text/english/dialog/acmynoc.msg.",
        };
    }
}
