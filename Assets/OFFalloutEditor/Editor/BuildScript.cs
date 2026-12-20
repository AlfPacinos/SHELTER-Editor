using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OFFalloutEditor
{
    public static class BuildScript
    {
        public static void BuildWindowsStandalone()
        {
            string projectPath = Directory.GetParent(Application.dataPath).FullName;
            string outputPath = Path.Combine(projectPath, "Build", "OGFalloutEditor.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            string[] scenes = new[] { "Assets/Scenes/SampleScene.unity" };
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Build failed: " + report.summary.result);
            Debug.Log("Build succeeded: " + outputPath);
        }
    }
}