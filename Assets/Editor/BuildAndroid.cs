using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using System.IO;
using System.Linq;

public class BuildAndroid
{
    [MenuItem("Build/Build Android APK")]
    public static void BuildAPK()
    {
        BuildAndroidAPK();
    }

    public static void BuildAndroidAPK()
    {
        // Get desktop path
        string desktopPath = System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop);
        string outputPath = Path.Combine(desktopPath, "build5.apk");

        // Ensure the directory exists
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

        // Get only enabled scenes, and ensure SampleSceneRoom is first
        var enabledScenes = new System.Collections.Generic.List<string>();
        string sampleSceneRoomPath = null;
        
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled)
            {
                if (scene.path.Contains("SampleSceneRoom"))
                {
                    sampleSceneRoomPath = scene.path; // Save SampleSceneRoom to put it first
                }
                else
                {
                    enabledScenes.Add(scene.path);
                }
            }
        }
        
        // Put SampleSceneRoom first (Unity uses the first scene as startup scene)
        string[] scenes;
        if (!string.IsNullOrEmpty(sampleSceneRoomPath))
        {
            scenes = new string[] { sampleSceneRoomPath }.Concat(enabledScenes).ToArray();
            Debug.Log($"SampleSceneRoom will be the startup scene: {sampleSceneRoomPath}");
        }
        else
        {
            scenes = enabledScenes.ToArray();
            Debug.LogWarning("SampleSceneRoom not found in enabled scenes!");
        }

        // Build options
        BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions();
        buildPlayerOptions.scenes = scenes;
        buildPlayerOptions.locationPathName = outputPath;
        buildPlayerOptions.target = BuildTarget.Android;
        buildPlayerOptions.options = BuildOptions.None;

        Debug.Log($"Building Android APK to: {outputPath}");

        // Build
        BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"Build succeeded! APK saved to: {outputPath}");
            Debug.Log($"Build size: {summary.totalSize / 1024 / 1024} MB");
        }
        else if (summary.result == BuildResult.Failed)
        {
            Debug.LogError("Build failed!");
            EditorApplication.Exit(1);
        }
    }
}
