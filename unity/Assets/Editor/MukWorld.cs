using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 프롤로그 씬 생성: 편의점(z +6~+15) → 비 오는 구시가 골목(-z 방향) → 침식점(z -14) → 사당(z -106).
// 배치는 웹 프로토타입 v0.5와 같은 좌표. 건물은 Kenney City Kit Commercial(CC0).
public static class MukWorld
{
    public const string Env = "Assets/Env";
    static System.Random rng;
    static float R() => (float)rng.NextDouble();
    static Transform world;

    // 공용 머티리얼
    static Material mGround, mWall, mDark, mWood, mRed, mStone, mTile, mMetal, mGlass, mWhiteGlow, mWarmGlow, mRedGlow, mTealGlow, mSkin, mGray;

    public static void Build()
    {
        rng = new System.Random(7);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        world = new GameObject("World").transform;
        Materials();
        Lighting(out var moon);
        Ground();
        Store(out var doorBlock, out var tv);
        Street();
        Shrine(out var shrineLight);
        var ero = Erosion(out var eroLight);
        var back = Wall("BackWall", new Vector3(0, 2, 60), new Vector3(16, 6, 1));

        // ---------- 캐릭터 (v0.8b: 오픈월드와 같이 쓰도록 함수로) ----------
        var rig = MakeCharacters();
        var pl = rig.pl; var playerGo = rig.playerGo; var dogT = rig.dogT; var oni = rig.oni; var fol = rig.muk; var trueGo = rig.trueMuk.gameObject;
        playerGo.transform.position = new Vector3(3, 0, 12);

        var granny = Granny(new Vector3(1.4f, 0.1f, 8.6f));
        Blob(granny, 0.45f);

        // ---------- 카메라 ----------
        var camGo = MakeCamera(playerGo.transform, 220f, true);
        PostVolume();

        // ---------- 시스템 ----------
        var sys = new GameObject("Systems");
        sys.AddComponent<FX>(); sys.AddComponent<Sfx>();
        var game = sys.AddComponent<Game>();
        sys.AddComponent<GameUI>(); sys.AddComponent<AutoPlay>();
        game.player = pl; game.dogTemplate = dogT; game.oni = oni; game.muk = fol; game.trueMuk = trueGo.transform;
        game.erosion = ero; game.erosionLight = eroLight; game.shrineLight = shrineLight; game.moon = moon;
        game.storeDoorBlock = doorBlock; game.backWall = back.transform; game.granny = granny; game.tv = tv;
        // v0.7j: 개척청 드론 — 실행 중 상자로 만들던 것(재질이 깨져 분홍으로 나왔음)을 Blender 모델로. 엔딩 전까지 숨겨 둠
        var droneGo = Prop("kr_drone", new Vector3(0, -60f, -70f), 0.42f, 0f, null, false);   // 높이 0.42m → 폭 약 1.9m
        if (droneGo) { droneGo.SetActive(false); game.droneModel = droneGo; MukSetup.L("drone parts " + string.Join(",", droneGo.GetComponentsInChildren<Transform>(true).Select(t => t.name).Where(n => n.StartsWith("Prop_")))); }
        game.titleTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/title.png");
        game.memoryTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/memory.png");
        game.introTex = Enumerable.Range(1, 6).Select(k => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/UI/intro_{k}.png")).ToArray();
        MukSetup.L("intro tex " + string.Join(",", game.introTex.Select(t => t ? $"{t.width}x{t.height}" : "none")));
        game.possessTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/possess.png");
        MukSetup.L($"ui tex title={game.titleTex != null} memory={game.memoryTex != null} possess={game.possessTex != null}");

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Prologue.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Prologue.unity", true) };
        AssetDatabase.SaveAssets();
        MukSetup.L("scene saved Prologue");
    }

    // ================= 캐릭터·카메라 (프롤로그·오픈월드 공용, v0.8b) =================
    public class Rig { public Player pl; public GameObject playerGo, dogT; public Oni oni; public Follower muk; public Transform trueMuk; }
    public static Rig MakeCharacters()
    {
        // v0.7: 주인공·빙의체의 걷기/뛰기/구르기/피격/쓰러짐은 Quaternius 범용 애니메이션(CC0)을 휴머노이드로 옮겨 쓴다
        //       (없으면 예전 Tripo/Mixamo 클립). 빙의체의 공격(A1~A3)·포효는 기존 클립 유지.
        System.Func<string, AnimationClip, AnimationClip> U = (n, fb) => MukSetup.Ual(n) ?? fb;
        var heroCtrl = MukSetup.MakeController("Hero", "Locomotion", U("Idle_Loop", MukSetup.Find("Hero", "idle")), U("Walk_Loop", MukSetup.Find("Hero", "swagger")), U("Jog_Fwd_Loop", MukSetup.Find("Hero", "run")),
            ("Punch", U("Punch_Cross", MukSetup.Find("Hero", "angry")), false), ("Cast", U("Spell_Simple_Shoot", MukSetup.Find("Hero", "angry")), false),
            ("Dodge", MukSetup.Ual("Roll"), false), ("Hit", MukSetup.Ual("Hit_Chest"), false), ("Die", MukSetup.Ual("Death01"), false),
            ("Talk", MukSetup.Ual("Idle_Talking_Loop"), false));
        var possCtrl = MukSetup.MakeController("PossBody", "Locomotion", MukSetup.Find("PossBody", "idle"), U("Walk_Loop", MukSetup.Find("PossBody", "swagger")), U("Sprint_Loop", MukSetup.Find("Hero", "run")),
            // v0.9f: 4연격·묵영파는 Mixamo 동작(애니메이션 전용 FBX, Characters/Mx*). 없으면 예전 내려찍기·앞차기
            ("A1", MukSetup.Mx("MxJab") ?? MukSetup.Find("PossBody", "chop"), false), ("A2", MukSetup.Mx("MxHook") ?? MukSetup.Find("PossBody", "chop"), MukSetup.Mx("MxHook") == null),
            ("A3", MukSetup.Mx("MxKick") ?? MukSetup.Find("PossBody", "kick"), false), ("A4", MukSetup.Mx("MxSpin"), false), ("Cast", MukSetup.Find("PossBody", "angry"), false),
            ("Dodge", MukSetup.Ual("Roll"), false), ("Hit", MukSetup.Ual("Hit_Chest"), false), ("Die", MukSetup.Ual("Death01"), false),
            ("Beam", MukSetup.Clips("PossBeam").FirstOrDefault(), false), ("Ult2", MukSetup.Mx("MxUlt"), false));   // Blender에서 내보내면 클립 이름이 "Scene"이라 첫 클립을 씀
        var oniCtrl = MukSetup.MakeController("Oni", "Loco", MukSetup.Find("Oni", "idle"), MukSetup.Find("Oni", "swagger"), MukSetup.Find("Hero", "run"),
            ("Slam", MukSetup.Find("Oni", "chop"), false), ("Kick", MukSetup.Find("Oni", "kick"), false), ("Roar", MukSetup.Find("Oni", "angry"), false));
        var wolfCtrl = MukSetup.SingleClip("Wolf", MukSetup.Find("Wolf", "walk"));
        var mukCtrl = MukSetup.SingleClip("MukSmall", MukSetup.Find("MukSmall", "walk"));

        var playerGo = new GameObject("Player"); playerGo.layer = 2;
        var cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.75f; cc.center = new Vector3(0, 0.9f, 0); cc.radius = 0.3f; cc.stepOffset = 0.35f;
        var hero = System.IO.File.Exists("Assets/Characters/HeroFull/HeroFull.fbx") ? MukSetup.Spawn("HeroFull", playerGo.transform, 1.72f, heroCtrl)
                                                                                : MukSetup.Spawn("Hero", playerGo.transform, 1.72f, heroCtrl);
        // v0.7: 머리를 Blender에서 목에 맞춰 붙이고 뼈 가중치를 준 PossFull(머리+갈기 포함, 뿔 끝까지 2.1m)
        GameObject poss;
        if (System.IO.File.Exists("Assets/Characters/PossFull/PossFull.fbx"))
        {
            poss = MukSetup.Spawn("PossFull", playerGo.transform, 2.1f, possCtrl);
            // 재질 순서 = Blender 슬롯 순서: 몸 / 갈기 / 가면
            var body = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/PossFull/PossFull_Mat.mat");
            var mane = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/PossFull/PossFull_Head_Mat.mat");
            var mask = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/PossFull/PossFull_Mask_Mat.mat");
            foreach (var sk in poss.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (sk.sharedMesh && sk.sharedMesh.subMeshCount == 3 && body && mane && mask)
                {
                    // 1·2번 중 더 큰 쪽이 갈기, 작은 쪽이 가면(내보낸 순서가 보장되지 않아 크기로 구분)
                    float s1 = sk.sharedMesh.GetSubMesh(1).bounds.size.magnitude, s2 = sk.sharedMesh.GetSubMesh(2).bounds.size.magnitude;
                    sk.sharedMaterials = s1 > s2 ? new[] { body, mane, mask } : new[] { body, mask, mane };
                    MukSetup.L($"poss mats 3 assigned sub1={s1:F2} sub2={s2:F2}");
                }
        }
        else { poss = MukSetup.Spawn("PossBody", playerGo.transform, 1.80f, possCtrl); MukSetup.AttachHead(poss, 1.80f); }
        poss.AddComponent<HeadSteady>();
        poss.AddComponent<ArmAim>();       // v0.7e: 필살기 충전·발사 팔 자세   // v0.7d: 대기 동작에서 목이 옆으로 꺾이던 것 → 목·머리를 가슴 기준 정면으로
        Blob(playerGo.transform, 0.55f);
        var pl = playerGo.AddComponent<Player>();
        pl.normalModel = hero.GetComponent<Animator>(); pl.possModel = poss.GetComponent<Animator>();
        poss.SetActive(false);

        var dogT = new GameObject("DogTemplate"); dogT.layer = 2;
        MukSetup.Spawn("Wolf", dogT.transform, 1.0f, wolfCtrl);
        Blob(dogT.transform, 0.6f);
        dogT.AddComponent<Dog>(); dogT.SetActive(false);

        var oniGo = new GameObject("Oni"); oniGo.layer = 2;
        MukSetup.Spawn("Oni", oniGo.transform, 5.5f, oniCtrl);
        Blob(oniGo.transform, 1.9f, 0.6f);
        var oni = oniGo.AddComponent<Oni>(); oniGo.SetActive(false);

        var mukGo = new GameObject("Muk"); mukGo.transform.position = new Vector3(-0.9f, 0, -0.8f);
        MukSetup.Spawn("MukSmall", mukGo.transform, 0.55f, mukCtrl);
        var fol = mukGo.AddComponent<Follower>(); fol.target = playerGo.transform;

        var trueGo = new GameObject("TrueMuk");
        var tm = MukSetup.Spawn("MukSmall", trueGo.transform, 2.8f, mukCtrl);
        var trueMat = MukSetup.Toon("Assets/Characters/MukSmall/MukTrue_Mat.mat", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Characters/MukSmall/Textures/MukSmall_BaseColor.png"),
            new Color(0.55f, 0.62f, 0.66f), null, 2.6f, new Color(0.0f, 0.12f, 0.11f), new Color(0.3f, 1f, 0.9f, 0.9f));
        foreach (var r in tm.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(trueMat, r.sharedMaterials.Length).ToArray();
        trueGo.SetActive(false);

        return new Rig { pl = pl, playerGo = playerGo, dogT = dogT, oni = oni, muk = fol, trueMuk = trueGo.transform };
    }

    public static GameObject MakeCamera(Transform target, float far, bool rain)
    {
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.1f; cam.farClipPlane = far; cam.fieldOfView = 55f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.04f, 0.09f);
        var cad = camGo.AddComponent<UniversalAdditionalCameraData>(); cad.renderPostProcessing = true; cad.antialiasing = AntialiasingMode.None;
        camGo.AddComponent<AudioListener>();
        var rig = camGo.AddComponent<CamRig>(); rig.target = target;
        if (rain) camGo.AddComponent<Rain>();
        return camGo;
    }

    // ================= 머티리얼 =================
    static Material T(string n, Color c, float outline = 0f, Color? emi = null) => MukSetup.Toon($"Assets/Materials/{n}.mat", null, c, new Color(0.62f, 0.6f, 0.78f), outline, emi, new Color(0.5f, 0.6f, 1f, 0.12f));

    // v0.7b: 발밑 그림자(블롭) — 캐릭터가 바닥에서 떠 보이지 않게. 점광원 그림자는 약해서 발 밑이 비어 보였음
    static Material blobMat;
    public static void Blob(Transform parent, float radius, float alpha = 0.55f)
    {
        if (!blobMat) blobMat = FXMat("Assets/Materials/Blob.mat", false, new Color(0.02f, 0.01f, 0.04f, alpha), AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/blob.png"));
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Blob";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false); q.transform.localPosition = new Vector3(0, 0.03f, 0); q.transform.localRotation = Quaternion.Euler(90, 0, 0);
        q.transform.localScale = Vector3.one * radius * 2 / Mathf.Max(parent.lossyScale.x, 1e-3f);
        var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = blobMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        q.layer = 2;
    }

    static Material FXMat(string path, bool add, Color c, Texture tex = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Muk/FX")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Muk/FX");
        m.SetColor("_BaseColor", c);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
        m.SetFloat("_Dst", add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Materials()
    {
        mGround = T("Ground", new Color(0.20f, 0.21f, 0.26f));
        mWall = T("StoreWall", new Color(0.78f, 0.80f, 0.84f), 1f);
        mDark = T("Dark", new Color(0.13f, 0.14f, 0.18f), 1f);
        mWood = T("Wood", new Color(0.36f, 0.17f, 0.12f), 1.2f);
        mRed = T("ShrineRed", new Color(0.78f, 0.22f, 0.17f), 1.2f);
        mStone = T("Stone", new Color(0.47f, 0.46f, 0.50f), 1.2f);
        mTile = T("RoofTile", new Color(0.11f, 0.11f, 0.14f), 1.2f);
        mMetal = T("Metal", new Color(0.72f, 0.75f, 0.80f), 1.2f);
        mSkin = T("GrannySkin", new Color(0.93f, 0.78f, 0.68f), 1.6f);
        mGray = T("GrannyHair", new Color(0.82f, 0.82f, 0.86f), 1.6f);
        mGlass = FXMat("Assets/Materials/Glass.mat", false, new Color(0.6f, 0.8f, 1f, 0.16f));
        mWhiteGlow = FXMat("Assets/Materials/GlowWhite.mat", true, new Color(1.4f, 1.45f, 1.6f, 1f));
        mWarmGlow = FXMat("Assets/Materials/GlowWarm.mat", true, new Color(2.2f, 1.6f, 0.9f, 1f));
        mRedGlow = FXMat("Assets/Materials/GlowRed.mat", true, new Color(2.4f, 0.4f, 0.3f, 1f));
        mTealGlow = FXMat("Assets/Materials/GlowTeal.mat", true, new Color(0.6f, 2.2f, 1.8f, 1f));

        // 런타임에서 Resources로 읽는 것들
        FXMat("Assets/Resources/Muk/FX_Add.mat", true, Color.white);
        FXMat("Assets/Resources/Muk/FX_Alpha.mat", false, Color.white);
        FXMat("Assets/Resources/Muk/Orb.mat", true, new Color(2.5f, 2.1f, 1.5f, 1f));
        MukSetup.Toon("Assets/Resources/Muk/Toon_Spike.mat", null, new Color(0.03f, 0.05f, 0.06f), new Color(0.6f, 0.7f, 0.75f), 1.2f, new Color(0.15f, 1.1f, 0.95f), new Color(0.3f, 1f, 0.9f, 1f));
        MukSetup.Toon("Assets/Resources/Muk/Toon_Crystal.mat", null, new Color(0.25f, 0.03f, 0.07f), new Color(0.7f, 0.5f, 0.6f), 1.2f, new Color(1.3f, 0.08f, 0.2f), new Color(1f, 0.3f, 0.4f, 0.8f));
        MukSetup.Toon("Assets/Resources/Muk/Toon_Metal.mat", null, new Color(0.85f, 0.88f, 0.93f), null, 1.2f);
        FXMat("Assets/Resources/Muk/Rain.mat", false, new Color(0.7f, 0.8f, 1f, 0.35f));
        { var bp = "Assets/Resources/Muk/Beam.mat"; var bm = AssetDatabase.LoadAssetAtPath<Material>(bp); if (!bm) { bm = new Material(Shader.Find("Muk/Beam")); AssetDatabase.CreateAsset(bm, bp); } bm.shader = Shader.Find("Muk/Beam"); EditorUtility.SetDirty(bm); }
        { var tp = "Assets/Resources/Muk/Text.mat"; var tm = AssetDatabase.LoadAssetAtPath<Material>(tp); if (!tm) { tm = new Material(Shader.Find("Muk/Text")); AssetDatabase.CreateAsset(tm, tp); } tm.shader = Shader.Find("Muk/Text"); EditorUtility.SetDirty(tm); }
        AssetDatabase.SaveAssets();
    }

    // ================= 조명·안개 =================
    static void Lighting(out Light moon)
    {
        var sun = new GameObject("Moon").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(0.62f, 0.7f, 1f); sun.intensity = 0.75f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f; sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
        moon = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.24f, 0.26f, 0.40f);
        RenderSettings.ambientEquatorColor = new Color(0.16f, 0.15f, 0.22f);
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.06f, 0.09f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.016f;
        RenderSettings.fogColor = new Color(0.07f, 0.06f, 0.12f);
        RenderSettings.skybox = null;
    }

    static void PostVolume()
    {
        string p = "Assets/Settings/MukVolume.asset";
        AssetDatabase.DeleteAsset(p);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(prof, p);
        var bloom = prof.Add<Bloom>(true); bloom.threshold.value = 0.95f; bloom.intensity.value = 0.9f; bloom.scatter.value = 0.65f;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.3f; vig.smoothness.value = 0.45f;
        var ca = prof.Add<ColorAdjustments>(true); ca.contrast.value = 8f; ca.saturation.value = 6f; ca.postExposure.value = 0.15f;
        foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
        EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
        var vgo = new GameObject("PostVolume"); var v = vgo.AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = prof;
    }

    // ================= 도형 도우미 =================
    static GameObject Prim(PrimitiveType t, string n, Vector3 pos, Vector3 scale, Material m, Transform parent, bool col = true, float rotY = 0, Vector3? rot = null)
    {
        var go = GameObject.CreatePrimitive(t); go.name = n;
        go.transform.SetParent(parent ? parent : world, false);
        go.transform.localPosition = pos; go.transform.localScale = scale;
        go.transform.localRotation = rot.HasValue ? Quaternion.Euler(rot.Value) : Quaternion.Euler(0, rotY, 0);
        if (m) go.GetComponent<Renderer>().sharedMaterial = m;
        if (!col) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
    static GameObject Box(string n, Vector3 pos, Vector3 size, Material m, Transform parent = null, bool col = true, float rotY = 0) => Prim(PrimitiveType.Cube, n, pos, size, m, parent, col, rotY);
    static GameObject Cyl(string n, Vector3 pos, float r, float h, Material m, Transform parent = null, bool col = false) => Prim(PrimitiveType.Cylinder, n, pos, new Vector3(r * 2, h / 2, r * 2), m, parent, col);
    static GameObject Ball(string n, Vector3 pos, float r, Material m, Transform parent = null) => Prim(PrimitiveType.Sphere, n, pos, Vector3.one * r * 2, m, parent, false);
    static GameObject Quad(string n, Vector3 pos, Vector2 size, Material m, float rotY, Transform parent = null)
    {
        var go = Prim(PrimitiveType.Quad, n, pos, new Vector3(size.x, size.y, 1), m, parent, false, rotY);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; return go;
    }
    static Light PLight(string n, Vector3 pos, Color c, float range, float intensity, Transform parent = null)
    {
        var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(parent ? parent : world, false); l.transform.localPosition = pos;
        l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None; return l;
    }
    static GameObject Wall(string n, Vector3 pos, Vector3 size)
    {
        var go = new GameObject(n); go.transform.SetParent(world, false); go.transform.localPosition = pos;
        var b = go.AddComponent<BoxCollider>(); b.size = size; return go;
    }
    // 간판 글자 (런타임에 OS 폰트로 만들어짐)
    static void Text(string s, Vector3 pos, float rotY, float size, Color c, Transform parent = null, bool vertical = false)
    {
        var go = new GameObject("Sign_" + s); go.transform.SetParent(parent ? parent : world, false);
        go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        var sg = go.AddComponent<Sign>(); sg.text = s; sg.color = c; sg.size = size; sg.vertical = vertical;
    }

    // ================= 땅 =================
    static void Ground()
    {
        // v0.7c: 실제 사진 질감(Poly Haven CC0) — 아스팔트 길 + 보도블록 인도 + 경계석. 없으면 단색
        var asph = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/Tex/asphalt_02.jpg");
        var pave = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/Tex/patterned_concrete_pavers.jpg");
        var gm = mGround;
        if (asph)
        {
            gm = MukSetup.Toon("Assets/Materials/RoadAsphalt.mat", asph, new Color(0.62f, 0.63f, 0.7f), new Color(0.55f, 0.55f, 0.66f), 0f);
            gm.SetTextureScale("_BaseMap", new Vector2(70f / 5f, 200f / 5f));
        }
        Box("Ground", new Vector3(0, -0.1f, -48), new Vector3(70, 0.2f, 200), gm);
        if (pave)
        {
            var pm = MukSetup.Toon("Assets/Materials/SidewalkPavers.mat", pave, new Color(0.7f, 0.68f, 0.7f), new Color(0.55f, 0.55f, 0.66f), 0f);
            pm.SetTextureScale("_BaseMap", new Vector2(2.4f / 1.6f, 118f / 1.6f));
            var curb = T("Curb", new Color(0.42f, 0.42f, 0.46f), 0.6f);
            foreach (var sx in new[] { -1f, 1f })
            {
                Box("Sidewalk", new Vector3(sx * 5.75f, 0.012f, -54f), new Vector3(2.4f, 0.024f, 118f), pm, null, false);
                Box("Curb", new Vector3(sx * 4.5f, 0.06f, -54f), new Vector3(0.16f, 0.12f, 118f), curb, null, false);
            }
        }
        // 차선처럼 보이는 배수로 띠 (어두운 줄)
        var gutter = T("Gutter", new Color(0.12f, 0.12f, 0.16f));
        Box("GutterL", new Vector3(-6.2f, 0.005f, -50), new Vector3(0.5f, 0.01f, 112), gutter, null, false);
        Box("GutterR", new Vector3(6.2f, 0.005f, -50), new Vector3(0.5f, 0.01f, 112), gutter, null, false);
        // 골목 양쪽 벽(보이지 않는 충돌) + 끝
        Wall("WallL", new Vector3(-7.45f, 3, -54.1f), new Vector3(1, 8, 119.8f));
        Wall("WallR", new Vector3(7.45f, 3, -54.1f), new Vector3(1, 8, 119.8f));
        Wall("WallEnd", new Vector3(0, 3, -113f), new Vector3(16, 8, 1));
    }

    // ================= 장면 1: 편의점 =================
    static void Store(out Collider doorBlock, out Transform tv)
    {
        var s = new GameObject("Store").transform; s.SetParent(world, false);
        // v0.7b: 바닥 60cm 타일, 벽은 크림색 + 아래 남색 띠(텍스처는 Assets/UI/store_*.png)
        var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/store_floor.png");
        var wallTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/store_wall.png");
        var floor = floorTex ? MukSetup.Toon("Assets/Materials/StoreFloorTex.mat", floorTex, new Color(0.95f, 0.95f, 0.97f), new Color(0.7f, 0.72f, 0.8f), 0.6f) : T("StoreFloor", new Color(0.66f, 0.69f, 0.74f));
        var swall = wallTex ? MukSetup.Toon("Assets/Materials/StoreWallTex.mat", wallTex, new Color(0.95f, 0.95f, 0.95f), new Color(0.72f, 0.72f, 0.8f), 0.6f) : mWall;
        Box("Floor", new Vector3(0, 0.05f, 11), new Vector3(10.8f, 0.1f, 9.2f), floor, s);
        Box("WallBack", new Vector3(0, 1.8f, 15.6f), new Vector3(11, 3.6f, 0.2f), swall, s);
        Box("WallL", new Vector3(-5.5f, 1.8f, 11), new Vector3(0.2f, 3.6f, 9.6f), swall, s);
        Box("WallR", new Vector3(5.5f, 1.8f, 11), new Vector3(0.2f, 3.6f, 9.6f), swall, s);
        Box("Ceiling", new Vector3(0, 3.65f, 11), new Vector3(11, 0.1f, 9.6f), T("StoreCeil", new Color(0.86f, 0.87f, 0.9f), 0.5f), s, true);   // 충돌 있어야 카메라가 천장 위로 안 나감
        Box("GlassL", new Vector3(-3.45f, 1.5f, 6.25f), new Vector3(4.1f, 3f, 0.06f), mGlass, s);
        Box("GlassR", new Vector3(3.45f, 1.5f, 6.25f), new Vector3(4.1f, 3f, 0.06f), mGlass, s);
        Box("Header", new Vector3(0, 3.3f, 6.2f), new Vector3(11.2f, 0.6f, 0.3f), mDark, s);
        foreach (var x in new[] { -1.4f, 1.4f, -5.5f, 5.5f }) Box("Frame", new Vector3(x, 1.5f, 6.2f), new Vector3(0.18f, 3f, 0.24f), mDark, s);
        Box("SignBoard", new Vector3(0, 4.45f, 6.15f), new Vector3(11.2f, 1.7f, 0.4f), T("StoreGreen", new Color(0.11f, 0.48f, 0.35f), 1f, new Color(0.05f, 0.25f, 0.18f)), s);
        Text("편의점 · コンビニ 24", new Vector3(0, 4.45f, 5.9f), 0, 0.075f, new Color(0.55f, 1f, 0.8f), s);
        // 문 막이(할머니와 이야기하기 전에는 못 나감)
        var db = Wall("DoorBlock", new Vector3(0, 1.5f, 6.2f), new Vector3(2.6f, 3, 0.3f)); db.transform.SetParent(s, true);
        doorBlock = db.GetComponent<Collider>();
        // 가게 앞 양옆 막음
        Box("FrontFillL", new Vector3(-6.4f, 2f, 6.4f), new Vector3(2f, 4f, 0.6f), mDark, s);
        Box("FrontFillR", new Vector3(6.4f, 2f, 6.4f), new Vector3(2f, 4f, 0.6f), mDark, s);

        var pal = new[] { new Color(0.89f, 0.28f, 0.24f), new Color(0.95f, 0.79f, 0.41f), new Color(0.37f, 0.69f, 1f), new Color(0.49f, 0.88f, 0.69f), new Color(1f, 0.54f, 0.85f), Color.white, new Color(1f, 0.62f, 0.26f) };
        var palM = pal.Select((c, i) => T("Goods" + i, c, 0.8f)).ToArray();
        var shelfM = T("Shelf", new Color(0.54f, 0.56f, 0.62f), 1f);
        bool tripoStore = AssetDatabase.LoadAssetAtPath<GameObject>($"{Env}/Korean/kr_shelf.glb");
        if (tripoStore)
        {
            // 진열대 2줄(등을 맞댄 양면) × 2칸, 뒷벽 냉장고 3대, 오른쪽 계산대, 창가 의자
            foreach (var sx in new[] { -3.0f, -0.2f })
                foreach (var sz in new[] { 10.0f, 12.4f })
                {
                    Prop("kr_shelf", new Vector3(sx + 0.34f, 0.1f, sz), 1.75f, PropYaw("kr_shelf", 90), s, true, 4f);
                    Prop("kr_shelf", new Vector3(sx - 0.34f, 0.1f, sz), 1.75f, PropYaw("kr_shelf", -90), s, false);
                }
            foreach (var x in new[] { -3.6f, -0.9f, 1.8f }) Prop("kr_cooler", new Vector3(x, 0.1f, 15.05f), 2.35f, PropYaw("kr_cooler", 180), s, true, 4f);
            Prop("kr_counter", new Vector3(4.45f, 0.1f, 9.2f), 1.2f, PropYaw("kr_counter", 0), s, true, 4f);
            Prop("kr_bar", new Vector3(-3.4f, 0.1f, 6.95f), 1.0f, PropYaw("kr_bar", 180), s, true, 4f);
            var fridgeGlow0 = FXMat("Assets/Materials/FridgeGlow.mat", true, new Color(0.75f, 0.95f, 1.15f, 0.75f));
            PLight("CoolerLight", new Vector3(0, 1.6f, 14.3f), new Color(0.8f, 0.92f, 1f), 5, 1.2f, s);
        }
        else
        foreach (var sx in new[] { -3.2f, -0.6f, 1.9f })
        {
            Box("Shelf", new Vector3(sx, 0.85f, 11.4f), new Vector3(0.7f, 1.7f, 4.4f), shelfM, s);
            for (int k = 0; k < 18; k++)
                Box("Goods", new Vector3(sx + (k % 2 == 1 ? -0.38f : 0.38f), 0.45f + (k % 3) * 0.52f, 9.5f + (k / 6) * 1.3f), new Vector3(0.22f, 0.3f, 0.28f), palM[Mathf.Abs(k * 3 + Mathf.RoundToInt(sx * 7)) % 7], s, false);
        }
        var fridgeM = T("Fridge", new Color(0.17f, 0.23f, 0.32f), 1f);
        var fridgeGlow = FXMat("Assets/Materials/FridgeGlow.mat", true, new Color(0.75f, 0.95f, 1.15f, 0.75f));
        if (!tripoStore) for (int k = 0; k < 4; k++)
        {
            Box("Fridge", new Vector3(-4 + k * 2.4f, 1.3f, 15.15f), new Vector3(2.2f, 2.6f, 0.6f), fridgeM, s);
            Quad("FridgeLight", new Vector3(-4 + k * 2.4f, 1.35f, 14.83f), new Vector2(1.9f, 2.2f), fridgeGlow, 180, s);
        }
        if (!tripoStore)
        {
            Box("Counter", new Vector3(4.2f, 0.52f, 9), new Vector3(1.4f, 1.05f, 3), mWood, s);
            Box("Register", new Vector3(4.2f, 1.25f, 8.2f), new Vector3(0.5f, 0.35f, 0.5f), mDark, s, false);
        }
        var tvGo = Quad("TV", new Vector3(-4.2f, 2.6f, 15.28f), new Vector2(1.9f, 1.1f), FXMat("Assets/Materials/TV.mat", false, new Color(0.10f, 0.15f, 0.30f, 1f)), 180, s);
        Text("연도시 밤 뉴스\n침식점 확률: 낮음", new Vector3(-4.2f, 2.6f, 15.2f), 0, 0.035f, new Color(0.85f, 0.92f, 1f), s);
        tv = new GameObject("TVSpot").transform; tv.SetParent(s, false); tv.localPosition = new Vector3(-4.2f, 0, 14.2f);
        foreach (var x in new[] { -3f, 0f, 3f }) Box("CeilLight", new Vector3(x, 3.55f, 11), new Vector3(1.6f, 0.06f, 0.25f), mWhiteGlow, s, false);
        PLight("StoreLight", new Vector3(0, 3.2f, 11), new Color(0.95f, 0.97f, 1f), 14, 3.2f, s);
        PLight("StoreLight2", new Vector3(0, 3.2f, 8), new Color(0.95f, 0.97f, 1f), 10, 1.6f, s);
        PLight("StoreOut", new Vector3(0, 3.2f, 4.6f), new Color(0.49f, 1f, 0.82f), 10, 2.4f, s);
        // 가게 앞 전단지 · 골목 예보판 (조사 지점)
        var paper = T("Flyer", new Color(0.93f, 0.92f, 0.86f), 0.8f);
        Box("Flyer", new Vector3(5.9f, 1.6f, 6.08f), new Vector3(0.8f, 1.0f, 0.02f), paper, s, false);
        Text("개척 사무소\n운반원 모집", new Vector3(5.9f, 1.7f, 6.06f), 0, 0.022f, new Color(0.15f, 0.2f, 0.35f), s);
        Box("Board", new Vector3(-6.75f, 1.9f, -12f), new Vector3(0.12f, 1.3f, 1.8f), T("Board", new Color(0.10f, 0.16f, 0.30f), 1f, new Color(0.03f, 0.06f, 0.14f)), null, false);
        Text("침식점 예보\n오늘 밤: 낮음", new Vector3(-6.68f, 1.95f, -12f), -90, 0.03f, new Color(0.6f, 1f, 0.85f));
    }

    static Transform Granny(Vector3 p)
    {
        // Tripo로 만든 할머니 모델이 있으면 그것을(휴머노이드, 주인공 대기 동작을 빌려 씀)
        if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Granny/Granny.fbx"))
        {
            var root = new GameObject("Granny").transform; root.SetParent(world, false); root.position = p; root.rotation = Quaternion.Euler(0, 90, 0);
            var ctrl = MukSetup.SingleClip("Granny", MukSetup.Ual("Idle_Talking_Loop") ?? MukSetup.Ual("Idle_Loop") ?? MukSetup.Find("Hero", "idle"));
            MukSetup.Spawn("Granny", root, 1.52f, ctrl);
            return root;
        }
        // 임시 모델(노인 캐릭터 모델은 다음 단계에서 Tripo로 교체)
        var g = new GameObject("Granny").transform; g.SetParent(world, false); g.position = p; g.rotation = Quaternion.Euler(0, 90, 0);
        var cardigan = T("GrannyCardigan", new Color(0.55f, 0.36f, 0.48f), 1.6f);
        var skirt = T("GrannySkirt", new Color(0.30f, 0.30f, 0.38f), 1.6f);
        Prim(PrimitiveType.Capsule, "Legs", new Vector3(0, 0.38f, 0), new Vector3(0.38f, 0.38f, 0.38f), skirt, g, false);
        Prim(PrimitiveType.Capsule, "Body", new Vector3(0, 0.95f, 0.02f), new Vector3(0.46f, 0.36f, 0.4f), cardigan, g, false, 0, new Vector3(8, 0, 0));
        Ball("Head", new Vector3(0, 1.42f, 0.06f), 0.15f, mSkin, g);
        Ball("Hair", new Vector3(0, 1.48f, 0.02f), 0.155f, mGray, g);
        Ball("Bun", new Vector3(0, 1.55f, -0.1f), 0.08f, mGray, g);
        Prim(PrimitiveType.Capsule, "ArmL", new Vector3(-0.27f, 0.95f, 0.08f), new Vector3(0.13f, 0.25f, 0.13f), cardigan, g, false, 0, new Vector3(20, 0, 10));
        Prim(PrimitiveType.Capsule, "ArmR", new Vector3(0.27f, 0.95f, 0.08f), new Vector3(0.13f, 0.25f, 0.13f), cardigan, g, false, 0, new Vector3(20, 0, -10));
        return g;
    }

    // ================= 장면 2~3: 골목 =================
    static readonly string[] Blds = { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", "m", "n" };

    static void Street()
    {
        var st = new GameObject("Street").transform; st.SetParent(world, false);
        var col = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Env}/Kenney/Textures/colormap.png");
        var tints = new[] { new Color(0.80f, 0.78f, 0.88f), new Color(0.86f, 0.80f, 0.74f), new Color(0.74f, 0.80f, 0.86f), new Color(0.88f, 0.82f, 0.86f), new Color(0.70f, 0.73f, 0.82f) }
            .Select((c, i) => MukSetup.Toon($"Assets/Materials/Bld{i}.mat", col, c, new Color(0.55f, 0.55f, 0.72f), 1.2f, null, new Color(0.5f, 0.6f, 1f, 0.1f))).ToArray();
        var prefabs = Blds.Select(b => AssetDatabase.LoadAssetAtPath<GameObject>($"{Env}/Kenney/building-{b}.fbx")).Where(p => p).ToArray();
        MukSetup.L($"kenney prefabs={prefabs.Length} colormap={col != null}");
        if (prefabs.Length == 0) return;
        float unit; { var t = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[0]); var b = MukSetup.Bounds(t); unit = Mathf.Max(b.size.x, b.size.z); Object.DestroyImmediate(t); }
        MukSetup.L($"kenney unit={unit:F3}");

        var signs = new[] { ("포장마차", new Color(1f, 0.7f, 0.42f)), ("居酒屋", new Color(1f, 0.36f, 0.45f)), ("약국", new Color(0.49f, 0.88f, 0.69f)), ("カラオケ", new Color(1f, 0.48f, 0.85f)), ("노래방", new Color(0.44f, 0.83f, 1f)),
            ("ラーメン", new Color(1f, 0.83f, 0.42f)), ("PC방", new Color(0.56f, 0.66f, 1f)), ("錢湯", new Color(0.62f, 0.94f, 1f)), ("식당", new Color(1f, 0.81f, 0.54f)), ("古本", new Color(0.88f, 0.76f, 1f)),
            ("세탁소", new Color(0.71f, 0.96f, 0.78f)), ("喫茶", new Color(1f, 0.69f, 0.63f)), ("국밥", new Color(1f, 0.82f, 0.54f)), ("藥局", new Color(0.53f, 0.94f, 0.75f)) };
        int si = 0, seed = 0, kb = 0;
        var krBlds = new[] { "kr_bldg_a", "kr_bldg_c", "kr_bldg_b", "kr_bldg_e", "kr_bldg_d" }.Where(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{Env}/Korean/{n}.glb")).ToArray();
        MukSetup.L("kr buildings " + string.Join(",", krBlds));
        foreach (int sd in new[] { -1, 1 })
        {
            float z = 3.4f;
            while (z > -97f)
            {
                // v0.7c: Tripo로 만든 한국 구시가 건물(상가·빨간 벽돌 빌라·2층 상가)을 Kenney 건물 사이사이에 섞음
                if (krBlds.Length > 0 && seed % 5 != 0 && z < 0f)   // 다섯 채 중 넷은 한국 건물
                {
                    var kn = krBlds[kb++ % krBlds.Length];
                    if (KrBuilding(kn, sd, z, st, out float klen)) { seed++; z -= klen + 0.15f; continue; }
                }
                var pf = prefabs[(int)(R() * prefabs.Length)];
                float sc = 6.8f / unit * (1f + R() * 0.12f);
                var b = PlaceBuilding(pf, sd, z, sc, tints[seed++ % tints.Length], st, out float len);
                if (R() < 0.85f)
                {
                    var (tx, c) = signs[si++ % signs.Length];
                    bool vert = R() < 0.55f;
                    float sz = z - len / 2 + (R() - 0.5f) * len * 0.4f;
                    var signBox = Box("Neon", vert ? new Vector3(sd * 6.55f, 4.6f + R() * 1.6f, sz) : new Vector3(sd * 6.85f, 4.6f + R() * 0.6f, sz),
                        vert ? new Vector3(0.18f, 2.6f, 0.75f) : new Vector3(0.15f, 0.8f, 2.6f), NeonMat(c), st, false);
                    // 글자는 길 가운데 쪽을 보게
                    float face = sd > 0 ? -90 : 90;
                    var tp = signBox.transform.localPosition + new Vector3(-sd * 0.12f, 0, 0);
                    Text(tx, tp, face + 180, vert ? 0.06f : 0.05f, Color.white, st, vert);
                    PLight("NeonLight", tp + new Vector3(-sd * 0.8f, 0, 0), c, 6, 1.2f, st);
                }
                z -= len + 0.2f;
            }
        }
        // 사당 주변을 막는 건물과 먼 스카이라인
        PlaceBuilding(prefabs[3 % prefabs.Length], -1, -97.5f, 6.8f / unit * 1.25f, tints[1], st, out _);
        PlaceBuilding(prefabs[6 % prefabs.Length], 1, -97.5f, 6.8f / unit * 1.25f, tints[2], st, out _);
        { var e = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[5 % prefabs.Length]); e.transform.SetParent(st, false); e.transform.localScale *= 6.8f / unit * 1.4f; e.transform.rotation = Quaternion.Euler(0, 0, 0); Fit(e, new Vector3(0, 0, -118f), tints[4]); }
        var sky = new[] { "skyscraper-a", "skyscraper-b", "skyscraper-c", "skyscraper-d" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{Env}/Kenney/building-{n}.fbx")).Where(p => p).ToArray();
        for (int k = 0; k < 16 && sky.Length > 0; k++)
        {
            int sd = k % 2 == 0 ? -1 : 1;
            var e = (GameObject)PrefabUtility.InstantiatePrefab(sky[k % sky.Length]); e.transform.SetParent(st, false);
            e.transform.localScale *= 6.8f / unit * (1.3f + R() * 0.5f); e.transform.rotation = Quaternion.Euler(0, R() * 360, 0);
            Fit(e, new Vector3(sd * (24 + R() * 10), 0, 6 - k * 8f), tints[4]);
        }

        // 가로등
        var pole = T("Pole", new Color(0.12f, 0.13f, 0.17f), 1f);
        foreach (var (x, z) in new[] { (-5.8f, -6f), (5.8f, -24f), (-5.8f, -42f), (5.8f, -60f), (-5.8f, -78f), (5.8f, -92f) })
        {
            Cyl("LampPole", new Vector3(x, 2.7f, z), 0.1f, 5.4f, pole, st, true);
            Box("LampArm", new Vector3(x - Mathf.Sign(x) * 0.45f, 5.35f, z), new Vector3(1f, 0.08f, 0.08f), pole, st, false);
            Ball("LampBulb", new Vector3(x - Mathf.Sign(x) * 0.9f, 5.2f, z), 0.17f, mWarmGlow, st);
            PLight("Lamp", new Vector3(x - Mathf.Sign(x) * 0.9f, 5f, z), new Color(1f, 0.72f, 0.45f), 16, 4.5f, st);
        }
        // 전봇대 (v0.7: Tripo로 만든 한국 콘크리트 전봇대+변압기, 없으면 원기둥)
        var wood = T("PoleWood", new Color(0.29f, 0.27f, 0.25f), 1f);
        for (float z = -14; z > -96; z -= 20) foreach (var x in new[] { -6.6f, 6.6f })
            {
                if (Prop("kr_pole", new Vector3(x, 0, z), 8.6f, x < 0 ? 90 : -90, st, true)) continue;
                Cyl("UtilityPole", new Vector3(x, 4, z), 0.15f, 8, wood, st, true);
                Box("Crossbar", new Vector3(x, 7.4f, z), new Vector3(1.4f, 0.1f, 0.1f), pole, st, false);
            }
        // 한국 골목 소품(Tripo 생성): 배달 오토바이, 에어컨 실외기, 쓰레기 더미
        foreach (var (x, z, yaw) in new[] { (5.5f, -9f, 160f), (-5.6f, -37f, 20f), (5.4f, -84f, 200f) }) Prop("kr_scooter", new Vector3(x, 0, z), 1.25f, yaw, st, true);
        foreach (var (x, z, y) in new[] { (-6.75f, -11f, 2.6f), (6.75f, -29f, 3.2f), (-6.75f, -56f, 2.4f), (6.75f, -75f, 2.8f), (-6.75f, -88f, 3.0f) })
            Prop("kr_aircon", new Vector3(x, y, z), 2.0f, x < 0 ? 90 : -90, st, false);
        foreach (var (x, z, yaw) in new[] { (-6.0f, -15.5f, 80f), (6.1f, -35f, -100f), (-6.0f, -55.5f, 95f), (6.0f, -76f, -80f) }) Prop("kr_trash", new Vector3(x, 0, z), 1.05f, yaw, st, true);
        // 자판기 — v0.7j: 상자 + 흰 발광판(과노출된 흰 덩어리로 보였음) → Blender 모델(진열창·투입구·꺼내는 곳). 발광판은 진열창 크기로 줄이고 약하게
        var vm = T("Vending", new Color(0.55f, 0.58f, 0.64f), 1f);
        var vmGlow = FXMat("Assets/Materials/VendingGlow.mat", true, new Color(0.55f, 0.62f, 0.75f, 0.32f));
        foreach (var (x, z) in new[] { (5.6f, 2.6f), (5.6f, 1.4f), (-5.7f, -33f), (5.7f, -68f) })
        {
            float sx = Mathf.Sign(x);
            if (Prop("kr_vending", new Vector3(x, 0, z), 1.95f, sx > 0 ? -90f : 90f, st, true))
                Quad("VendingFront", new Vector3(x - sx * 0.43f, 1.29f, z), new Vector2(0.82f, 1.02f), vmGlow, x > 0 ? -90 : 90, st);
            else
            {
                Box("Vending", new Vector3(x, 0.95f, z), new Vector3(0.8f, 1.9f, 1.05f), vm, st);
                Quad("VendingFront", new Vector3(x - sx * 0.41f, 1.05f, z), new Vector2(0.95f, 1.6f), vmGlow, x > 0 ? -90 : 90, st);
            }
            PLight("VendLight", new Vector3(x - sx * 0.9f, 1.2f, z), new Color(0.85f, 0.9f, 1f), 3, 0.5f, st);
        }
        // 포장마차
        var pm = new GameObject("Pojangmacha").transform; pm.SetParent(st, false); pm.localPosition = new Vector3(-4.4f, 0, -49);
        if (Prop("kr_pocha", new Vector3(-4.6f, 0, -49), 2.7f, 90, st, true)) PLight("PojangLight", new Vector3(0.2f, 1.9f, 0), new Color(1f, 0.55f, 0.25f), 8, 3f, pm);
        else {
        var tarp = Box("Tarp", new Vector3(0, 2.35f, 0), new Vector3(2.8f, 0.06f, 3.6f), T("Tarp", new Color(1f, 0.42f, 0.13f), 1f, new Color(0.35f, 0.1f, 0f)), pm, false);
        tarp.transform.localRotation = Quaternion.Euler(0, 0, 7);
        foreach (var (x, z) in new[] { (1.25f, 1.6f), (1.25f, -1.6f), (-1.25f, 1.6f), (-1.25f, -1.6f) }) Box("Post", new Vector3(x, 1.12f, z), new Vector3(0.07f, 2.25f, 0.07f), pole, pm, false);
        Box("Bar", new Vector3(0.35f, 0.45f, 0), new Vector3(1f, 0.9f, 2.4f), mWood, pm);
        Ball("Lantern", new Vector3(1.3f, 1.95f, 1.4f), 0.22f, mRedGlow, pm); Ball("Lantern", new Vector3(1.3f, 1.95f, -1.4f), 0.22f, mRedGlow, pm);
        foreach (var z in new[] { 0.6f, -0.6f }) Cyl("Stool", new Vector3(1.3f, 0.21f, z), 0.17f, 0.42f, T("Stool", new Color(0.89f, 0.28f, 0.24f), 1f), pm);
        PLight("PojangLight", new Vector3(0, 1.9f, 0), new Color(1f, 0.55f, 0.25f), 8, 3f, pm);
        }
        // 이자카야 등불 줄
        for (int k = 0; k < 8; k++) Ball("Chochin", new Vector3(5.7f, 3.1f - Mathf.Sin(k / 7f * Mathf.PI) * 0.35f, -62 - k * 1.05f), 0.2f, mRedGlow, st);
        PLight("ChochinLight", new Vector3(5f, 2.8f, -65.5f), new Color(1f, 0.36f, 0.3f), 7, 2f, st);
        // 차양
        var aw = AssetDatabase.LoadAssetAtPath<GameObject>($"{Env}/Kenney/detail-awning-wide.fbx");
        // v0.7g: 보스전은 z -14 ~ -45 사이에서 벌어짐 → 그 안의 차양(-20, -45)이 높은 보스전 카메라 앞을 큰 판처럼 가려서 뺌
        if (aw) foreach (var z in new[] { -71f })
            {
                var a = (GameObject)PrefabUtility.InstantiatePrefab(aw); a.transform.SetParent(st, false);
                a.transform.localScale *= 6.8f / unit; a.transform.localPosition = new Vector3(-6.75f, 0, z); a.transform.localRotation = Quaternion.Euler(0, 90, 0);
                foreach (var r in a.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(tints[3], r.sharedMaterials.Length).ToArray();
            }
    }

    // Tripo 소품(GLB) 배치: 높이에 맞춰 크기 조절, 툰 재질로 교체(텍스처 유지). 파일이 없으면 null → 예전 도형 사용.
    // PROP_YAW: 소품 모델의 정면이 유니티에서 바라보는 방향 보정값
    const float PROP_YAW = 0f;
    // 모델마다 '정면이 +Z가 되도록' 더해 줄 회전(Blender 확인 결과로 채움)
    static readonly Dictionary<string, float> propFix = new Dictionary<string, float>();
    static float PropYaw(string name, float yaw) => yaw + (propFix.TryGetValue(name, out var f) ? f : 0f);
    static readonly Dictionary<string, Material> propMats = new Dictionary<string, Material>();
    public static GameObject Prop(string name, Vector3 pos, float height, float yaw, Transform parent, bool solid, float colMax = 1.6f)
    {
        // v0.12: 'ph_fern_02#1'처럼 #번호 = 파일 안 여러 변형(Poly Haven 풀·잡초는 한 파일에 줄지어 있음) 중 하나만
        string file = name; int variant = -1; int hi = name.IndexOf('#');
        if (hi > 0) { file = name.Substring(0, hi); int.TryParse(name.Substring(hi + 1), out variant); }
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Env}/Korean/{file}.glb");
        if (!pf) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf); go.name = name; go.transform.SetParent(parent, false);
        if (variant >= 0)
        {
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var holder = go.transform; while (holder.childCount == 1 && holder.GetChild(0).childCount > 1) holder = holder.GetChild(0);
            for (int c = holder.childCount - 1; c >= 0; c--) if (c != variant % Mathf.Max(1, holder.childCount)) Object.DestroyImmediate(holder.GetChild(c).gameObject);
        }
        int mi = 0;
        // v0.12: Poly Haven 모델(ph_)·식물 키트(veg_)·Tripo 실사 모델(tp_)은 glTF 재질(실사, 잎은 알파 자르기·양면)을 그대로 씀
        if (file.StartsWith("ph_") || file.StartsWith("veg_") || file.StartsWith("tp_"))
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.On; r.sharedMaterials = r.sharedMaterials.Select(sm => GltfLit(sm, file)).ToArray(); }
            go.transform.localRotation = Quaternion.Euler(0, yaw + PROP_YAW, 0);
            var b0 = MukSetup.Bounds(go); go.transform.localScale *= height / Mathf.Max(b0.size.y, 1e-3f);
            b0 = MukSetup.Bounds(go);
            bool trunk = file.StartsWith("veg_tree");   // 나무는 모델 원점 = 줄기 밑동 → 수관이 한쪽으로 쏠려도 줄기를 pos에(상자 가운데로 옮기지 않음)
            if (trunk) { var tp = go.transform.position; go.transform.position = new Vector3(pos.x, tp.y + pos.y - b0.min.y, pos.z); }
            else go.transform.position += pos - new Vector3(b0.center.x, b0.min.y, b0.center.z);
            if (solid && trunk)
            {
                var ct = new GameObject(name + "_Col"); ct.transform.SetParent(go.transform.parent, false); ct.transform.position = pos + Vector3.up * 2.5f;
                ct.AddComponent<CapsuleCollider>().height = 5f; ct.GetComponent<CapsuleCollider>().radius = 0.35f;
            }
            else if (solid)
            {
                b0 = MukSetup.Bounds(go);
                var col0 = new GameObject(name + "_Col"); col0.transform.SetParent(go.transform.parent, false); col0.transform.position = b0.center;
                var bx0 = col0.AddComponent<BoxCollider>(); bx0.size = new Vector3(Mathf.Min(b0.size.x, colMax), b0.size.y, Mathf.Min(b0.size.z, colMax)) * 0.9f;
            }
            return go;
        }
        bool kit = name.StartsWith("kr_sg") || name.StartsWith("kr_st") || name.StartsWith("kr_tower");   // v0.10b~d: 상가·거리·폐허 키트는 아틀라스 한 장·재질 하나를 같이 씀
        // v0.11: 상가 키트는 노멀맵(PBR)에 탄젠트가 필요 → 탄젠트를 버리는 CompactMesh를 건너뜀. 재질은 glTF 재질 이름대로 바꿔 낌
        bool pbrKit = kit;   // v0.11: 상가·거리·폐허 키트 전부 탄젠트를 넣어 내보냄(build_*_v11.py)
        if (!pbrKit) foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) mf.sharedMesh = CompactMesh(mf.sharedMesh, $"{Env}/Korean/Mesh/{name}_{mi++}.asset");
        if (kit)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterials = r.sharedMaterials.Select(sm => KitMat(sm ? sm.name : "")).ToArray(); r.shadowCastingMode = ShadowCastingMode.On; }
        }
        string mk = kit ? "kr_sg" : name;
        Material m = null;
        if (!kit && !propMats.TryGetValue(mk, out m))
        {
            Texture bc = null; var src = go.GetComponentInChildren<Renderer>().sharedMaterial;
            if (src) foreach (var p in src.GetTexturePropertyNames()) { var t = src.GetTexture(p); var lp = p.ToLowerInvariant(); if (t && (lp.Contains("basecolor") || lp.Contains("maintex"))) { bc = t; break; } }
            if (bc) bc = PropTex(name, bc);   // v0.7g: GLB 안 텍스처(압축 안 된 2K, 개당 20MB)를 PNG로 꺼내 압축 텍스처로 — 빌드 크기 크게 줄임(웹 버전용)
            m = MukSetup.Toon($"Assets/Materials/Prop_{name}.mat", bc, new Color(0.92f, 0.9f, 0.92f), new Color(0.55f, 0.55f, 0.68f), 1.4f);
            propMats[name] = m;
        }
        if (!kit) foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray(); r.shadowCastingMode = ShadowCastingMode.On; }
        go.transform.localRotation = Quaternion.Euler(0, yaw + PROP_YAW, 0);
        var b = MukSetup.Bounds(go); go.transform.localScale *= height / Mathf.Max(b.size.y, 1e-3f);
        b = MukSetup.Bounds(go);
        go.transform.position += pos - new Vector3(b.center.x, b.min.y, b.center.z);
        if (solid)
        {
            b = MukSetup.Bounds(go);
            var col = new GameObject(name + "_Col"); col.transform.SetParent(go.transform.parent, false); col.transform.position = b.center;
            // 둥근 소품은 85%로(걸리지 않게). v0.9g: 상자 모양(컨테이너)은 85%면 끝이 0.9m씩 비어 카메라·몸이 속으로 들어갔음 → 거의 꽉 채움
            bool boxy = name.StartsWith("kr_cont") || name.StartsWith("kr_sg") || name.StartsWith("kr_st_bus") || name.StartsWith("kr_st_car");
            var bx = col.AddComponent<BoxCollider>(); bx.size = Vector3.Scale(new Vector3(Mathf.Min(b.size.x, colMax), b.size.y, Mathf.Min(b.size.z, colMax)), boxy ? new Vector3(0.98f, 1f, 0.98f) : Vector3.one * 0.85f);
        }
        return go;
    }

    // v0.7i: glTFast가 만든 메시는 '읽기 가능' 상태라 유니티 정점 압축이 걸리지 않음 → 정점당 48바이트(위치·법선·탄젠트·UV 전부 float).
    // 툰 재질은 탄젠트를 안 쓰므로 버리고, 법선 Float16×4, UV UNorm16×2(0~1 밖이면 float)로 직접 담은 메시 에셋을 만들어 바꿔 낌 → 24바이트.
    // (Tripo 모델은 UV가 잘게 쪼개져 있어 Blender 감량은 텍스처가 찢어짐 — 시험 후 포기. 모양은 그대로 두고 데이터 형식만 줄임)
    static readonly Dictionary<Mesh, Mesh> compactMeshes = new Dictionary<Mesh, Mesh>();
    static Mesh CompactMesh(Mesh src, string path)
    {
        if (!src) return src;
        if (compactMeshes.TryGetValue(src, out var done)) return done;
        var pos = src.vertices; var nrm = src.normals; var uv = new List<Vector2>(); src.GetUVs(0, uv);
        int n = pos.Length;
        if (n == 0) return src;
        bool hasN = nrm != null && nrm.Length == n, hasUV = uv.Count == n;
        bool uv01 = hasUV && uv.All(u => u.x >= -0.001f && u.x <= 1.001f && u.y >= -0.001f && u.y <= 1.001f);   // Tripo UV는 0~1을 0.0003쯤 넘는 점이 있음(2K에서 1텍셀 미만) → 잘라서 담음
        var attrs = new List<VertexAttributeDescriptor> { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3) };
        if (hasN) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float16, 4));
        if (hasUV) attrs.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, uv01 ? VertexAttributeFormat.UNorm16 : VertexAttributeFormat.Float32, 2));
        int stride = 12 + (hasN ? 8 : 0) + (hasUV ? (uv01 ? 4 : 8) : 0);
        var buf = new byte[n * stride];
        void F(ref int o, float v) { var b = System.BitConverter.GetBytes(v); System.Buffer.BlockCopy(b, 0, buf, o, 4); o += 4; }
        void U(ref int o, ushort v) { buf[o] = (byte)(v & 0xff); buf[o + 1] = (byte)(v >> 8); o += 2; }
        ushort UN(float v) => (ushort)Mathf.RoundToInt(Mathf.Clamp01(v) * 65535f);
        for (int i = 0; i < n; i++)
        {
            int o = i * stride;
            F(ref o, pos[i].x); F(ref o, pos[i].y); F(ref o, pos[i].z);
            if (hasN) { var q = nrm[i]; U(ref o, Mathf.FloatToHalf(q.x)); U(ref o, Mathf.FloatToHalf(q.y)); U(ref o, Mathf.FloatToHalf(q.z)); U(ref o, 0); }
            if (hasUV) { if (uv01) { U(ref o, UN(uv[i].x)); U(ref o, UN(uv[i].y)); } else { F(ref o, uv[i].x); F(ref o, uv[i].y); } }
        }
        var m = new Mesh { name = src.name };
        m.SetVertexBufferParams(n, attrs.ToArray());
        m.SetVertexBufferData(buf, 0, 0, buf.Length);
        var subs = Enumerable.Range(0, src.subMeshCount).Select(s => src.GetIndices(s)).ToArray();
        int total = subs.Sum(a => a.Length);
        var fmt = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        m.SetIndexBufferParams(total, fmt);
        if (fmt == IndexFormat.UInt16) m.SetIndexBufferData(subs.SelectMany(a => a).Select(x => (ushort)x).ToArray(), 0, 0, total);
        else m.SetIndexBufferData(subs.SelectMany(a => a).ToArray(), 0, 0, total);
        m.subMeshCount = subs.Length;
        int start = 0;
        for (int s = 0; s < subs.Length; s++) { m.SetSubMesh(s, new SubMeshDescriptor(start, subs[s].Length, src.GetTopology(s)), MeshUpdateFlags.DontRecalculateBounds); start += subs[s].Length; }
        m.bounds = src.bounds;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();   // 게임 중 CPU 사본도 안 둠
        AssetDatabase.SaveAssets();
        MukSetup.L($"MESH_COMPACT {Path.GetFileNameWithoutExtension(path)} v={n} {48 * n / 1024}KB->{stride * n / 1024}KB idx={fmt} uv01={uv01}");
        compactMeshes[src] = m;
        return m;
    }

    // GLB에 들어 있는 기본색 텍스처를 PNG 파일로 한 번 꺼내 두고(그 뒤로는 재사용), 일반 텍스처처럼 압축해서 쓴다.
    // glTFast가 만든 텍스처는 압축 없는 RGBA라 소품 하나가 20MB였음(웹 빌드 데이터 210MB의 대부분).
    // v0.11: 배경은 URP Lit(PBR) — 원신처럼 캐릭터만 툰, 배경은 실사 재질 + 색 보정. v0.10 툰 아틀라스는 '2천원짜리 게임 맵' 같다는 피드백
    public static Material SgMat() => LitAtlas("kr_sg", 0.22f);
    public static Material GlassMat() => LitAtlas("kr_sg_glass", 0.9f);
    static Material LitAtlas(string key, float smooth)
    {
        if (propMats.TryGetValue(key, out var m) && m) return m;
        var at = AtlasTex($"{Env}/Korean/Tex/sg_atlas.png");
        m = LitMat($"Assets/Materials/Pbr/{key}.mat", at, null, null, Color.white, smooth);
        propMats[key] = m; return m;
    }
    // v0.12b: glTF 재질(ph_/veg_/tp_) → URP Lit + 압축 텍스처
    //   까닭: glTFast는 GLB 안 텍스처를 압축 없이 들여와 v0.12a 빌드가 648MB → 1115MB. 또 glTFast 양면 재질은 뒷면 노멀을 뒤집어 풀 카드 뒷면이 시커멨음
    //   텍스처는 tools_opt/v12/dump_tex_v12.py가 Blender에서 꺼낸 PNG(Assets/Env/Korean/GlTex/<키>_d·_n·_ms.png, <키>.clip)
    //   키: veg_는 재질 이름만(나무·덤불·풀이 잎·껍질 재질을 같이 씀), 그 밖은 '<파일>__<재질>'
    public static string GlKey(string file, string mat)
    {
        string n = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(mat ?? "", @"\.\d{3}$", ""), @"[^A-Za-z0-9]", "_");   // Blender가 붙인 '.001'은 dump_tex_v12.py처럼 뗌
        return file.StartsWith("veg_") ? n : file + "__" + n;
    }
    public static Material GltfLit(Material src, string file)
    {
        if (!src) return src;
        string key = GlKey(file, src.name);
        if (propMats.TryGetValue("gl_" + key, out var m) && m) return m;
        string b = $"{Env}/Korean/GlTex/{key}";
        if (!File.Exists(b + "_d.png")) { MukSetup.L("GLTEX_MISSING " + key); return src; }
        bool clip = File.Exists(b + ".clip");
        var bc = GlTex(b + "_d.png", false, true, clip);
        var nr = File.Exists(b + "_n.png") ? GlTex(b + "_n.png", true, false, false) : null;
        var ms = File.Exists(b + "_ms.png") ? GlTex(b + "_ms.png", false, false, false) : null;
        // 풀은 땅빛에 맞게 조금 밝고 따뜻하게(첫 화면에서 푸르스름하고 어두웠음)
        var tint = key.Contains("grass") ? new Color(1.08f, 1.08f, 0.9f) : Color.white;
        m = LitMat($"Assets/Materials/Gl/{key}.mat", bc, nr, ms, tint, ms ? 1f : 0.2f, ms ? 1f : 0f);
        var fol = clip ? Shader.Find("Muk/Foliage") : null;
        if (fol)
        {   // v0.14: 잎·풀은 바람에 흔들리는 Muk/Foliage(정점 색 R = 흔들림 무게). 풀은 짧고 빠르게, 잎은 크고 느리게
            m.shader = fol; m.SetTexture("_BaseMap", bc); if (nr) m.SetTexture("_BumpMap", nr); m.SetColor("_BaseColor", tint); m.SetFloat("_Cutoff", 0.5f);
            bool g = key.Contains("grass"); m.SetFloat("_WindAmp", g ? 0.07f : 0.13f); m.SetFloat("_WindFreq", g ? 2.1f : 1.3f); m.SetFloat("_Trans", 0.3f);
            m.doubleSidedGI = true; m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else if (clip)
        {
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        m.enableInstancing = true; EditorUtility.SetDirty(m);
        propMats["gl_" + key] = m; return m;
    }
    public static Texture2D GlTex(string p, bool normal, bool srgb, bool alpha)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        if (!ti) { AssetDatabase.ImportAsset(p); ti = (TextureImporter)AssetImporter.GetAtPath(p); }
        if (!ti) return null;
        var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != want || ti.sRGBTexture != srgb || ti.maxTextureSize != 1024 || ti.alphaIsTransparency != alpha || ti.textureCompression != TextureImporterCompression.Compressed)
        {
            ti.textureType = want; ti.sRGBTexture = srgb; ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.anisoLevel = 4;
            ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = alpha; ti.mipMapsPreserveCoverage = alpha; ti.alphaTestReferenceValue = 0.5f;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
    static Material LitMat(string path, Texture bc, Texture nrm, Texture ms, Color tint, float smooth, float metal = 0f)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", bc); m.SetColor("_BaseColor", tint);
        if (nrm) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); } else m.DisableKeyword("_NORMALMAP");
        if (ms) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); } else m.DisableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        m.SetFloat("_EnvironmentReflections", 1f); m.SetFloat("_SpecularHighlights", 1f);
        EditorUtility.SetDirty(m);
        return m;
    }
    // (도로는 asphalt_02 — road_damaged는 흙빛이라 길이 갈색으로 보였음. 옥상 초록은 rough_concrete에 초록을 곱함 — concrete_floor_painted는 잔디처럼 보였음)
    // Poly Haven(CC0) 2K 텍스처: Assets/Env/Pbr/<id>_Diffuse.jpg, _nor_gl.jpg, _Rough.jpg(→ 거칠기를 뒤집어 알파에 담은 _MS.png를 만듦)
    // 키 → (텍스처, 색 곱하기, 매끄러움 배율). 키 이름 = Blender 재질 'pbr_<키>'(tools_opt/v10/build_sangga_v11.py)
    public static readonly Dictionary<string, (string tex, Color tint, float smooth)> PbrDefs = new Dictionary<string, (string, Color, float)> {
        { "wall_white", ("painted_plaster_wall", new Color(0.95f, 0.94f, 0.92f), 0.9f) }, { "wall_beige", ("beige_wall_001", new Color(1f, 0.97f, 0.92f), 0.9f) },
        { "wall_pink", ("plastered_wall_02", new Color(1f, 0.8f, 0.78f), 0.9f) }, { "wall_sky", ("plastered_wall_02", new Color(0.76f, 0.87f, 1f), 0.9f) },
        { "wall_mint", ("plastered_wall_02", new Color(0.78f, 0.95f, 0.86f), 0.9f) }, { "wall_grey", ("grey_plaster", Color.white, 0.9f) },
        { "wall_brick", ("red_brick_03", Color.white, 0.8f) }, { "wall_yellow", ("painted_plaster_wall", new Color(1f, 0.9f, 0.66f), 0.9f) },
        { "wall_tile", ("rectangular_facade_tiles", Color.white, 1.1f) }, { "wall_tile2", ("concrete_tile_facade", Color.white, 1.1f) },
        { "wall_peel", ("peeling_painted_wall", Color.white, 0.9f) },
        { "trim", ("concrete_wall_008", new Color(0.92f, 0.9f, 0.88f), 0.8f) }, { "roof", ("rough_concrete", Color.white, 0.7f) },
        { "roof_green", ("rough_concrete", new Color(0.42f, 0.8f, 0.5f), 1.3f) }, { "shutter", ("painted_metal_shutter", Color.white, 1f) },
        { "shutter_rust", ("rusted_shutter", Color.white, 1f) }, { "metal", ("metal_plate", new Color(0.45f, 0.45f, 0.47f), 1f) },
        { "rust", ("rusty_metal_02", Color.white, 1f) },
        { "road", ("asphalt_02", new Color(0.78f, 0.78f, 0.8f), 1f) }, { "asphalt", ("asphalt_02", Color.white, 1f) }, { "walk", ("interlocking_concrete_pavers", new Color(0.95f, 0.92f, 0.92f), 0.9f) },
        { "curb", ("concrete_wall_008", new Color(0.85f, 0.84f, 0.82f), 0.8f) }, { "debris", ("cracked_concrete", Color.white, 0.8f) },
        // 차·버스 유광 도장(금속판 결 + 색 + 매끄러움, PbrMat에서 금속성 0.35)
        { "paint_red", ("metal_plate", new Color(0.62f, 0.1f, 0.08f), 1f) }, { "paint_white", ("metal_plate", new Color(0.9f, 0.9f, 0.88f), 1f) },
        { "paint_silver", ("metal_plate", new Color(0.62f, 0.64f, 0.66f), 1f) }, { "paint_blue", ("metal_plate", new Color(0.12f, 0.24f, 0.5f), 1f) },
    };
    public static Material PbrMat(string key)
    {
        if (propMats.TryGetValue("pbr_" + key, out var m) && m) return m;
        if (!PbrDefs.TryGetValue(key, out var d)) { MukSetup.L("PBR_MISSING " + key); return SgMat(); }
        string b = $"{Env}/Pbr/{d.tex}";
        var bc = PbrTex(b + "_Diffuse.jpg", false, true); var nr = PbrTex(b + "_nor_gl.jpg", true, false); var ms = SmoothTex(b);
        m = LitMat($"Assets/Materials/Pbr/pbr_{key}.mat", bc, nr, ms, d.tint, d.smooth, key.StartsWith("paint_") ? 0.35f : 0f);
        propMats["pbr_" + key] = m; return m;
    }
    // glTF 재질 이름(Blender 재질 이름) → 유니티 재질
    public static Material KitMat(string glName)
    {
        string n = glName ?? ""; int sp = n.IndexOf(' '); if (sp > 0) n = n.Substring(0, sp);
        if (n.StartsWith("pbr_")) return PbrMat(n.Substring(4));
        if (n == "atlas_glass") return GlassMat();
        if (n == "grime") return GrimeMat();
        return SgMat();
    }
    // v0.11 빗물 얼룩: 반투명(알파 블렌드), 그림자 안 드리움(벽 바로 앞 판이라 네모 그림자가 생김)
    public static Material GrimeMat()
    {
        if (propMats.TryGetValue("grime", out var m) && m) return m;
        string tp = $"{Env}/Korean/Tex/grime.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti && (ti.alphaSource != TextureImporterAlphaSource.FromInput || !ti.alphaIsTransparency)) { ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
        m = LitMat("Assets/Materials/Pbr/grime.mat", AssetDatabase.LoadAssetAtPath<Texture2D>(tp), null, null, new Color(1f, 1f, 1f, 0.85f), 0.1f);
        MakeTransparent(m); m.SetShaderPassEnabled("ShadowCaster", false);
        propMats["grime"] = m; return m;
    }
    // v0.11 물웅덩이: 어둡고 아주 매끄러움 → 반사 프로브의 하늘·간판이 비침('코팅' 느낌)
    public static Material PuddleMat()
    {
        if (propMats.TryGetValue("puddle", out var m) && m) return m;
        string tp = $"{Env}/Korean/Tex/puddle.png";   // 가장자리가 부드럽고 들쭉날쭉한 알파(처음엔 단색이라 팔각형 구멍처럼 보였음)
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti && (ti.alphaSource != TextureImporterAlphaSource.FromInput || !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)) { ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
        m = LitMat("Assets/Materials/Pbr/puddle.mat", AssetDatabase.LoadAssetAtPath<Texture2D>(tp), null, null, new Color(0.06f, 0.06f, 0.07f, 0.85f), 0.97f);
        MakeTransparent(m); m.SetShaderPassEnabled("ShadowCaster", false);
        propMats["puddle"] = m; return m;
    }
    static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_AlphaClip", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.DisableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
    }
    static Texture2D PbrTex(string p, bool normal, bool srgb)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        if (!ti) { MukSetup.L("PBR_TEX_MISSING " + p); return null; }
        var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != want || ti.sRGBTexture != srgb || ti.maxTextureSize != 2048 || ti.anisoLevel != 8)
        {
            ti.textureType = want; ti.sRGBTexture = srgb; ti.maxTextureSize = 2048; ti.anisoLevel = 8; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
    // URP Lit은 매끄러움을 _MetallicGlossMap 알파에서 읽음 → 거칠기(Rough)를 뒤집어 1024 PNG로(금속 0)
    static Texture2D SmoothTex(string b)
    {
        string outp = b + "_MS.png", src = b + "_Rough.jpg";
        if (!File.Exists(outp) && File.Exists(src))
        {
            var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(src));
            int w = 1024, h = 1024; var o = new Texture2D(w, h, TextureFormat.RGBA32, false); var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = t.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h); byte a = (byte)Mathf.Clamp(Mathf.RoundToInt((1f - c.r) * 255f), 0, 255); px[y * w + x] = new Color32(0, 0, 0, a); }
            o.SetPixels32(px); o.Apply(); File.WriteAllBytes(outp, o.EncodeToPNG());
            Object.DestroyImmediate(t); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(outp);
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(outp);
        if (!ti) return null;
        if (ti.sRGBTexture || ti.alphaSource != TextureImporterAlphaSource.FromInput || ti.maxTextureSize != 1024)
        { ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outp);
    }
    static Texture AtlasTex(string p)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        if (ti && (ti.maxTextureSize != 4096 || ti.textureCompression != TextureImporterCompression.CompressedHQ))
        {
            ti.maxTextureSize = 4096; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        if (!t) MukSetup.L("prop atlas missing " + p);
        return t;
    }
    public static Texture PropTex(string name, Texture src)
    {
        string p = $"{Env}/Korean/Tex/{name}_bc.png";
        if (!File.Exists(p))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t2 = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            t2.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); t2.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(p, t2.EncodeToPNG()); Object.DestroyImmediate(t2);
            AssetDatabase.ImportAsset(p);
            MukSetup.L($"prop tex extracted {name} {src.width}x{src.height}");
        }
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        if (ti && (ti.maxTextureSize != 2048 || ti.textureCompression != TextureImporterCompression.Compressed))
        {
            ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.Compressed; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p) ?? src;
    }

    static readonly Dictionary<Color, Material> neon = new Dictionary<Color, Material>();
    static Material NeonMat(Color c)
    {
        if (neon.TryGetValue(c, out var m)) return m;
        m = MukSetup.Toon($"Assets/Materials/Neon_{ColorUtility.ToHtmlStringRGB(c)}.mat", null, c * 0.4f, null, 0.8f, c * 1.6f, new Color(c.r, c.g, c.b, 0.3f));
        neon[c] = m; return m;
    }

    // Kenney 건물 정면(+Z)이 길 가운데를 보게 회전하고, 안쪽 면을 x = ±6.9에 맞춤
    static GameObject PlaceBuilding(GameObject pf, int sd, float z, float sc, Material mat, Transform parent, out float len)
    {
        var e = (GameObject)PrefabUtility.InstantiatePrefab(pf); e.transform.SetParent(parent, false);
        e.transform.localScale *= sc;
        e.transform.rotation = Quaternion.Euler(0, sd > 0 ? -90 : 90, 0);
        foreach (var r in e.GetComponentsInChildren<Renderer>()) { r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray(); r.shadowCastingMode = ShadowCastingMode.On; }
        var b = MukSetup.Bounds(e);
        len = b.size.z; float depth = b.size.x;
        var want = new Vector3(sd * (6.9f + depth / 2), b.size.y / 2, z - len / 2);
        e.transform.position += want - b.center;
        return e;
    }
    // Tripo 건물: 정면(+Z)이 길을 보게 돌리고, 높이 9~11m, 길 쪽 면을 x=±6.9에 맞춤. 길이(z 방향 폭)를 돌려줌
    static readonly Dictionary<string, float> krH = new Dictionary<string, float> { { "kr_bldg_a", 10.5f }, { "kr_bldg_b", 12f }, { "kr_bldg_c", 7.5f }, { "kr_bldg_d", 10.5f }, { "kr_bldg_e", 7.5f } };
    static bool KrBuilding(string name, int sd, float z, Transform parent, out float len)
    {
        len = 0;
        var go = Prop(name, new Vector3(sd * 9f, 0, z), krH.TryGetValue(name, out var h) ? h : 10f, sd > 0 ? -90 : 90, parent, false);
        if (!go) return false;
        var b = MukSetup.Bounds(go);
        len = b.size.z; float depth = b.size.x;
        go.transform.position += new Vector3(sd * (6.9f + depth / 2) - b.center.x, 0, (z - len / 2) - b.center.z);
        b = MukSetup.Bounds(go);
        var col = new GameObject(name + "_Col"); col.transform.SetParent(parent, false); col.transform.position = b.center;
        col.AddComponent<BoxCollider>().size = b.size;
        return true;
    }

    static void Fit(GameObject e, Vector3 groundCenter, Material mat)
    {
        foreach (var r in e.GetComponentsInChildren<Renderer>()) r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
        var b = MukSetup.Bounds(e);
        e.transform.position += new Vector3(groundCenter.x - b.center.x, -b.min.y, groundCenter.z - b.center.z);
    }

    // ================= 장면 4: 사당 =================
    static void Shrine(out Light glow)
    {
        var g = new GameObject("Shrine").transform; g.SetParent(world, false); g.localPosition = new Vector3(0, 0, -106);
        // v0.7c: Tripo로 만든 사당(기와 지붕·붉은 기둥·금줄·석등 포함). 없으면 예전 도형
        if (Prop("kr_shrine", new Vector3(0, 0, -106.3f), 4.6f, 0, world, true, 6f))
        {
            glow = PLight("ShrineGlow", new Vector3(0, 1.6f, 1.9f), new Color(0.61f, 0.42f, 1f), 10, 0, g);
            ShrineGateAndYard();
            return;
        }
        Box("Base", new Vector3(0, 0.25f, 0), new Vector3(6, 0.5f, 4.4f), mStone, g);
        Box("Step", new Vector3(0, 0.15f, 2.7f), new Vector3(4.4f, 0.3f, 1.2f), mStone, g);
        var h = new GameObject("Hall").transform; h.SetParent(g, false); h.localPosition = new Vector3(0, 0.5f, -0.4f); h.localRotation = Quaternion.Euler(0, 0, 2.3f);
        foreach (var x in new[] { -1.2f, 1.2f }) foreach (var z in new[] { -0.9f, 0.9f }) Cyl("Pillar", new Vector3(x, 1.05f, z), 0.11f, 2.1f, mRed, h);
        Box("Body", new Vector3(0, 1.1f, -0.1f), new Vector3(2.5f, 1.6f, 1.8f), mWood, h);
        var r1 = Box("Roof1", new Vector3(0, 2.45f, 0.55f), new Vector3(3.6f, 0.16f, 1.7f), mTile, h, false); r1.transform.localRotation = Quaternion.Euler(31, 0, 0);
        var r2 = Box("Roof2", new Vector3(0, 2.45f, -0.75f), new Vector3(3.6f, 0.16f, 1.7f), mTile, h, false); r2.transform.localRotation = Quaternion.Euler(-31, 0, 0);
        var rope = Cyl("Rope", new Vector3(0, 2.0f, 0.95f), 0.07f, 2.6f, T("Rope", new Color(0.85f, 0.79f, 0.63f), 1f), h); rope.transform.localRotation = Quaternion.Euler(0, 0, 90);
        var paper = T("Paper", new Color(0.96f, 0.94f, 0.91f), 0.8f);
        for (int k = 0; k < 5; k++) { var sp = Box("Shide", new Vector3(-1 + k * 0.5f, 1.72f, 0.97f), new Vector3(0.16f, 0.42f, 0.02f), paper, h, false); sp.transform.localRotation = Quaternion.Euler(0, 0, k % 2 == 1 ? 14 : -14); }
        Quad("Inner", new Vector3(0, 1.1f, 0.81f), new Vector2(1.6f, 1f), FXMat("Assets/Materials/ShrineInner.mat", false, new Color(0.05f, 0.03f, 0.08f, 1f)), 180, h);
        glow = PLight("ShrineGlow", new Vector3(0, 1.6f, 1.6f), new Color(0.61f, 0.42f, 1f), 10, 0, g);
        ShrineGateAndYard();
    }

    static void ShrineGateAndYard()
    {
        // 도리이 계열 문
        var gate = new GameObject("Gate").transform; gate.SetParent(world, false); gate.localPosition = new Vector3(0, 0, -97.5f);
        // 기둥은 카메라 충돌에서 빼서(레이어 2) 전투 중 카메라가 기둥에 붙지 않게
        bool trGate = Prop("kr_torii", new Vector3(0, 0, -97.5f), 5.6f, 0, world, false);
        foreach (var x in new[] { -2.6f, 2.6f })
        {
            var gp = Cyl("GatePillar", new Vector3(x, 2.5f, 0), 0.2f, 5, mRed, gate, true); gp.layer = 2;
            if (trGate) gp.GetComponent<Renderer>().enabled = false;   // 모델이 있으면 충돌만 남김
        }
        if (!trGate)
        {
            Box("Kasagi", new Vector3(0, 4.8f, 0), new Vector3(6.6f, 0.3f, 0.4f), mRed, gate, false);
            Box("Nuki", new Vector3(0, 4.1f, 0), new Vector3(5.6f, 0.22f, 0.3f), mRed, gate, false);
        }
        // 석등
        foreach (var x in new[] { -3.6f, 3.6f })
        {
            var l = new GameObject("StoneLantern").transform; l.SetParent(world, false); l.localPosition = new Vector3(x, 0, -101);
            if (trGate) { PLight("LanternLight", new Vector3(0, 1.5f, 0), new Color(1f, 0.69f, 0.38f), 6, 1.2f, l); continue; }   // 도형 석등은 빼고 불빛만(사당 모델에 석등 포함)
            Cyl("Base", new Vector3(0, 0.15f, 0), 0.35f, 0.3f, mStone, l, true); Cyl("Shaft", new Vector3(0, 0.8f, 0), 0.12f, 1f, mStone, l);
            Box("Fire", new Vector3(0, 1.5f, 0), new Vector3(0.6f, 0.5f, 0.6f), mStone, l, false);
            Box("FireGlow", new Vector3(0, 1.5f, 0), new Vector3(0.62f, 0.3f, 0.3f), mWarmGlow, l, false);
            PLight("LanternLight", new Vector3(0, 1.5f, 0), new Color(1f, 0.69f, 0.38f), 6, 1.6f, l);
        }
        // 소원 천을 단 나무
        var tree = new GameObject("WishTree").transform; tree.SetParent(world, false); tree.localPosition = new Vector3(-5.6f, 0, -104);
        var bark = T("Bark", new Color(0.16f, 0.13f, 0.10f), 1.2f);
        Cyl("Trunk", new Vector3(0, 2, 0), 0.3f, 4, bark, tree, true);
        var clr = new[] { new Color(0.18f, 0.42f, 1f), new Color(0.89f, 0.28f, 0.24f), new Color(0.95f, 0.79f, 0.41f), Color.white };
        for (int k = 0; k < 14; k++) { var rb = Box("Ribbon", new Vector3((R() - 0.5f) * 1.6f, 2.4f + R() * 1.2f, (R() - 0.5f) * 0.8f), new Vector3(0.08f, 0.7f, 0.02f), T("Ribbon" + (k % 4), clr[k % 4], 0.6f), tree, false); rb.transform.localRotation = Quaternion.Euler(0, 0, (R() - 0.5f) * 57); }
        var leaves = T("Leaves", new Color(0.13f, 0.20f, 0.17f), 1.2f);
        Ball("Crown", new Vector3(0, 4.6f, 0), 1.6f, leaves, tree); Ball("Crown2", new Vector3(0.9f, 4.1f, 0.4f), 1.1f, leaves, tree);
    }

    // ================= 침식점 =================
    static Transform Erosion(out Light light)
    {
        var e = new GameObject("Erosion").transform; e.SetParent(world, false); e.localPosition = new Vector3(0, 0, Game.EZ);
        var tex = ErosionDecal();
        Quad("Decal", new Vector3(0, 0.03f, 0), new Vector2(20, 20), FXMat("Assets/Materials/ErosionDecal.mat", false, Color.white, tex), 0, e).transform.localRotation = Quaternion.Euler(90, 0, 0);
        var crystal = Resources.Load<Material>("Muk/Toon_Crystal") ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Muk/Toon_Crystal.mat");
        var octa = OctaAsset();
        void Crystal(Vector3 p, Vector3 s, Vector3 rot)
        {
            var go = new GameObject("Crystal"); go.transform.SetParent(e, false); go.transform.localPosition = p; go.transform.localScale = s; go.transform.localRotation = Quaternion.Euler(rot);
            go.AddComponent<MeshFilter>().sharedMesh = octa; go.AddComponent<MeshRenderer>().sharedMaterial = crystal;
            // 플레이어는 막고(전투 중 결정 속으로 들어가 화면이 가려지던 문제), 카메라는 통과(레이어 2)
            // v0.7g: 뾰족한 볼록 메시 충돌체 사이에 플레이어가 끼던 문제 → 둥근 캡슐(미끄러져 빠져나감). 팔면체 높이 0~1, 반폭 0.25
            if (s.x > 0.6f) { var cc = go.AddComponent<CapsuleCollider>(); cc.direction = 1; cc.center = new Vector3(0, 0.5f, 0); cc.height = 1f; cc.radius = 0.2f; go.layer = 2; }
        }
        for (int i = 0; i < 40; i++)
        {
            float a = R() * Mathf.PI * 2, r = 5 + R() * 3.6f;
            var p = new Vector3(Mathf.Cos(a) * r * 0.82f, 0, Mathf.Sin(a) * r * 0.7f);
            if (Mathf.Abs(p.x) < 3f) p.x = (p.x >= 0 ? 1 : -1) * (3f + R() * 2);   // 가운데 길은 비워서 오니·플레이어가 가려지지 않게
            // 결정 무리: 굵은 것 하나 + 작은 것 둘 (아트 바이블 05b: 검은 바위 위 육각 결정 무리)
            float big = 0.7f + R() * 0.6f;
            Crystal(p - Vector3.up * 0.15f, new Vector3(big, big * (1.2f + R() * 0.8f), big), new Vector3((R() - 0.5f) * 30, R() * 180, (R() - 0.5f) * 30));
            for (int k = 0; k < 2; k++) { var o = new Vector3((R() - 0.5f) * 1.4f, 0, (R() - 0.5f) * 1.4f); float sm = 0.4f + R() * 0.4f; Crystal(p + o - Vector3.up * 0.1f, new Vector3(sm, sm * (1.2f + R()), sm), new Vector3((R() - 0.5f) * 50, R() * 180, (R() - 0.5f) * 50)); }
            var rock = Ball("Rock", p + Vector3.down * 0.25f, 0.7f + R() * 0.4f, T("ErosionRock", new Color(0.09f, 0.07f, 0.09f), 1f), e); rock.transform.localScale = new Vector3(rock.transform.localScale.x * 1.4f, rock.transform.localScale.y * 0.6f, rock.transform.localScale.z * 1.2f);
        }
        // 덩굴: 벽을 타고 오르는 검붉은 줄기
        var vine = T("Vine", new Color(0.17f, 0.03f, 0.06f), 1f, new Color(0.3f, 0.03f, 0.08f));
        for (int i = 0; i < 16; i++)
        {
            int sd = i % 2 == 0 ? -1 : 1; float y = 0, z = (R() - 0.5f) * 12;
            for (int s = 0; s < 5; s++)
            {
                float ny = y + 1 + R() * 1.4f, nz = z + (R() - 0.5f) * 2.4f;
                var a = new Vector3(sd * 6.5f, y, z); var b = new Vector3(sd * 6.5f, ny, nz);
                var seg = Cyl("Vine", (a + b) / 2, 0.07f + R() * 0.05f, Vector3.Distance(a, b), vine, e);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                y = ny; z = nz;
            }
        }
        light = PLight("ErosionLight", new Vector3(0, 3, Game.EZ), new Color(1f, 0.23f, 0.28f), 26, 0);
        return e;
    }

    static Texture2D ErosionDecal()
    {
        string p = $"{Env}/erosion_decal.png";
        int n = 512; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = x / (float)n - 0.5f, v = y / (float)n - 0.5f; float r = Mathf.Sqrt(u * u + v * v) * 2;
                float f = 0, amp = 0.5f, fr = 6; for (int o = 0; o < 5; o++) { f += amp * Mathf.PerlinNoise(u * fr + 13.1f, v * fr + 7.7f); fr *= 2.03f; amp *= 0.5f; }
                float veins = Mathf.Clamp01(1 - Mathf.Abs(f - 0.5f) / 0.035f);
                float edge = Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - r) / (0.45f - 0.15f * f)));
                var bc = Color.Lerp(new Color(0.07f, 0.01f, 0.03f), new Color(0.32f, 0.03f, 0.12f), f);
                var c = bc + new Color(1.0f, 0.15f, 0.25f) * veins * 0.85f;
                c.a = edge * 0.92f;
                t.SetPixel(x, y, c);
            }
        t.Apply();
        Directory.CreateDirectory(Env);
        File.WriteAllBytes(p, t.EncodeToPNG());
        AssetDatabase.ImportAsset(p);
        var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static Mesh OctaAsset()
    {
        string p = $"{Env}/octa.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
        if (m) return m;
        m = new Mesh { name = "octa" };
        var v = new[] { Vector3.up, Vector3.forward * 0.5f, Vector3.right * 0.5f, Vector3.back * 0.5f, Vector3.left * 0.5f, Vector3.down };
        var tri = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4 };
        var vv = new Vector3[tri.Length]; var tt = new int[tri.Length];
        for (int i = 0; i < tri.Length; i++) { vv[i] = v[tri[i]] * 0.5f + Vector3.up * 0.5f; tt[i] = i; }
        m.vertices = vv; m.triangles = tt; m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, p);
        return m;
    }
}
