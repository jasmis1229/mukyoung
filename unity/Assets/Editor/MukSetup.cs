using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 배치 모드에서 한 번에: URP 설정 → 모델 임포트 → 툰 머티리얼 → 애니메이터 → 프롤로그 씬(MukWorld) → (선택) 빌드
public static class MukSetup
{
    public const string Root = "Assets/Characters";
    public static void L(string s) => Debug.Log("SETUP_ " + s);

    public static void Run() { Guard(() => { DoSetup(); EditorApplication.Exit(0); }); }
    public static void RunAndBuild() { Guard(() => { DoSetup(); DoBuild(); }); }
    public static void Build() { Guard(DoBuild); }
    public static void SetupForWeb() => DoSetup();   // 웹 빌드 전에 씬만 다시 만들기(MukWebBuild에서 호출)

    static void Guard(Action a)
    {
        try { a(); }
        catch (Exception e) { Debug.LogError("SETUP_FAIL " + e); EditorApplication.Exit(3); }
    }

    static void DoSetup()
    {
        SetupURP();
        SetupTextures();
        SetupAudio();
        foreach (var n in new[] { "Hero", "PossBody", "Oni" }) SetupModel(n, true);
        if (File.Exists($"{Root}/Granny/Granny.fbx")) SetupModel("Granny", true);
        if (File.Exists($"{Root}/PossFull/PossFull.fbx")) SetupModel("PossFull", true);
        foreach (var n in new[] { "Harin", "Clerk", "Merchant" }) if (File.Exists($"{Root}/{n}/{n}.fbx")) SetupModel(n, true);   // v0.9c 동료·거점 NPC(Tripo, Mixamo 뼈대)
        if (File.Exists($"{Root}/HeroFull/HeroFull.fbx")) SetupModel("HeroFull", true);   // 바인드 자세로 다시 내보낸 주인공(리타겟용)
        foreach (var n in new[] { "UAL1", "UAL2" }) if (File.Exists($"{Root}/{n}/{n}.fbx")) SetupModel(n, true);
        foreach (var n in MxNames) if (File.Exists($"{Root}/{n}/{n}.fbx")) SetupModel(n, true);   // v0.9f Mixamo 동작(뼈대만, 애니메이션 전용)
        if (File.Exists($"{Root}/PossBeam/PossBeam.fbx")) SetupModel("PossBeam", true);   // v0.7f 묵영파 발사 동작(Blender에서 직접 만든 것, 애니메이션 전용)   // Quaternius 범용 애니메이션(CC0)
        foreach (var n in new[] { "Wolf", "MukSmall" }) SetupModel(n, false);
        if (File.Exists($"{Root}/Bulgasari/Bulgasari.fbx")) SetupModel("Bulgasari", false);   // v0.9d 본체(Tripo 4족)
        MukWorld.Build();
        MukRegion.Build();   // v0.8b: 오픈월드 '동래 해안' 그레이박스(뿌리 씬 + 칸 36개)
    }

    // v0.11: 화면 공간 그늘(SSAO) — 벽과 땅이 만나는 곳, 간판 밑, 골목 안이 어두워져야 물건이 땅에 '붙어' 보임
    // URP 버전마다 클래스가 공개/비공개라 이름으로 찾음. 설정 필드 이름이 없으면 로그(noprop)만 남김
    static void AddSSAO()
    {
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/MukURP_Renderer.asset");
        if (!rd) { L("SSAO no renderer data"); return; }
        var t = typeof(UniversalRendererData).Assembly.GetTypes().FirstOrDefault(x => x.Name == "ScreenSpaceAmbientOcclusion" && typeof(ScriptableRendererFeature).IsAssignableFrom(x));
        if (t == null) { L("SSAO type missing"); return; }
        var f = rd.rendererFeatures.FirstOrDefault(x => x && x.GetType() == t);
        if (!f)
        {
            f = (ScriptableRendererFeature)ScriptableObject.CreateInstance(t); f.name = "SSAO";
            AssetDatabase.AddObjectToAsset(f, rd); rd.rendererFeatures.Add(f);
            var sr = new SerializedObject(rd); var map = sr.FindProperty("m_RendererFeatureMap");
            if (map != null) { map.arraySize = rd.rendererFeatures.Count; long id; AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out id); map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id; sr.ApplyModifiedPropertiesWithoutUndo(); }
        }
        var so = new SerializedObject(f);
        void Fl(string n, float v) { var p = so.FindProperty("m_Settings." + n); if (p != null) p.floatValue = v; else L("noprop ssao " + n); }
        void En(string n, int v) { var p = so.FindProperty("m_Settings." + n); if (p != null) p.enumValueIndex = v; else L("noprop ssao " + n); }
        void Bo(string n, bool v) { var p = so.FindProperty("m_Settings." + n); if (p != null) p.boolValue = v; else L("noprop ssao " + n); }
        Fl("Intensity", 1.6f); Fl("Radius", 0.45f); Fl("DirectLightingStrength", 0.35f); Fl("Falloff", 60f);
        En("Source", 0);   // 깊이만(툰 셰이더에는 DepthNormals 패스가 없음)
        En("NormalSamples", 2); Bo("Downsample", false); Bo("AfterOpaque", false);
        so.ApplyModifiedPropertiesWithoutUndo(); f.SetActive(true);
        EditorUtility.SetDirty(rd); EditorUtility.SetDirty(f);
        L($"SSAO ok features={rd.rendererFeatures.Count}");
    }

    // ---------- URP ----------
    static void SetupURP()
    {
        Directory.CreateDirectory("Assets/Settings");
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/MukURP.asset");
        if (rp == null)
        {
            var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rd, "Assets/Settings/MukURP_Renderer.asset");
            var ppd = AssetDatabase.FindAssets("t:PostProcessData").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (ppd != null)
            {
                var so = new SerializedObject(rd); var p = so.FindProperty("postProcessData");
                if (p != null) { p.objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ppd); so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            rp = UniversalRenderPipelineAsset.Create(rd);
            AssetDatabase.CreateAsset(rp, "Assets/Settings/MukURP.asset");
        }
        rp.shadowDistance = 45f;
        rp.msaaSampleCount = 4;
        EditorUtility.SetDirty(rp);
        var so2 = new SerializedObject(rp);
        void SetInt(string prop, int v) { var p = so2.FindProperty(prop); if (p != null) p.intValue = v; else L("noprop " + prop); }
        void SetBool(string prop, bool v) { var p = so2.FindProperty(prop); if (p != null) p.boolValue = v; else L("noprop " + prop); }
        SetInt("m_MainLightShadowmapResolution", 4096);
        SetInt("m_ShadowCascadeCount", 4);
        SetBool("m_SoftShadowsSupported", true);
        // 가로등·침식 빛이 툰 셰이더에 픽셀 단위로 들어오게
        SetInt("m_AdditionalLightsRenderingMode", 1);
        SetInt("m_AdditionalLightsPerObjectLimit", 8);
        SetBool("m_SupportsHDR", true);
        so2.ApplyModifiedPropertiesWithoutUndo();
        AddSSAO();
        GraphicsSettings.defaultRenderPipeline = rp;
        int cur = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; QualitySettings.realtimeReflectionProbes = true; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; }   // v0.11 반사 프로브·비스듬한 길 텍스처 선명하게
        QualitySettings.SetQualityLevel(cur, false);

        // 예전에 '항상 포함' 목록에 넣었던 셰이더를 뺀다: GUI/Text Shader(내장)를 넣으면 빌드가
        // unity_builtin_extra 쓰기에서 실패함(m_LockCount 단언). 우리 셰이더는 Resources 머티리얼로 포함됨.
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
        if (gs != null)
        {
            var so = new SerializedObject(gs); var arr = so.FindProperty("m_AlwaysIncludedShaders");
            for (int i = arr.arraySize - 1; i >= 0; i--)
            {
                var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null && (sh.name == "GUI/Text Shader" || sh.name.StartsWith("Muk/")))
                {
                    arr.GetArrayElementAtIndex(i).objectReferenceValue = null; arr.DeleteArrayElementAtIndex(i); L("always-include removed " + sh.name);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
        L("URP ok " + (GraphicsSettings.defaultRenderPipeline != null) + " toon=" + (Shader.Find("Muk/Toon") != null) + " fx=" + (Shader.Find("Muk/FX") != null) + " text=" + (Shader.Find("Muk/Text") != null));
    }

    // ---------- 텍스처 ----------
    static void SetupTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) continue;
            bool normal = path.Contains("_Normal");
            bool data = path.Contains("_Metallic") || path.Contains("_Roughness");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !(normal || data);
            ti.maxTextureSize = path.Contains("_Head_") ? 4096 : 2048;
            ti.SaveAndReimport();
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI", "Assets/Resources/UI" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) continue;
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = false; ti.maxTextureSize = 2048; ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = path.Contains("/Resources/UI/") ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }
        L("textures ok");
    }

    // ---------- 소리 (v0.7: CC0 음원) ----------
    // 효과음: 짧으니 메모리에 풀어 둔다(지연 없음). 배경음·환경음: 길어서 스트리밍(메모리 절약).
    static void SetupAudio()
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/Audio" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ai = AssetImporter.GetAtPath(path) as AudioImporter; if (ai == null) continue;
            var name = Path.GetFileNameWithoutExtension(path);
            bool longClip = name.StartsWith("bgm_") || name.StartsWith("amb_") || name == "siren";
            var s = ai.defaultSampleSettings;
            if (longClip) { s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f; }
            else { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.ADPCM; }
            ai.defaultSampleSettings = s; ai.forceToMono = !longClip; ai.loadInBackground = longClip;
            ai.SaveAndReimport(); n++;
        }
        L("audio ok " + n);
    }

    // ---------- 툰 머티리얼 ----------
    public static Material Toon(string path, Texture tex, Color baseCol, Color? shade = null, float outline = 2.2f, Color? emission = null, Color? rim = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("Muk/Toon");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex); // 없으면 셰이더 기본값(white). 런타임 whiteTexture를 에셋에 넣으면 빌드가 unity_builtin_extra 쓰기에서 실패함
        m.SetColor("_BaseColor", baseCol);
        var s = shade ?? new Color(0.66f, 0.62f, 0.76f);
        m.SetColor("_ShadeColor", s);
        m.SetColor("_ShadeColor2", new Color(s.r * 0.66f, s.g * 0.64f, s.b * 0.74f));
        m.SetFloat("_OutlinePx", outline);
        m.SetColor("_EmissionColor", emission ?? Color.black);
        m.SetColor("_RimColor", rim ?? new Color(0.55f, 0.75f, 1f, 0.25f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MakeMat(string n)
    {
        string dir = $"{Root}/{n}";
        var bc = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Textures/{n}_BaseColor.png");
        // 캐릭터: 외곽선 2.2px, 그림자는 보랏빛이 도는 차분한 색 (아트 바이블: 셀 2~3단)
        if (n == "PossBody" || n == "PossFull")   // 어두운 갑주가 밤 골목에 묻혀서: 밝기 올리고 청록 림(아트 바이블: 먹 검정 + 청록 빛)
            return Toon($"{dir}/{n}_Mat.mat", bc, new Color(1.45f, 1.45f, 1.5f), new Color(0.72f, 0.72f, 0.82f), 2.2f, new Color(0.02f, 0.06f, 0.06f), new Color(0.3f, 1f, 0.9f, 0.7f));
        if (n == "Wolf") return Toon($"{dir}/{n}_Mat.mat", bc, new Color(1.2f, 1.15f, 1.15f), null, 1.8f, null, new Color(1f, 0.35f, 0.35f, 0.35f));
        if (n == "Bulgasari") return Toon($"{dir}/{n}_Mat.mat", bc, new Color(1.15f, 1.05f, 1.0f), new Color(0.66f, 0.55f, 0.52f), 2.4f, null, new Color(1f, 0.45f, 0.25f, 0.35f));   // v0.9d: 털이 그늘에서 회녹색으로 보여 따뜻한 그늘·주황 림
        if (n == "Oni") return Toon($"{dir}/{n}_Mat.mat", bc, new Color(1.15f, 1.1f, 1.1f), null, 2.4f, null, new Color(1f, 0.3f, 0.3f, 0.4f));
        // v0.7b: 외곽선 2.2px → 1.5px (굵은 검은 테두리가 캐릭터를 배경에서 '오려 붙인' 듯 떠 보이게 했음)
        return Toon($"{dir}/{n}_Mat.mat", bc, Color.white, null, n == "MukSmall" ? 1.6f : 1.5f);
    }

    // ---------- 모델 ----------
    static readonly string[] LoopWords = { "idle", "run", "walk", "swagger", "loop" };

    static void SetupModel(string n, bool humanoid)
    {
        string path = $"{Root}/{n}/{n}.fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        if (mi == null) throw new Exception("no importer " + path);
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.animationType = humanoid ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.SaveAndReimport();

        if (humanoid)
        {
            var av0 = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if ((av0 == null || !av0.isHuman) && !n.StartsWith("UAL")) FixHeadless(n, path, mi);
        }

        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            string low = c.name.ToLowerInvariant();
            c.loopTime = LoopWords.Any(w => low.Contains(w));
            c.loopPose = c.loopTime;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;
            c.lockRootHeightY = true; c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
            if (n.StartsWith("UAL")) c.rotationOffset = 180f;   // 기준 자세를 180° 돌려 놓은 만큼 몸 방향을 되돌림(EnforceTPose 참고)
        }
        mi.clipAnimations = clips;
        mi.SaveAndReimport();

        if (humanoid) EnforceTPose(n, path, mi);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        L($"model {n} clips=[{string.Join(",", Clips(n).Select(c => c.name))}] avatar={(avatar ? (avatar.isHuman ? "human" : "generic") : "none")} valid={(avatar && avatar.isValid)}");
        if (n.StartsWith("UAL") || n == "PossBeam" || n.StartsWith("Mx")) return;   // 애니메이션 전용
        MakeMat(n);
        if (n == "Hero" || n == "HeroFull") MakeHeadMat(n);
        if (n == "PossFull")   // 해태 가면 머리: 몸과 같은 밝기 + 청록 림(눈·문양이 살짝 빛나게)
        {
            var ht = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/{n}/Textures/{n}_Head_BaseColor.png");
            // v0.7c: Tripo로 텍스처를 다시 입힘(회백색 해태 가면 + 남색 갈기 + 청록 끝) → 밝기 보정 거의 없이
            Toon($"{Root}/{n}/{n}_Head_Mat.mat", ht, new Color(1.08f, 1.08f, 1.12f), new Color(0.66f, 0.68f, 0.8f), 2.0f, new Color(0.02f, 0.05f, 0.06f), new Color(0.3f, 1f, 0.9f, 0.5f));
            // v0.7b: 가면·뿔은 텍스처가 거의 검정이라(평균 밝기 10%) 텍스처 없이 청동빛 단색 + 툰 음영으로(콘셉트: 청동 해태 가면)
            Toon($"{Root}/{n}/{n}_Mask_Mat.mat", null, new Color(0.86f, 0.72f, 0.5f), new Color(0.55f, 0.5f, 0.55f), 2.0f, new Color(0.03f, 0.02f, 0.0f), new Color(0.3f, 1f, 0.9f, 0.5f));
        }
    }

    static Material MakeHeadMat(string n)
    {
        string dir = $"{Root}/{n}";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/Textures/{n}_Head_BaseColor.png");
        if (tex == null) { L("head tex missing"); return null; }
        // 얼굴은 그림자를 단순하게(아트 바이블 7장): 그림자 색을 밝게, 2단만
        var m = Toon($"{dir}/{n}_Head_Mat.mat", tex, Color.white, new Color(0.84f, 0.78f, 0.84f), 1.4f);
        m.SetFloat("_Step1", -0.2f);
        L($"head mat {tex.width}x{tex.height}");
        return m;
    }

    static void FixHeadless(string n, string path, ModelImporter mi)
    {
        var heroMi = (ModelImporter)AssetImporter.GetAtPath($"{Root}/Hero/Hero.fbx");
        var heroHuman = heroMi.humanDescription.human;
        mi.animationType = ModelImporterAnimationType.Generic; mi.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var all = model.GetComponentsInChildren<Transform>(true);
        var names = new HashSet<string>(all.Select(t => t.name));
        var human = heroHuman.Where(h => names.Contains(h.boneName)).ToList();
        if (!human.Any(h => h.humanName == "Head"))
        {
            var neck = human.FirstOrDefault(h => h.humanName == "Neck");
            string headBone = null;
            if (!string.IsNullOrEmpty(neck.boneName))
            {
                var nt = all.First(t => t.name == neck.boneName);
                var deeper = nt.GetComponentsInChildren<Transform>().FirstOrDefault(t => t != nt);
                headBone = deeper ? deeper.name : nt.name;
                if (headBone == nt.name) human.Remove(neck);
            }
            if (headBone == null) throw new Exception("headless: no neck bone");
            var hb = new HumanBone { humanName = "Head", boneName = headBone }; hb.limit.useDefaultValues = true;
            human.Add(hb);
            L($"headless Head->{headBone} mapped={human.Count}");
        }
        var skel = all.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
        var hd = heroMi.humanDescription; hd.human = human.ToArray(); hd.skeleton = skel;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.humanDescription = hd;
        mi.SaveAndReimport();
    }

    // v0.7: Tripo 캐릭터는 A자세(팔 45° 아래)로 묶여 있고 Quaternius 애니메이션은 T자세라,
    // 그대로 옮기면 팔이 45° 들려서 손이 얼굴로 올라간다. 유니티 '자세 → T자세 강제'와 같은 일을 코드로 한다:
    // 아바타의 기준 자세(skeleton)에서 위팔·아래팔을 수평으로 펴서 다시 가져온다.
    static void EnforceTPose(string n, string path, ModelImporter mi)
    {
        var hd = mi.humanDescription;
        if (hd.human == null || hd.human.Length == 0) { L($"tpose {n} skip(no human)"); return; }
        string B(string h) => hd.human.FirstOrDefault(x => x.humanName == h).boneName;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var inst = (GameObject)UnityEngine.Object.Instantiate(prefab);
        try
        {
            var all = inst.GetComponentsInChildren<Transform>(true);
            // 프리팹 기본 자세가 바인드 자세가 아닐 수 있다(Hero.fbx는 첫 애니메이션 프레임으로 들어옴).
            // 스킨의 bindposes로 진짜 바인드 자세를 복원한 뒤 팔을 편다 → 몇 번을 돌려도 같은 결과.
            var bindW = new Dictionary<Transform, Matrix4x4>();
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bp = smr.sharedMesh ? smr.sharedMesh.bindposes : null; if (bp == null) continue;
                for (int i = 0; i < smr.bones.Length && i < bp.Length; i++)
                    if (smr.bones[i] && !bindW.ContainsKey(smr.bones[i])) bindW[smr.bones[i]] = smr.transform.localToWorldMatrix * bp[i].inverse;
            }
            int Depth(Transform t) { int d = 0; while (t.parent) { d++; t = t.parent; } return d; }
            foreach (var kv in bindW.OrderBy(k => Depth(k.Key)))
            {
                var m = kv.Value;
                kv.Key.SetPositionAndRotation(m.GetColumn(3), Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)));
            }
            Transform T(string h) { var b = B(h); return string.IsNullOrEmpty(b) ? null : all.FirstOrDefault(t => t.name == b); }
            // 캐릭터 기준 좌우: 엉덩이에서 본 왼/오른 위팔 위치 차이로 '오른쪽' 방향을 구한다(모델 축이 제각각이어서)
            var lu = T("LeftUpperArm"); var ru = T("RightUpperArm");
            if (!lu || !ru) { L($"tpose {n} skip(no arms)"); return; }
            Vector3 right = ru.position - lu.position; right.y = 0; right.Normalize();
            // 유니티 휴머노이드는 기준 자세에서 +Z를 바라봐야 한다. Quaternius 리그는 -Z를 봐서
            // 팔 '내림/올림' 근육이 뒤집혔다(걷는데 팔이 위로). 뼈 최상단을 180° 돌려 +Z로 맞춘다.
            if (right.x < -0.5f)
            {
                var hips = T("Hips"); var top = hips; while (top && top.parent && top.parent != inst.transform) top = top.parent;
                if (top) { top.RotateAround(inst.transform.position, Vector3.up, 180f); L($"tpose {n} turned 180 ({top.name})"); }
                right = ru.position - lu.position; right.y = 0; right.Normalize();
            }
            var ll = T("LeftLowerArm"); var lh = T("LeftHand"); var ls = T("LeftShoulder");
            L($"tpose {n} map sh={B("LeftShoulder")} up={B("LeftUpperArm")} lo={B("LeftLowerArm")} hand={B("LeftHand")} right={right} upPos={lu.position} loPos={(ll ? ll.position : Vector3.zero)} handPos={(lh ? lh.position : Vector3.zero)} rootRot={inst.transform.rotation.eulerAngles} skel0={hd.skeleton?.Length}");
            float before = 0, after = 0;
            foreach (var (side, dir) in new[] { ("Left", -right), ("Right", right) })
            {
                var up = T(side + "UpperArm"); var lo = T(side + "LowerArm"); var hand = T(side + "Hand");
                if (!up || !lo || !hand) continue;
                before += Vector3.Angle(lo.position - up.position, dir);
                up.rotation = Quaternion.FromToRotation(lo.position - up.position, dir) * up.rotation;
                lo.rotation = Quaternion.FromToRotation(hand.position - lo.position, dir) * lo.rotation;
                after += Vector3.Angle(lo.position - up.position, dir);
            }
            // v0.7b: 척추·목이 앞으로 숙여 있거나 다리가 벌어진 바인드 자세면, 그 자세가 '바로 선 자세'로 기준이 되어
            // 모든 동작이 앞으로 쏠리고 엉거주춤해진다(대기 자세가 전투 태세처럼 보인 원인). 척추는 위로, 다리는 아래로 곧게 편다.
            float lean = 0, legs = 0;
            void Align(string a, string b, Vector3 dir, ref float acc)
            {
                var ta = T(a); var tb = T(b); if (!ta || !tb) return;
                var cur = tb.position - ta.position; if (cur.sqrMagnitude < 1e-8f) return;
                acc += Vector3.Angle(cur, dir);
                ta.rotation = Quaternion.FromToRotation(cur, dir) * ta.rotation;
            }
            string[] spine = { "Hips", "Spine", "Chest", "UpperChest", "Neck", "Head" };
            var chain = spine.Where(x => T(x)).ToArray();
            for (int i = 1; i < chain.Length - 1; i++) Align(chain[i], chain[i + 1], Vector3.up, ref lean);
            foreach (var sd in new[] { "Left", "Right" })
            {
                Align(sd + "UpperLeg", sd + "LowerLeg", Vector3.down, ref legs);
                Align(sd + "LowerLeg", sd + "Foot", Vector3.down, ref legs);
            }
            L($"tpose {n} straighten spine {lean:F0}deg legs {legs:F0}deg");
            var root = inst.transform;
            hd.skeleton = all.Select(t => new SkeletonBone { name = t == root ? prefab.name : t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
            mi.humanDescription = hd; mi.SaveAndReimport();
            L($"tpose {n} arm angle {before / 2:F0}deg -> {after / 2:F0}deg");
        }
        finally { UnityEngine.Object.DestroyImmediate(inst); }
    }

    public static List<AnimationClip> Clips(string n) =>
        AssetDatabase.LoadAllAssetsAtPath($"{Root}/{n}/{n}.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();

    // Quaternius 범용 애니메이션에서 정확한 이름(예: "Idle_Loop")으로 찾는다. 아바타가 휴머노이드로 안 잡혔으면 null(→ 예전 클립 사용)
    public static AnimationClip Ual(string clip)
    {
        foreach (var n in new[] { "UAL1", "UAL2" })
        {
            string path = $"{Root}/{n}/{n}.fbx";
            var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (!av || !av.isHuman || !av.isValid) continue;
            var c = Clips(n).FirstOrDefault(x => x.name.Equals(clip, StringComparison.OrdinalIgnoreCase) || x.name.EndsWith("|" + clip, StringComparison.OrdinalIgnoreCase));
            if (c) { L($"ual {clip} <- {n}:{c.name} {c.length:F2}s"); return c; }
        }
        L($"ual {clip} missing"); return null;
    }

    public static readonly string[] MxNames = { "MxJab", "MxHook", "MxKick", "MxSpin", "MxUlt" };
    // v0.9f Mixamo 동작 하나(파일마다 클립 1개). 아바타가 휴머노이드로 안 잡혔으면 null → 예전 클립
    public static AnimationClip Mx(string n)
    {
        string path = $"{Root}/{n}/{n}.fbx";
        var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (!av || !av.isHuman || !av.isValid) { L($"mx {n} missing/not human"); return null; }
        var c = Clips(n).FirstOrDefault(); L($"mx {n} <- {(c ? c.name + " " + c.length.ToString("F2") + "s" : "none")}"); return c;
    }

    public static AnimationClip Find(string n, string word) =>
        Clips(n).FirstOrDefault(c => c.name.ToLowerInvariant().Contains(word));

    // ---------- 애니메이터 ----------
    // states: (상태 이름, 클립, 좌우 반전)
    public static AnimatorController MakeController(string name, string locoName, AnimationClip idle, AnimationClip walk, AnimationClip run, params (string st, AnimationClip clip, bool mirror)[] states)
    {
        Directory.CreateDirectory("Assets/Animators");
        string p = $"Assets/Animators/{name}.controller";
        AssetDatabase.DeleteAsset(p);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(p);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter(new AnimatorControllerParameter { name = "ASpd", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        var sm = ac.layers[0].stateMachine;
        var loco = ac.CreateBlendTreeInController(locoName, out BlendTree tree, 0);
        tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
        if (idle) tree.AddChild(idle, 0f);
        if (walk) tree.AddChild(walk, 2.2f);
        if (run) tree.AddChild(run, 5.5f);
        sm.defaultState = loco;
        foreach (var (st, clip, mirror) in states)
        {
            if (!clip) { L($"ctrl {name} missing clip for {st}"); continue; }
            var s = sm.AddState(st); s.motion = clip; s.mirror = mirror;
            s.speedParameter = "ASpd"; s.speedParameterActive = true;
        }
        EditorUtility.SetDirty(ac);
        return ac;
    }

    public static AnimatorController SingleClip(string name, AnimationClip clip)
    {
        Directory.CreateDirectory("Assets/Animators");
        string p = $"Assets/Animators/{name}.controller";
        AssetDatabase.DeleteAsset(p);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(p);
        var st = ac.layers[0].stateMachine.AddState("Loop"); st.motion = clip;
        return ac;
    }

    // ---------- 캐릭터 배치 ----------
    public static GameObject Spawn(string n, Transform parent, float height, RuntimeAnimatorController ctrl)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{n}/{n}.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = n;
        if (parent) go.transform.SetParent(parent, false);
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/{n}/{n}_Mat.mat");
        var headMat = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/{n}/{n}_Head_Mat.mat");
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            if (headMat && r is SkinnedMeshRenderer sk && sk.sharedMesh && sk.sharedMesh.subMeshCount > 1)
            {
                int hi = 0; float best = float.MaxValue;
                for (int i = 0; i < sk.sharedMesh.subMeshCount; i++) { float sz = sk.sharedMesh.GetSubMesh(i).bounds.size.magnitude; if (sz < best) { best = sz; hi = i; } }
                var ms = sk.sharedMaterials; ms[hi] = headMat; sk.sharedMaterials = ms;
                L($"spawn {n} head submesh={hi}/{sk.sharedMesh.subMeshCount}");
            }
            r.shadowCastingMode = ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }
        float h = Bounds(go).size.y;
        if (h > 1e-4f) go.transform.localScale *= height / h;
        var b = Bounds(go);
        go.transform.position += Vector3.up * (go.transform.parent ? go.transform.parent.position.y : 0f) - Vector3.up * b.min.y;
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        SetLayer(go, 2);
        L($"spawn {n} rawH={h:F3} scale={go.transform.localScale.x:F3}");
        return go;
    }

    public static void SetLayer(GameObject go, int layer) { foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

    public static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    public static void AttachHead(GameObject body, float bodyH)
    {
        var headPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/PossHead/PossHead.glb");
        var anim = body.GetComponent<Animator>();
        var bone = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
        if (headPrefab == null || bone == null) { L($"head skip prefab={headPrefab != null} bone={bone != null}"); return; }
        var head = (GameObject)PrefabUtility.InstantiatePrefab(headPrefab);
        head.name = "PossHead";
        foreach (var r in head.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            var src = r.sharedMaterial;
            Texture bc = null;
            if (src) foreach (var p in src.GetTexturePropertyNames())
            {
                var t = src.GetTexture(p); if (!t) continue;
                var lp = p.ToLowerInvariant();
                if (lp.Contains("basecolor") || lp.Contains("maintex")) bc = bc ? bc : t;
            }
            // 빙의 머리(해태 가면): 청록 눈·문양이 살짝 빛나게 림을 청록으로
            var m = Toon($"{Root}/PossHead/PossHead_Mat.mat", bc, Color.white, null, 2.0f, null, new Color(0.3f, 0.95f, 0.86f, 0.45f));
            r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
        }
        const float band = 0.55f;
        var hb = Bounds(head);
        float s = (bodyH * 0.20f) / Mathf.Max(hb.size.y * band, 1e-4f);
        head.transform.localScale *= s;
        var verts = new List<Vector3>();
        foreach (var mf in head.GetComponentsInChildren<MeshFilter>())
            foreach (var v in mf.sharedMesh.vertices) verts.Add(mf.transform.TransformPoint(v));
        float top = verts.Max(v => v.y), h = top - verts.Min(v => v.y);
        var face = verts.Where(v => v.y > top - h * band).ToList();
        Vector3 fc = new Vector3(face.Average(v => v.x), face.Min(v => v.y), face.Average(v => v.z));
        Vector3 want = new Vector3(bone.position.x, bone.position.y - bodyH * 0.01f, bone.position.z) + body.transform.forward * (bodyH * 0.02f);
        head.transform.position += want - fc;
        head.transform.SetParent(bone, true);
        SetLayer(head, 2);
        L($"head attached s={s:F3}");
    }

    // ---------- 빌드 ----------
    static void DoBuild()
    {
        PlayerSettings.productName = "Mukyoung";
        PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;   // v0.7i: 웹판과 같게 시작 로고 끔(로고 그림이 빌드에 남지 않게 둘 다)
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Prologue.unity" }.Concat(File.Exists(MukRegion.RootScene) ? MukRegion.AllScenes() : Enumerable.Empty<string>()).ToArray(),   // v0.8b: 오픈월드 씬(윈도우판만, 웹판은 프롤로그 고정)
            locationPathName = "Build/Mukyoung.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"BUILD_{rep.summary.result} errors={rep.summary.totalErrors} size={rep.summary.totalSize / 1048576}MB time={rep.summary.totalTime}");
        EditorApplication.Exit(rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 4);
    }
}
