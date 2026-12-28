using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using V3 = System.Numerics.Vector3;
using Q = System.Numerics.Quaternion;

namespace OFFalloutEditor
{
    /// <summary>One recorded line a talking head says.</summary>
    [Serializable]
    public sealed class HeadSpeech
    {
        /// <summary>The name of the sound, up to 8 letters, and the words, which make the lips right.</summary>
        public string Name = "", Words = "";
        /// <summary>The sound as the game stores it, among the files of the project.</summary>
        public string Sound = "";
        /// <summary>The line of a dialogue file it belongs to; 0 for none.</summary>
        public string Dialogue = "";
        public int Line;
        /// <summary>The words of that line as the file had them. With them it is found again when its number changes.</summary>
        public string Text = "";
    }

    /// <summary>Where a head stands in one game.</summary>
    [Serializable]
    public sealed class HeadStand
    {
        public string GameFolder = "", FileName = "";
        public int Line = -1;
        /// <summary>The sounds named in dialogues when it was last written: file, a space, and the name of the sound.</summary>
        public List<string> Voices = new List<string>();
    }

    /// <summary>A talking head of the user: the model, the settings, and what it says. The model and sounds are kept apart by their
    /// id, so that a step of Undo stays small.</summary>
    [Serializable]
    public sealed class HeadProject
    {
        public const string Extension = ".talkinghead";
        public const int FormatVersion = 1, LongestName = 5, LongestSound = 8;
        /// <summary>A dot nobody set by hand.</summary>
        private const float Free = 99;

        public int Version = FormatVersion;
        public string Name = "New head", FileName = "";
        /// <summary>The model among the files; empty for the example person.</summary>
        public string Model = "", Source = "";
        /// <summary>Where the face is in the model, 8 numbers; empty while the editor has to look for it.</summary>
        public List<float> Place = new List<float>();
        /// <summary>Three numbers for each dot of the face, in the units of the place; empty while none was moved.</summary>
        public List<float> Dots = new List<float>();
        public bool OwnShapes = true, Shoulders = true;
        public int Shirt;
        public int Size = 70, Across, Down, Brightness = 100, Contrast = 100, Colour = 100, Lamp = 42, Soft = 12;
        /// <summary>Its personality, a copy of its own.</summary>
        public HeadManner Manner = HeadManner.All[0].Copy();
        public int Mood = 100, Mouth = 100, Moves = 100;
        public List<HeadSpeech> Speeches = new List<HeadSpeech>();
        public List<HeadStand> Stands = new List<HeadStand>();
        public List<CharacterPicture> Files = new List<CharacterPicture>();

        [NonSerialized] public string Path = "";
        [NonSerialized] public Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>();

        public static readonly string[] ShirtNames = { "Brown", "Green", "Blue", "Grey", "Red", "Black" };
        private static readonly V3[] shirts =
        {
            new V3(0.30f, 0.24f, 0.17f), new V3(0.24f, 0.28f, 0.17f), new V3(0.17f, 0.23f, 0.34f), new V3(0.34f, 0.34f, 0.33f),
            new V3(0.38f, 0.14f, 0.11f), new V3(0.10f, 0.10f, 0.11f)
        };

        public V3 ShirtColour { get { return shirts[Shirt]; } }
        public bool IsExample { get { return Model.Length == 0; } }
        public byte[] Bytes(string id) { return Data.TryGetValue(id ?? "", out byte[] b) ? b : null; }

        /// <summary>Changes when the face has to be made anew.</summary>
        public string FaceKey() { return Model + "|" + string.Join(",", Place) + "|" + string.Join(",", Dots) + "|" + OwnShapes + Shoulders + Shirt; }
        /// <summary>Changes when the pictures have to be drawn anew.</summary>
        public string LookKey() { return string.Join("|", Size, Across, Down, Brightness, Contrast, Colour, Lamp, Soft, Mood, Mouth, Moves, Manner.Key()); }

        public HeadLook Look()
        {
            return new HeadLook
            {
                Size = Size, EyesX = 194 + Across, EyesY = 76 + Down, Brightness = Brightness / 100f, Contrast = Contrast / 100f, Colour = Colour / 100f,
                LampAside = Lamp, Soft = Soft / 100f
            };
        }

        public HeadPlace? At
        {
            get
            {
                if (Place.Count != 8) return null;
                return new HeadPlace { Eyes = new V3(Place[0], Place[1], Place[2]), Size = Place[3], Turn = new Q(Place[4], Place[5], Place[6], Place[7]) };
            }
            set
            {
                Place.Clear();
                if (value is HeadPlace p) Place.AddRange(new[] { p.Eyes.X, p.Eyes.Y, p.Eyes.Z, p.Size, p.Turn.X, p.Turn.Y, p.Turn.Z, p.Turn.W });
            }
        }

        /// <summary>The dots set by hand, NaN for the others; null when there are none.</summary>
        public V3[] ByHand
        {
            get
            {
                if (Dots.Count != HeadDots.Count * 3) return null;
                return Enumerable.Range(0, HeadDots.Count).Select(i => Dots[i * 3] == Free ? new V3(float.NaN)
                    : new V3(Dots[i * 3], Dots[i * 3 + 1], Dots[i * 3 + 2])).ToArray();
            }
            set { Dots = value == null ? new List<float>() : value.SelectMany(p => float.IsNaN(p.X) ? new[] { Free, 0, 0 }
                : new[] { p.X, p.Y, p.Z }).ToList(); }
        }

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

        /// <summary>The settings without the files, for Undo.</summary>
        public string State()
        {
            Files.Clear();
            return JsonUtility.ToJson(this);
        }

        public static HeadProject FromState(string json, HeadProject from)
        {
            var p = JsonUtility.FromJson<HeadProject>(json);
            p.Data = from.Data;
            p.Path = from.Path;
            return p;
        }

        public string ToJson()
        {
            var used = new HashSet<string>(Speeches.Select(s => s.Sound)) { Model };
            Files = used.Where(id => Data.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => new CharacterPicture { Id = id, Data = Convert.ToBase64String(Data[id]) }).ToList();
            string json = JsonUtility.ToJson(this);
            Files.Clear();
            return json;
        }

        public static HeadProject FromJson(string json)
        {
            HeadProject p = null;
            try { p = JsonUtility.FromJson<HeadProject>(json); } catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
            if (p == null || !json.Contains("\"OwnShapes\"") || !json.Contains("\"Speeches\"")) throw new InvalidDataException("This is not a talking head of S.H.E.L.T.E.R.");
            if (p.Version > FormatVersion) throw new InvalidDataException("This head was made with a newer version of the editor.");
            p.Data = new Dictionary<string, byte[]>();
            foreach (CharacterPicture f in p.Files ?? new List<CharacterPicture>())
                try { p.Data[f.Id] = Convert.FromBase64String(f.Data); } catch (FormatException) { throw new InvalidDataException("A part of this file is damaged."); }
            p.Files = new List<CharacterPicture>();
            p.Path = "";
            p.Repair();
            return p;
        }

        /// <summary>A file changed by hand may hold wrong numbers; none of them may stop the editor.</summary>
        private void Repair()
        {
            Name = (Name ?? "").Trim();
            if (Name.Length == 0) Name = "Unnamed";
            FileName = CleanName(FileName, LongestName);
            Model = Model ?? "";
            Source = Source ?? "";
            if (Model.Length > 0 && !Data.ContainsKey(Model)) throw new InvalidDataException("The 3D model is missing in this file.");
            bool Bad(List<float> l) { return l == null || l.Any(f => float.IsNaN(f) || float.IsInfinity(f)); }
            if (Bad(Place) || Place.Count != 8 || Place[3] <= 0) Place = new List<float>();
            if (Bad(Dots) || Dots.Count != HeadDots.Count * 3) Dots = new List<float>();
            Shirt = Mathf.Clamp(Shirt, 0, ShirtNames.Length - 1);
            Size = Mathf.Clamp(Size, 30, 120);
            Across = Mathf.Clamp(Across, -100, 100);
            Down = Mathf.Clamp(Down, -60, 80);
            Brightness = Mathf.Clamp(Brightness, 30, 250);
            Contrast = Mathf.Clamp(Contrast, 50, 200);
            Colour = Mathf.Clamp(Colour, 0, 200);
            Lamp = Mathf.Clamp(Lamp, -80, 80);
            Soft = Mathf.Clamp(Soft, 0, 100);
            Mood = Mathf.Clamp(Mood, 0, 130);
            Manner = (Manner ?? new HeadManner()).Fix();
            Mouth = Mathf.Clamp(Mouth, 20, 150);
            Moves = Mathf.Clamp(Moves, 0, 200);
            Speeches = (Speeches ?? new List<HeadSpeech>()).Where(s => s != null && Data.ContainsKey(s.Sound ?? "")).ToList();
            foreach (HeadSpeech s in Speeches)
            {
                s.Name = CleanName(s.Name, LongestSound);
                s.Words = s.Words ?? "";
                s.Dialogue = s.Dialogue ?? "";
                s.Text = s.Text ?? "";
            }
            Stands = (Stands ?? new List<HeadStand>()).Where(s => s != null && !string.IsNullOrEmpty(s.GameFolder)).ToList();
            foreach (HeadStand s in Stands)
                s.Voices = (s.Voices ?? new List<string>()).Where(v => v != null && v.Contains(" ")).ToList();
        }

        /// <summary>Only small letters and digits: the names are files of an old game.</summary>
        public static string CleanName(string name, int most)
        {
            string s = new string((name ?? "").ToLowerInvariant().Where(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9').ToArray());
            return s.Length > most ? s.Substring(0, most) : s;
        }

        /// <summary>A name for a sound no other line of this head has.</summary>
        public string FreeSound(string wish)
        {
            string s = CleanName(wish, LongestSound);
            if (s.Length == 0) s = "line";
            for (int i = 1; ; i++)
            {
                string end = i == 1 ? "" : i.ToString(), name = s.Substring(0, Math.Min(s.Length, LongestSound - end.Length)) + end;
                if (Speeches.All(x => x.Name != name)) return name;
            }
        }
    }
}
