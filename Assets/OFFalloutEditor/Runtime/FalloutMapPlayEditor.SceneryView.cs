using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>How the New scenery screen looks: the settings at the left, and the thing on its hex beside a person.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Vector2Int sceneryShownAt;
        private int sceneryPerson = -1;
        private ProtoDatabase sceneryPersonOf;

        private void DrawSceneryMaker()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { sceneryOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("New scenery", accentStyle);
            GUILayout.FlexibleSpace();
            bool none = sceneryFrom == null;
            if (GUILayout.Button(Tip("Open picture..."), none ? accentStyleButton : GUI.skin.button)) { PickScenery(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Copy chosen object"))) { CopyChosenObject(); GUIUtility.ExitGUI(); }
            GUI.enabled = !none;
            if (GUILayout.Button(Tip("Add to the game and place..."), none ? GUI.skin.button : accentStyleButton)) { AskAddScenery(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f, side = Mathf.Clamp(UiWidth * 0.3f, 270f, 380f);
            GUILayout.BeginArea(new Rect(0, top, side, UiHeight - top), panelStyle);
            sceneryScroll = GUILayout.BeginScrollView(sceneryScroll);
            if (none)
                Wrap("Click Open picture... to make scenery from a PNG or JPG of your own.\n\nOr choose an object in the strip under the map first, and click Copy chosen object here. Mirror the copy or change its size: the object of the game stays as it is.");
            else DrawScenerySettings();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            if (!none) DrawSceneryStage(new Rect(side + 6f, top, UiWidth - side - 6f, UiHeight - top));
        }

        private void DrawScenerySettings()
        {
            sceneryName = TextField("Name of the scenery", sceneryName);
            GUILayout.Label("Description", miniStyle);
            sceneryText = GUILayout.TextArea(sceneryText, ProtoWriter.LongestDescription, GUILayout.MinHeight(44f));
            Bold("Picture");
            scenerySize = IntSlider("Size, %", scenerySize, 1, 300);
            sceneryMirror = GUILayout.Toggle(sceneryMirror, Tip(" Mirror"));
            sceneryNoBack = GUILayout.Toggle(sceneryNoBack, Tip(" Take away the background"));
            GUI.enabled = sceneryNoBack;
            sceneryNear = IntSlider("How near the colour", sceneryNear, 0, 120);
            GUI.enabled = true;
            sceneryRight = IntSlider("Move right", sceneryRight, -80, 80);
            sceneryDown = IntSlider("Move down", sceneryDown, -80, 80);
            Bold("In the game");
            sceneryBlocks = GUILayout.Toggle(sceneryBlocks, Tip(" Blocks the way"));
            GUI.enabled = sceneryBlocks;
            sceneryShots = GUILayout.Toggle(sceneryShots, Tip(" Shots pass over it"));
            GUI.enabled = true;
            sceneryFlat = GUILayout.Toggle(sceneryFlat, Tip(" Lies flat on the ground"));
            Mini("The picture gets the colours of the game. One picture serves for all directions, and it does not move.");
        }

        private void DrawSceneryStage(Rect area)
        {
            if (Event.current.type != EventType.Repaint) return;
            string key = string.Join("|", sceneryFrom.GetHashCode(), scenerySize, sceneryMirror, sceneryNoBack, sceneryNear, sceneryRight, sceneryDown);
            if (key != sceneryShownFor)
            {
                DropSceneryPicture();
                sceneryShownFor = key;
                PictureShape p = MakeScenery(out sceneryShownAt);
                if (p != null)
                {
                    byte[] frm = SceneryFrm(p, sceneryShownAt);
                    sceneryShown = SpriteThumbnails.FromFrame(new FrmFrame { Width = p.Width, Height = p.Height, Pixels = frm
                        .Skip(0x4A).ToArray() }, canvas.Art.PaletteArgb);
                }
            }
            DrawRect(area, new Color(0.2f, 0.19f, 0.17f));
            if (sceneryShown == null) { GUI.Label(new Rect(area.x + 12f, area.y + 12f, area.width - 24f, 60f), "Nothing to show: the picture is empty now, or larger than " + LargestScenery + " pixels.", wrapStyle); return; }
            float k = Mathf.Clamp(Mathf.Min(area.width / (sceneryShown.width + 160f), (area.height - 80f) / (Mathf.Max(80,
                sceneryShown.height) + 30f)), 0.5f, 3f);
            var hex = new Vector2(area.center.x + 30f * k, area.y + area.height * 0.5f + Mathf.Max(80, sceneryShown.height) * k * 0.5f);
            GUI.BeginGroup(area);
            Vector2 at = hex - area.position;
            DrawStageHex(at, k, ThemeAccent);
            // The person stands three hexes to the side, at the size of the game.
            Vector2 person = at + new Vector2(-(Mathf.Min(150f, sceneryShown.width * 0.5f) + 40f) * k, 0f);
            DrawStageHex(person, k, new Color(1f, 1f, 1f, 0.35f));
            FrmFrame f = ScenePerson();
            Texture2D body = f == null ? null : thumbs.ForObject(canvas.Art, sceneryPerson, 2);
            if (body != null) DrawStanding(body, person + new Vector2(f.ArtOffsetX + f.OffsetX, f.ArtOffsetY + f.OffsetY) * k, k);
            DrawStanding(sceneryShown, at + new Vector2(sceneryShownAt.x, sceneryShownAt.y) * k, k);
            GUI.Label(new Rect(10f, 8f, area.width - 20f, 22f), sceneryShown.width + " x " + sceneryShown.height + " pixels. The yellow hex is where it stands.", miniStyle);
            GUI.EndGroup();
        }

        private FrmFrame ScenePerson()
        {
            if (sceneryPersonOf != protos)
            {
                sceneryPersonOf = protos;
                sceneryPerson = protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter
                    && (canvas.Art.ResolveObjectArt(p.Fid) ?? "").Contains("/hm")
                    && canvas.Art.GetObjectFrame(p.Fid, 2, 0) != null).Select(p => p.Fid).DefaultIfEmpty(-1).First();
            }
            return sceneryPerson < 0 ? null : canvas.Art.GetObjectFrame(sceneryPerson, 2, 0);
        }

        /// <summary>The middle of the lowest row stands on the point, as in the game.</summary>
        private static void DrawStanding(Texture2D t, Vector2 at, float k)
        {
            GUI.DrawTexture(new Rect(at.x - t.width / 2 * k, at.y - (t.height - 1) * k, t.width * k, t.height * k), t);
        }

        private static void DrawStageHex(Vector2 at, float k, Color c)
        {
            // The hex of the game is 32 x 16 pixels.
            for (int y = -8; y < 8; y++)
            {
                float half = Mathf.Abs(y + 0.5f) <= 4f ? 16f : 16f - (Mathf.Abs(y + 0.5f) - 4f) * 4f;
                if (y == -8 || y == 7) DrawRect(new Rect(at.x - half * k, at.y + y * k, half * 2f * k, k), c);
                else
                {
                    float wide = Mathf.Abs(y + 0.5f) <= 4f ? 1f : 4f;
                    DrawRect(new Rect(at.x - half * k, at.y + y * k, wide * k, k), c);
                    DrawRect(new Rect(at.x + (half - wide) * k, at.y + y * k, wide * k, k), c);
                }
            }
        }
    }
}
