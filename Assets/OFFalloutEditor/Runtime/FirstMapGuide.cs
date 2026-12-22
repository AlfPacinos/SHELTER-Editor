using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The guided first map: a few steps, from an empty map to a walk in the game. It looks at the map to see what is done, so
    /// the user can also do a step in another way than the guide says.
    /// </summary>
    public sealed class FirstMapGuide
    {
        public enum Step { Folder, NewMap, Ground, House, Door, Person, Start, Save, Test, End }

        /// <summary>What the guide can see of the editor.</summary>
        public struct Look
        {
            public bool HasFolder, Saved, Tested;
            public object Map;
            public int Floor, Walls, Doors, People, Start;
        }

        public Step Now { get; private set; }
        public readonly HashSet<Step> Skipped = new HashSet<Step>();
        private Look before;
        private bool fresh = true;

        public static readonly string[] Titles =
        {
            "Choose your Fallout folder", "Make a new map", "Fill the ground", "Draw a house", "Add a door", "Put a person on the map",
            "Say where the player starts", "Save the map", "Walk through it in the game", "Your first map is ready"
        };

        public static readonly string[] Texts =
        {
            "The editor shows the art of your own game. Click Show me and choose the folder that holds master.dat.",
            "Click Show me for an empty map. If you have unsaved work, you are asked first.",
            "Click Show me, then Fill in the panel on the left. The whole level gets desert ground.",
            "Click Show me, then drag a box on the map with the left mouse button. Make it about 10 hexes wide or more. You get walls, a floor and a roof.",
            "Click Show me, then click on a wall of your house. The player needs a way in.",
            "Click Show me and pick somebody in the list on the left. Then click on the map, on open ground.",
            "Click Show me, then click the hex where the player appears. Choose open ground, not a wall.",
            "Click Show me. Give the map a name of up to 8 letters, and save it in the game's maps folder.",
            "Click Show me to start the game with your map. In the game choose New Game. Close the game to come back here.",
            "Next: people can talk (Dialogue tab), quests and the world map wait in the top bar, and F1 explains every screen."
        };

        /// <summary>Goes on while steps are done. Returns true when the step changed.</summary>
        public bool Update(Look look)
        {
            Step was = Now;
            for (int i = 0; i < Titles.Length && Now != Step.End; i++)
            {
                if (fresh) { before = look; fresh = false; }
                if (!Done(look)) break;
                Next();
            }
            return Now != was;
        }

        public void Skip()
        {
            if (Now == Step.End) return;
            Skipped.Add(Now);
            Next();
        }

        private void Next() { Now++; fresh = true; }

        private bool Done(Look n)
        {
            switch (Now)
            {
                case Step.Folder: return n.HasFolder;
                case Step.NewMap: return n.Map != null && !ReferenceEquals(n.Map, before.Map);
                case Step.Ground: return n.Floor >= 1000;
                case Step.House: return n.Walls >= before.Walls + 8;
                case Step.Door: return n.Doors > before.Doors;
                case Step.Person: return n.People > before.People;
                case Step.Start: return n.Start != before.Start;
                case Step.Save: return n.Saved;
                case Step.Test: return n.Tested;
                default: return false;
            }
        }

        public static Look LookAt(FalloutMap map, int level, ProtoDatabase db, bool folder, bool saved, bool tested)
        {
            var look = new Look { HasFolder = folder, Map = map, Saved = saved, Tested = tested };
            if (map == null) return look;
            look.Start = map.EnteringTile;
            if (!map.HasElevation(level)) return look;
            look.Floor = map.Tiles[level].Count(t => !GroundFill.IsEmpty(t));
            foreach (MapObject o in map.Objects[level])
            {
                if (o.ObjectType == ObjectType.Wall) look.Walls++;
                else if (o.ObjectType == ObjectType.Critter) look.People++;
                else if (db != null && BuildingTemplate.IsDoor(db, o.Pid)) look.Doors++;
            }
            return look;
        }
    }
}
