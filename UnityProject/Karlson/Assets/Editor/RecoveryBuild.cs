using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RecoveryBuild
{
    static double playStarted;

    [InitializeOnLoadMethod]
    static void RegisterSmokeTest()
    {
        if (Environment.GetCommandLineArgs().Contains("-recoverySmoke"))
            EditorApplication.update += SmokeUpdate;
    }

    public static void Smoke()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Initialize.unity");
        EditorApplication.isPlaying = true;
    }

    static void SmokeUpdate()
    {
        if (!EditorApplication.isPlaying) return;
        if (playStarted == 0) playStarted = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - playStarted < 15) return;
        UnityEngine.Debug.Log("RECOVERY_SMOKE scene=" + SceneManager.GetActiveScene().name + " time=" + Time.time);
        EditorApplication.Exit(0);
    }

    [MenuItem("Recovery/Build WebGL")]
    public static void BuildWeb()
    {
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../WebGL Build"));
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        BuildReport report = BuildPipeline.BuildPlayer(scenes, output, BuildTarget.WebGL, BuildOptions.None);
        UnityEngine.Debug.Log("RECOVERY_BUILD " + report.summary.result + " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("WebGL build failed");
    }
}
