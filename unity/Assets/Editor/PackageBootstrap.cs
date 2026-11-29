// 배치 모드에서 필요한 패키지를 한 번에 설치하고 종료한다.
// 실행: Unity.exe -batchmode -projectPath ... -executeMethod PackageBootstrap.Run
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

public static class PackageBootstrap
{
    static AddAndRemoveRequest req;

    public static void Run()
    {
        req = Client.AddAndRemove(new[] {
            "com.unity.render-pipelines.universal",
            "com.unity.inputsystem",
            "com.unity.cinemachine",
            "com.unity.cloud.gltfast"
        }, null);
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (req == null || !req.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (req.Status == StatusCode.Success)
        {
            foreach (var p in req.Result)
                if (p.name.Contains("render-pipelines.universal") || p.name.Contains("inputsystem") || p.name.Contains("cinemachine") || p.name.Contains("gltfast"))
                    Debug.Log("PKG_OK " + p.name + "@" + p.version);
            EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError("PKG_FAIL " + req.Error.message);
            EditorApplication.Exit(2);
        }
    }
}
