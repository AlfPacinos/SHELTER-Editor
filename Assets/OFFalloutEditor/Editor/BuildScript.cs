using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Builds the Windows program: Build/SHELTER/SHELTER.exe, with the F1 help and the user manual beside it.</summary>
    public static class BuildScript
    {
        public const string Version = FalloutMapPlayEditor.Version;

        public static void BuildWindowsStandalone()
        {
            string projectPath = Directory.GetParent(Application.dataPath).FullName;
            string folder = Path.Combine(projectPath, "Build", "SHELTER");
            string outputPath = Path.Combine(folder, "SHELTER.exe");
            Directory.CreateDirectory(folder);

            // Only for this build: the project's own settings are put back after it.
            string product = PlayerSettings.productName, version = PlayerSettings.bundleVersion;
            FullScreenMode screen = PlayerSettings.fullScreenMode;
            bool resizable = PlayerSettings.resizableWindow, background = PlayerSettings.runInBackground;
            bool splash = PlayerSettings.SplashScreen.show;
            Texture2D[] icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/OFFalloutEditor/Runtime/Resources/" + FalloutMapPlayEditor.IconResource + ".png");
            if (icon == null) throw new System.Exception("The program icon is missing.");
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            BuildReport report;
            try
            {
                PlayerSettings.productName = "SHELTER";
                PlayerSettings.bundleVersion = Version;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = true;
                PlayerSettings.SplashScreen.show = false; // the start screen takes its place
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                    locationPathName = outputPath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
            }
            finally
            {
                PlayerSettings.productName = product;
                PlayerSettings.bundleVersion = version;
                PlayerSettings.fullScreenMode = screen;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.runInBackground = background;
                PlayerSettings.SplashScreen.show = splash;
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, icons, IconKind.Any);
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
            }
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Build failed: " + report.summary.result);

            // The program reads these as files, from the same places as in the project.
            string help = Path.Combine(folder, "SHELTER_Data", "OFFalloutEditor", "Help");
            Directory.CreateDirectory(help);
            File.Copy(Path.Combine(Application.dataPath, "OFFalloutEditor", "Help", "HowToUse.md"), Path.Combine(help, "HowToUse.md"), true);
            foreach (string doc in new[] { "USER_MANUAL.md", "README.md" }) File.Copy(Path.Combine(projectPath, doc), Path.Combine(folder, doc), true);
            Debug.Log("Build succeeded: " + outputPath);
        }
    }
}
