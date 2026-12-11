// 제출용 UnityPackage 내보내기 (12/04): Unity를 끈 상태에서
//   Unity.exe -batchmode -nographics -quit -projectPath <프로젝트> -executeMethod PackageExporter.Export [-hpOut Builds/HearingPainting.unitypackage] -logFile export.log
// 앱 폴더와 XR·URP 설정만 넣고, 장면·프리팹이 참조하는 에셋은 의존성으로 함께 담는다 (수업 예제 폴더는 참조되지 않으면 빠짐).
// AR Foundation·ARCore 같은 패키지는 unitypackage에 들어가지 않는다 → 받는 쪽은 Packages/manifest.json을 맞춰야 함 (README).
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class PackageExporter
{
    static readonly string[] Roots =
    {
        "Assets/HearingPainting",               // 장면, 코드, 프리팹, 인식 이미지, 글꼴, 테스트, 에디터 도구
        "Assets/Resources/HearingPainting",     // 그림 23장의 소리 묶음
        "Assets/XR",                            // XR Plug-in Management, ARCore 설정
        "Assets/Settings",                      // URP 렌더 파이프라인 설정
        "Assets/TextMesh Pro",                  // TMP Essential Resources (TMP_Settings 등). 빼면 빈 프로젝트에서 글자 표시가 NullReference (12/04 확인)
    };

    public static void Export()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-hpOut");
        string outPath = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Builds/HearingPainting.unitypackage";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));

        string[] roots = Roots.Where(AssetDatabase.IsValidFolder).ToArray();
        string[] all = AssetDatabase.GetDependencies(
                AssetDatabase.FindAssets("", roots).Select(AssetDatabase.GUIDToAssetPath).Where(p => !AssetDatabase.IsValidFolder(p)).ToArray(), true)
            .Where(p => p.StartsWith("Assets/"))
            .Distinct().OrderBy(p => p).ToArray();
        var outside = all.Where(p => !roots.Any(r => p.StartsWith(r + "/"))).ToArray();
        Debug.Log($"[PackageExporter] 에셋 {all.Length}개, 지정 폴더 밖 의존성 {outside.Length}개:\n" + string.Join("\n", outside));

        // 빈 프로젝트에서 바로 돌도록 앱에 필요한 프로젝트 설정도 넣음 (가져오면 받는 쪽 설정을 덮어씀)
        // InputSystem_Actions: EditorBuildSettings가 프로젝트 전체 입력 액션으로 참조
        string[] extra = { "Assets/InputSystem_Actions.inputactions" };
        string[] settings = { "ProjectSettings/ProjectSettings.asset", "ProjectSettings/GraphicsSettings.asset", "ProjectSettings/QualitySettings.asset",
                              "ProjectSettings/EditorBuildSettings.asset", "ProjectSettings/TagManager.asset", "ProjectSettings/InputManager.asset" };
        string[] paths = all.Concat(extra.Where(File.Exists)).Concat(settings.Where(File.Exists)).ToArray();

        // 저장소 동기화(sync_to_repo.ps1)와 같게: Unity 조직 ID(학번 포함)·클라우드 프로젝트 ID를 비우고,
        // 빌드 목록에서 패키지에 없는 수업 실습 장면을 뺀 사본을 잠깐 디스크에 쓰고 내보낸 뒤 되돌림
        const string ps = "ProjectSettings/ProjectSettings.asset", eb = "ProjectSettings/EditorBuildSettings.asset";
        string psOrig = File.ReadAllText(ps), ebOrig = File.ReadAllText(eb);
        try
        {
            File.WriteAllText(ps, Regex.Replace(psOrig, @"(?m)^(\s*(organizationId|cloudProjectId):).*$", "$1 "));
            File.WriteAllText(eb, Regex.Replace(ebOrig, @"(?m)^  - enabled: \d\r?\n    path: Assets/Scenes/[^\r\n]+\r?\n    guid: [0-9a-f]+\r?\n", ""));
            AssetDatabase.ExportPackage(paths, outPath, ExportPackageOptions.IncludeLibraryAssets);
        }
        finally
        {
            File.WriteAllText(ps, psOrig);
            File.WriteAllText(eb, ebOrig);
        }
        var size = new FileInfo(outPath).Length / (1024f * 1024f);
        Debug.Log($"[PackageExporter] {outPath} {size:F1}MB");
    }
}
