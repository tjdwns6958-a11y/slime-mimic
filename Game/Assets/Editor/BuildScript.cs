using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Windows 빌드 (x86_64, Mono, 1920x1080 창 모드). 실행: -Mode Execute -Method BuildScript.BuildWin</summary>
public static class BuildScript
{
    /// <summary>개발 빌드(자동 완주 봇과 -slimeStage 6 촬영이 들어간다): Builds/WinDev/SlimeMimic.exe. 정식 빌드(BuildWin)에는 봇이 없다.</summary>
    public static void BuildWinDev() => Build("Builds/WinDev/SlimeMimic.exe", BuildOptions.Development);

    public static void BuildWin() => Build("Builds/Win/SlimeMimic.exe", BuildOptions.None);

    static void Build(string path, BuildOptions options)
    {
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = path,
            target = BuildTarget.StandaloneWindows64,
            options = options
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("Build result: " + report.summary.result + " size=" + report.summary.totalSize);
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
