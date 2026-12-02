using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;

// 보스전 끼임 지점 근처에 무엇이 있는지(렌더러·콜라이더) 로그로 출력
public static class MukProbe
{
    public static void Run()
    {
        var sc = EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled);
        EditorSceneManager.OpenScene(sc.path);
        var c = new Vector3(-4.4f, 1f, -17.6f);
        Debug.Log("PROBE_SCENE " + sc.path + " EZ=" + Game.EZ);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var b = r.bounds; var d = b.SqrDistance(c);
            if (d < 9f) Debug.Log($"PROBE_R {Path(r.transform)} d={Mathf.Sqrt(d):F2} center={b.center:F2} size={b.size:F2} mat={(r.sharedMaterial ? r.sharedMaterial.name : "-")} layer={r.gameObject.layer} active={r.gameObject.activeInHierarchy}");
        }
        foreach (var k in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            var b = k.bounds; var d = b.SqrDistance(c);
            if (d < 9f) Debug.Log($"PROBE_C {Path(k.transform)} {k.GetType().Name} d={Mathf.Sqrt(d):F2} center={b.center:F2} size={b.size:F2} layer={k.gameObject.layer} trig={k.isTrigger}");
        }
        EditorApplication.Exit(0);
    }
    static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
}
