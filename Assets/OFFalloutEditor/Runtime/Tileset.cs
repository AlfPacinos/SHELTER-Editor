using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public enum TilesetKind { Building, Floor, Road, Cave }

    /// <summary>A block of floor or roof tiles, by art name. An empty name is no tile.</summary>
    [Serializable]
    public sealed class TileGrid
    {
        public int W = 1, H = 1;
        public string[] Names = { "" };

        public TileGrid() { }
        public TileGrid(int w, int h) { W = w; H = h; Names = Enumerable.Repeat("", w * h).ToArray(); }
        public string At(int x, int y) { return Names[y * W + x] ?? ""; }
        public void Set(int x, int y, string name) { Names[y * W + x] = name ?? ""; }

        /// <summary>Changes the size; what still fits stays, and new places repeat the block.</summary>
        public void Resize(int w, int h)
        {
            var old = (W, H, Names);
            W = Math.Max(1, w); H = Math.Max(1, h);
            Names = new string[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) Names[y * W + x] = old.Names[y % old.H * old.W + x % old.W];
        }

        public void Repair()
        {
            W = Math.Max(1, W); H = Math.Max(1, H);
            if (Names == null || Names.Length != W * H) { var all = Names ?? new string[0]; Names = Enumerable.Range(0, W * H).Select(i => i < all.Length ? all[i] : "").ToArray(); }
        }
    }

    /// <summary>One sprite of a door or window: hexes from its start along the wall, and rows or columns away from the wall line.</summary>
    [Serializable]
    public sealed class TilesetPiece { public int Along, Away; public string Art = ""; public int Rotation, Flags = TemplatePiece.ProtoFlags; public bool Door; }

    [Serializable]
    public sealed class TilesetOpening
    {
        public int Side, Length = 2, Parity = 1;
        public bool Door = true;
        /// <summary>Wall pieces it stands between in the game, as "before after"; "-" is any. Used to pick the best spot.</summary>
        public string[] Ends = new string[0];
        public List<TilesetPiece> Pieces = new List<TilesetPiece>();
    }

    /// <summary>A road seen across: curb, road, curb. The other side of the block repeats along the road.</summary>
    [Serializable]
    public sealed class TilesetRoad { public TileGrid Tiles = new TileGrid(1, 1); public int Left, Right; }

    /// <summary>One sprite put in place of another in a cave.</summary>
    [Serializable]
    public sealed class TilesetSwap { public string Kind = "wall", From = "", To = ""; }

    /// <summary>A number of the game the cave map was made with, and the art it stood for.</summary>
    [Serializable]
    public sealed class TilesetNumber { public bool Tile; public int Number; public string Art = ""; }

    /// <summary>A picture the tileset brought into the game, kept inside so another game folder can get it too.</summary>
    [Serializable]
    public sealed class TilesetPicture { public string Name = "", Kind = "wall", Like = "", Frm = ""; }

    /// <summary>
    /// Sprites the user picked for a drawing tool. Everything is kept by art name, never by number: numbers differ between
    /// games and mods. Saved as one JSON file that can be shared.
    /// </summary>
    [Serializable]
    public sealed partial class Tileset
    {
        public const string Extension = ".tileset";
        public const int FormatVersion = 1;

        public int Version = FormatVersion;
        public TilesetKind Kind;
        public string Name = "";

        // Building
        public string[] Back = new string[0], Front = new string[0], Left = new string[0], Right = new string[0];
        public string[] Corners = { "", "", "", "" };
        public string FrontFirst = "";
        public string[] Extra = new string[0];
        public int LeftStart = 2, RightStart = 2;
        public bool Stepped;
        public List<TilesetOpening> Openings = new List<TilesetOpening>();
        public TileGrid Floor = new TileGrid(2, 2);
        /// <summary>The roof of a whole house of HouseW x HouseH hexes with its eaves; the middle repeats on bigger ones.</summary>
        public TileGrid Roof = new TileGrid(1, 1);
        public int HouseW = 17, HouseH = 15;

        // Floor pattern
        public TileGrid Pattern = new TileGrid(2, 2);
        public bool OnRoof;

        // Road, one cross-section for each way it can run
        public TilesetRoad RoadA = new TilesetRoad(), RoadB = new TilesetRoad();

        // Cave: a cave of the game or a map inside this file, and the sprites swapped in it
        public string BaseCave = "", CaveMap = "";
        public List<TilesetNumber> Numbers = new List<TilesetNumber>();
        public List<TilesetSwap> Swaps = new List<TilesetSwap>();

        public List<TilesetPicture> Pictures = new List<TilesetPicture>();

        /// <summary>Where it was loaded from; empty until it is saved.</summary>
        [NonSerialized] public string Path = "";

        public string ToJson() { return JsonUtility.ToJson(this, true); }

        public static Tileset FromJson(string json)
        {
            Tileset t;
            try { t = JsonUtility.FromJson<Tileset>(json); }
            catch (ArgumentException) { t = null; }
            if (t == null || !json.Contains("\"Kind\"") || !json.Contains("\"RoadA\"")) throw new InvalidDataException("This is not a tileset file.");
            if (t.Version > FormatVersion) throw new InvalidDataException("This tileset was made with a newer version of the editor.");
            if (!Enum.IsDefined(typeof(TilesetKind), t.Kind)) throw new InvalidDataException("This tileset is of a kind the editor does not know.");
            t.Repair();
            return t;
        }

        /// <summary>A file edited by hand may lack parts; none of them may stop the editor.</summary>
        private void Repair()
        {
            Name = (Name ?? "").Replace('\t', ' ').Trim();
            if (Name.Length == 0) Name = "Unnamed";
            string[] Clean(string[] list) { return (list ?? new string[0]).Select(n => (n ?? "").Trim().ToLowerInvariant()).ToArray(); }
            Back = Clean(Back); Front = Clean(Front); Left = Clean(Left); Right = Clean(Right); Extra = Clean(Extra);
            Corners = Clean(Corners).Concat(new[] { "", "", "", "" }).Take(4).ToArray();
            FrontFirst = (FrontFirst ?? "").Trim().ToLowerInvariant();
            LeftStart = Mathf.Clamp(LeftStart, 1, 3); RightStart = Mathf.Clamp(RightStart, 1, 3);
            HouseW = Mathf.Clamp(HouseW, BuildingTemplate.MinSize, BuildingTemplates.MaxSize) | 1; HouseH = Mathf.Clamp(HouseH, BuildingTemplate.MinSize, BuildingTemplates.MaxSize) | 1;
            foreach (TileGrid g in new[] { Floor, Roof, Pattern, RoadA.Tiles, RoadB.Tiles }) { g.Repair(); g.Names = Clean(g.Names); }
            foreach (TilesetRoad r in new[] { RoadA, RoadB }) { r.Left = Mathf.Clamp(r.Left, 0, r.Tiles.W); r.Right = Mathf.Clamp(r.Right, 0, r.Tiles.W - r.Left); }
            foreach (TilesetOpening o in Openings)
            {
                o.Side = Mathf.Clamp(o.Side, 0, 3); o.Length = Mathf.Clamp(o.Length, 1, 12); o.Parity = Mathf.Clamp(o.Parity, -1, 1);
                o.Ends = Clean(o.Ends);
                o.Pieces.RemoveAll(p => p.Along < 0 || p.Along >= o.Length || Math.Abs(p.Away) > 1);
            }
            Swaps.RemoveAll(s => string.IsNullOrEmpty(s.From) || string.IsNullOrEmpty(s.To));
        }

        /// <summary>A file name from the tileset's name.</summary>
        public static string FileNameOf(string name)
        {
            string clean = new string((name ?? "").Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ' ? c : '_').ToArray()).Trim();
            return clean.Length == 0 ? "tileset" : clean.Length > 60 ? clean.Substring(0, 60).Trim() : clean;
        }
    }

    /// <summary>The art names of the loaded game, both ways: name to prototype or tile number, and back.</summary>
    public sealed class ArtNames
    {
        /// <summary>Walls, doors and windows, as the building styles use them.</summary>
        public readonly Dictionary<string, ProtoInfo> Building;
        public readonly Dictionary<string, ProtoInfo> Walls = new Dictionary<string, ProtoInfo>(), Scenery = new Dictionary<string, ProtoInfo>();
        public readonly Dictionary<string, int> Tiles = new Dictionary<string, int>();
        private readonly Dictionary<int, string> ofPid = new Dictionary<int, string>();
        private readonly string[] ofTile;

        public ArtNames(ProtoDatabase db, GameArt art)
        {
            Building = BuildingKit.IndexArt(db, art);
            foreach (ProtoInfo p in db.Catalog)
            {
                int type = PidUtil.TypeOf(p.Pid);
                if (type != (int)ObjectType.Wall && type != (int)ObjectType.Scenery) continue;
                string file = art.ResolveObjectArt(p.Fid);
                if (string.IsNullOrEmpty(file)) continue;
                string name = System.IO.Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                ofPid[p.Pid] = name;
                var into = type == (int)ObjectType.Wall ? Walls : Scenery;
                if (!into.ContainsKey(name)) into[name] = p;
            }
            ofTile = db.TileNames.Select(n => System.IO.Path.GetFileNameWithoutExtension((n ?? "").Trim()).ToLowerInvariant()).ToArray();
            for (int i = 2; i < Math.Min(ofTile.Length, MapConstants.ArtLimit); i++)
                if (ofTile[i].Length > 0 && !ofTile[i].StartsWith("reserve") && !Tiles.ContainsKey(ofTile[i])) Tiles[ofTile[i]] = i;
        }

        public string OfPid(int pid) { return ofPid.TryGetValue(pid, out string n) ? n : ""; }
        public string OfTile(int tile) { return tile > MapConstants.NoTile && tile < ofTile.Length ? ofTile[tile] : ""; }
        /// <summary>The tile number of a name; no tile for an empty or unknown one.</summary>
        public int Tile(string name) { return !string.IsNullOrEmpty(name) && Tiles.TryGetValue(name, out int t) ? t : MapConstants.NoTile; }
    }
}
