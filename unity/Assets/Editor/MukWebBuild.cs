using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 웹(WebGL) 빌드: 깃허브 페이지에 올려 브라우저에서 바로 해 볼 수 있게.
// 깃허브는 파일 하나가 100MB를 넘으면 안 받음 → Brotli 압축 + 압축 해제 대체(JS)로 서버 설정 없이 동작, 크기를 로그로 확인.
public static class MukWebBuild
{
    public static void Build()
    {
        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            // 웹 전용 텍스처 크기: 그림(UI)은 2048, 나머지(캐릭터·소품·바닥)는 1024, 압축
            int n = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                int max = path.StartsWith("Assets/UI") || path.Contains("/Resources/UI") ? 2048 : 1024;
                var ps = ti.GetPlatformTextureSettings("WebGL");
                if (ps.overridden && ps.maxTextureSize == max && ps.textureCompression == TextureImporterCompression.Compressed) continue;
                ps.overridden = true; ps.maxTextureSize = max; ps.format = TextureImporterFormat.Automatic; ps.textureCompression = TextureImporterCompression.Compressed;
                ti.SetPlatformTextureSettings(ps); ti.SaveAndReimport(); n++;
            }
            Debug.Log("WEBBUILD tex overrides " + n);
            if (System.Environment.GetCommandLineArgs().Contains("-websetup")) MukSetup.SetupForWeb();   // 씬 다시 만들기(소품 텍스처 꺼내기 포함)
            PlayerSettings.productName = "Mukyoung";
            PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;   // v0.7i: Unity 6부터 개인 라이선스도 시작 로고를 끌 수 있음(로고 그림 2.7MB 빠짐, 게임 자체 타이틀이 있음)
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;   // Brotli는 압축만 30분 넘게 걸려서 Gzip(조금 더 큼)
            PlayerSettings.WebGL.decompressionFallback = true;      // 깃허브 페이지는 Content-Encoding 헤더를 못 붙임
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.maximumMemorySize = 4096;
            PlayerSettings.defaultWebScreenWidth = 1280; PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            string outDir = Path.GetFullPath("../web_build");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Prologue.unity" }, locationPathName = outDir,
                target = BuildTarget.WebGL, options = BuildOptions.None
            });
            Debug.Log($"WEBBUILD_{rep.summary.result} errors={rep.summary.totalErrors} size={rep.summary.totalSize / 1048576}MB time={rep.summary.totalTime}");
            foreach (var f in Directory.Exists(outDir) ? Directory.GetFiles(outDir, "*", SearchOption.AllDirectories) : new string[0])
                Debug.Log($"WEBFILE {f.Substring(outDir.Length)} {new FileInfo(f).Length / 1048576f:F1}MB");
            EditorApplication.Exit(rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 4);
        }
        catch (System.Exception e) { Debug.LogError("WEBBUILD_FAIL " + e); EditorApplication.Exit(3); }
    }
}
