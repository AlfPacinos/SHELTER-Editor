using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>
    /// The building styles of the game, sorted by hand from its 1,990 wall sprites and checked against how often each piece
    /// stands beside the next one in the original maps.
    /// </summary>
    public static class BuildingKits
    {
        /// <summary>Art that shows a window. The game names many of these just "Wall".</summary>
        public static readonly HashSet<string> WindowArt = new HashSet<string>(BuildingKit.Names("vaw1000-1005 vwindw1-7 mmb1009-1014 dv1009-1014 vltwd001-007 enclw001-009 vcwind01-12 nec144-151 nec148b nec149b nec150b nec151b nec162 nec163 jaw1000-1002 jcw1000-1003 wareh01-04 adb0998 adb0999 adb1000 adb1001 adb1015-1017 adb0996 adb0997 adb1011 adb1012"));

        /// <summary>Windows made of several wall sprites, which must stay together.</summary>
        public static readonly string[] WholeWindows = { "adb1011 adb1012", "adb0996 adb0997", "adb0998 adb0999 adb1000 adb1001", "adb1015-1017", "jaw1000-1002", "jcw1000-1003",
            // Windows of any length: only the first and the last piece must both be there.
            "vaw1000 vaw1005", "vwindw1 vwindw6", "mmb1009 mmb1014", "vltwd001 vltwd007", "dv1009 dv1014", "enclw001 enclw004", "enclw005 enclw009" };

        private const string TownDoors = "doorb01-08 necdoor1-4 wdoor1 wdoor2 wdoor5 wdoor7 doorbars doorbar2 door05";
        private const string Plaster = "nec094 nec096 nec095 nec098 nec097 nec099 nec100 nec096", PlasterRight = "nec102 nec103 nec106 nec109";
        private const string PlasterOpenings = "nec090-093 nec104 nec105 nec107 nec108 nec125 nec126 nec148-151";
        private const string Ribbed = "nec074 nec076 nec075 nec078 nec077 nec076", RibbedRight = "nec082 nec083 nec086 nec089";
        private const string RibbedOpenings = "nec070-073 nec084 nec085 nec087 nec088 nec125b nec126b nec148b nec149b nec150b nec151b";
        private const string BrickFront = "nec052 nec053 nec058 nec059", BrickLeft = "nec060-062";
        private const string BrickOpenings = " nec158-163";
        private const string DarkOpenings = " dorfrm1-4 inside1-4 nec168-171 nec144-147";
        private const string ShackOpenings = "jad1000 jad1001 jcd1000-1003 jdd1000-1005 jbs3001 jbs3002 jaw1000-1002 jcw1000-1003";
        private const string ShackDoors = "wdoor3 wdoor4 wdoor5 wdoor6 wdoor7 door1";
        private const string ShackExtra = "jas2000-2003 jcs2000 jcs2001 jcs3000-3003 jds2000 jds2001 jds3000-3003 jbs1001 jbs2000-2003";

        public static List<BuildingKit> All()
        {
            var kits = new List<BuildingKit>
            {
                Kit("brick", "Brick house", Plaster, BrickFront, BrickLeft, PlasterRight, "nec068 nec101 nec050 nec067", PlasterOpenings + BrickOpenings, TownDoors),
                Kit("brickworn", "Worn brick house", Ribbed, BrickFront, BrickLeft, RibbedRight, "nec068 nec081 nec050 nec067", RibbedOpenings + BrickOpenings, TownDoors),
                Kit("plaster", "Plaster house", Plaster, Plaster, PlasterRight, PlasterRight, "nec120 nec101 nec123 nec118", PlasterOpenings, TownDoors),
                Kit("panel", "Dark panel house", Plaster, "nec003 nec008 nec009 nec011", "nec013-015", PlasterRight, "nec044 nec101 nec001 nec012", PlasterOpenings + DarkOpenings, TownDoors + " cathdor1 cathdor2", "nec004 nec006 nec010 nec016-019"),
                Kit("dark", "Dark metal house", Plaster, "nec030 nec031 nec025 nec032", "nec035 nec036", PlasterRight, "nec044 nec101 nec040 nec043", PlasterOpenings + DarkOpenings, TownDoors + " cathdor1 cathdor2", "nec027-029 nec034 nec037 nec038 nec042"),
                Kit("shack", "Shack", "jas1001 jas1000", "jcs1000 jcs1001", "jds1000 jds1001", "jbs1000 jbs1002", "cni2008 cni1000 corn001 cnx2000", ShackOpenings, ShackDoors, ShackExtra),
                Kit("patched", "Patched shack", "jas1001 jas1000 jas2000 jas2001 jas1001 jas1000 jas2002 jas2003", "jcs1000 jcs1001 jcs2000 jcs2001 jcs1000 jcs1001 jcs3000 jcs3001 jcs3002 jcs3003",
                    "jds1000 jds1001 jds2000 jds2001 jds1000 jds3000-3003 jds1001", "jbs1000 jbs1002 jbs1000 jbs2000-2003 jbs1002", "cni2008 cni1000 corn001 cnx2000", ShackOpenings, ShackDoors),
                Kit("adobe", "Adobe house", "adb1020-1026 adb1019", "adb1005-1008", "adb0989-0991", "adb1027-1030", "adb1002 adb1031 adb1003 adb1018",
                    "adb0992-0999 adb1000 adb1001 adb0992b adb0993b adb1009-1017 adb1009b adb1010b", "ncrdoor1-6 vcdoor01-05 vcwind01-12"),
                Kit("ware", "Warehouse", "ware010 ware011 ware012 ware009", null, "ware005-008", null, "ware004 ware001 ware002 ware003", "ware007b ware010b ware013-022", "wareh01-04 wareh11-14"),
                Kit("vault", "Vault and Navarro", "va1000 va5001", null, "vb4003 vb4000", null, "vcn4000 vcn6000 vtx000 vcn3000", "vd5000-5003 vd2002 vd6000 vd6001 vaw1000-1005 vwindw1-7", "vdoorf vdoors",
                    "va2000 va2001 va5000 va6000 va6001 va7000 va7001 vb1000 vb1001 vb3000 vb3001 vb4001 vb5000 vb5001"),
                Kit("oldvault", "Old vault (Gecko, Vault 15)", "dv1000 dv1004", null, "dv1021 dv1019", null, "dv1032 dv1033 dv1053 dv1031", "dv1009-1014 dv1034-1044", "brndor01 brndor02",
                    "dv1001-1003 dv1005-1008 dv1015-1018 dv1020 dv1055-1061"),
                Kit("base", "Military base", "mmb1025 mmb1003", null, "mmb1022 mmb1020", null, "mmb1033 mmb1034 mmb1050 mmb1032", "mmb1009-1014 mmb1036-1041 vltwd001-007", "vdoorf vdoors",
                    "mmb1000-1002 mmb1005-1008 mmb1015-1019 mmb1021 mmb1023 mmb1024"),
                Kit("enclave", "Enclave", "enclav01-06", null, "enclav07-12", null, "enclav13 enclav16 enclav14 enclav15", "encdor01-16 enclw001-009", "encldor1-4"),
                Kit("ship", "Rusty ship", "ship01-06", null, "ship07-12", null, "ship13 ship16 ship14 ship15", "ship28-31", "shipdor1 shipdor2"),
                Kit("steel", "Ribbed steel", "st05000 st04000", null, "st11000", null, "st15000 st16000 st01000 st08000", "steldor1-9 st50000-50003", "door03 door04 door06",
                    "st02000 st09000 st17000 st18000 st19000 st20000 st21000 st22000 st23000 st24000 st25000 st26000 st29000"),
                Kit("temple", "Stone temple", "temple01-08", null, "temple09-16", null, "temple21 temple19 temple20 temple18", "temple33-36", "acavedr4 chinador"),
            };
            foreach (BuildingKit k in kits)
            {
                k.Joints = BuildingJoints.Of(k.Key);
                if (k.Key.StartsWith("brick")) k.FrontFirst = "nec051";
                if (k.Key == "panel") k.FrontFirst = "nec002";
                if (k.Key == "dark") k.FrontFirst = "nec041";
                if (k.Key == "shack" || k.Key == "patched") k.RightStart = 1;
                if (k.Key == "adobe") { k.Adobe = true; k.LeftStart = 3; k.RightStart = 1; k.InnerCorners = new[] { "adb1033", "adb1034", "adb1032", "adb1035" }; }
            }
            return kits;
        }

        /// <summary>The walls between two rooms, for a style whose outer walls are not used inside; null for the others.</summary>
        public static BuildingKit Rooms(string key)
        {
            if (key != "adobe") return null;
            BuildingKit k = Kit("adoberoom", "Adobe house", "adb2012 adb2013 adb2014 adb2011", null, "adb2003-2006", null, "adb2023 adb2017 adb2021 adb2022", "adb2010 adb2000 adb2001 adb2007", "ncrdoor1-6 ncrdor01-06 vcdoor01-05");
            k.LeftStart = k.RightStart = 1;
            k.FromAbove = "adb2000"; k.ToRight = "adb2010";
            k.Joints = BuildingJoints.Of(k.Key);
            return k;
        }

        /// <summary>A null front or right wall uses the same sprites as the back or left one.</summary>
        private static BuildingKit Kit(string key, string label, string back, string front, string left, string right, string corners, string openings, string doors, string extra = "")
        {
            var k = new BuildingKit { Key = key, Label = label, Corners = BuildingKit.Names(corners), Openings = BuildingKit.Names(openings), Doors = BuildingKit.Names(doors), Extra = BuildingKit.Names(extra) };
            k.Walls[BuildingKit.Back] = BuildingKit.Names(back);
            k.Walls[BuildingKit.Front] = BuildingKit.Names(front ?? back);
            k.Walls[BuildingKit.Left] = BuildingKit.Names(left);
            k.Walls[BuildingKit.Right] = BuildingKit.Names(right ?? left);
            return k;
        }
    }
}
