using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 에디터에서 빙의체를 정면/측면/후면으로 근접 렌더해 PNG로 저장 (머리 부착 확인용)
public static class MukPreview
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Test.unity");
            var poss = GameObject.Find("Player").transform.Find("PossBody").gameObject;
            poss.SetActive(true);
            GameObject.Find("Player").transform.Find("Hero").gameObject.SetActive(false);
            var head = poss.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "PossHead");
            var rs = poss.GetComponentsInChildren<Renderer>(true);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Debug.Log($"PREVIEW_ bounds={b.min}..{b.max} head={(head ? head.position.ToString() : "none")} headRenderers={(head ? head.GetComponentsInChildren<Renderer>(true).Length : 0)}");
            if (head) foreach (var r in head.GetComponentsInChildren<Renderer>(true))
                Debug.Log($"PREVIEW_ headR {r.name} enabled={r.enabled} bounds={r.bounds.center} size={r.bounds.size} shader={(r.sharedMaterial ? r.sharedMaterial.shader.name : "null")}");

            var go = new GameObject("PrevCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 30; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.5f, 0.55f);
            var rt = new RenderTexture(768, 1024, 24); cam.targetTexture = rt;
            Vector3 c = b.center; float d = b.size.y * 2.1f;
            string dir = "../shots_prev"; Directory.CreateDirectory(dir);
            foreach (var (name, yaw) in new[] { ("front", 0f), ("side", 90f), ("back", 180f), ("front34", 35f) })
            {
                var off = Quaternion.Euler(0, yaw, 0) * (poss.transform.forward * d);
                go.transform.position = c + off + Vector3.up * 0.1f; go.transform.LookAt(c);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                File.WriteAllBytes($"{dir}/poss_{name}.png", tex.EncodeToPNG());
            }
            Debug.Log("PREVIEW_ done");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("PREVIEW_FAIL " + e); EditorApplication.Exit(3); }
    }
}
