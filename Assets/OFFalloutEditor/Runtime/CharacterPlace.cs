using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Where a character stands in one game: its lines in the two lists, and what was written there.</summary>
    [Serializable]
    public sealed class CharacterPlace
    {
        public string GameFolder = "", ProtoFile = "";
        public int ArtLine = -1, Pid, WrittenLike;
        public bool WrittenScript;
        public List<string> Written = new List<string>();

        public CharacterPlace In(string folder)
        {
            return new CharacterPlace { GameFolder = folder, ProtoFile = ProtoFile, ArtLine = ArtLine, Pid = Pid, WrittenLike = WrittenLike, WrittenScript = WrittenScript, Written = new List<string>(Written) };
        }
    }

    public sealed partial class CharacterProject
    {
        /// <summary>The same character in other game folders. The fields of the project itself are the place used last.</summary>
        public List<CharacterPlace> Others = new List<CharacterPlace>();

        public CharacterPlace Place
        {
            get { return new CharacterPlace { GameFolder = GameFolder, ProtoFile = ProtoFile, ArtLine = ArtLine, Pid = Pid, WrittenLike = WrittenLike, WrittenScript = WrittenScript, Written = new List<string>(Written) }; }
            set
            {
                GameFolder = value.GameFolder; ProtoFile = value.ProtoFile; ArtLine = value.ArtLine; Pid = value.Pid;
                WrittenLike = value.WrittenLike; WrittenScript = value.WrittenScript; Written = new List<string>(value.Written);
            }
        }

        /// <summary>Every game it was written into, the one used last first.</summary>
        public List<CharacterPlace> Places() { return new[] { Place }.Concat(Others).Where(p => p.ArtLine >= 0 && p.GameFolder.Length > 0).ToList(); }
    }
}
