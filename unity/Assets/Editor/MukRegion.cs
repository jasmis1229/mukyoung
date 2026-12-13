using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// v0.8b: 오픈월드 첫 지역 '동래 해안' 그레이박스 생성(설계: 프로젝트 문서 "오픈월드 설계 (v0.8~)").
// 1.536km × 1.536km = 256m 칸 6×6. 원점 = 지역 중심(끝까지 768m — 좌표 떨림 걱정 없는 범위).
// 지형 높이는 H(x,z) 한 함수에서 나옴(같은 입력 → 같은 결과, 칸 경계가 저절로 맞음).
// 바다는 동·남쪽. 구역: 전진기지 / 해운대 해변 / 수영강 하구 / 이기대 절벽 / 부산항 창고 지대 / 산복도로 마을 / 침식 구역.
// 씬: World_Dongnae(뿌리: 플레이어·카메라·시스템·하늘·바다·먼 경치·이음문 위치) + T_Dongnae_x_z(지형 + 그 칸의 물체) 36개.
public static class MukRegion
{
    public const string RootScene = "Assets/Scenes/World_Dongnae.unity";
    const string SceneDir = "Assets/Scenes/Dongnae", Dir = "Assets/World/Dongnae";
    public const int NX = 6, NZ = 6; public const float TILE = 256f, X0 = -768f, Z0 = -768f;
    const int HRES = 129, ARES = 128;               // 칸당 높이맵 129(2m 간격), 색칠 맵 128
    const float YMIN = -20f, YSIZE = 240f;          // 지형 높이 범위 -20 ~ 220m
    public static string TileName(int x, int z) => $"T_Dongnae_{x}_{z}";
    public static IEnumerable<string> AllScenes() { yield return RootScene; for (int z = 0; z < NZ; z++) for (int x = 0; x < NX; x++) yield return $"{SceneDir}/{TileName(x, z)}.unity"; }

    // ================= 지형 높이 =================
    static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static float Fbm(float x, float z)
    {
        float s = 0, a = 1, f = 1 / 220f;
        for (int i = 0; i < 4; i++) { s += (Mathf.PerlinNoise(x * f + 31.7f, z * f + 11.3f) - 0.5f) * a; a *= 0.5f; f *= 2.03f; }
        return s;   // 대략 -0.9 ~ 0.9
    }
    static float SegDist(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return Vector2.Distance(p, a + ab * t); }
    // 수영강: 북쪽 산에서 남동쪽 바다로
    public static readonly Vector2[] River = { new Vector2(-60, 1500), new Vector2(40, 790), new Vector2(90, 520), new Vector2(170, 300), new Vector2(250, 120), new Vector2(360, 20) };
    public static float RiverDist(float x, float z) { var p = new Vector2(x, z); float d = 1e9f; for (int i = 0; i + 1 < River.Length; i++) d = Mathf.Min(d, SegDist(p, River[i], River[i + 1])); return d; }

    // 해안선까지 거리(+ 육지, - 바다): 동해안과 남해안 중 가까운 쪽
    public static float Coast(float x, float z)
    {
        float east = (335 + 45 * Mathf.Sin(z / 170f) + 25 * Mathf.Sin(z / 61f + 1.3f)) - x;
        east -= 40 * SS(80, 200, z) * (1 - SS(380, 480, z));                     // 해운대 쪽으로 해안이 조금 들어감
        float south = z - (-430 + 35 * Mathf.Sin(x / 140f + 0.7f) + 20 * Mathf.Sin(x / 53f));
        return Mathf.Min(east, south);
    }

    public static readonly Vector2 BaseC = new Vector2(-120, 40), VillageC = new Vector2(-430, 400), ErosionC = new Vector2(-80, 590);
    public static float H(float x, float z)
    {
        float d = Coast(x, z), n = Fbm(x, z);
        if (d < 0) return Mathf.Max(-18f, -1.2f + d * 0.10f + n * 1.5f);          // 바다 바닥
        var p = new Vector2(x, z);
        float h = 1.0f + Mathf.Min(d, 400) * 0.035f + n * 5f * SS(0, 80, d);      // 해안에서 내륙으로 완만히
        // 산복도로 마을: 북서 언덕, 6m 계단식(평지 30% + 경사 70%)
        float hv = Vector2.Distance(p, VillageC);
        float hill = 60f * (1 - SS(40, 340, hv)) + n * 3f;
        float v = Mathf.Max(0, hill) / 6f, fr = v - Mathf.Floor(v);
        float hillT = 6f * (Mathf.Floor(v) + SS(0.3f, 1.0f, fr));   // 계단 사이 경사 최대 약 33°(0.6이면 48°라 캐릭터가 못 올라감 — v0.8b 봇에서 발견)
        h = Mathf.Max(h, Mathf.Lerp(hill, hillT, 1 - SS(250, 340, hv)));
        // 지역 경계 산(서·북)
        h += SS(540, 745, Mathf.Max(-x, z)) * (150f + n * 30f);
        // 이기대 절벽(남동): 해발 34m 고원이 바다에 닿는 곳에서 절벽
        float cliff = SS(100, 180, x) * SS(-160, -260, z);
        h = Mathf.Lerp(h, 34f + n * 4f, cliff * SS(0, 12, d));
        // 해운대 해변(동쪽, 북위 100~420): 넓고 낮은 모래
        float beach = SS(60, 140, z) * (1 - SS(400, 480, z)) * (1 - SS(60, 115, d)) * (1 - cliff);
        h = Mathf.Lerp(h, 0.6f + d * 0.03f, beach);
        // 부산항(남서): 해발 4m 평평한 부두, 바다 쪽은 안벽
        float port = SS(-600, -540, x) * (1 - SS(-60, 0, x)) * (1 - SS(-250, -190, z));
        h = Mathf.Lerp(h, 4f, port * SS(0, 3, d));
        // 전진기지: 반지름 90m 평탄지(해발 14m)
        h = Mathf.Lerp(h, 14f, 1 - SS(85, 135, Vector2.Distance(p, BaseC)));
        // 침식 구역: 움푹 꺼진 땅
        float ed = Vector2.Distance(p, ErosionC); h -= 10f * (1 - SS(30, 130, ed));
        // 수영강: 해수면 아래로 파임(바다 물이 그대로 강이 됨)
        float rd = RiverDist(x, z);
        h = Mathf.Lerp(Mathf.Min(h, -2.5f), h, SS(14, 42 + Mathf.Max(0, h - 12) * 0.8f, rd));   // 산속에선 골짜기를 넓혀 벽처럼 서지 않게(v0.8b 지도에서 발견)
        return h;
    }

    // 구역 이름(오픈월드 진행이 구역에 들어설 때 표시)과 순회 경로(봇)
    public static readonly (string name, string sub, Vector2 c, float r)[] Zones = {
        ("개척청 동래 전진기지", "침식 40년 · 남쪽 최전선", BaseC, 130),
        ("해운대 해변", "옛 피서지의 모래사장", new Vector2(300, 280), 170),
        ("수영강 하구", "강과 바다가 만나는 곳", new Vector2(300, 60), 90),
        ("이기대 절벽", "바다를 내려다보는 해안 절벽", new Vector2(250, -340), 160),
        ("부산항 창고 지대", "멈춘 크레인과 컨테이너 미로", new Vector2(-300, -350), 230),
        ("산복도로 마을", "언덕을 따라 층층이 쌓인 집", VillageC, 230),
        ("침식 구역", "붉게 갈라진 땅 — 위험", ErosionC, 140),
    };
    public static readonly Vector2 BridgeA = new Vector2(185, 235), BridgeB = new Vector2(285, 80);
    // 다리 축(강에 수직)과 양 끝(축 방향 60m)
    static Vector2 BridgeAxis(Vector2 c, out float yaw)
    {
        Vector2 dir = Vector2.right; float best = 1e9f;
        for (int i = 0; i + 1 < River.Length; i++) { float dd = SegDist(c, River[i], River[i + 1]); if (dd < best) { best = dd; dir = (River[i + 1] - River[i]).normalized; } }
        yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 90;
        return new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
    }
    // 봇 순회 경로: 벽·강·창고에 막히지 않게 문·다리 끝·길 위 점을 거침
    public static (string name, Vector2 p)[] Tour()
    {
        var aAx = BridgeAxis(BridgeA, out _); var bAx = BridgeAxis(BridgeB, out _);
        Vector2 aW = BridgeA - aAx * 62, aE = BridgeA + aAx * 62; if (aW.x > aE.x) { var t = aW; aW = aE; aE = t; }
        Vector2 bN = BridgeB - bAx * 62, bS = BridgeB + bAx * 62; if (bN.y < bS.y) { var t = bN; bN = bS; bS = t; }
        return new[] {
            ("base", BaseC + new Vector2(20, -10)), ("base_e", BaseC + new Vector2(100, 0)), ("bridgeA_w", aW), ("bridgeA_e", aE),
            ("beach", new Vector2(272, 292)), ("beach_s", new Vector2(282, 190)), ("bridgeB_n", bN), ("bridgeB_s", bS), ("cliff_up", new Vector2(220, -200)),
            ("lighthouse", new Vector2(260, -360)), ("port_e", new Vector2(-60, -330)), ("port", new Vector2(-300, -330)),
            ("port_w", new Vector2(-590, -330)), ("village_low", new Vector2(-430, 120)), ("village_top", new Vector2(-430, 400)),
            ("village_mid", new Vector2(-430, 250)), ("erosion", ErosionC + new Vector2(0, -105)), ("base_n", BaseC + new Vector2(0, 100)), ("home", BaseC + new Vector2(0, 10)),   // 북문으로 들어와 지휘탑(중심+30) 앞에서 끝
        };
    }
    public static readonly (string name, Vector2 p)[] Gates = { ("전진기지", BaseC + new Vector2(-40, 30)), ("부산항", new Vector2(-260, -300)), ("이기대", new Vector2(220, -300)) };

    // ================= 생성 =================
    struct Obj { public string name; public PrimitiveType t; public Vector3 pos, size; public float yaw, pitch; public Material m; public bool col; }
    static List<Obj> objs;
    static System.Random rng;
    static float R() => (float)rng.NextDouble();
    static Material mGround, mConcrete, mWarehouse, mRoof, mHouse, mHouse2, mWood, mRed, mTeal, mStone, mSand, mSea, mFar, mCont1, mCont2, mCont3, mCrane, mWhite, mCrystal;

    static Material M(string n, Color c, float outline = 1.2f, Color? emi = null) => MukSetup.Toon($"{Dir}/Mat_{n}.mat", null, c, new Color(0.72f, 0.72f, 0.82f), outline, emi, new Color(0.6f, 0.7f, 1f, 0.08f));

    public static void Build()
    {
        rng = new System.Random(11);
        Directory.CreateDirectory(Dir); Directory.CreateDirectory(SceneDir); Directory.CreateDirectory($"{Dir}/Terrain"); Directory.CreateDirectory($"{Dir}/Far");
        Materials();
        var layers = TerrainLayers(out var tmat);
        objs = new List<Obj>();
        Layout();
        MukSetup.L($"REGION objs={objs.Count}");

        // ---- 칸 씬 36개 ----
        for (int tz = 0; tz < NZ; tz++)
            for (int tx = 0; tx < NX; tx++)
            {
                var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                float x0 = X0 + tx * TILE, z0 = Z0 + tz * TILE;
                var root = new GameObject(TileName(tx, tz)).transform;
                var td = MakeTerrainData(tx, tz, layers);
                var tgo = Terrain.CreateTerrainGameObject(td); tgo.name = "Terrain"; tgo.transform.SetParent(root, false);
                tgo.transform.position = new Vector3(x0, YMIN, z0);
                var ter = tgo.GetComponent<Terrain>();
                ter.materialTemplate = tmat; ter.allowAutoConnect = true; ter.groupingID = 7; ter.drawInstanced = true;
                ter.heightmapPixelError = 4; ter.basemapDistance = 500; ter.shadowCastingMode = ShadowCastingMode.TwoSided;
                int n = 0;
                foreach (var o in objs)
                    if (o.pos.x >= x0 && o.pos.x < x0 + TILE && o.pos.z >= z0 && o.pos.z < z0 + TILE) { Spawn(o, root); n++; }
                EditorSceneManager.SaveScene(sc, $"{SceneDir}/{TileName(tx, tz)}.unity");
                if (tx == 0) MukSetup.L($"REGION tile row {tz} saved (last objs {n})");
            }

        // ---- 뿌리 씬 ----
        var main = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Lighting();
        Sea();
        var far = FarChunks();
        Skirt();
        var rig = MukWorld.MakeCharacters();
        rig.muk.gameObject.SetActive(false);   // 빙의 상태로 시작(묵영이 몸에 들어가 있음)
        var spawnP = new Vector3(BaseC.x + 20, H(BaseC.x + 20, BaseC.y - 10) + 0.3f, BaseC.y - 10);
        rig.playerGo.transform.position = spawnP;
        var camGo = MukWorld.MakeCamera(rig.playerGo.transform, 2200f, false);
        var cam = camGo.GetComponent<Camera>(); cam.clearFlags = CameraClearFlags.Skybox;
        Volume();

        var sys = new GameObject("Systems");
        sys.AddComponent<FX>(); sys.AddComponent<Sfx>();
        var wd = sys.AddComponent<WorldDirector>();
        sys.AddComponent<GameUI>(); sys.AddComponent<WorldBot>();
        var st = sys.AddComponent<RegionStreamer>();
        st.prefix = "T_Dongnae"; st.nx = NX; st.nz = NZ; st.tile = TILE; st.origin = new Vector2(X0, Z0); st.farChunks = far; st.target = rig.playerGo.transform;
        wd.player = rig.pl; wd.dogTemplate = rig.dogT; wd.regionName = "동래 해안";
        wd.spawnPos = spawnP; wd.spawnYaw = 45f;
        wd.zoneNames = Zones.Select(z => z.name).ToArray(); wd.zoneSubs = Zones.Select(z => z.sub).ToArray();
        wd.zoneCenters = Zones.Select(z => new Vector3(z.c.x, 0, z.c.y)).ToArray(); wd.zoneRadii = Zones.Select(z => z.r).ToArray();
        var tour = Tour(); wd.tourNames = tour.Select(t => t.name).ToArray(); wd.tourPoints = tour.Select(t => new Vector3(t.p.x, H(t.p.x, t.p.y), t.p.y)).ToArray();
        wd.gateNames = Gates.Select(g => g.name).ToArray(); wd.gatePoints = Gates.Select(g => new Vector3(g.p.x, H(g.p.x, g.p.y), g.p.y)).ToArray();
        wd.mapMin = new Vector2(X0, Z0); wd.mapSize = TILE * NX;
        if (rig.oni) Object.DestroyImmediate(rig.oni.gameObject);
        EditorSceneManager.SaveScene(main, RootScene);

        // 빌드 목록: 프롤로그 + 뿌리 + 칸
        var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene("Assets/Scenes/Prologue.unity", true) };
        list.AddRange(AllScenes().Select(p => new EditorBuildSettingsScene(p, true)));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        MukSetup.L($"REGION done scenes={list.Count} spawn={spawnP}");
    }

    // ---------------- 재질 ----------------
    static void Materials()
    {
        mConcrete = M("Concrete", new Color(0.62f, 0.62f, 0.6f)); mWarehouse = M("Warehouse", new Color(0.55f, 0.6f, 0.66f)); mRoof = M("Roof", new Color(0.32f, 0.36f, 0.42f));
        mHouse = M("House", new Color(0.86f, 0.82f, 0.74f)); mHouse2 = M("House2", new Color(0.66f, 0.74f, 0.8f)); mWood = M("Wood", new Color(0.52f, 0.38f, 0.26f));
        mRed = M("Red", new Color(0.72f, 0.2f, 0.18f)); mStone = M("Stone", new Color(0.5f, 0.5f, 0.52f)); mWhite = M("White", new Color(0.92f, 0.92f, 0.9f));
        mTeal = M("Teal", new Color(0.2f, 0.75f, 0.68f), 1.2f, new Color(0.15f, 0.9f, 0.8f));
        mCont1 = M("Cont1", new Color(0.75f, 0.35f, 0.2f)); mCont2 = M("Cont2", new Color(0.22f, 0.42f, 0.62f)); mCont3 = M("Cont3", new Color(0.35f, 0.55f, 0.35f));
        mCrane = M("Crane", new Color(0.85f, 0.65f, 0.2f));
        mSea = M("Sea", new Color(0.16f, 0.4f, 0.55f), 0f, new Color(0.02f, 0.06f, 0.09f));
        mFar = M("Far", new Color(0.5f, 0.56f, 0.5f), 0f);
        mCrystal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Muk/Toon_Crystal.mat") ?? mRed;
    }

    // 지형 색: 0 땅(회녹색 바둑판) 1 모래 2 바위 3 콘크리트 — 4m 바둑판 + 선(크기 가늠용)
    static TerrainLayer[] TerrainLayers(out Material tmat)
    {
        TerrainLayer Make(string n, Color a, Color b)
        {
            string tp = $"{Dir}/Terrain/grid_{n}.png";
            var t = new Texture2D(256, 256, TextureFormat.RGB24, true);
            for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                {
                    bool chk = ((x / 128) + (y / 128)) % 2 == 0; bool line = x % 128 < 3 || y % 128 < 3;
                    var c = chk ? a : b; if (line) c *= 0.75f; c.a = 1; t.SetPixel(x, y, c);
                }
            File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tp);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            string lp = $"{Dir}/Terrain/{n}.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
            if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, lp); }
            l.diffuseTexture = tex; l.tileSize = new Vector2(8, 8); l.smoothness = 0; l.metallic = 0;
            EditorUtility.SetDirty(l);
            return l;
        }
        var layers = new[] {
            Make("ground", new Color(0.46f, 0.52f, 0.42f), new Color(0.42f, 0.48f, 0.39f)),
            Make("sand", new Color(0.86f, 0.8f, 0.64f), new Color(0.82f, 0.76f, 0.6f)),
            Make("rock", new Color(0.42f, 0.41f, 0.42f), new Color(0.38f, 0.37f, 0.38f)),
            Make("concrete", new Color(0.66f, 0.66f, 0.65f), new Color(0.61f, 0.61f, 0.6f)),
        };
        string mp = $"{Dir}/Terrain/TerrainLit.mat";
        tmat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!tmat) { tmat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(tmat, mp); }
        return layers;
    }

    static TerrainData MakeTerrainData(int tx, int tz, TerrainLayer[] layers)
    {
        float x0 = X0 + tx * TILE, z0 = Z0 + tz * TILE;
        var td = new TerrainData();
        // 먼저 에셋으로 저장해야 레이어 칠(alphamap)이 함께 저장됨 (v0.8b 첫 빌드에서 칠이 전부 사라졌던 원인)
        string p2 = $"{Dir}/Terrain/td_{tx}_{tz}.asset";
        AssetDatabase.DeleteAsset(p2); AssetDatabase.CreateAsset(td, p2);
        td.heightmapResolution = HRES; td.size = new Vector3(TILE, YSIZE, TILE);
        var hs = new float[HRES, HRES];
        float step = TILE / (HRES - 1);
        for (int j = 0; j < HRES; j++) for (int i = 0; i < HRES; i++) hs[j, i] = Mathf.Clamp01((H(x0 + i * step, z0 + j * step) - YMIN) / YSIZE);
        td.SetHeights(0, 0, hs);
        td.terrainLayers = layers; td.alphamapResolution = ARES;
        var am = new float[ARES, ARES, 4];
        float as_ = TILE / ARES;
        for (int j = 0; j < ARES; j++) for (int i = 0; i < ARES; i++)
            {
                float x = x0 + (i + 0.5f) * as_, z = z0 + (j + 0.5f) * as_;
                float h = H(x, z), d = Coast(x, z);
                float sl = Mathf.Max(Mathf.Abs(H(x + 2, z) - H(x - 2, z)), Mathf.Abs(H(x, z + 2) - H(x, z - 2))) / 4f;   // 기울기(높이/거리)
                var p = new Vector2(x, z);
                float sand = (h < 3.2f && d < 140) || RiverDist(x, z) < 30 ? 1 : 0;
                float concrete = (Vector2.Distance(p, BaseC) < 95 || (x < -40 && x > -580 && z < -230 && h > 2.5f && h < 6)) ? 1 : 0;
                float rock = SS(0.55f, 0.9f, sl);
                float w0 = 1, w1 = sand, w2 = rock, w3 = concrete * (1 - rock);
                if (sand > 0) w0 = 0; if (concrete > 0) { w0 = 0; w1 = 0; }
                float s = w0 + w1 + w2 + w3 + 1e-4f;
                am[j, i, 0] = w0 / s; am[j, i, 1] = w1 / s; am[j, i, 2] = w2 / s; am[j, i, 3] = w3 / s;
            }
        td.SetAlphamaps(0, 0, am);
        EditorUtility.SetDirty(td);
        return td;
    }

    // ---------------- 배치(그레이박스 물체) ----------------
    static void Add(string n, PrimitiveType t, float x, float z, Vector3 size, float yaw, Material m, float yOff = 0, bool col = true)
    {
        float gy = H(x, z);
        objs.Add(new Obj { name = n, t = t, pos = new Vector3(x, gy + yOff, z), size = size, yaw = yaw, m = m, col = col });
    }
    static void Spawn(Obj o, Transform parent)
    {
        var go = GameObject.CreatePrimitive(o.t); go.name = o.name; go.transform.SetParent(parent, false);
        var s = o.size; float halfH = s.y * 0.5f;
        go.transform.position = o.pos + Vector3.up * halfH;
        go.transform.rotation = Quaternion.Euler(o.pitch, o.yaw, 0);
        go.transform.localScale = o.t == PrimitiveType.Cylinder ? new Vector3(s.x, s.y * 0.5f, s.z) : s;
        go.GetComponent<Renderer>().sharedMaterial = o.m;
        if (!o.col) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = true;
    }

    static void Layout()
    {
        // 전진기지: 외벽(남쪽 문), 지휘 탑, 막사, 이음문
        var b = BaseC;
        for (int k = 0; k < 24; k++)
        {
            float a = k / 24f * Mathf.PI * 2; float ad = a * Mathf.Rad2Deg; if (Mathf.Abs(Mathf.DeltaAngle(ad, Mathf.Round(ad / 90) * 90)) < 18) continue;   // 동서남북 문
            Add("BaseWall", PrimitiveType.Cube, b.x + Mathf.Cos(a) * 80, b.y + Mathf.Sin(a) * 80, new Vector3(22, 6, 2), 90 - a * Mathf.Rad2Deg, mConcrete, -1f);
        }
        Add("CommandTower", PrimitiveType.Cube, b.x, b.y + 30, new Vector3(10, 18, 10), 0, mWarehouse);
        Add("CommandTop", PrimitiveType.Cube, b.x, b.y + 30, new Vector3(13, 3, 13), 0, mRed, 18);
        for (int k = 0; k < 4; k++) Add("Barrack", PrimitiveType.Cube, b.x - 45 + k * 20, b.y - 30, new Vector3(14, 5, 9), 0, mHouse2);
        for (int k = 0; k < 3; k++) Add("Tent", PrimitiveType.Cube, b.x + 40, b.y + 10 - k * 16, new Vector3(9, 4, 7), 15, mWhite);
        // 이음문(그레이박스: 기둥 두 개 + 위 돌 + 청록 판)
        foreach (var g in Gates)
        {
            Add("GatePillarL", PrimitiveType.Cube, g.p.x - 2.4f, g.p.y, new Vector3(1.2f, 6, 1.2f), 0, mStone);
            Add("GatePillarR", PrimitiveType.Cube, g.p.x + 2.4f, g.p.y, new Vector3(1.2f, 6, 1.2f), 0, mStone);
            Add("GateTop", PrimitiveType.Cube, g.p.x, g.p.y, new Vector3(6.4f, 1, 1.4f), 0, mStone, 6);
            Add("GateGlow", PrimitiveType.Cube, g.p.x, g.p.y, new Vector3(3.6f, 5.2f, 0.15f), 0, mTeal, 0.3f, false);
        }
        // 해운대 해변: 망루·파라솔·데크
        for (int k = 0; k < 6; k++) { float z = 160 + k * 50; float x = 335 - 40 - (z > 200 && z < 400 ? 40 : 0) - 30; Add("Lifeguard", PrimitiveType.Cube, x, z, new Vector3(2.5f, 5, 2.5f), 0, mRed); }
        for (int k = 0; k < 30; k++) { float z = 150 + R() * 280, x = 250 + R() * 50; Add("Parasol", PrimitiveType.Cylinder, x, z, new Vector3(3, 0.3f, 3), 0, k % 2 == 0 ? mRed : mHouse2, 2.4f, false); Add("Pole", PrimitiveType.Cylinder, x, z, new Vector3(0.12f, 2.4f, 0.12f), 0, mWhite, 0, false); }
        for (int k = 0; k < 10; k++) Add("Boardwalk", PrimitiveType.Cube, 210, 140 + k * 30, new Vector3(8, 0.4f, 30), 0, mWood, 0.2f);
        // 수영강 다리 2개(강 방향에 수직)
        Bridge(BridgeA); Bridge(BridgeB);
        // 이기대 절벽: 등대, 난간, 정자
        Add("Lighthouse", PrimitiveType.Cylinder, 280, -390, new Vector3(5, 22, 5), 0, mWhite);
        Add("LighthouseTop", PrimitiveType.Cylinder, 280, -390, new Vector3(6, 3, 6), 0, mRed, 22);
        Add("Pavilion", PrimitiveType.Cube, 200, -330, new Vector3(8, 0.6f, 8), 0, mWood, 4);
        for (int k = 0; k < 4; k++) Add("PavPost", PrimitiveType.Cube, 200 + (k % 2 == 0 ? -3.5f : 3.5f), -330 + (k < 2 ? -3.5f : 3.5f), new Vector3(0.5f, 4, 0.5f), 0, mWood);
        // 부산항: 창고 두 줄 사이 길, 컨테이너 더미, 크레인
        for (int k = 0; k < 6; k++) { Add("Warehouse", PrimitiveType.Cube, -520 + k * 80, -390, new Vector3(50, 12, 26), 0, mWarehouse); Add("WRoof", PrimitiveType.Cube, -520 + k * 80, -390, new Vector3(52, 1.5f, 28), 0, mRoof, 12); }
        for (int k = 0; k < 5; k++) { Add("Warehouse", PrimitiveType.Cube, -500 + k * 85, -270, new Vector3(44, 10, 22), 0, mWarehouse); Add("WRoof", PrimitiveType.Cube, -500 + k * 85, -270, new Vector3(46, 1.5f, 24), 0, mRoof, 10); }
        var conts = new[] { mCont1, mCont2, mCont3 };
        for (int k = 0; k < 40; k++)
        {
            float x = -540 + (k % 10) * 46 + R() * 8, z = -318 - (k / 10) * 4.5f + (k / 20) * 30;
            int stack = 1 + (int)(R() * 3);
            for (int s = 0; s < stack; s++) Add("Container", PrimitiveType.Cube, x, z, new Vector3(12, 2.6f, 2.5f), 0, conts[(k + s) % 3], s * 2.6f);
        }
        for (int k = 0; k < 3; k++)
        {
            float x = -450 + k * 170, z = -440;
            Add("CraneLegA", PrimitiveType.Cube, x - 8, z, new Vector3(2, 30, 2), 0, mCrane); Add("CraneLegB", PrimitiveType.Cube, x + 8, z, new Vector3(2, 30, 2), 0, mCrane);
            Add("CraneBoom", PrimitiveType.Cube, x, z - 10, new Vector3(4, 3, 50), 0, mCrane, 30);
        }
        // 산복도로 마을: 남북 큰 길(x=-430) 양옆 계단식 집
        for (int k = 0; k < 70; k++)
        {
            float a = R() * Mathf.PI * 2, r = 30 + R() * 200;
            float x = VillageC.x + Mathf.Cos(a) * r, z = VillageC.y + Mathf.Sin(a) * r;
            if (Mathf.Abs(x - VillageC.x) < 18) continue;   // 큰 길
            Add("House", PrimitiveType.Cube, x, z, new Vector3(7 + R() * 5, 5 + R() * 4, 7 + R() * 5), Mathf.Round(R() * 4) * 90 + R() * 10, k % 3 == 0 ? mHouse2 : mHouse, -1.5f);
        }
        // 침식 구역: 붉은 결정 무리
        for (int k = 0; k < 40; k++)
        {
            float a = R() * Mathf.PI * 2, r = R() * 110;
            float x = ErosionC.x + Mathf.Cos(a) * r, z = ErosionC.y + Mathf.Sin(a) * r;
            float s = 1.5f + R() * 4;
            Add("Crystal", PrimitiveType.Cube, x, z, new Vector3(s * 0.5f, s * 2.2f, s * 0.5f), R() * 90, mCrystal, -0.5f);
        }
        // 길 표시(콘크리트 판): 기지 → 다리 → 해변, 기지 → 항구, 기지 → 마을
        Road(BaseC + new Vector2(0, -80), new Vector2(-300, -330)); Road(BaseC + new Vector2(-60, 40), new Vector2(-430, 150)); Road(BaseC + new Vector2(70, 20), new Vector2(185, 235));
    }

    static void Bridge(Vector2 c)
    {
        var axis = BridgeAxis(c, out float yaw);   // 강에 수직
        float hA = H(c.x + axis.x * 45, c.y + axis.y * 45), hB = H(c.x - axis.x * 45, c.y - axis.y * 45);
        float deck = Mathf.Max(hA, hB, 1.5f) + 0.3f;
        objs.Add(new Obj { name = "Bridge", t = PrimitiveType.Cube, pos = new Vector3(c.x, deck - 0.8f, c.y), size = new Vector3(8, 0.8f, 96), yaw = yaw, m = mConcrete, col = true });
        for (int s = -1; s <= 1; s += 2) objs.Add(new Obj { name = "Rail", t = PrimitiveType.Cube, pos = new Vector3(c.x + Mathf.Cos(yaw * Mathf.Deg2Rad) * 3.8f * s, deck, c.y - Mathf.Sin(yaw * Mathf.Deg2Rad) * 3.8f * s), size = new Vector3(0.3f, 1, 96), yaw = yaw, m = mWhite, col = true });
        // 다리 양끝 경사로(땅과 이어지게)
        foreach (var sgn in new[] { 1f, -1f })
        {
            var e = c + axis * 48 * sgn; float hg = H(e.x, e.y);
            float rise = deck - hg; if (rise < 0.4f) continue;
            float len = Mathf.Max(6, rise / Mathf.Tan(20 * Mathf.Deg2Rad));
            var mid = c + axis * (48 + len * 0.5f) * sgn;
            // 경사로의 앞(+z)이 축 방향: sgn=+1이면 다리에서 멀어질수록 내려감 → x축 회전 +각도
            objs.Add(new Obj { name = "Ramp", t = PrimitiveType.Cube, pos = new Vector3(mid.x, (deck + hg) * 0.5f - 0.6f, mid.y), size = new Vector3(8, 0.6f, Mathf.Sqrt(len * len + rise * rise)), yaw = yaw, pitch = Mathf.Atan2(rise, len) * Mathf.Rad2Deg * sgn, m = mConcrete, col = true });
        }
    }

    static void Road(Vector2 a, Vector2 b)
    {
        int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 10f);
        for (int i = 0; i <= n; i++)
        {
            var p = Vector2.Lerp(a, b, i / (float)n); if (RiverDist(p.x, p.y) < 45 || Coast(p.x, p.y) < 2) continue;
            var dir = (b - a).normalized; float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            Add("Road", PrimitiveType.Cube, p.x, p.y, new Vector3(6, 0.25f, 11), yaw, mConcrete, -0.12f, false);
        }
    }

    // ---------------- 하늘·빛·바다·먼 경치 ----------------
    static void Lighting()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.86f); sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f; sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.6f, 0.66f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.46f, 0.47f, 0.5f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.23f, 0.23f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 280; RenderSettings.fogEndDistance = 1900;
        RenderSettings.fogColor = new Color(0.66f, 0.74f, 0.84f);
        string sp = $"{Dir}/Sky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(sp);
        if (!sky) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, sp); }
        sky.SetFloat("_SunSize", 0.03f); sky.SetFloat("_AtmosphereThickness", 0.9f); sky.SetFloat("_Exposure", 1.15f);
        RenderSettings.skybox = sky; RenderSettings.sun = sun;
    }

    static void Sea()
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Sea";
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.position = new Vector3(0, 0.05f, 0); q.transform.rotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(20000, 20000, 1);
        var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mSea; r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // 지역 전체를 8m 간격 메시 36조각으로: 늘 켜 두고, 가까운 칸이 불러와지면 그 조각만 숨김(지평선이 비지 않게)
    static GameObject[] FarChunks()
    {
        var root = new GameObject("FarTerrain").transform;
        var res = new GameObject[NX * NZ]; const int N = 33; float step = TILE / (N - 1);
        for (int tz = 0; tz < NZ; tz++) for (int tx = 0; tx < NX; tx++)
            {
                float x0 = X0 + tx * TILE, z0 = Z0 + tz * TILE;
                var v = new Vector3[N * N]; var t = new List<int>();
                for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) v[j * N + i] = new Vector3(i * step, H(x0 + i * step, z0 + j * step) - 0.3f, j * step);
                for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++) { int a = j * N + i; t.AddRange(new[] { a, a + N, a + 1, a + 1, a + N, a + N + 1 }); }
                var m = new Mesh { name = $"far_{tx}_{tz}" }; m.vertices = v; m.triangles = t.ToArray(); m.RecalculateNormals(); m.RecalculateBounds();
                string p = $"{Dir}/Far/far_{tx}_{tz}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
                var go = new GameObject($"Far_{tx}_{tz}"); go.transform.SetParent(root, false); go.transform.position = new Vector3(x0, 0, z0);
                go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mFar; mr.shadowCastingMode = ShadowCastingMode.Off;
                go.isStatic = true;
                res[tz * NX + tx] = go;
            }
        return res;
    }

    // v0.8b: 지역 바깥 둘레(가장자리가 낭떠러지 벽처럼 보이던 문제) — 산맥·해안선을 2km 바깥까지 이어 붙인 낮은 해상도 메시, 늘 켜 둠
    public static float HOuter(float x, float z)
    {
        float m = Mathf.Max(-x, z);   // 서·북으로 멀어질수록
        float ridge = Mathf.Abs(Fbm(x * 0.45f + 900, z * 0.45f - 300));          // 0~0.9, 능선 모양
        return H(x, z) + SS(768, 1300, m) * SS(0, 60, Coast(x, z)) * SS(20, 90, RiverDist(x, z)) * (40f + 260f * ridge);   // 강 골짜기는 산이 막지 않게
    }
    static void Skirt()
    {
        const float S = 16f; const int R = 174;   // 16m 간격(768이 16의 배수라 경계에 정점이 맞음; 48m였을 땐 경계에서 틈이 보임), ±2784m
        int N = R * 2 + 1; var v = new Vector3[N * N]; var t = new List<int>();
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float x = (i - R) * S, z = (j - R) * S; v[j * N + i] = new Vector3(x, HOuter(x, z) - 0.6f, z); }
        bool Inside(float x, float z) => x > X0 - 1 && x < -X0 + 1 && z > Z0 - 1 && z < -Z0 + 1;
        for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++)
            {
                float x = (i - R) * S, z = (j - R) * S;
                if (Inside(x, z) && Inside(x + S, z + S)) continue;   // 안쪽은 지형 칸·먼 조각이 맡음
                int a = j * N + i; t.AddRange(new[] { a, a + N, a + 1, a + 1, a + N, a + N + 1 });
            }
        var mesh = new Mesh { name = "skirt", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = v; mesh.triangles = t.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string p = $"{Dir}/Far/skirt.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(mesh, p);
        var go = new GameObject("FarSkirt"); go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mFar; mr.shadowCastingMode = ShadowCastingMode.Off; go.isStatic = true;
    }

    static void Volume()
    {
        string p = "Assets/Settings/WorldVolume.asset";   // 프롤로그의 MukVolume과 따로(그쪽은 매번 지우고 다시 만들어서 공유하면 참조가 끊김)
        AssetDatabase.DeleteAsset(p);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, p);
        var bloom = prof.Add<Bloom>(true); bloom.threshold.value = 1.1f; bloom.intensity.value = 0.5f;
        var ca = prof.Add<ColorAdjustments>(true); ca.contrast.value = 6f; ca.saturation.value = 4f;
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.18f;
        foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
        EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
        var vgo = new GameObject("PostVolume"); var v = vgo.AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = prof;
    }
}
