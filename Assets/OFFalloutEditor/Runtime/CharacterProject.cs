using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>How one move is cut out of a sprite sheet. Lengths are pixels of the picture; the foot point counts from the corner of a cell.</summary>
    [Serializable]
    public sealed class CharacterSheet
    {
        public string Code = "", Picture = "", Source = "";
        public int CellW = 64, CellH = 80, MarginX, MarginY, GapX, GapY, FirstColumn, Frames = 1;
        /// <summary>For each of the six directions: its row in the picture, and whether it is turned round.</summary>
        public int[] RowOf = { 0, 1, 2, 3, 4, 5 };
        public bool[] Mirror = new bool[6];
        /// <summary>The directions stand side by side and the frames below each other. RowOf then names the column.</summary>
        public bool Across;
        /// <summary>The piece of the picture that belongs to this move; no width means all of it.</summary>
        public int PartX, PartY, PartW, PartH;
        /// <summary>The user picked the background, so the editor does not guess it again.</summary>
        public bool OwnKey;
        public int FootX = 32, FootY = 76, Fps = 10, Action, Scale = 100;
        /// <summary>Walk and run: pixels covered while the frames play once, facing right.</summary>
        public int Step = 40;
        public bool UseKey;
        public int Key, Tolerance = 8;

        public CharacterSheet Copy() { return JsonUtility.FromJson<CharacterSheet>(JsonUtility.ToJson(this)); }
    }

    /// <summary>A ready FRM file. Name is what comes after the six letters of the critter, such as "ba.fr3".</summary>
    [Serializable]
    public sealed class CharacterFile { public string Name = "", Picture = ""; }

    [Serializable]
    public sealed class CharacterPicture { public string Id = "", Data = ""; }

    /// <summary>
    /// A character of the user: pictures, settings, and where it stands in the game's lists. The bytes of the pictures are kept
    /// apart, so an undo step stays small.
    /// </summary>
    [Serializable]
    public sealed partial class CharacterProject
    {
        public const string Extension = ".character";
        public const int FormatVersion = 1;
        public static readonly string[] Prefixes = { "nm", "nf", "ma" };

        public int Version = FormatVersion;
        public string Name = "New character", Description = "";
        /// <summary>0 man, 1 woman, 2 creature. It decides the first letters of the art name, and with them the sounds.</summary>
        public int Sort;
        public string ArtName = "";
        public int Like;
        public bool KeepScript;
        /// <summary>The art name of the critter whose sounds it makes; "auto" takes those of the critter it copies.</summary>
        public string SoundsOf = CritterSounds.Like;
        /// <summary>The critter that lends its pictures for the moves in Borrowed.</summary>
        public string BorrowFrom = "";
        public List<string> Borrowed = new List<string>();
        public List<CharacterSheet> Sheets = new List<CharacterSheet>();
        public List<CharacterFile> Files = new List<CharacterFile>();
        /// <summary>The 3D model its moves are made from, if there is one.</summary>
        public ModelSetup Model = new ModelSetup();

        // Filled when it was written into a game.
        public string GameFolder = "", ProtoFile = "";
        public int ArtLine = -1, Pid, WrittenLike;
        public bool WrittenScript;
        public List<string> Written = new List<string>();

        public List<CharacterPicture> Pictures = new List<CharacterPicture>();

        [NonSerialized] public string Path = "";
        /// <summary>The bytes of every PNG and FRM by their id. Shared between the copies undo keeps.</summary>
        [NonSerialized] public Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>();

        public CharacterSheet Sheet(string code) { return Sheets.FirstOrDefault(s => s.Code == code); }
        public byte[] Bytes(string id) { return Data.TryGetValue(id ?? "", out byte[] b) ? b : null; }

        /// <summary>Keeps a file and gives its id. The same file twice is kept once.</summary>
        public string Keep(byte[] bytes)
        {
            using (MD5 md5 = MD5.Create())
            {
                string id = string.Concat(md5.ComputeHash(bytes).Select(b => b.ToString("x2")));
                Data[id] = bytes;
                return id;
            }
        }

        /// <summary>The settings without the pictures, for undo.</summary>
        public string State()
        {
            Pictures.Clear();
            return JsonUtility.ToJson(this);
        }

        public static CharacterProject FromState(string json, CharacterProject from)
        {
            var p = JsonUtility.FromJson<CharacterProject>(json);
            p.Data = from.Data;
            p.Path = from.Path;
            return p;
        }

        /// <summary>Undo goes back over the settings, never over where the character stands in the game: its files are written.</summary>
        public void KeepPlace(CharacterProject now)
        {
            if (now.ArtLine < 0 && now.Others.Count == 0) return;
            Place = now.Place;
            Others = now.Others.Select(p => p.In(p.GameFolder)).ToList();
            if (now.Pid != 0) { ArtName = now.ArtName; Sort = now.Sort; }
        }

        public string ToJson()
        {
            var used = new HashSet<string>(Sheets.Select(s => s.Picture).Concat(Files.Select(f => f.Picture))) { Model.Model };
            Pictures = used.Where(id => Data.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).Select(id => new CharacterPicture { Id = id, Data = Convert.ToBase64String(Data[id]) }).ToList();
            string json = JsonUtility.ToJson(this);
            Pictures.Clear();
            return json;
        }

        public static CharacterProject FromJson(string json)
        {
            CharacterProject p = null;
            try { p = JsonUtility.FromJson<CharacterProject>(json); } catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
            if (p == null || !json.Contains("\"ArtName\"") || !json.Contains("\"Sheets\"")) throw new InvalidDataException("This is not a character file.");
            if (p.Version > FormatVersion) throw new InvalidDataException("This character was made with a newer version of the editor.");
            p.Data = new Dictionary<string, byte[]>();
            foreach (CharacterPicture c in p.Pictures ?? new List<CharacterPicture>())
                try { p.Data[c.Id] = Convert.FromBase64String(c.Data); } catch (FormatException) { throw new InvalidDataException("A picture in this file is damaged."); }
            p.Pictures = new List<CharacterPicture>();
            p.Path = "";
            p.Repair();
            return p;
        }

        /// <summary>A file changed by hand may hold wrong numbers; none of them may stop the editor.</summary>
        private void Repair()
        {
            Name = (Name ?? "").Trim();
            if (Name.Length == 0) Name = "Unnamed";
            Sort = Mathf.Clamp(Sort, 0, 2);
            Model = Model ?? new ModelSetup();
            Sheets.RemoveAll(s => s == null || CritterCodes.Find(s.Code) == null);
            Files.RemoveAll(f => f == null || f.Name == null || !IsMoveFile(f.Name));
            foreach (CharacterSheet s in Sheets)
            {
                if (s.RowOf == null || s.RowOf.Length != 6) s.RowOf = new[] { 0, 1, 2, 3, 4, 5 };
                if (s.Mirror == null || s.Mirror.Length != 6) s.Mirror = new bool[6];
            }
        }

        /// <summary>"ba.fr3" and the like: a move the game knows, and nothing that could leave the folder.</summary>
        public static bool IsMoveFile(string name)
        {
            return name.Length == 6 && CritterCodes.Find(name.Substring(0, 2)) != null && System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-z]{2}\.fr[m0-5]$");
        }

        /// <summary>The six letters for the game: two for the sort, four from the name.</summary>
        public static string ArtNameFor(int sort, string name)
        {
            string s = CleanTail(name);
            return Prefixes[Mathf.Clamp(sort, 0, 2)] + (s.Length > 4 ? s.Substring(0, 4) : s.PadRight(4, '0'));
        }

        public static string CleanTail(string text)
        {
            return new string((text ?? "").ToLowerInvariant().Where(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')).ToArray());
        }
    }
}
