using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The editor's own Place object tool starts the critter, and moving critters make no undo step or unsaved change.</summary>
        private static void TestIdleInEditor(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var go = new GameObject("idle test");
            var canvas = new MapCanvasView();
            try
            {
                var ed = go.AddComponent<FalloutMapPlayEditor>();
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                object Get(string name) { return typeof(FalloutMapPlayEditor).GetField(name, flags).GetValue(ed); }
                void Set(string name, object value) { typeof(FalloutMapPlayEditor).GetField(name, flags).SetValue(ed, value); }
                void Call(string name, params object[] args) { typeof(FalloutMapPlayEditor).GetMethod(name, flags).Invoke(ed, args); }
                Call("CreateMap", FalloutGame.Fallout2);
                Set("protos", db);
                Set("selectedProto", db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && IdleSway(art, p.Fid) >= 0));
                canvas = (MapCanvasView)Get("canvas");
                canvas.Art = art;
                var map = (FalloutMap)Get("map");
                var rect = new Rect(0f, 0f, 800f, 600f);
                canvas.CenterOnHex(20100);
                canvas.Redraw(rect, map, 0, -1, null, true);
                canvas.StepIdle(0, false);
                canvas.StepIdle(0.5, false);
                Call("PlaceObjectAt", 20100);
                canvas.Redraw(rect, map, 0, -1, (MapObject)Get("selectedObject"), true);
                canvas.StepIdle(0.51, false);
                bool atOnce = canvas.Idle.Actors.Count == 1 && canvas.Idle.Actors[0].Playing;
                Call("CommitPendingEdit");
                Set("dirty", false);
                int steps = canvas.IdleSteps, redraws = canvas.RedrawsDone;
                for (double now = 0.55; now < 12.0; now += 0.05) canvas.StepIdle(now, false);
                bool untouched = !(bool)Get("dirty") && !(bool)Get("pendingCommit") && canvas.RedrawsDone == redraws && !canvas.NeedsRedraw;
                Check(atOnce, "Idle: a critter placed with the Place object tool plays at once");
                Check(untouched && canvas.IdleSteps > steps + 10, "Idle: " + (canvas.IdleSteps - steps) + " steps later the map has no unsaved change, no undo step and was not drawn again");
                Call("UndoEdit", false);
                canvas.Redraw(rect, (FalloutMap)Get("map"), 0, -1, null, true);
                canvas.StepIdle(12.0, false);
                Check(canvas.Idle.Actors.Count == 0 && canvas.Idle.Poses.Count == 0, "Idle: one Undo takes the critter away, and its moving picture too");
            }
            finally
            {
                canvas.Dispose();
                Object.DestroyImmediate(go);
            }
        }
    }
}
