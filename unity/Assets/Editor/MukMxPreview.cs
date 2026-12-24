using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// v0.9f: Mixamo 동작(4연격·묵영파)을 빙의체에 입혀 시간별로 찍어 한 장으로(동작이 제대로 옮겨졌는지 눈으로 확인)
public static class MukMxPreview
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Prologue.unity");
            var hs = Object.FindObjectsByType<HeadSteady>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var obj = hs.gameObject; obj.SetActive(true);
            foreach (Transform c in obj.transform.parent) if (c.gameObject != obj && c.GetComponent<Animator>()) c.gameObject.SetActive(false);
            obj.transform.root.position = new Vector3(0, -500, 0); obj.transform.root.rotation = Quaternion.identity;
            var names = MukSetup.MxNames; var ts = new[] { 0f, 0.15f, 0.3f, 0.42f, 0.55f, 0.7f, 0.85f };
            int W = 256, H = 320;
            var sheet = new Texture2D(W * ts.Length, H * names.Length, TextureFormat.RGB24, false);
            var go = new GameObject("PrevCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 30; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.5f, 0.55f);
            var lg = new GameObject("PrevLight"); var li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(35, 150, 0);
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            var c0 = obj.transform.position + Vector3.up * 1.0f;
            for (int r = 0; r < names.Length; r++)
            {
                var clip = MukSetup.Mx(names[r]); if (!clip) continue;
                for (int k = 0; k < ts.Length; k++)
                {
                    AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(obj, clip, clip.length * ts[k]);
                    AnimationMode.EndSampling();
                    var dir = Quaternion.Euler(0, 60, 0) * Vector3.forward;
                    go.transform.position = c0 + dir * 6.2f + Vector3.up * 0.4f; go.transform.LookAt(c0);
                    cam.Render(); RenderTexture.active = rt;
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                    sheet.SetPixels(k * W, (names.Length - 1 - r) * H, W, H, tex.GetPixels());
                    AnimationMode.StopAnimationMode();
                }
            }
            sheet.Apply(); Directory.CreateDirectory("../shots_prev");
            File.WriteAllBytes("../shots_prev/mx_sheet.png", sheet.EncodeToPNG());
            Debug.Log("APREV_MX done");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("APREV_FAIL " + e); EditorApplication.Exit(3); }
    }
}
