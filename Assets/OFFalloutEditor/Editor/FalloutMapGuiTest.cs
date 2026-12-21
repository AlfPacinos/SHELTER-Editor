using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// GUI smoke test in the real Unity editor (not batch mode). It sends mouse and key events to the
    /// editor window, reloads scripts, enters Play mode and saves screenshots.
    /// Run: Unity.exe -projectPath "<project>" -executeMethod OFFalloutEditor.FalloutMapGuiTest.Run
    /// Report and screenshots: %TEMP%\of_gui_test\
    /// </summary>
    [InitializeOnLoad]
    public static partial class FalloutMapGuiTest
    {
        private const string StepKey = "OFGuiTest.Step";
        private const string LinesKey = "OFGuiTest.Lines";
        private const string MapName = "ARTEMPLE.MAP";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static double waitUntil;

        static FalloutMapGuiTest()
        {
            if (SessionState.GetInt(StepKey, -1) >= 0) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            foreach (string f in Directory.GetFiles(OutDir)) File.Delete(f);
            SessionState.SetString(LinesKey, "");
            SessionState.SetInt(StepKey, 0);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static string OutDir { get { return Path.Combine(Path.GetTempPath(), "of_gui_test"); } }

        private static void Log(string line)
        {
            SessionState.SetString(LinesKey, SessionState.GetString(LinesKey, "") + line + "\n");
            File.WriteAllText(Path.Combine(OutDir, "report.txt"), SessionState.GetString(LinesKey, ""));
            Debug.Log("OF GUI test: " + line);
        }

        private static void Check(bool ok, string name) { Log((ok ? "PASS " : "FAIL ") + name); }

        private static void Next(int step, double delaySeconds)
        {
            SessionState.SetInt(StepKey, step);
            waitUntil = EditorApplication.timeSinceStartup + delaySeconds;
        }

        private static FalloutMapEditorWindow Window
        {
            get { return Resources.FindObjectsOfTypeAll<FalloutMapEditorWindow>().FirstOrDefault(); }
        }

        private static object Get(object o, string field) { return o.GetType().GetField(field, Any).GetValue(o); }
        private static void Set(object o, string field, object value) { o.GetType().GetField(field, Any).SetValue(o, value); }
        private static object Call(object o, string method, params object[] args) { return o.GetType().GetMethod(method, Any).Invoke(o, args); }
        private static void SetEnum(object o, string field, string name)
        {
            FieldInfo fi = o.GetType().GetField(field, Any);
            fi.SetValue(o, Enum.Parse(fi.FieldType, name));
        }

        private static void Shot(EditorWindow w, string name)
        {
            try
            {
                // Read the window's own back buffer (never the screen), so other apps are not captured.
                float scale = EditorGUIUtility.pixelsPerPoint;
                Rect r = w.position;
                int width = (int)(r.width * scale), height = (int)(r.height * scale);
                object parent = typeof(EditorWindow).GetField("m_Parent", Any).GetValue(w);
                MethodInfo grab = parent.GetType().GetMethod("GrabPixels", Any);
                if (grab == null) { Log("SHOT SKIPPED " + name + ": GrabPixels is not available"); return; }
                var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                grab.Invoke(parent, new object[] { rt, new Rect(0, 0, width, height) });
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                Color[] px = tex.GetPixels();
                var flipped = new Color[px.Length];
                for (int y = 0; y < height; y++) Array.Copy(px, y * width, flipped, (height - 1 - y) * width, width);
                tex.SetPixels(flipped);
                tex.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                Log("SHOT " + name + ".png");
            }
            catch (Exception ex) { Log("SHOT FAILED " + name + ": " + ex.Message); }
        }

        private static void Send(EditorWindow w, Event e)
        {
            w.SendEvent(e);
            w.Repaint();
        }

        private static Vector2 CanvasCenter(EditorWindow w)
        {
            Rect canvas = (Rect)Get(w, "lastCanvasRect");
            return canvas.center;
        }

        private static void Tick()
        {
            // After a script reload the static wait is 0: give Unity a moment to settle.
            if (waitUntil == 0) { waitUntil = EditorApplication.timeSinceStartup + 3; return; }
            if (EditorApplication.timeSinceStartup < waitUntil) return;
            int step = SessionState.GetInt(StepKey, -1);
            if (step < 0) { EditorApplication.update -= Tick; return; }
            try { RunStep(step); }
            catch (Exception ex)
            {
                Log("FAIL step " + step + ": " + ex);
                Finish();
            }
        }

        private static void Finish()
        {
            FalloutMapEditorWindow w = Window;
            if (w != null)
            {
                Set(w, "dirty", false);
                w.Close();
            }
            MapRecovery.Clear(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "Library", "OFFalloutEditor"));
            string lines = SessionState.GetString(LinesKey, "");
            int fails = lines.Split('\n').Count(l => l.StartsWith("FAIL", StringComparison.Ordinal));
            Log("GUI TEST RESULT: " + (fails == 0 ? "ALL PASSED" : fails + " FAILURE(S)"));
            SessionState.SetInt(StepKey, -1);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(fails == 0 ? 0 : 1);
        }
    }
}
