using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 실기기 검증용 APK를 배치 모드로 굽는 에디터 도구.
/// 메뉴: Tools > Barcode Scanner > 검증용 APK 빌드
///
/// CLI:
///   Unity.exe -batchmode -nographics -projectPath &lt;프로젝트&gt; -buildTarget Android
///             -executeMethod BuildAndroid.Development -logFile &lt;로그&gt;
///
/// 산출물은 Builds/yyMMdd_HHmm.apk — 기존 빌드(260813_1818.apk)와 같은 규칙이라
/// 파일명만 보고 어느 시점 코드인지 알 수 있다. Development + ConnectWithProfiler로 굽는 이유는
/// 검증 항목 c6(스캔 중 GC Alloc)이 Profiler 연결 없이는 확인이 불가능하기 때문.
/// </summary>
public static class BuildAndroid
{
    private const string OutputDirectory = "Builds";

    [MenuItem("Tools/Barcode Scanner/검증용 APK 빌드")]
    public static void Development()
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Fail("빌드 대상 씬이 없습니다. Build Settings의 Scenes In Build를 확인하세요.");
            return;
        }

        Directory.CreateDirectory(OutputDirectory);
        string apkPath = Path.Combine(OutputDirectory, DateTime.Now.ToString("yyMMdd_HHmm") + ".apk");

        // App Bundle이 켜져 있으면 .aab가 나와 실기기 설치 절차가 달라진다.
        EditorUserBuildSettings.buildAppBundle = false;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = apkPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.Development | BuildOptions.ConnectWithProfiler,
        };

        Debug.Log($"[BuildAndroid] 시작 — {apkPath} / 씬 {scenes.Length}개: {string.Join(", ", scenes)}");

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result != BuildResult.Succeeded)
        {
            Fail($"빌드 실패 — result={summary.result}, 에러 {summary.totalErrors}건, 경과 {summary.totalTime}");
            return;
        }

        Debug.Log($"[BuildAndroid] 성공 — {apkPath} / {summary.totalSize / 1024 / 1024}MB / 경과 {summary.totalTime} / 경고 {summary.totalWarnings}건");

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(0);
        }
    }

    private static void Fail(string message)
    {
        Debug.LogError("[BuildAndroid] " + message);

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
    }
}
