using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 에디터에서 캐릭터별 애니메이션 상태를 몇 프레임씩 뽑아 한 장(행=캐릭터, 열=동작)으로 저장.
// 리타겟이 어색한지(머리 숙임, 팔 꼬임 등) 눈으로 확인하는 용도.
public static class MukAnimPreview
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Prologue.unity");
            var player = GameObject.Find("Player").transform;
            var rows = new List<(string, GameObject)>();
            foreach (Transform c in player) if (c.GetComponent<Animator>()) rows.Add((c.name, c.gameObject));
            var g = GameObject.Find("Granny"); if (g) { var a = g.GetComponentInChildren<Animator>(); if (a) rows.Add(("Granny", a.gameObject)); }
            var cols = new[] { ("muscle0", 0f), ("idle", 0.3f), ("walk", 0.25f), ("walk", 0.75f), ("run", 0.3f), ("roll", 0.35f), ("hit", 0.5f), ("death", 0.98f), ("punch_cross", 0.45f), ("spell", 0.5f), ("chop", 0.42f), ("kick", 0.46f) };
            int W = 256, H = 384;
            var sheet = new Texture2D(W * cols.Length, H * rows.Count, TextureFormat.RGB24, false);
            var go = new GameObject("PrevCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 30; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.5f, 0.55f);
            var lg = new GameObject("PrevLight"); var li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(35, 150, 0);
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            for (int r = 0; r < rows.Count; r++)
            {
                var (name, obj) = rows[r]; obj.SetActive(true);
                // 다른 캐릭터는 숨김
                foreach (var (n2, o2) in rows) if (o2 != obj) o2.SetActive(false);
                obj.transform.root.position = new Vector3(0, -500, 0); obj.transform.root.rotation = Quaternion.identity;
                var anim = obj.GetComponent<Animator>();
                var clips = anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips : new AnimationClip[0];
                for (int k = 0; k < cols.Length; k++)
                {
                    var (key, tn) = cols[k];
                    var clip = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains(key));
                    if (key == "muscle0")
                    {
                        var hph = new HumanPoseHandler(anim.avatar, obj.transform); var hp = new HumanPose();
                        hph.GetHumanPose(ref hp); for (int m = 0; m < hp.muscles.Length; m++) hp.muscles[m] = 0; hph.SetHumanPose(ref hp);
                        Shot(obj, go, cam, rt, sheet, k * W, (rows.Count - 1 - r) * H, W, H);
                        var lu = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); var ll = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                        Debug.Log($"APREV_ {name} muscle0 leftArmDir={(ll.position - lu.position).normalized} fwd={obj.transform.forward}");
                        continue;
                    }
                    if (!clip) { Fill(sheet, k * W, (rows.Count - 1 - r) * H, W, H, new Color(0.2f, 0.2f, 0.2f)); continue; }
                    AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(obj, clip, clip.length * tn);
                    AnimationMode.EndSampling();
                    {
                        var hph2 = new HumanPoseHandler(anim.avatar, obj.transform); var hp2 = new HumanPose(); hph2.GetHumanPose(ref hp2);
                        int iu = System.Array.IndexOf(HumanTrait.MuscleName, "Left Arm Down-Up"), isd = System.Array.IndexOf(HumanTrait.MuscleName, "Left Shoulder Down-Up");
                        var lu2 = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); var ll2 = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                        Debug.Log($"APREV_M {name} {key} armDU={hp2.muscles[iu]:F2} shDU={hp2.muscles[isd]:F2} armDir={(ll2.position - lu2.position).normalized} avatar={anim.avatar.name}");
                    }
                    var rs = obj.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    float d = Mathf.Max(b.size.y, 1.6f) * 2.3f;
                    var fwd = obj.transform.forward; var dir = Quaternion.Euler(0, 215, 0) * fwd;
                    go.transform.position = b.center + dir * d + Vector3.up * 0.2f; go.transform.LookAt(b.center);
                    cam.Render(); RenderTexture.active = rt;
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                    sheet.SetPixels(k * W, (rows.Count - 1 - r) * H, W, H, tex.GetPixels());
                    AnimationMode.StopAnimationMode();
                    Debug.Log($"APREV_ {name} {key} <- {clip.name}");
                }
            }
            sheet.Apply();
            Directory.CreateDirectory("../shots_prev");
            File.WriteAllBytes("../shots_prev/anim_sheet.png", sheet.EncodeToPNG());
            Debug.Log("APREV_ done rows=" + string.Join(",", rows.Select(x => x.Item1)) + " cols=" + string.Join(",", cols.Select(c => c.Item1)));
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("APREV_FAIL " + e); EditorApplication.Exit(3); }
    }
    static void Shot(GameObject obj, GameObject go, Camera cam, RenderTexture rt, Texture2D sheet, int x, int y, int W, int H)
    {
        var rs = obj.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var q in rs) b.Encapsulate(q.bounds);
        float d = Mathf.Max(b.size.y, 1.6f) * 2.3f; var dir = Quaternion.Euler(0, 215, 0) * obj.transform.forward;
        go.transform.position = b.center + dir * d + Vector3.up * 0.2f; go.transform.LookAt(b.center);
        cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        sheet.SetPixels(x, y, W, H, tex.GetPixels());
    }

    // 대기 동작 후보를 캐릭터별로 비교(행=캐릭터, 열=클립). 클립은 UAL1/UAL2/Hero에서 이름으로 찾음
    public static void RunIdle()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Prologue.unity");
            var player = GameObject.Find("Player").transform;
            var rows = new List<(string, GameObject)>();
            foreach (Transform c in player) if (c.GetComponent<Animator>() && c.name.StartsWith("Hero")) rows.Add((c.name, c.gameObject));
            var g = GameObject.Find("Granny"); if (g) { var a = g.GetComponentInChildren<Animator>(); if (a) rows.Add(("Granny", a.gameObject)); }
            var names = new[] { "Idle_Loop", "Idle_Talking_Loop", "Idle_FoldArms_Loop", "Idle_No_Loop", "Idle_TalkingPhone_Loop", "Idle_Rail_Loop", "Idle_Lantern_Loop", "HERO:idle" };
            var all = new List<AnimationClip>();
            foreach (var n in new[] { "UAL1", "UAL2" }) all.AddRange(MukSetup.Clips(n));
            int W = 256, H = 384;
            var sheet = new Texture2D(W * names.Length, H * rows.Count, TextureFormat.RGB24, false);
            var go = new GameObject("PrevCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 30; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.5f, 0.55f);
            var lg = new GameObject("PrevLight"); var li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(35, 150, 0);
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            for (int r = 0; r < rows.Count; r++)
            {
                var (name, obj) = rows[r];
                foreach (var (n2, o2) in rows) o2.SetActive(o2 == obj);
                obj.transform.root.position = new Vector3(0, -500, 0);
                for (int k = 0; k < names.Length; k++)
                {
                    AnimationClip clip = names[k].StartsWith("HERO:") ? MukSetup.Find("Hero", "idle")
                        : all.FirstOrDefault(c => c.name.EndsWith("|" + names[k]));
                    if (!clip) continue;
                    AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(obj, clip, clip.length * 0.3f);
                    AnimationMode.EndSampling();
                    Shot(obj, go, cam, rt, sheet, k * W, (rows.Count - 1 - r) * H, W, H);
                    AnimationMode.StopAnimationMode();
                }
            }
            sheet.Apply(); Directory.CreateDirectory("../shots_prev");
            File.WriteAllBytes("../shots_prev/idle_sheet.png", sheet.EncodeToPNG());
            Debug.Log("APREV_ idle done " + string.Join(",", names));
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("APREV_FAIL " + e); EditorApplication.Exit(3); }
    }

    // v0.7d: 빙의체 대기 동작에서 목·머리 확인. 위 줄 = 애니메이션 그대로, 아래 줄 = HeadSteady(실행 중 보정)를 같은 식으로 적용
    public static void RunPoss()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Prologue.unity");
            var hs = Object.FindObjectsByType<HeadSteady>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var obj = hs.gameObject; obj.SetActive(true);
            foreach (Transform c in obj.transform.parent) if (c.gameObject != obj && c.GetComponent<Animator>()) c.gameObject.SetActive(false);
            obj.transform.root.position = new Vector3(0, -500, 0); obj.transform.root.rotation = Quaternion.identity;
            var anim = obj.GetComponent<Animator>();
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck); var head = anim.GetBoneTransform(HumanBodyBones.Head);
            Quaternion nr = neck.localRotation, hr = head.localRotation;
            var clips = anim.runtimeAnimatorController.animationClips;
            var keys = new[] { ("idle", 0.4f), ("scene", 0.06f), ("scene", 0.3f), ("scene", 0.45f), ("scene", 0.65f), ("scene", 0.95f) };   // scene = 묵영파 발사 동작(PossBeam)
            int W = 320, H = 400;
            var sheet = new Texture2D(W * keys.Length, H * 2, TextureFormat.RGB24, false);
            var go = new GameObject("PrevCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 30; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.5f, 0.55f);
            var lg = new GameObject("PrevLight"); var li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(30, 160, 0);
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < keys.Length; k++)
                {
                    var (key, tn) = keys[k];
                    var clip = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains(key));
                    if (!clip) { Fill(sheet, k * W, (1 - row) * H, W, H, new Color(0.2f, 0.2f, 0.2f)); continue; }
                    AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(obj, clip, clip.length * tn);
                    AnimationMode.EndSampling();
                    var nr0 = neck.localRotation; var hr0 = head.localRotation;
                    if (row == 1) { neck.localRotation = Quaternion.Slerp(neck.localRotation, nr, hs.neckWeight); head.localRotation = Quaternion.Slerp(head.localRotation, hr, hs.headWeight); }
                    var chest = anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
                    float yawRel = Vector3.SignedAngle(Vector3.ProjectOnPlane(chest.forward, Vector3.up), Vector3.ProjectOnPlane(head.forward, Vector3.up), Vector3.up);
                    Debug.Log($"APREV_P row{row} {key}@{tn} clip={clip.name} neckDelta={Quaternion.Angle(nr0, nr):F1} headDelta={Quaternion.Angle(hr0, hr):F1} headYawVsChest={yawRel:F1}");
                    var c0 = head.position + Vector3.down * 0.25f;
                    var dir = Quaternion.Euler(0, 60, 0) * obj.transform.forward;
                    go.transform.position = c0 + dir * 4.2f + Vector3.up * 0.15f; go.transform.LookAt(c0);
                    cam.Render(); RenderTexture.active = rt;
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                    sheet.SetPixels(k * W, (1 - row) * H, W, H, tex.GetPixels());
                    AnimationMode.StopAnimationMode();
                }
            sheet.Apply(); Directory.CreateDirectory("../shots_prev");
            File.WriteAllBytes("../shots_prev/poss_sheet.png", sheet.EncodeToPNG());
            Debug.Log("APREV_P done");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("APREV_FAIL " + e); EditorApplication.Exit(3); }
    }

    // v0.7e: 목 가까이(정면·비스듬히·옆) — 대기 동작 + HeadSteady 보정 적용, 게임 셰이더 그대로
    public static void RunNeck()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Prologue.unity");
            var hs = Object.FindObjectsByType<HeadSteady>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var obj = hs.gameObject; obj.SetActive(true);
            foreach (Transform c in obj.transform.parent) if (c.gameObject != obj && c.GetComponent<Animator>()) c.gameObject.SetActive(false);
            obj.transform.root.position = new Vector3(0, -500, 0); obj.transform.root.rotation = Quaternion.identity;
            var anim = obj.GetComponent<Animator>();
            var neck = anim.GetBoneTransform(HumanBodyBones.Neck); var head = anim.GetBoneTransform(HumanBodyBones.Head);
            Quaternion nr = neck.localRotation, hr = head.localRotation;
            var clip = anim.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle"));
            var angs = new[] { 0f, 35f, 70f, -45f };
            int W = 512, H = 512;
            var sheet = new Texture2D(W * angs.Length, H, TextureFormat.RGB24, false);
            var go = new GameObject("PrevCam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 26; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.22f, 0.24f, 0.3f);
            var lg = new GameObject("PrevLight"); var li = lg.AddComponent<Light>(); li.type = LightType.Directional; li.intensity = 1.3f; lg.transform.rotation = Quaternion.Euler(35, 200, 0);
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling();
            if (clip) AnimationMode.SampleAnimationClip(obj, clip, clip.length * 0.4f);
            AnimationMode.EndSampling();
            neck.localRotation = nr; head.localRotation = hr;
            for (int k = 0; k < angs.Length; k++)
            {
                var c0 = head.position + Vector3.down * 0.02f;
                var dir = Quaternion.Euler(0, angs[k], 0) * obj.transform.forward;
                go.transform.position = c0 + dir * 1.25f + Vector3.up * 0.1f; go.transform.LookAt(c0);
                cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                sheet.SetPixels(k * W, 0, W, H, tex.GetPixels());
            }
            AnimationMode.StopAnimationMode();
            sheet.Apply(); Directory.CreateDirectory("../shots_prev");
            File.WriteAllBytes("../shots_prev/neck_close.png", sheet.EncodeToPNG());
            Debug.Log("APREV_N done");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("APREV_FAIL " + e); EditorApplication.Exit(3); }
    }
    static void Fill(Texture2D t, int x, int y, int w, int h, Color c) { var px = Enumerable.Repeat(c, w * h).ToArray(); t.SetPixels(x, y, w, h, px); }
}
