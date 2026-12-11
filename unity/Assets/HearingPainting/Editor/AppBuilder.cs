// 명령줄 APK 빌드 (12/04): Unity를 끈 상태에서
//   Unity.exe -batchmode -nographics -quit -projectPath <프로젝트> -executeMethod AppBuilder.BuildApk [-hpOut Builds/HearingPainting.apk] -logFile build.log
// 빌드 설정(File → Build Profiles)에서 켜 둔 장면을 그대로 쓰고, 디버그 키로 서명한다. 실패하면 종료 코드 1.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AppBuilder
{
    public static void BuildApk()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-hpOut");
        string outPath = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Builds/HearingPainting.apk";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false;

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[AppBuilder] 빌드에 켜 둔 장면이 없음");
            EditorApplication.Exit(1);
            return;
        }
        Debug.Log("[AppBuilder] 장면: " + string.Join(", ", scenes) + " → " + outPath);

        BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        });
        var s = r.summary;
        Debug.Log($"[AppBuilder] 결과 {s.result}, 크기 {s.totalSize / (1024f * 1024f):F1}MB, 시간 {s.totalTime.TotalSeconds:F0}초, 오류 {s.totalErrors}, 경고 {s.totalWarnings}");
        if (s.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
