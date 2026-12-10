using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Readies the project for the submission build: the island is the only scene, and the game
/// carries the team's name instead of Unity's template defaults. Running it again changes nothing.
/// </summary>
internal static class BuildSetup
{
    private const string Scene = "Assets/Scenes/Level_01.unity";
    private const string Company = "OverClocked";
    private const string Product = "Last Signal";
    private const string Identifier = "com.overclocked.lastsignal";

    [MenuItem("Tools/Last Signal/Prepare Build Settings")]
    public static void Run()
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        PlayerSettings.companyName = Company;
        PlayerSettings.productName = Product;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, Identifier);
        AssetDatabase.SaveAssets();
        Debug.Log($"BuildSetup: scenes [{string.Join(", ", System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path))}], " +
                  $"company {PlayerSettings.companyName}, product {PlayerSettings.productName}, " +
                  $"id {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)}");
    }

    // ---------- Building the game ----------

    [MenuItem("Tools/Last Signal/Build macOS (Universal)")]
    public static void BuildMac()
    {
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
        Build(BuildTarget.StandaloneOSX, "Builds/Mac/Last Signal.app");
    }

    [MenuItem("Tools/Last Signal/Build Windows (64-bit)")]
    public static void BuildWindows()
    {
        // IL2CPP can't cross-compile a Windows player on a Mac, so Windows builds use Mono.
        // The scripting backend is shared by all desktop platforms, so put the Mac's back afterwards.
        var standalone = NamedBuildTarget.Standalone;
        ScriptingImplementation previous = PlayerSettings.GetScriptingBackend(standalone);
        PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);
        try
        {
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Last Signal/Last Signal.exe");
        }
        finally
        {
            PlayerSettings.SetScriptingBackend(standalone, previous);
        }
    }

    private static void Build(BuildTarget target, string path)
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("BuildSetup: stop Play mode first.");
            return;
        }
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
        {
            Debug.LogError($"BuildSetup: the {target} build module isn't installed. Add it in Unity Hub > Installs > Add modules.");
            return;
        }
        Run();
        var options = new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = path,
            target = target,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        bool ok = summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded && summary.totalErrors == 0;
        (ok ? (System.Action<object>)Debug.Log : Debug.LogError)($"BuildSetup: {target} {(ok ? "Succeeded" : "FAILED")}, {summary.totalSize / (1024f * 1024f):0} MB, {summary.totalErrors} errors, " +
                  $"{summary.totalTime.TotalMinutes:0.0} min -> {path}");
    }
}
