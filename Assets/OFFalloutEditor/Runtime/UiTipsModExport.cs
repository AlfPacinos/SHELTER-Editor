using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of Export as a mod; UiTips adds them to its list.</summary>
    internal static class UiTipsModExport
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Export as a mod..."] = "Gather the maps, dialogues, quests and other files you changed into one folder or .zip to share. Your game does not change.",
            ["Look again"] = "Search the game's data folder once more, after you saved something.",
            ["Write the mod..."] = "Choose a folder outside the game and write the ticked files there. The editor reads them back to check them.",
            ["Show in Explorer"] = "Open the folder the mod was written to.",
            ["Mod name"] = "Small letters, digits, _ and -. It names the folder, the .zip and the line in mods_order.txt.",
            ["Mod author"] = "Your name or nickname, if you want it in the readme. It can stay empty.",
            ["About your mod"] = "A few words for the readme: what the mod does and where to go in the game.",
            ["Mod layout:sfall mods folder"] = "The files go into mods\\ with a folder of their own. The player adds one line to mods_order.txt.",
            ["Mod layout:Loose files (data folder)"] = "The files go into the game's data folder. They win over every mod, and replace files with the same names.",
            ["Folder"] = "Write the mod as a folder.",
            [".zip file"] = "Write the mod as one .zip file. Players unpack it into their game folder.",
            ["Show the readme"] = "See the text file that goes into the mod.",
            ["Find file"] = "Show only files with this in their name, or of this mod.",
            ["Mod group"] = "Open or close this group.",
            ["Mod all"] = "Tick every file in this group, or only those that Find file shows.",
            ["Mod none"] = "Take the ticks away in this group, or only from those that Find file shows.",
            ["Mod file"] = "Ticked files go into the mod. The lines below say why the file is here, and what to look out for.",
        };
    }
}
