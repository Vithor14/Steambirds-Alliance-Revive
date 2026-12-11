namespace SteambirdsLauncher.UI;

// The help of Settings > Units (the Help button, F1). English texts: the window translates every paragraph with L.T, so
// each paragraph is a line of lang\<code>.json. A paragraph starting with "## " is a sub-heading and "- " an item of a list.
internal static class UnitOriginsHelp
{
    public static readonly IReadOnlyList<HelpTopic> Topics = new[]
    {
        new HelpTopic("What the Units page does",
            "This page says where each unit of the game comes from. The unit pickers of the launcher (Enemy AI, Formation, the map editor, the enemies of a biome, the units of a procedural dungeon) list, under each dungeon, each biome and Generic, exactly the units assigned here.",
            "The file is server\\unit-origins.json. The server does not read it, and it changes nothing in a map or in the open-world lists: a map keeps the units it already uses. This page only decides what can be picked. A unit may belong to several places.",
            "The page is under Settings, and it appears once CREATE has been opened. Help, or F1 while this page is showing, opens this window.",
            "This window: the box at the top searches every topic. Every word you type has to appear. The matches are marked in the text, F3 goes to the next match and Shift+F3 to the previous one. Esc clears the search, and the next Esc closes the window.",
            "## Before the file exists",
            "With no file, the pickers list what the maps and the world lists already use. The line under the buttons says so. The first change on this page, or Fill from maps and world lists, writes the file from that, and then the pickers follow the file. Nothing disappears from a picker just because one unit was assigned.",
            "If the file is there but cannot be read, the line says why, and the pickers fall back to the maps and the world lists. Fix the file, or press Fill from maps and world lists to make a new one."),

        new HelpTopic("Finding a unit",
            "The table is every unit of the game, plus any name the file already has that the game data does not list.",
            "## Find and Show",
            "- Find: hides every unit whose name does not contain what you type.",
            "- Show: All units, Units with no origin, Generic units, then one line per dungeon and one per biome. A dungeon line keeps the units assigned to that dungeon. A biome line keeps the units assigned to that biome.",
            "- Armed units only: hides units that have no guns (walls, scenery, units that only fly).",
            "- Reload reads the file from the disk again, and rebuilds the Show list from the dungeons and the biomes that exist now.",
            "## Columns",
            "- Unit: the id of the game unit.",
            "- Armed: yes when the unit has guns.",
            "- Dungeons: the dungeons it is assigned to, if any.",
            "- World: the biomes it is assigned to, if any.",
            "- Generic: yes when it is marked generic.",
            "The line under the table says how many units are shown and how many of all of them have an origin. A unit with no row in those three columns has no origin: the pickers do not offer it under a dungeon, a biome or Generic, unless the Unassigned folder is on."),

        new HelpTopic("Giving a unit a place",
            "Select one or more rows. Ctrl adds a row to the selection, Shift selects the range. Every button except Edit works on the whole selection. A change is saved at once. There is no separate Save.",
            "## Add, remove, edit",
            "- Add to... adds the places you tick (dungeons, biomes, Generic) to every selected unit. Places the unit already had stay.",
            "- Take out of... removes the places you tick. The other places stay. It is off while there is no file yet.",
            "- Edit... (or a double-click) is for one unit. It sets exactly the places you leave ticked, for the dungeons and biomes this page knows. A place the file has that is not in those lists (a dungeon that has no map here) is left as it is.",
            "- Mark generic and Unmark generic turn the Generic mark on or off for the selection, without touching the dungeons and the biomes.",
            "## Fill from maps and world lists",
            "Adds what the project already uses: the units of every dungeon map (and of the tutorial), the types of enemies.json that are in no dungeon (those become Generic) and the enemies of each biome. It never takes a unit out of a place. Pressing it again, once everything is already listed, adds nothing and says so.",
            "Use it when the file is new, or when a map has gained a unit that the pickers do not offer yet. Assigning one unit by hand also builds the file first, when there was none, so the other units stay listed."),

        new HelpTopic("What the pickers show",
            "Three switches, saved at once in the same file:",
            "- Show the \"All game units\" folder in the pickers: every unit of the game, once, whatever else it is assigned to. Useful for trying an AI on a unit that has no place of its own.",
            "- Show the \"Generic\" folder in the pickers: the units marked generic on this page.",
            "- Show an \"Unassigned\" folder with the units that have no origin: the ones this page has not put in a dungeon, a biome or Generic.",
            "Under those, the pickers group the assigned units as Dungeons, then the name of the dungeon, and World, then the name of the biome. A unit in several places is listed in each. Enemy AI flies the AI that place gives it.",
            "## What this page does not do",
            "It does not choose the AI, the formation, the health or the guns. Those are the map, the Enemy AI tab, the Formation tab and the open-world list. A unit written in green on the Enemy AI tab has an AI file made for it. That color is not an origin, and this page does not set it.",
            "The server never reads unit-origins.json. Two launchers can disagree about what the pickers list, and the game they host still spawns the units their maps name.")
    };
}
