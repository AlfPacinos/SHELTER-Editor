using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The preview of a 3D model as a critter: one move from one side, made in the background, beside a person of the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] ModelQuick = { "aa", "ab", "at", "aq", "ar", "ao", "ba", "cj" };
        private Task<FrmAnimation> modelTask;
        /// <summary>What the running task makes, and what is shown.</summary>
        private string modelTaskKey = "", modelShownKey = "", modelOtherKey = "";
        private StageFigure modelFigure, modelOther;
        private char modelWeapon = 'h';

        private string ModelPreviewKey() { return modelBodyKey + "|" + chr.Model.LookKey() + "|" + chrCode + (modelSides ? 6 : chrDirection); }

        /// <summary>Takes a finished move and starts the next one. The old one stays on the stage until then.</summary>
        private void FeedModelPreview()
        {
            if (!modelOpen || modelBody == null) return;
            if (modelTask != null && modelTask.IsCompleted)
            {
                if (modelTask.Status == TaskStatus.RanToCompletion)
                {
                    DropFigure(modelFigure);
                    modelFigure = Figure(modelTask.Result);
                }
                else Debug.LogWarning(modelTask.Exception);
                modelShownKey = modelTaskKey;
                modelTask = null;
            }
            string key = ModelPreviewKey();
            if (modelTask != null || modelMaker != null || key == modelShownKey || !modelBody.Stands) return;
            modelTaskKey = key;
            ModelBody body = modelBody;
            ModelLook look = chr.Model.Look();
            uint[] palette = canvas.Art.PaletteArgb;
            ModelMoves moves = ModelMaker.Moves;
            string code = chrCode, style = chr.Model.Style;
            int direction = modelSides ? -1 : chrDirection;
            modelTask = Task.Run(() => ModelMaker.Make(new ModelActor(body, moves, style), ModelMaker.Render(look, palette), code, direction));
        }

        private static void DropFigure(StageFigure f)
        {
            if (f != null) foreach (Texture2D t in f.Frames) if (t != null) DestroyImmediate(t);
        }

        private void ForgetModelPictures()
        {
            DropFigure(modelFigure);
            DropFigure(modelOther);
            modelFigure = modelOther = null;
            modelShownKey = modelOtherKey = modelFrontFor = "";
            foreach (Texture2D t in new[] { modelFront, modelSide }) if (t != null) DestroyImmediate(t);
            modelFront = modelSide = null;
            modelViewer = null;
        }

        private void DrawModelPreview(Rect area)
        {
            GUILayout.BeginArea(area, panelStyle);
            GUILayout.Label("As the game shows it", accentStyle);
            int quick = Array.IndexOf(ModelQuick, chrCode);
            int now = GUILayout.SelectionGrid(quick, ModelQuick.Select(c => Tip(CritterCodes.Find(c).Name, "Model move")).ToArray(), 2);
            if (now != quick && now >= 0) chrCode = ModelQuick[now];
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Weapon: " + WeaponName(modelWeapon), "Model next weapon"), GUILayout.MinWidth(60f)))
            {
                modelWeapon = ModelWeapon.Letters[(ModelWeapon.Letters.IndexOf(modelWeapon) + 1) % ModelWeapon.Letters.Length];
                chrCode = modelWeapon + "a";
            }
            if (GUILayout.Button(Tip("Next move", "Model next move"), GUILayout.MinWidth(60f))) NextModelMove();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Turn"))) chrDirection = (chrDirection + 5) % 6;
            if (GUILayout.Button(Tip("Turn >"))) chrDirection = (chrDirection + 1) % 6;
            chrPlay = GUILayout.Toggle(chrPlay, Tip("Play"));
            if (GUILayout.Button(Tip(chrZoom + "x", "Preview zoom"), GUILayout.Width(36f))) chrZoom = chrZoom % 4 + 1;
            GUILayout.EndHorizontal();
            modelSides = GUILayout.Toggle(modelSides, Tip("All six sides"));
            CritterMove move = CritterCodes.Find(chrCode);
            Mini((CritterCodes.IsWeapon(chrCode) ? WeaponName(chrCode[0]) + ": " : "")
                + move.Name + ", " + (modelSides ? "all sides" : SpriteSheet.DirectionNames[chrDirection].ToLowerInvariant())
                + (modelShownKey == ModelPreviewKey() || !modelBody.Stands ? "" : ", working..."));
            Rect stage = GUILayoutUtility.GetRect(area.width - 20f, 60f, GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                // In a low window two people one above the other only fit when they are smaller.
                int zoom = chrZoom;
                chrZoom = Mathf.Clamp((int)(stage.height / 175f), 1, zoom);
                ReadModelOther();
                if (modelSides) DrawModelSides(stage); else DrawModelStage(stage);
                chrZoom = zoom;
            }
            KeepTip(); GUILayout.EndArea();
        }

        /// <summary>Goes through the moves of the weapon that is chosen.</summary>
        private void NextModelMove()
        {
            string[] codes = ModelRecipe.All.Where(r => r.Weapon == modelWeapon).Select(r => r.Code).OrderBy(c => c, StringComparer.Ordinal).ToArray();
            chrCode = codes[(Array.IndexOf(codes, chrCode) + 1) % codes.Length];
        }

        /// <summary>The person of the game beside it, in the same move.</summary>
        private void ReadModelOther()
        {
            string other = chr.Sort == 1 ? "hfjmps" : "hmjmps";
            if (modelOtherKey == other + chrCode) return;
            modelOtherKey = other + chrCode;
            DropFigure(modelOther);
            modelOther = Figure(CritterPlace.ReadPlaced(gameFs, other, chrCode));
        }

        private void DrawModelStage(Rect stage)
        {
            GUI.BeginGroup(stage);
            DrawRect(new Rect(0, 0, stage.width, stage.height), new Color(0.05f, 0.05f, 0.06f));
            float w = stage.width / chrZoom, h = stage.height / chrZoom, midX = Mathf.Floor(w / 2f), low = Mathf.Floor(h * 0.86f),
                high = Mathf.Floor(h * 0.42f);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, stage.width, stage.height), HexPattern(), new Rect(-(midX - 16f) / 32f,
                (low - 8f - h) / 24f, w / 32f, h / 24f));
            DrawFigure(modelOther, midX, high, false, 0);
            // A finished figure holds one direction. It stays until the next one is there.
            if (modelBody.Stands) DrawFigure(modelFigure, midX, low, false, 0);
            GUI.EndGroup();
            GUI.Label(new Rect(stage.x + 6f, stage.y + 2f, stage.width - 12f, 20f), "Above: a person of the game. Below: your model.", miniStyle);
        }
    }
}
