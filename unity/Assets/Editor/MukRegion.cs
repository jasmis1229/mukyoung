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
    const int HRES = 129, ARES = 256;               // 칸당 높이맵 129(2m 간격), 색칠 맵 256(1m)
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
    // 흙길(지형에 칠함): 기지 남문 → 항구, 서문 → 마을, 동문 → 다리 → 해변, 북문 → 침식 구역, 마을 → 항구 서쪽
    public static readonly Vector2[][] Roads = {
        new[] { new Vector2(-120, -40), new Vector2(-170, -160), new Vector2(-300, -250) },
        new[] { new Vector2(-200, 40), new Vector2(-330, 90), new Vector2(-430, 150), new Vector2(-430, 260) },
        new[] { new Vector2(-40, 40), new Vector2(60, 110), new Vector2(128, 210) },
        new[] { new Vector2(-120, 120), new Vector2(-110, 300), new Vector2(-90, 460) },
        new[] { new Vector2(-480, 100), new Vector2(-560, -100), new Vector2(-560, -260) },
    };
    public static float RoadDist(float x, float z)
    {
        var p = new Vector2(x, z); float d = 1e9f;
        foreach (var r in Roads) for (int i = 0; i + 1 < r.Length; i++) d = Mathf.Min(d, SegDist(p, r[i], r[i + 1]));
        return d;
    }

    // ================= 지형 레이어 무게(가까운 지형 칠하기 = 먼 경치 색 = 풀·나무 밀도가 모두 이 함수 하나에서) =================
    public const int NL = 8;   // 0 풀 1 마른 풀밭 2 모래 3 바위 4 흙길 5 포장 6 침식 7 어두운 바위(v0.8c: 큰 산 비탈이 한 색으로 밋밋해서)
    public static readonly string[] LayerNames = { "t_grass", "t_meadow", "t_sand", "t_rock", "t_dirt", "t_pave", "t_erosion", "t_rock2" };
    // v0.13: 색을 단계로 줄인 툰 그림(stylize.py) → 실사 PBR 사진 그대로(원신식 배경). 원본: ambientCG Grass004·Ground037·Rock023, Poly Haven coast_sand_01·patterned_concrete_pavers(CC0), v0.14: 흙길 = gravel_road 채도 45%(원본은 해 질 녘에 너무 빨갰고, Ground054는 모래 언덕 무늬라 해변처럼 보였음)·검은 바위 Rock030(분홍빛이던 dry_riverbed_rock). 침식만 예전 그림
    //   파일은 chain이 Assets/Env/Terrain/pbr/<레이어>_d.jpg·_n.jpg로 복사. 타일 = 실제 크기(m)
    static readonly float[] LayerTile = { 4, 5, 5, 8, 4, 4, 9, 10 };
    // 각 레이어 텍스처의 평균색(sRGB, 256px로 줄여 잰 값) — 먼 경치 정점 색
    static readonly Color[] LayerAvg = {
        new Color(0.378f, 0.426f, 0.19f), new Color(0.598f, 0.576f, 0.343f), new Color(0.509f, 0.448f, 0.358f), new Color(0.55f, 0.546f, 0.537f),
        new Color(0.451f, 0.381f, 0.318f), new Color(0.529f, 0.487f, 0.427f), new Color(0.291f, 0.101f, 0.136f), new Color(0.311f, 0.301f, 0.273f) };
    static void Over(float[] w, int i, float a) { a = Mathf.Clamp01(a); for (int j = 0; j < NL; j++) w[j] *= 1 - a; w[i] += a; }
    public static void Weights(float x, float z, System.Func<float, float, float> hf, float[] w)
    {
        float h = hf(x, z), d = Coast(x, z);
        float sl = Mathf.Max(Mathf.Abs(hf(x + 2, z) - hf(x - 2, z)), Mathf.Abs(hf(x, z + 2) - hf(x, z - 2))) / 4f;   // 기울기(높이/거리)
        var p = new Vector2(x, z);
        float n1 = Fbm(x * 1.9f + 500, z * 1.9f - 200), n2 = Fbm(x * 5f - 77, z * 5f + 31);
        float meadow = SS(-0.08f, 0.22f, n1 + SS(25, 110, h) * 0.3f);
        for (int j = 0; j < NL; j++) w[j] = 0;
        meadow *= 1 - Mtn(x, z) * 0.9f;   // v0.13: 산 숲 바닥은 짙은 풀(마른 풀밭은 밝아서 장난감처럼 보였음)
        w[0] = 1 - meadow; w[1] = meadow;
        float sand = Mathf.Max((1 - SS(2.4f, 4.4f, h + n2 * 1.5f)) * (1 - SS(100, 160, d)), (1 - SS(18, 30, RiverDist(x, z) + n2 * 6)) * (1 - SS(6, 14, h)));
        Over(w, 2, sand);
        float mtn = Mtn(x, z);   // v0.13: 경계 산은 숲(바위·맨땅 원뿔처럼 보였음) — 아주 가파른 곳만 바위
        float rock = Mathf.Max(SS(0.48f + mtn * 1.2f, 0.8f + mtn * 1.3f, sl + n2 * 0.08f), SS(120, 175, h) * SS(-0.1f, 0.25f, n1 + n2 * 0.5f) * (1 - mtn * 0.85f));
        Over(w, 3, rock);
        { float r2 = SS(-0.1f, 0.25f, Fbm(x * 0.8f + 300, z * 0.8f - 700) + SS(60, 160, h) * 0.2f); float t = w[3] * r2; w[3] -= t; w[7] += t; }   // 바위를 두 색으로 얼룩지게
        {   // v0.14c: 산복도로 언덕 계단(6m) — 비탈면은 돌 축대(검은 바위), 평평한 단은 풀밭·마른 풀(맨땅 줄무늬처럼 보였음)
            float vil = 1 - SS(250f, 340f, Vector2.Distance(p, VillageC));
            float riser = SS(0.3f, 0.55f, sl) * vil;
            Over(w, 1, vil * (1 - riser) * SS(-0.15f, 0.25f, n1 + n2 * 0.4f) * 0.7f);
            Over(w, 7, riser * 0.92f);
        }
        Over(w, 4, (1 - SS(2.6f, 4.6f, RoadDist(x, z) + n2 * 1.2f)) * (1 - SS(0.35f, 0.6f, sl)));
        float port = SS(-610, -585, x) * (1 - SS(-55, -35, x)) * (1 - SS(-245, -228, z)) * SS(2.0f, 3.0f, h);
        Over(w, 5, Mathf.Max(1 - SS(60, 68, Vector2.Distance(p, BaseC)), port));   // v0.8c: 기지 포장은 광장(60m)까지, 벽 안쪽 띠는 풀밭
        Over(w, 6, 1 - SS(65, 125, Vector2.Distance(p, ErosionC) + n1 * 40 + n2 * 10));
        Over(w, 5, (1 - SS(8.5f, 10.5f, UrbanDist(x, z) + n2 * 0.8f)) * (1 - SS(0.35f, 0.6f, sl)));   // v0.10b: 상가 거리는 길+인도 포장(폭 약 18m)
        { float dist = (1 - SS(52f, 70f, UrbanDist(x, z) + n1 * 18f)) * (1 - SS(0.4f, 0.7f, sl)) * SS(84f, 98f, Vector2.Distance(p, BaseC)); Over(w, 5, dist * 0.92f); Over(w, 4, dist * SS(0.02f, 0.22f, n2) * 0.75f); }   // v0.10e 시가지 땅: 포장 + 흙 얼룩(나무·풀이 안 남)
    }
    // v0.10b 상가 거리 구간(Roads 안의 선분) — 지형 포장 폭과 건물 배치가 같은 선을 씀
    public static readonly Vector2[][] Urban = {
        new[] { new Vector2(-120, -40), new Vector2(-170, -160) }, new[] { new Vector2(-170, -160), new Vector2(-300, -250) },
        new[] { new Vector2(-200, 40), new Vector2(-330, 90) },
    };
    public static float UrbanDist(float x, float z)
    {
        var p = new Vector2(x, z); float d = 1e9f;
        foreach (var s in Urban) d = Mathf.Min(d, SegDist(p, s[0], s[1]));
        return d;
    }
    public static Color FarColor(float x, float z, System.Func<float, float, float> hf)
    {
        var w = new float[NL]; Weights(x, z, hf, w);
        Color c = Color.black; for (int j = 0; j < NL; j++) c += LayerAvg[j].linear * w[j];
        if (hf(x, z) < -0.5f) c = Color.Lerp(c, LayerAvg[2].linear, 0.5f);   // 물 밑은 모래빛(바다 셰이더가 덮음)
        c = Color.Lerp(c, ForestC.linear, Forest(x, z, hf) * 0.85f * Mathf.Max(SS(0f, 48f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) + X0), Mtn(x, z) * 0.6f));   // v0.13: 지역 밖 산은 숲(맨 바위 원뿔처럼 보였음). 지역 안은 가까운 지형과 색을 맞추려고 그대로
        c.a = 1; return c;
    }
    public static float Mtn(float x, float z) => SS(520f, 640f, Mathf.Max(-x, z)) * SS(0, 160, Coast(x, z));
    static readonly Color ForestC = new Color(0.2f, 0.27f, 0.13f);
    // 숲 정도(0~1): 높은 산비탈. 아주 가파른 곳만 바위로 남김
    public static float Forest(float x, float z, System.Func<float, float, float> hf)
    {
        float h = hf(x, z); float sl = Mathf.Max(Mathf.Abs(hf(x + 4, z) - hf(x - 4, z)), Mathf.Abs(hf(x, z + 4) - hf(x, z - 4))) / 8f;
        float n = Fbm(x * 0.6f + 41, z * 0.6f - 17);
        return SS(28f, 70f, h + n * 25f) * (1 - SS(1.7f, 2.6f, sl + n * 0.3f));   // v0.14: 가파른 비탈이 바위+안개로 분홍빛 → 거의 다 숲
    }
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
        h += SS(540, 745, Mathf.Max(-x, z)) * (150f + n * 30f) * SS(0, 160, d);   // 해안에서 160m에 걸쳐 솟음(v0.8c: 바다에 바로 수직 절벽이 서던 것)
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
    // v0.9b 적 무리(종류 0 재들개, 1 게딱지, 2 도깨비불). st_ = 의뢰 전용(Story/part1.json의 clear 단계와 이름이 같아야 함)
    public static readonly (string name, Vector2 p, int kind, int n)[] Packs = {
        ("st_beach", new Vector2(252, 288), 0, 3), ("st_port", new Vector2(-246, -284), 1, 2), ("st_village", new Vector2(-418, 372), 2, 3),
        ("p_beach_s", new Vector2(300, 175), 0, 3), ("p_base_n", new Vector2(-110, 150), 0, 2), ("p_port_w", new Vector2(-520, -305), 1, 3),
        ("p_cliff", new Vector2(225, -330), 1, 2), ("p_village", new Vector2(-430, 250), 2, 2), ("p_erosion_d", new Vector2(-95, 560), 0, 4), ("p_erosion_w", new Vector2(-60, 610), 2, 2),
    };
    public static readonly (string name, Vector2 p)[] Gates = { ("전진기지", BaseC + new Vector2(-40, 30)), ("부산항", new Vector2(-260, -300)), ("이기대", new Vector2(220, -300)) };

    // ================= 생성 =================
    struct Obj { public string name; public PrimitiveType t; public Vector3 pos, size; public float yaw, pitch; public Material m; public bool col; public string prop; public float ph; public bool hidden; public Mesh mesh; public string[] mats; public bool probe; }   // hidden: 충돌만(모델이 따로 보일 때)   // prop: Tripo GLB 이름(v0.8c), ph: 높이(m)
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
        Ruins();      // v0.10d: 무너진 아파트(상가보다 먼저 — 상가가 겹치지 않게 피함)·결정·잔해
        Downtown();   // v0.10b: 기지→항구·마을 길가 옛 상가 거리
        Street();     // v0.10c: 아스팔트·인도·차선·횡단보도, 전봇대·전선, 신호등, 버려진 차·버스, 정류장
        Green();      // v0.12: 가로수·잡초·덤불·생활 소품(Poly Haven)
        Plants();
        MukSetup.L($"REGION objs={objs.Count}");
        BakeMap();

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
                // v0.8c 나무·풀
                ter.treeDistance = 460; ter.treeBillboardDistance = 5000; ter.treeMaximumFullLODCount = 5000; ter.treeCrossFadeLength = 0;
                ter.detailObjectDistance = 85; ter.detailObjectDensity = 1f; ter.drawTreesAndFoliage = true;
                Vegetation(td, tx, tz);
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
        farTreeN = 0; var far = FarChunks(); MukSetup.L($"REGION far trees {farTreeN} (impostor)");
        Skirt();
        var rig = MukWorld.MakeCharacters();
        rig.muk.gameObject.SetActive(false);   // 빙의 상태로 시작(묵영이 몸에 들어가 있음)
        var spawnP = new Vector3(BaseC.x + 20, H(BaseC.x + 20, BaseC.y - 10) + 0.3f, BaseC.y - 10);
        rig.playerGo.transform.position = spawnP;
        var camGo = MukWorld.MakeCamera(rig.playerGo.transform, 2200f, false);
        var cam = camGo.GetComponent<Camera>(); cam.clearFlags = CameraClearFlags.Skybox;
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;   // 바다 수심·거품
        Volume();

        var sys = new GameObject("Systems");
        sys.AddComponent<FX>(); sys.AddComponent<Sfx>();
        var wd = sys.AddComponent<WorldDirector>();
        sys.AddComponent<GameUI>(); sys.AddComponent<WorldBot>(); sys.AddComponent<WorldUI>(); sys.AddComponent<StoryBot>();   // v0.9a 지도·목표 표시, 의뢰 봇
        var st = sys.AddComponent<RegionStreamer>();
        st.prefix = "T_Dongnae"; st.nx = NX; st.nz = NZ; st.tile = TILE; st.origin = new Vector2(X0, Z0); st.farChunks = far; st.target = rig.playerGo.transform;
        wd.player = rig.pl; wd.dogTemplate = rig.dogT; wd.regionName = "동래 해안";
        wd.spawnPos = spawnP; wd.spawnYaw = -25f;   // v0.9c: 첫 화면에 광장·하린이 보이게
        wd.zoneNames = Zones.Select(z => z.name).ToArray(); wd.zoneSubs = Zones.Select(z => z.sub).ToArray();
        wd.zoneCenters = Zones.Select(z => new Vector3(z.c.x, 0, z.c.y)).ToArray(); wd.zoneRadii = Zones.Select(z => z.r).ToArray();
        var tour = Tour(); wd.tourNames = tour.Select(t => t.name).ToArray(); wd.tourPoints = tour.Select(t => new Vector3(t.p.x, H(t.p.x, t.p.y), t.p.y)).ToArray();
        wd.gateNames = Gates.Select(g => g.name).ToArray(); wd.gatePoints = Gates.Select(g => new Vector3(g.p.x, H(g.p.x, g.p.y), g.p.y)).ToArray();
        wd.mapMin = new Vector2(X0, Z0); wd.mapSize = TILE * NX;
        // v0.9b: 일반 이형 틀(게딱지 = Blender kr_crab, 도깨비불 = 코드 빛 덩어리)과 무리 배치
        var crabT = new GameObject("CrabTemplate"); crabT.layer = 2;
        var crabM = MukWorld.Prop("kr_crab", Vector3.zero, 1.4f, 0f, crabT.transform, false);   // 첫 판 1.1m는 빙의체 옆에서 너무 작았음
        if (crabM) foreach (var tr in crabM.GetComponentsInChildren<Transform>(true)) { tr.gameObject.layer = 2; var r = tr.GetComponent<Renderer>(); if (r) r.shadowCastingMode = ShadowCastingMode.On; }
        else MukSetup.L("REGION kr_crab.glb 없음");
        crabT.AddComponent<Crab>(); crabT.SetActive(false);
        var wispT = new GameObject("WispTemplate"); wispT.layer = 2; wispT.AddComponent<Wisp>(); wispT.SetActive(false);
        wd.crabTemplate = crabT; wd.wispTemplate = wispT;
        Npcs(wd);   // v0.9c 하린·접수원·상인
        BossArena(wd);   // v0.9d 부두 불가사리·기름통
        // v0.9e 그림 장면: 연결 그림 2장(지하철 소문·운반원 면접), 기억 조각(소리), 1부 끝 화면 — Tripo Studio 이미지(Nano Banana), 아트 바이블 그림체
        wd.linkTex = new[] { "link_1", "link_2" }.Select(n => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/UI/{n}.png")).Where(t => t).ToArray();
        wd.memorySoundTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/memory_sound.png");
        wd.endTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/part1_end.png");
        MukSetup.L($"REGION cut tex link={wd.linkTex.Length} memory={wd.memorySoundTex != null} end={wd.endTex != null}");
        wd.packNames = Packs.Select(k => k.name).ToArray(); wd.packKind = Packs.Select(k => k.kind).ToArray(); wd.packCount = Packs.Select(k => k.n).ToArray();
        wd.packStory = Packs.Select(k => k.name.StartsWith("st_")).ToArray();
        wd.packPos = Packs.Select(k => { var f = FreeSpot(k.p, 7f); return new Vector3(f.x, H(f.x, f.y), f.y); }).ToArray();   // 물체(창고·컨테이너) 위에 생기지 않게 빈자리로
        for (int i = 0; i < Packs.Length; i++) MukSetup.L($"REGION pack {Packs[i].name} {Packs[i].p} -> {wd.packPos[i]}");
        if (rig.oni) Object.DestroyImmediate(rig.oni.gameObject);
        EditorSceneManager.SaveScene(main, RootScene);

        // 빌드 목록: 프롤로그 + 뿌리 + 칸
        var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene("Assets/Scenes/Prologue.unity", true) };
        list.AddRange(AllScenes().Select(p => new EditorBuildSettingsScene(p, true)));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        MukSetup.L($"REGION done scenes={list.Count} spawn={spawnP} trees={treeCount} bushes={bushCount}");
    }

    // ---------------- v0.9c NPC ----------------
    // 하린(동료): 기지 의뢰판 왼쪽 → 1부 끝에 부두 크레인 아래 쓰러짐. 접수원 강 주임: 의뢰판 오른쪽. 상인 박 씨: 보급 상자 앞.
    static void Npcs(WorldDirector wd)
    {
        var list = new List<Npc>();
        Npc Make(string id, string disp, string model, float h, RuntimeAnimatorController ctrl, Vector2 p, float yaw)
        {
            if (!File.Exists($"{MukSetup.Root}/{model}/{model}.fbx")) { MukSetup.L($"REGION npc {id} 모델 없음({model})"); return null; }
            var root = new GameObject("NPC_" + id); root.layer = 2;   // 카메라 충돌·지면 레이 무시, 몸 충돌은 유지
            root.transform.SetPositionAndRotation(new Vector3(p.x, H(p.x, p.y), p.y), Quaternion.Euler(0, yaw, 0));
            MukSetup.Spawn(model, root.transform, h, ctrl);
            var cap = root.AddComponent<CapsuleCollider>(); cap.radius = 0.35f; cap.height = h; cap.center = new Vector3(0, h * 0.5f, 0);
            var npc = root.AddComponent<Npc>(); npc.id = id; npc.displayName = disp;
            list.Add(npc); MukSetup.L($"REGION npc {id} at {root.transform.position}");
            return npc;
        }
        var talk = MukSetup.Ual("Idle_Talking_Loop"); var walkU = MukSetup.Ual("Walk_Loop");
        var hIdle = MukSetup.Find("Harin", "idle") ?? MukSetup.Ual("Idle_Loop");
        var harinC = MukSetup.MakeController("Harin", "Loco", hIdle, MukSetup.Find("Harin", "walk") ?? walkU, MukSetup.Find("Harin", "run"),
            ("Wave", MukSetup.Find("Harin", "greet") ?? MukSetup.Ual("Yes"), false), ("Down", MukSetup.Find("Harin", "fall"), false));
        var hp = BaseC + new Vector2(7.5f, 16.5f);   // 의뢰판 왼쪽(오른쪽은 강 주임) — 의뢰판 대화 때 화면 안에
        Make("harin", "하린", "Harin", 1.66f, harinC, hp, 170f);
        wd.harinBasePos = new Vector3(hp.x, H(hp.x, hp.y), hp.y); wd.harinBaseYaw = 170f;
        // v0.9d: 창고 사이 길로 내려오면 바로 앞에 보이게(첫 판 -405는 카메라 뒤)
        var dp = new Vector2(-236, -417);
        wd.harinDownPos = new Vector3(dp.x, H(dp.x, dp.y), dp.y); wd.harinDownYaw = 200f;
        Make("clerk", "접수원 강 주임", "Clerk", 1.72f, MukSetup.MakeController("Clerk", "Loco", talk ?? hIdle, walkU, null), BaseC + new Vector2(15.5f, 16.5f), 190f);
        Make("merchant", "상인 박 씨", "Merchant", 1.70f, MukSetup.MakeController("Merchant", "Loco", MukSetup.Ual("Idle_FoldArms_Loop") ?? talk, walkU, null), BaseC + new Vector2(-43.5f, 14.5f), 180f);
        wd.npcs = list.ToArray();
    }

    // ---------------- v0.9d 불가사리 싸움터 ----------------
    // 부산항 창고 줄(z -401) 앞 부두. 플레이어는 창고 사이 길(x -240)로 들어와 쓰러진 하린을 보고, 남쪽 바다 쪽에서 불가사리가 몸을 돌림.
    // 먹이 = 컨테이너 두 더미(쇠), 기름통 6개(터뜨리면 갑주가 녹음).
    static void BossArena(WorldDirector wd)
    {
        var c = new Vector2(-240, -420);
        var arena = new GameObject("BossArena");
        // 바다 쪽 보이지 않는 벽: 첫 전체 검사에서 봇이 보스 등 뒤(바다)로 돌다 부두 끝에서 떨어져 못 올라옴
        { var wall = new GameObject("ArenaSeaWall"); wall.transform.SetParent(arena.transform, false);
          wall.transform.position = new Vector3(c.x, H(c.x, -436f) + 1.5f, -437.5f);
          var bc = wall.AddComponent<BoxCollider>(); bc.size = new Vector3(90f, 6f, 1f); }
        var eats = new List<Vector3>();
        string[] cn = { "kr_cont_red", "kr_cont_blue", "kr_cont_green" };
        int ci = 0;
        foreach (var e in new[] { new Vector2(-258, -406), new Vector2(-222, -406) })
        {
            float g0 = H(e.x, e.y);
            for (int s2 = 0; s2 < 2; s2++) { var cg = MukWorld.Prop(cn[ci++ % 3], new Vector3(e.x, g0 + s2 * 2.6f, e.y), 2.6f, 0f, arena.transform, true, 999f); if (cg) cg.name = "EatContainer"; }
            eats.Add(new Vector3(e.x, g0, e.y - 4f));
        }
        // 기름통: 먹이 컨테이너마다 곁에 2개(먹는 보스에게 7.5m+몸 반경 안), 가운데 2개. 첫 배치는 컨테이너에서 10m 넘게 떨어져 전체 검사에서 한 번도 못 씀
        var drums = new List<OilDrum>();
        foreach (var dpos in new[] { new Vector2(-250, -413), new Vector2(-266, -414), new Vector2(-230, -413), new Vector2(-214, -414), new Vector2(-247, -425), new Vector2(-233, -425) })
        {
            var root = new GameObject("OilDrum"); root.transform.SetParent(arena.transform, false);
            root.transform.position = new Vector3(dpos.x, H(dpos.x, dpos.y), dpos.y);
            var m = MukWorld.Prop("kr_drum", root.transform.position, 0.95f, (dpos.x * 7 + dpos.y) % 360, root.transform, true);
            if (!m) MukSetup.L("REGION kr_drum.glb 없음");
            drums.Add(root.AddComponent<OilDrum>());
        }
        // 본체: 뿌리(Bulgasari) → Pose(코드 자세) → 모델
        if (!File.Exists($"{MukSetup.Root}/Bulgasari/Bulgasari.fbx")) { MukSetup.L("REGION boss 모델 없음(Bulgasari)"); wd.drums = drums.ToArray(); return; }
        var br = new GameObject("Boss_Bulgasari"); br.layer = 2;
        var bp = new Vector2(-240, -428);
        br.transform.SetPositionAndRotation(new Vector3(bp.x, H(bp.x, bp.y), bp.y), Quaternion.Euler(0, 0, 0));
        var pose = new GameObject("Pose"); pose.transform.SetParent(br.transform, false); pose.layer = 2;
        var walk = MukSetup.Find("Bulgasari", "walk") ?? MukSetup.Find("Bulgasari", "");
        var ctrl = MukSetup.MakeController("Bulgasari", "Loco", null, walk, null);
        MukSetup.Spawn("Bulgasari", pose.transform, 4.2f, ctrl);   // 키 4.2m → 몸길이 약 7m
        var bul = br.AddComponent<Bulgasari>();
        bul.arenaC = new Vector3(c.x, H(c.x, c.y), c.y); bul.arenaHalf = new Vector2(24, 12); bul.eatSpots = eats.ToArray();
        // 싸움터 z -432~-408: 바다 끝(-437)에서 몸길이 절반만큼 안쪽
        foreach (var dr in drums) dr.boss = bul;
        wd.boss = bul; wd.drums = drums.ToArray();
        MukSetup.L($"REGION boss at {br.transform.position} walk={(walk ? walk.name : "none")} drums={drums.Count} eats={eats.Count}");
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
        mSea = new Material(Shader.Find("Muk/Sea")); mSea.SetTexture("_WaveTex", LoadTex($"{TexDir}/t_wave_n.png", true));
        SaveMat(ref mSea, $"{Dir}/Mat_Sea2.mat");
        mFar = new Material(Shader.Find("Muk/Far"));
        {   // v0.13: 먼 산에도 가까운 지형과 같은 풀·바위 무늬
            var ga = LoadTex($"{TexDir}/pbr/t_grass_d.jpg", false, 2048); var rb = LoadTex($"{TexDir}/pbr/t_rock_d.jpg", false, 2048);
            if (ga && rb) { mFar.SetTexture("_DetA", ga); mFar.SetTexture("_DetB", rb); mFar.SetColor("_AvgA", LayerAvg[0].linear); mFar.SetColor("_AvgB", LayerAvg[3].linear); }
            else mFar.SetFloat("_DetStr", 0f);
        }
        SaveMat(ref mFar, $"{Dir}/Mat_Far2.mat");
        {
            var at = MukWorld.GlTex("Assets/Env/Korean/GlTex/far_trees.png", false, true, true);
            if (at)
            {
                mFarTree = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                mFarTree.SetTexture("_BaseMap", at); mFarTree.SetFloat("_Smoothness", 0f); mFarTree.SetFloat("_EnvironmentReflections", 0f); mFarTree.SetFloat("_SpecularHighlights", 0f);
                mFarTree.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); mFarTree.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                mFarTree.SetFloat("_AlphaClip", 1f); mFarTree.SetFloat("_Cutoff", 0.5f); mFarTree.EnableKeyword("_ALPHATEST_ON");
                mFarTree.SetFloat("_Cull", 0f); mFarTree.SetOverrideTag("RenderType", "TransparentCutout"); mFarTree.renderQueue = (int)RenderQueue.AlphaTest;
                SaveMat(ref mFarTree, $"{Dir}/Mat_FarTree.mat");
            }
            else { mFarTree = null; MukSetup.L("REGION missing far_trees.png"); }
        }
        mCrystal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Muk/Toon_Crystal.mat") ?? mRed;
    }

    // 지형 레이어(v0.8c): Poly Haven CC0 사진 텍스처를 색 그러데이션으로 다시 칠한 그림(tools_opt\v08c\stylize.py) — Assets/Env/Terrain/t_*.jpg, *_n.png
    const string TexDir = "Assets/Env/Terrain";
    static Texture2D LoadTex(string p, bool normal, int max = 1024)
    {
        var ti = AssetImporter.GetAtPath(p) as TextureImporter;
        if (ti != null)
        {
            bool dirty = false;
            var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != want) { ti.textureType = want; dirty = true; }
            if (ti.maxTextureSize != max) { ti.maxTextureSize = max; dirty = true; }
            if (ti.anisoLevel != 4) { ti.anisoLevel = 4; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
        else MukSetup.L("REGION missing tex " + p);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
    static void SaveMat(ref Material m, string p) { AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); }
    static TerrainLayer[] TerrainLayers(out Material tmat)
    {
        var layers = new TerrainLayer[NL];
        for (int i = 0; i < NL; i++)
        {
            string n = LayerNames[i];
            string lp = $"{Dir}/Terrain/{n}.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
            if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, lp); }
            bool pbr = File.Exists($"{TexDir}/pbr/{n}_d.jpg");
            l.diffuseTexture = pbr ? LoadTex($"{TexDir}/pbr/{n}_d.jpg", false, 2048) : LoadTex($"{TexDir}/{n}.jpg", false);
            l.normalMapTexture = pbr ? LoadTex($"{TexDir}/pbr/{n}_n.jpg", true, 2048) : LoadTex($"{TexDir}/{n}_n.png", true); l.normalScale = 1f;
            if (!pbr) MukSetup.L("REGION terrain layer stylized " + n);
            l.diffuseRemapMin = Vector4.zero; l.diffuseRemapMax = Vector4.one;
            l.tileSize = new Vector2(LayerTile[i], LayerTile[i]); l.smoothness = 0; l.metallic = 0;
            EditorUtility.SetDirty(l);
            layers[i] = l;
        }
        string mp = $"{Dir}/Terrain/TerrainLit.mat";
        tmat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!tmat) { tmat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(tmat, mp); }
        tmat.EnableKeyword("_NORMALMAP");
        tmat.SetFloat("_EnableInstancedPerPixelNormal", 1); tmat.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
        EditorUtility.SetDirty(tmat);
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
        var am = new float[ARES, ARES, NL]; var w = new float[NL];
        float as_ = TILE / ARES;
        for (int j = 0; j < ARES; j++) for (int i = 0; i < ARES; i++)
            {
                Weights(x0 + (i + 0.5f) * as_, z0 + (j + 0.5f) * as_, H, w);
                float s = 1e-4f; for (int k = 0; k < NL; k++) s += w[k];
                for (int k = 0; k < NL; k++) am[j, i, k] = w[k] / s;
            }
        td.SetAlphamaps(0, 0, am);
        EditorUtility.SetDirty(td);
        return td;
    }

    // ---------------- 식생(v0.8c): 나무(Blender 생성 GLB → 합친 메시 프리팹, 지형 나무) + 풀(지형 디테일, 인스턴싱) ----------------
    static GameObject[] treePf; static float[] treeR;   // 프리팹, 충돌/간격 반지름
    // v0.12: 둥근 덩어리 나무(Tripo·툰) → 잎 카드 나무(tools_opt/v12/build_veg_v12.py). 순서(종류 번호)는 그대로: 0·1 큰 나무(예전 소나무 자리), 2·3 활엽수, 4·5 덤불, 6 죽은 나무
    static readonly string[] TreeNames = { "veg_tree_2", "veg_tree_0", "veg_tree_1", "veg_tree_3", "veg_bush_0", "veg_bush_1", "kr_deadtree" };
    static GameObject grassGreen, grassDry;
    static List<Vector3> blockers;   // 나무를 두지 않을 곳(xz, 반지름)
    static void Plants()
    {
        string dir = $"{Dir}/Plants"; Directory.CreateDirectory(dir);
        farTrees.Clear(); treeCount = bushCount = 0;
        treePf = new GameObject[TreeNames.Length]; treeR = new float[TreeNames.Length];
        for (int i = 0; i < TreeNames.Length; i++)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Env/Korean/{TreeNames[i]}.glb");
            if (!src) { MukSetup.L("REGION missing tree " + TreeNames[i]); continue; }
            if (TreeNames[i].StartsWith("veg_")) { treePf[i] = VegPrefab(dir, TreeNames[i], src, out treeR[i]); continue; }
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(src);
            var cis = new List<CombineInstance>(); Texture tex = null;
            foreach (var mf in tmp.GetComponentsInChildren<MeshFilter>())
            {
                cis.Add(new CombineInstance { mesh = mf.sharedMesh, transform = tmp.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                var r = mf.GetComponent<Renderer>();
                if (!tex && r && r.sharedMaterial) foreach (var p in r.sharedMaterial.GetTexturePropertyNames()) { var t = r.sharedMaterial.GetTexture(p); if (t && (p.ToLowerInvariant().Contains("basecolor") || p.ToLowerInvariant().Contains("maintex"))) { tex = t; break; } }
            }
            var mesh = new Mesh { name = TreeNames[i] }; mesh.CombineMeshes(cis.ToArray(), true, true); mesh.RecalculateBounds();
            Object.DestroyImmediate(tmp);
            string mp = $"{dir}/{TreeNames[i]}_mesh.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            if (tex) tex = MukWorld.PropTex(TreeNames[i], tex);
            bool leafy = !TreeNames[i].Contains("dead");
            var mat = MukSetup.Toon($"{dir}/M_{TreeNames[i]}.mat", tex, Color.white, leafy ? new Color(0.6f, 0.66f, 0.74f) : new Color(0.6f, 0.55f, 0.65f), TreeNames[i].Contains("bush") ? 1.0f : 1.3f);
            mat.enableInstancing = true; EditorUtility.SetDirty(mat);
            var go = new GameObject(TreeNames[i]);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On;
            bool bush = TreeNames[i].Contains("bush");
            if (!bush) { var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 0.45f; cc.height = 5f; cc.center = new Vector3(0, 2.5f, 0); }
            treeR[i] = bush ? 1.2f : 3.2f;
            treePf[i] = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{TreeNames[i]}.prefab"); Object.DestroyImmediate(go);
        }
        // v0.12 풀: 풀잎 카드 덤불(grass_bermuda_01 아틀라스). 예전 셰이더 풀(GrassPrefab)은 없을 때 대신
        var vg0 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Env/Korean/veg_grass_0.glb"); var vg2 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Env/Korean/veg_grass_2.glb");
        grassGreen = vg0 ? VegPrefab(dir, "veg_grass_0", vg0, out _) : GrassPrefab(dir, "grass_green", new Color(0.2f, 0.31f, 0.13f), new Color(0.42f, 0.56f, 0.24f), new Color(0.54f, 0.58f, 0.27f), 0.48f);
        grassDry = vg2 ? VegPrefab(dir, "veg_grass_2", vg2, out _) : GrassPrefab(dir, "grass_dry", new Color(0.32f, 0.34f, 0.15f), new Color(0.6f, 0.6f, 0.33f), new Color(0.5f, 0.56f, 0.26f), 0.32f);
        blockers = new List<Vector3>();
        foreach (var o in objs) if (o.name != "Crystal") blockers.Add(new Vector3(o.pos.x, o.pos.z, Mathf.Max(o.size.x, o.size.z) * 0.6f + 3f));
        foreach (var g in Gates) blockers.Add(new Vector3(g.p.x, g.p.y, 8));
    }
    // v0.12 잎 카드 식물 → 지형 나무·풀 프리팹: 메시 하나(서브메시 = 줄기·잎), glTF 재질을 복사해 인스턴싱 켬(지형 풀은 인스턴싱 필요)
    static GameObject VegPrefab(string dir, string name, GameObject src, out float rad)
    {
        var tmp = (GameObject)PrefabUtility.InstantiatePrefab(src);
        var cis = new List<CombineInstance>(); var mats = new List<Material>();
        foreach (var mf in tmp.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>();
            for (int sm = 0; sm < mf.sharedMesh.subMeshCount; sm++)
            {
                cis.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = sm, transform = tmp.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                var srcM = r.sharedMaterials[Mathf.Min(sm, r.sharedMaterials.Length - 1)];
                mats.Add(MukWorld.GltfLit(srcM, name));   // v0.12b: 압축 텍스처 URP Lit(같은 잎·껍질 재질을 같이 씀)
            }
        }
        var mesh = new Mesh { name = name }; mesh.CombineMeshes(cis.ToArray(), false, true); mesh.RecalculateBounds();
        Object.DestroyImmediate(tmp);
        string meshp = $"{dir}/{name}_mesh.asset"; AssetDatabase.DeleteAsset(meshp); AssetDatabase.CreateAsset(mesh, meshp);
        var go = new GameObject(name); go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
        bool grass = name.Contains("grass"); mr.shadowCastingMode = grass ? ShadowCastingMode.Off : ShadowCastingMode.On;
        bool tree = name.Contains("tree");
        if (tree) { var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 0.4f; cc.height = 5f; cc.center = new Vector3(0, 2.5f, 0); }
        rad = tree ? 3.2f : grass ? 0.4f : 1.4f;
        var pf = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{name}.prefab"); Object.DestroyImmediate(go);
        MukSetup.L($"REGION veg prefab {name} sub={mats.Count} tris={mesh.triangles.Length / 3} h={mesh.bounds.size.y:F1}");
        return pf;
    }
    // 풀 덤불 메시: 반지름 0.35m 안에 잎 9장, 잎마다 3마디(끝으로 갈수록 가늘고 휘어짐). uv.y = 높이 비율(셰이더 색·바람)
    static GameObject GrassPrefab(string dir, string name, Color root, Color tip, Color varc, float hgt)
    {
        var r = new System.Random(name.GetHashCode());
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int b = 0; b < 9; b++)
        {
            float a = (float)r.NextDouble() * Mathf.PI * 2, rad = (float)r.NextDouble() * 0.3f;
            var c = new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
            float face = (float)r.NextDouble() * Mathf.PI * 2; var side = new Vector3(Mathf.Cos(face), 0, Mathf.Sin(face));
            var lean = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.12f + (float)r.NextDouble() * 0.15f);
            float h = hgt * (0.6f + (float)r.NextDouble() * 0.6f), w = 0.05f + (float)r.NextDouble() * 0.03f;
            int i0 = v.Count;
            for (int k = 0; k <= 3; k++)
            {
                float t = k / 3f; var p = c + Vector3.up * h * t + lean * t * t * h;
                float ww = w * (1 - t * 0.85f);
                if (k < 3) { v.Add(p - side * ww); v.Add(p + side * ww); uv.Add(new Vector2(0, t)); uv.Add(new Vector2(1, t)); }
                else { v.Add(p); uv.Add(new Vector2(0.5f, 1)); }
            }
            for (int k = 0; k < 2; k++) { int q = i0 + k * 2; tri.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 }); }
            tri.AddRange(new[] { i0 + 4, i0 + 6, i0 + 5 });
        }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.normals = Enumerable.Repeat(Vector3.up, v.Count).ToArray(); m.RecalculateBounds();
        string mp = $"{dir}/{name}_mesh.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
        var mat = new Material(Shader.Find("Muk/Grass")) { enableInstancing = true };
        mat.SetColor("_Root", root); mat.SetColor("_Tip", tip); mat.SetColor("_Var", varc);
        string matp = $"{dir}/M_{name}.mat"; AssetDatabase.DeleteAsset(matp); AssetDatabase.CreateAsset(mat, matp);
        var go = new GameObject(name); go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
        var pf = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{name}.prefab"); Object.DestroyImmediate(go);
        return pf;
    }
    static bool Blocked(float x, float z, float pad)
    {
        foreach (var b in blockers) { float dx = x - b.x, dz = z - b.y, rr = b.z + pad; if (dx * dx + dz * dz < rr * rr) return true; }
        return false;
    }
    public static int treeCount, bushCount;
    static readonly Dictionary<int, List<Vector4>> farTrees = new Dictionary<int, List<Vector4>>();   // v0.8c: 먼 경치용 나무 자리(칸별) — x, 땅높이, z, 크기(+소나무/-활엽수)
    static void Vegetation(TerrainData td, int tx, int tz)
    {
        if (treePf == null) return;
        float x0 = X0 + tx * TILE, z0 = Z0 + tz * TILE;
        var protos = new List<TreePrototype>(); var idx = new int[TreeNames.Length];
        for (int i = 0; i < TreeNames.Length; i++) { idx[i] = -1; if (treePf[i]) { idx[i] = protos.Count; protos.Add(new TreePrototype { prefab = treePf[i] }); } }
        td.treePrototypes = protos.ToArray();
        var rr = new System.Random(1000 + tx * 31 + tz * 7);
        float Rn() => (float)rr.NextDouble();
        var list = new List<TreeInstance>(); var w = new float[NL];
        var placed = new List<Vector3>();
        bool Near(float x, float z, float r) { foreach (var p in placed) { float dx = x - p.x, dz = z - p.y; if (dx * dx + dz * dz < (r + p.z) * (r + p.z)) return true; } return false; }
        void Put(int kind, float x, float z, float s)
        {
            if (idx[kind] < 0) return;
            float y = (H(x, z) - YMIN) / YSIZE;
            list.Add(new TreeInstance { prototypeIndex = idx[kind], position = new Vector3((x - x0) / TILE, y, (z - z0) / TILE), widthScale = s, heightScale = s * (0.9f + Rn() * 0.2f), rotation = Rn() * Mathf.PI * 2, color = Color.white, lightmapColor = Color.white });
            placed.Add(new Vector3(x, z, treeR[kind] * s * 0.6f));
            if (kind >= 4 && kind <= 5) bushCount++; else treeCount++;
            if (kind <= 3) { int key = tz * NX + tx; if (!farTrees.TryGetValue(key, out var ft)) farTrees[key] = ft = new List<Vector4>(); ft.Add(new Vector4(x, H(x, z), z, kind < 2 ? s : -s)); }
        }
        const float G = 6.5f;
        for (float gz = z0 + G * 0.5f; gz < z0 + TILE; gz += G)
            for (float gx = x0 + G * 0.5f; gx < x0 + TILE; gx += G)
            {
                float x = gx + (Rn() - 0.5f) * G * 0.9f, z = gz + (Rn() - 0.5f) * G * 0.9f;
                float h = H(x, z); if (h < 1.0f) continue;
                Weights(x, z, H, w);
                if (w[2] > 0.4f || w[4] > 0.15f || w[5] > 0.1f) continue;        // 모래·길·포장 위엔 없음
                float slope = Mathf.Max(Mathf.Abs(H(x + 2, z) - H(x - 2, z)), Mathf.Abs(H(x, z + 2) - H(x, z - 2))) / 4f;
                float mtn = Mtn(x, z);
                if (slope > 0.75f + mtn * 1.3f) continue;
                var p = new Vector2(x, z);
                if (Vector2.Distance(p, BaseC) < 105 || RiverDist(x, z) < 26 || RoadDist(x, z) < 7) continue;
                float forest = SS(0.02f, 0.3f, Fbm(x * 1.4f + 900, z * 1.4f + 400));
                float coast = Coast(x, z);
                float ero = w[6];
                if (ero > 0.3f) { if (Rn() < 0.06f && !Blocked(x, z, 2)) Put(6, x, z, 0.8f + Rn() * 0.5f); continue; }
                float pTree = forest * 0.55f + (coast < 220 ? 0.12f : 0.03f) + SS(30, 120, h) * 0.12f + mtn * 0.65f;
                pTree *= (1 - (w[3] + w[7]) * 0.8f) * (1 - SS(0.45f + mtn * 1.2f, 0.75f + mtn * 1.3f, slope));
                float rnd = Rn();
                if (rnd < pTree)
                {
                    if (Blocked(x, z, 3) || Near(x, z, 2.5f)) continue;
                    bool pineZone = coast < 260 || h > 40 || Fbm(x * 0.8f, z * 0.8f) > 0.12f;   // 해안·산은 소나무, 평지는 활엽수 섞임
                    int kind = pineZone ? (Rn() < 0.8f ? (Rn() < 0.5f ? 0 : 1) : (Rn() < 0.5f ? 2 : 3)) : (Rn() < 0.75f ? (Rn() < 0.5f ? 2 : 3) : (Rn() < 0.5f ? 0 : 1));
                    Put(kind, x, z, (0.75f + Rn() * 0.5f) * (1 + mtn * 0.55f));   // 산 숲은 조금 큰 나무로 수관이 이어지게
                }
                else if (rnd < pTree + 0.07f + forest * 0.15f)
                {
                    if (Blocked(x, z, 1) || Near(x, z, 0.8f)) continue;
                    Put(Rn() < 0.5f ? 4 : 5, x, z, 0.7f + Rn() * 0.8f);
                }
            }
        td.SetTreeInstances(list.ToArray(), true);

        // 풀: 1m 칸마다 덤불 수(0~3)
        if (!grassGreen) return;
        const int DR = 256;
        td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        td.SetDetailResolution(DR, 32);
        DetailPrototype DP(GameObject pf) => new DetailPrototype { usePrototypeMesh = true, prototype = pf, renderMode = DetailRenderMode.VertexLit, useInstancing = true, minWidth = 0.8f, maxWidth = 1.4f, minHeight = 0.7f, maxHeight = 1.35f, noiseSpread = 0.4f, healthyColor = Color.white, dryColor = Color.white };
        td.detailPrototypes = new[] { DP(grassGreen), DP(grassDry) };
        var g0 = new int[DR, DR]; var g1 = new int[DR, DR];
        float cs = TILE / DR;
        for (int j = 0; j < DR; j++) for (int i = 0; i < DR; i++)
            {
                float x = x0 + (i + 0.5f) * cs, z = z0 + (j + 0.5f) * cs;
                Weights(x, z, H, w);
                float h = H(x, z); if (h < 0.8f) continue;
                float bare = Mathf.Max(w[2], Mathf.Max(w[3] + w[7], Mathf.Max(w[4], Mathf.Max(w[5], w[6]))));
                if (bare > 0.35f) continue;
                float patch = 0.55f + 0.45f * SS(-0.15f, 0.2f, Fbm(x * 3.1f + 70, z * 3.1f - 50));
                float a = w[0] * patch * 1.6f, b = w[1] * patch * 0.8f;   // v0.8c: 마른 풀은 밀밭처럼 보여 줄임. v0.12: 잎 카드 덤불은 한 덩이가 커서 줄임
                g0[j, i] = Mathf.FloorToInt(a + Rn()); g1[j, i] = Mathf.FloorToInt(b + Rn());
            }
        td.SetDetailLayer(0, 0, 0, g0); td.SetDetailLayer(0, 0, 1, g1);
    }

    // ---------------- 배치(그레이박스 물체) ----------------
    static void Add(string n, PrimitiveType t, float x, float z, Vector3 size, float yaw, Material m, float yOff = 0, bool col = true)
    {
        float gy = H(x, z);
        objs.Add(new Obj { name = n, t = t, pos = new Vector3(x, gy + yOff, z), size = size, yaw = yaw, m = m, col = col });
    }
    // v0.8c: Tripo 모델 배치. 바닥은 발자국 안 지형의 가장 낮은 곳 - sink(비탈에서 뜨지 않게, 오르막 쪽은 땅에 묻힘)
    // ================= v0.10d 폐허(무너진 아파트·결정·잔해·덤불) =================
    static readonly (Vector2 p, int k)[] Towers = { (new Vector2(-218, -92), 0), (new Vector2(-84, -150), 1), (new Vector2(-282, -188), 2) };
    static readonly float[] TowerH = { 44.4f, 50f, 50f };
    static readonly float[] RubbleH = { 1.77f, 1.88f, 1.47f };
    static void Ruins()
    {
        var rnd = new System.Random(3030); int n = 0;
        foreach (var (p, k) in Towers)
        {
            // 앞(발코니 면)이 가장 가까운 상가 길을 봄
            Vector2 best = p; float bd = 1e9f;
            foreach (var sg in Urban) { var ab = sg[1] - sg[0]; float t = Mathf.Clamp01(Vector2.Dot(p - sg[0], ab) / ab.sqrMagnitude); var q = sg[0] + ab * t; float d = Vector2.Distance(p, q); if (d < bd) { bd = d; best = q; } }
            var f = (best - p).normalized; float yaw = Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg;
            AddProp("Tower", "kr_tower_" + k, p.x, p.y, TowerH[k], new Vector3(34, 0, 16), yaw, 1.5f); n++;
            // 무너진 가운데를 뚫고 나온 결정
            var cp = p + f * 9f + new Vector2(f.y, -f.x) * ((float)rnd.NextDouble() * 8 - 4);
            AddProp("Crystal", "kr_crystal", cp.x, cp.y, 14f + (float)rnd.NextDouble() * 6f, new Vector3(5, 0, 5), (float)rnd.NextDouble() * 360, 0.5f, true); n++;
            MukSetup.L($"REGION tower {k} at {p} faces road d={bd:F0}");
        }
        // 꺾이는 길모퉁이 바깥 결정 무더기(목표 그림의 분홍 결정)
        var corner = Urban[0][1]; var d0 = (Urban[0][1] - Urban[0][0]).normalized; var d1 = (Urban[1][1] - Urban[1][0]).normalized; var outv = (d0 - d1).normalized;
        for (int i = 0; i < 3; i++) { var c = corner + outv * (17f + i * 3f) + new Vector2(-outv.y, outv.x) * (i - 1) * 4f; AddProp("Crystal", "kr_crystal", c.x, c.y, 7f + i * 3f, new Vector3(3, 0, 3), i * 70f, 0.3f, true); n++; }
        // 인도의 잔해 더미, 건물 밑 덤불
        foreach (var sg in Urban)
        {
            Vector2 a = sg[0], b = sg[1], dir = (b - a).normalized, nrm = new Vector2(-dir.y, dir.x); float L = Vector2.Distance(a, b);
            for (int i = 0; i < 4; i++)
            {
                float u = 12 + (float)rnd.NextDouble() * (L - 24); int sd = rnd.NextDouble() < 0.5 ? -1 : 1; var q = a + dir * u + nrm * sd * (7.2f + (float)rnd.NextDouble() * 0.6f);
                if (Vector2.Distance(q, BaseC) < 90) continue;
                int rk = rnd.Next(3); AddProp("Rubble", "kr_st_rubble_" + rk, q.x, q.y, RubbleH[rk], new Vector3(3, 0, 3), (float)rnd.NextDouble() * 360, 0.1f, true, H(q.x, q.y) + 0.15f); n++;
            }
            // v0.11: 건물 밑 툰 덤불(Tripo)은 실사 재질 거리에서 초록 덩어리로 떠 보여 뺌
        }
        MukSetup.L($"REGION ruins {n}");
    }
    // ================= v0.10c 거리(상가 구간 Urban 위) =================
    // 아틀라스(tools_opt/v10/sg_atlas.json) 색 칸 — 128px 칸 가운데 40%만 씀(밉맵 번짐 방지)
    static Vector4 Cell(int x, int y) { float cx = x + 64, cy = y + 64; return new Vector4((cx - 26) / 2048f, 1 - (cy + 26) / 4096f, (cx + 26) / 2048f, 1 - (cy - 26) / 4096f); }
    static Vector4 CellFull(int x, int y) => new Vector4((x + 3) / 2048f, 1 - (y + 125) / 4096f, (x + 125) / 2048f, 1 - (y + 3) / 4096f);   // 무늬 있는 칸(금 간 아스팔트)은 칸 거의 전부
    static readonly Vector4[] UV_CRACK = { CellFull(0, 3936), CellFull(128, 3936), CellFull(256, 3936), CellFull(384, 3936) };
    static readonly Vector4 UV_DIRT = Cell(0, 3808), UV_MOSS = Cell(128, 3808), UV_DEBRIS = Cell(256, 3808);
    static readonly Vector4 UV_ASPH = Cell(384, 128), UV_WALK = Cell(512, 128), UV_WHITE = Cell(640, 128), UV_YEL = Cell(768, 128), UV_WIRE = Cell(1920, 128), UV_CURB = Cell(256, 128);
    class MB
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>();
        // v0.11: 재질별 삼각형 묶음(아틀라스 'atlas' + PBR 키). t = 지금 쓰는 묶음
        public Dictionary<string, List<int>> sub = new Dictionary<string, List<int>>();
        public MB() { sub["atlas"] = t; }
        List<int> Sub(string k) { if (!sub.TryGetValue(k, out var l)) sub[k] = l = new List<int>(); return l; }
        void Tri(List<int> tl, int i, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0) tl.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else tl.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        // 네 점(둘레 순서) + 보이는 쪽 방향 n
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 r, Vector3 n)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(r.x, r.y)); uv.Add(new Vector2(r.z, r.y)); uv.Add(new Vector2(r.z, r.w)); uv.Add(new Vector2(r.x, r.w));
            Tri(t, i, a, b, c, n);
        }
        // PBR 면: 실제 크기 UV(tile m마다 한 번 반복). 바닥은 xz, 벽은 (가로 방향, 높이)
        public void QuadW(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string mat, float tile, Vector3 n)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            var hor = new Vector3(n.z, 0, -n.x); bool flat = Mathf.Abs(n.y) > 0.7f;
            foreach (var q in new[] { a, b, c, d }) uv.Add(flat ? new Vector2(q.x, q.z) / tile : new Vector2(Vector3.Dot(q, hor.normalized), q.y) / tile);
            Tri(Sub(mat), i, a, b, c, n);
        }
        // 불규칙한 얼룩(흙·이끼): 가운데 + 둘레 점 부채꼴, 위를 봄
        public void Blob(Vector2 c, float r, System.Random rnd, Vector4 uvr, System.Func<Vector2, Vector3> place, string mat = "atlas")
        {
            var t = Sub(mat);
            int n = 7, i0 = v.Count; v.Add(place(c)); uv.Add(new Vector2((uvr.x + uvr.z) / 2, (uvr.y + uvr.w) / 2));
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2 / n + (float)rnd.NextDouble() * 0.4f, rr = r * (0.55f + (float)rnd.NextDouble() * 0.6f);
                v.Add(place(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr)); uv.Add(new Vector2(Mathf.Lerp(uvr.x, uvr.z, 0.5f + Mathf.Cos(a) * 0.5f), Mathf.Lerp(uvr.y, uvr.w, 0.5f + Mathf.Sin(a) * 0.5f)));
            }
            for (int k = 0; k < n; k++)
            {
                int a = i0 + 1 + k, b = i0 + 1 + (k + 1) % n;
                if (Vector3.Dot(Vector3.Cross(v[a] - v[i0], v[b] - v[i0]), Vector3.up) >= 0) t.AddRange(new[] { i0, a, b }); else t.AddRange(new[] { i0, b, a });
            }
        }
        public string[] keys;
        public Mesh Save(string path)
        {
            var m = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            keys = sub.Where(kv => kv.Value.Count > 0).Select(kv => kv.Key).ToArray();
            m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = keys.Length;
            for (int k = 0; k < keys.Length; k++) m.SetTriangles(sub[keys[k]], k);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();   // 탄젠트: PBR 노멀맵용
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); return m;
        }
    }
    // v0.12 차: 있는 모델만(키트 파일이 없으면 v0.11 상자 차). n, 높이, 길이
    // v0.14h 산복도로 집 키트(house_manifest.json): 이름, 폭, 깊이, 높이(물탱크 포함)
    static readonly (string n, float w, float d, float h)[] HouseKit = {
        ("kr_sgh_0", 6f, 7.5f, 10.45f), ("kr_sgh_1", 8f, 8.5f, 8f), ("kr_sgh_2", 6f, 6.5f, 10.9f), ("kr_sgh_3", 9f, 6.5f, 7.55f), ("kr_sgh_4", 6f, 6.5f, 8f), ("kr_sgh_5", 8f, 8.5f, 10.45f),
        ("kr_sgh_6", 6f, 7.5f, 10.45f), ("kr_sgh_7", 8f, 7.5f, 10.9f), ("kr_sgh_8", 8f, 8.5f, 10.9f), ("kr_sgh_9", 9f, 8.5f, 9.3f), ("kr_sgh_10", 8f, 7.5f, 8f), ("kr_sgh_11", 7f, 8.5f, 10.45f) };
    static string lastCar = "";
    static (string n, float h, float len)[] Cars => new[] { ("tp_car_hatch", 1.5f, 3.6f), ("tp_truck", 2.1f, 4.1f), ("ph_covered_car", 1.41f, 4.4f), ("tp_car_hatch", 1.5f, 3.6f), ("tp_truck", 2.1f, 4.1f) }
        .Where(c => File.Exists($"{MukWorld.Env}/Korean/{c.Item1}.glb")).DefaultIfEmpty(("kr_st_car_0", 1.45f, 4.6f)).ToArray();
    static bool Has(string n) => File.Exists($"{MukWorld.Env}/Korean/{(n.Contains('#') ? n.Substring(0, n.IndexOf('#')) : n)}.glb");
    public static int greenCount;
    // v0.12 가로수·잡초·생활 소품: 상가 구간마다. 가로수는 연석 쪽(전봇대·횡단보도·신호등 자리 피함), 풀은 연석 틈·건물 밑, 덤불은 골목 틈
    static void Green()
    {
        var rnd = new System.Random(4040); greenCount = 0;
        foreach (var sg in Urban)
        {
            Vector2 a = sg[0], b = sg[1], dir = (b - a).normalized, nrm = new Vector2(-dir.y, dir.x); float L = Vector2.Distance(a, b);
            float[] cross = { 14f, L * 0.5f, L - 14f };
            for (int sdI = 0; sdI < 2; sdI++)
            {
                int sd = sdI == 0 ? -1 : 1;
                for (float u = 10f + sdI * 8f; u < L - 6f; u += 16f)
                {
                    bool nearPole = false; for (float pu = 8f + sdI * 14f; pu < L; pu += 28f) if (Mathf.Abs(pu - u) < 4f) nearPole = true;
                    foreach (var c in cross) if (Mathf.Abs(c - u) < 6f) nearPole = true;
                    if (nearPole || rnd.NextDouble() < 0.25) continue;   // 25%는 잘려 나간 빈 자리
                    var q = a + dir * u + nrm * sd * (ROAD + 1.3f);
                    if (Vector2.Distance(q, BaseC) < 90 || !Has("veg_tree_1")) continue;
                    string tn = rnd.NextDouble() < 0.6 ? "veg_tree_1" : "veg_tree_3";
                    AddProp("StreetTree", tn, q.x, q.y, (tn == "veg_tree_1" ? 7.9f : 5.4f) * (0.85f + (float)rnd.NextDouble() * 0.3f), new Vector3(0.6f, 0, 0.6f), (float)rnd.NextDouble() * 360, 0.05f, true, H(q.x, q.y) + W_UP - 0.05f); greenCount++;
                    for (int g = 0; g < 3; g++) { var gq = q + new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 1.2f; AddProp("Grass", "veg_grass_" + rnd.Next(3), gq.x, gq.y, 0.5f + (float)rnd.NextDouble() * 0.5f, Vector3.zero, (float)rnd.NextDouble() * 360, 0.02f, false, H(gq.x, gq.y) + W_UP); greenCount++; }
                }
                // 연석 틈(차도 쪽)·건물 밑에 잡초 줄
                for (float u = 4f; u < L - 4f; u += 2.2f)
                {
                    if (rnd.NextDouble() < 0.45) { var q = a + dir * (u + (float)rnd.NextDouble()) + nrm * sd * (ROAD - 0.15f - (float)rnd.NextDouble() * 0.3f); AddProp("Grass", "veg_grass_" + rnd.Next(3), q.x, q.y, 0.35f + (float)rnd.NextDouble() * 0.4f, Vector3.zero, (float)rnd.NextDouble() * 360, 0.02f, false, H(q.x, q.y) + A_UP); greenCount++; }
                    if (rnd.NextDouble() < 0.5) { var q = a + dir * (u + (float)rnd.NextDouble()) + nrm * sd * (WALK - 0.35f); AddProp("Grass", "veg_grass_" + rnd.Next(3), q.x, q.y, 0.5f + (float)rnd.NextDouble() * 0.6f, Vector3.zero, (float)rnd.NextDouble() * 360, 0.02f, false, H(q.x, q.y) + W_UP); greenCount++; }
                    if (rnd.NextDouble() < 0.06 && Has("ph_fern_02")) { var q = a + dir * u + nrm * sd * (WALK - 0.6f); AddProp("Grass", "ph_fern_02#" + rnd.Next(4), q.x, q.y, 0.6f + (float)rnd.NextDouble() * 0.4f, Vector3.zero, (float)rnd.NextDouble() * 360, 0.02f, false, H(q.x, q.y) + W_UP); greenCount++; }
                    if (rnd.NextDouble() < 0.05) { var q = a + dir * u + nrm * sd * (WALK - 0.9f); AddProp("Bush", "veg_bush_" + rnd.Next(2), q.x, q.y, 1.0f + (float)rnd.NextDouble() * 0.8f, new Vector3(1.5f, 0, 1.5f), (float)rnd.NextDouble() * 360, 0.05f, false, H(q.x, q.y) + W_UP); greenCount++; }
                }
                // 생활 소품: 쓰레기통(건물 앞), 분전함(전봇대 옆), 타이어·휠
                for (float u = 12f; u < L - 8f; u += 9f)
                {
                    double r = rnd.NextDouble(); var q = a + dir * u + nrm * sd * (WALK - 1.2f);
                    if (r < 0.18 && Has("ph_metal_trash_can")) AddProp("Trash", "ph_metal_trash_can#" + (rnd.NextDouble() < 0.6 ? 4 : 0), q.x, q.y, 0.91f, new Vector3(0.6f, 0, 0.6f), (float)rnd.NextDouble() * 360, 0.02f, true, H(q.x, q.y) + W_UP);
                    else if (r < 0.28 && Has("ph_old_tyre")) AddProp("Tyre", "ph_old_tyre", q.x, q.y, 0.6f, new Vector3(0.6f, 0, 0.6f), (float)rnd.NextDouble() * 360, 0.02f, false, H(q.x, q.y) + W_UP);
                    else if (r < 0.34 && Has("ph_utility_box_01")) { var q2 = a + dir * u + nrm * sd * (ROAD + 0.9f); AddProp("UtilBox", "ph_utility_box_01", q2.x, q2.y, 1.12f, new Vector3(0.6f, 0, 0.5f), Mathf.Atan2(-nrm.x * sd, -nrm.y * sd) * Mathf.Rad2Deg, 0.02f, true, H(q2.x, q2.y) + W_UP); }
                }
            }
            // 길 위 맨홀(가운데선 옆)
            for (float u = 20f; u < L - 10f; u += 37f) { if (!Has("ph_water_manhole_cover")) break; var q = a + dir * u + nrm * 1.6f; AddProp("Manhole", "ph_water_manhole_cover", q.x, q.y, 0.07f, Vector3.zero, (float)rnd.NextDouble() * 360, 0.055f, false, H(q.x, q.y) + A_UP + 0.02f); }
        }
        MukSetup.L($"REGION green {greenCount}");
    }
    static int meshN;
    static void AddMesh(string n, MB b, Vector2 at)
    {
        if (b.v.Count == 0) return;
        var m = b.Save($"{MukWorld.Env}/Korean/Mesh/street_{meshN++}.asset");
        objs.Add(new Obj { name = n, mesh = m, mats = b.keys, pos = new Vector3(at.x, 0, at.y), size = Vector3.zero, col = false });
    }
    static Vector3 G(Vector2 p, float up) => new Vector3(p.x, H(p.x, p.y) + up, p.y);
    const float ROAD = 4.5f, WALK = 9f, A_UP = 0.08f, W_UP = 0.2f, L_UP = 0.12f;
    public static int streetProps;
    static void Street()
    {
        meshN = 0; streetProps = 0; var rnd = new System.Random(2020);
        var poles = new List<(Vector3 p, Vector2 across)>[2];
        for (int si = 0; si < Urban.Length; si++)
        {
            Vector2 a = Urban[si][0], b = Urban[si][1], dir = (b - a).normalized, nrm = new Vector2(-dir.y, dir.x); float L = Vector2.Distance(a, b);
            float t0 = si == 0 ? 0 : -ROAD, t1 = L + (si == 0 ? ROAD : 0);   // 꺾이는 곳은 이어 붙도록 조금 겹침
            // 길과 인도 — 16m 덩어리(칸 씬 경계에 맞게 나눔)
            for (float c0 = t0; c0 < t1 - 0.01f; c0 += 16f)
            {
                float c1 = Mathf.Min(t1, c0 + 16f); var mb = new MB();
                for (float u = c0; u < c1 - 0.01f; u += 2f)
                {
                    float u1 = Mathf.Min(c1, u + 2f); Vector2 p0 = a + dir * u, p1 = a + dir * u1;
                    float[] xs = { -ROAD, 0, ROAD };
                    for (int k = 0; k + 1 < xs.Length; k++)   // v0.11: 아스팔트는 PBR(갈라진 도로 사진 재질, 5m마다 반복)
                        mb.QuadW(G(p0 + nrm * xs[k], A_UP), G(p0 + nrm * xs[k + 1], A_UP), G(p1 + nrm * xs[k + 1], A_UP), G(p1 + nrm * xs[k], A_UP), "road", 5f, Vector3.up);
                    foreach (int sd in new[] { -1, 1 })
                    {
                        Vector2 q0 = p0 + nrm * sd * ROAD, q1 = p1 + nrm * sd * ROAD, r0 = p0 + nrm * sd * WALK, r1 = p1 + nrm * sd * WALK;
                        mb.QuadW(G(q0, W_UP), G(r0, W_UP), G(r1, W_UP), G(q1, W_UP), "walk", 2.5f, Vector3.up);
                        mb.QuadW(G(q0, A_UP - 0.05f), G(q1, A_UP - 0.05f), G(q1, W_UP), G(q0, W_UP), "curb", 1.5f, new Vector3(-nrm.x * sd, 0, -nrm.y * sd));   // 연석 앞면(길 쪽)
                        mb.QuadW(G(r0, -0.3f), G(r1, -0.3f), G(r1, W_UP), G(r0, W_UP), "curb", 1.5f, new Vector3(nrm.x * sd, 0, nrm.y * sd));               // 인도 바깥 턱
                        mb.QuadW(G(q0, W_UP + 0.006f), G(q1, W_UP + 0.006f), G(q1 + nrm * sd * 0.25f, W_UP + 0.006f), G(q0 + nrm * sd * 0.25f, W_UP + 0.006f), "curb", 1.5f, Vector3.up);   // 연석 윗면(인도 쪽 25cm, 보도블록과 다른 돌)
                    }
                    bool worn = rnd.NextDouble() < 0.18;   // v0.10d: 닳아 끊긴 차선
                    // 가운데 노란 겹선
                    if (!worn) foreach (float off in new[] { -0.27f, 0.12f })
                        mb.Quad(G(p0 + nrm * off, L_UP), G(p0 + nrm * (off + 0.15f), L_UP), G(p1 + nrm * (off + 0.15f), L_UP), G(p1 + nrm * off, L_UP), UV_YEL, Vector3.up);
                    // 바깥 흰 실선(길 가장자리 30cm 안)
                    foreach (int sd in new[] { -1, 1 })
                    {
                        if (rnd.NextDouble() < 0.15) continue;
                        float o0 = sd * (ROAD - 0.45f), o1 = sd * (ROAD - 0.3f);
                        mb.Quad(G(p0 + nrm * o0, L_UP), G(p0 + nrm * o1, L_UP), G(p1 + nrm * o1, L_UP), G(p1 + nrm * o0, L_UP), UV_WHITE, Vector3.up);
                    }
                }
                // v0.10d 흙·모래가 쌓인 연석 가, 인도 바깥(건물 밑)의 이끼
                for (float u = c0; u < c1 - 0.01f; u += 2f)
                    foreach (int sd in new[] { -1, 1 })
                    {
                        var p = a + dir * (u + (float)rnd.NextDouble() * 2f);
                        // v0.11: 아틀라스 흙·이끼 얼룩은 실사 재질 위에서 종이 조각처럼 보여 뺌(물웅덩이만)
                        if (rnd.NextDouble() < 0.14) mb.Blob(p + nrm * sd * (1f + (float)rnd.NextDouble() * 3f), 0.8f + (float)rnd.NextDouble() * 1.5f, rnd, new Vector4(0, 0, 1, 1), q => G(q, L_UP + 0.014f), "puddle");   // v0.11 물웅덩이(길가 낮은 곳)
                    }
                AddMesh("Street", mb, a + dir * ((c0 + c1) * 0.5f));
            }
            // 횡단보도: 구간 끝 쪽과 가운데(길 방향으로 3m 긴 흰 줄 0.5m 간격)
            foreach (float tc in new[] { 14f, L * 0.5f, L - 14f })
            {
                var mb = new MB();
                for (float x = -ROAD + 0.6f; x < ROAD - 0.6f; x += 1f)
                {
                    Vector2 p0 = a + dir * (tc - 1.5f) + nrm * x, p1 = a + dir * (tc + 1.5f) + nrm * x;
                    mb.Quad(G(p0, L_UP + 0.01f), G(p0 + nrm * 0.5f, L_UP + 0.01f), G(p1 + nrm * 0.5f, L_UP + 0.01f), G(p1, L_UP + 0.01f), UV_WHITE, Vector3.up);
                }
                AddMesh("Crosswalk", mb, a + dir * tc);
                // 신호등: 횡단보도 양쪽 연석, 팔이 길 위로
                foreach (int sd in new[] { -1, 1 })
                {
                    if (rnd.NextDouble() < 0.35) continue;
                    var f = -nrm * sd; var foot = a + dir * (tc + sd * 2.6f) + nrm * sd * (ROAD + 0.7f);
                    var c = foot + f * 2.24f;   // 모델 상자 가운데 = 기둥에서 팔 쪽으로 2.24m
                    float yaw = Mathf.Atan2(f.y, -f.x) * Mathf.Rad2Deg;   // 모델의 팔(Blender +x) = 유니티 -x(glTFast가 x를 뒤집음)
                    AddProp("TrafficLight", "kr_st_tlight", c.x, c.y, 6.2f, new Vector3(0.6f, 0, 0.6f), yaw, 0.05f, false, H(foot.x, foot.y) + W_UP - 0.05f); streetProps++;
                }
            }
            // 전봇대: 인도 연석 쪽, 28m마다(양쪽 엇갈림)
            for (int sdI = 0; sdI < 2; sdI++)
            {
                int sd = sdI == 0 ? -1 : 1; if (poles[sdI] == null) poles[sdI] = new List<(Vector3, Vector2)>();
                for (float u = 8f + sdI * 14f; u < L - 4f; u += 28f)
                {
                    var q = a + dir * u + nrm * sd * (ROAD + 0.55f);   // 연석 쪽(건물 앞 차양·세로 간판과 겹치지 않게)
                    if (Vector2.Distance(q, BaseC) < 88 || Mathf.Abs(u - 14f) < 5f || Mathf.Abs(u - L * 0.5f) < 5f || Mathf.Abs(u - (L - 14f)) < 5f) continue;   // 신호등 자리 비움
                    float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;   // 가로대(모델 x)가 길을 가로지름
                    float gy = H(q.x, q.y) + W_UP - 0.05f;
                    AddProp("Pole", "kr_st_pole", q.x, q.y, 10f, new Vector3(0.5f, 0, 0.5f), yaw, 0.05f, true, gy); streetProps++;
                    poles[sdI].Add((new Vector3(q.x, gy, q.y), nrm));
                }
            }
            // 버려진 차: 차선 가장자리·인도에 비스듬히(가운데 3.4m는 비움 — 봇 길)
            int nc = 3 + rnd.Next(3);
            for (int k = 0; k < nc; k++)
            {
                float u = 10 + (float)rnd.NextDouble() * (L - 20); int sd = rnd.NextDouble() < 0.5 ? -1 : 1;
                bool walk = rnd.NextDouble() < 0.3; float lat = walk ? 6.4f : 3.0f + (float)rnd.NextDouble() * 0.35f;
                var q = a + dir * u + nrm * sd * lat; var fd = dir * (rnd.NextDouble() < 0.5 ? 1 : -1);
                float yaw = Mathf.Atan2(fd.x, fd.y) * Mathf.Rad2Deg + (float)(rnd.NextDouble() * 2 - 1) * (walk ? 55 : 10);
                int ci = rnd.Next(Cars.Length); for (int t = 0; t < 8 && Cars[ci].n == lastCar; t++) ci = rnd.Next(Cars.Length);   // v0.12b: 같은 차가 줄지어 서지 않게
                var cm = Cars[ci]; lastCar = cm.n;   // v0.12: 상자 같은 차 → Tripo 실사 차·Poly Haven 덮개 씌운 차
                AddProp("Car", cm.n, q.x, q.y, cm.h, new Vector3(2f, 0, cm.len), yaw, 0.02f, true, H(q.x, q.y) + (walk ? W_UP : A_UP)); streetProps++;
            }
            if (si == 1)   // 항구로 가는 길: 정류장과 멈춘 버스
            {
                float u = L * 0.32f; var q = a + dir * u + nrm * (ROAD + 2.2f); var f = -nrm;
                AddProp("BusStop", "kr_st_busstop", q.x, q.y, 3.3f, new Vector3(4.2f, 0, 1.5f), Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg, 0.02f, true, H(q.x, q.y) + W_UP);
                var bq = a + dir * (u + 3f) + nrm * 3.05f;
                AddProp("Bus", Has("tp_bus") ? "tp_bus" : "kr_st_bus", bq.x, bq.y, 3.1f, new Vector3(2.7f, 0, 11f), Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 4f, 0.02f, true, H(bq.x, bq.y) + A_UP); streetProps += 2;
            }
        }
        // v0.11 반사 프로브: 상가 구간을 따라 60m마다(높이 4m), 상자 크기 70×40×70(Spawn). size는 0 — 나무 막기·빈자리 찾기에 끼지 않게
        foreach (var sg in Urban)
        {
            float L = Vector2.Distance(sg[0], sg[1]);
            for (float u = 20f; u < L; u += 60f) { var q = Vector2.Lerp(sg[0], sg[1], u / L); objs.Add(new Obj { name = "ReflProbe", probe = true, pos = G(q, 4f), size = Vector3.zero, col = false }); }
        }
        // 전선: 같은 쪽 이웃 전봇대 사이 — 가로대 애자 4줄 + 아래 2줄, 처짐 0.7~1.1m
        float[] wx = { -1.05f, -0.35f, 0.35f, 1.05f, -0.8f, 0.8f }, wz = { 9.3f, 9.3f, 9.3f, 9.3f, 7.72f, 7.72f };
        int wires = 0;
        foreach (var side in poles)
        {
            if (side == null) continue;
            for (int i = 0; i + 1 < side.Count; i++)
            {
                var (pa, na) = side[i]; var (pb, nb) = side[i + 1];
                if (Vector3.Distance(pa, pb) > 40f) continue;   // 다른 구간 전봇대끼리는 잇지 않음
                var mb = new MB(); float sag = 0.7f + (float)rnd.NextDouble() * 0.4f;
                for (int w = 0; w < wx.Length; w++)
                {
                    Vector3 A = pa + new Vector3(na.x, 0, na.y) * wx[w] + Vector3.up * wz[w], B = pb + new Vector3(nb.x, 0, nb.y) * wx[w] + Vector3.up * wz[w];
                    const int SEG = 10; const float R = 0.025f;
                    for (int k = 0; k < SEG; k++)
                    {
                        float s0 = k / (float)SEG, s1 = (k + 1) / (float)SEG;
                        Vector3 P0 = Vector3.Lerp(A, B, s0) + Vector3.down * sag * 4 * s0 * (1 - s0), P1 = Vector3.Lerp(A, B, s1) + Vector3.down * sag * 4 * s1 * (1 - s1);
                        var fwd = (P1 - P0).normalized; var side1 = Vector3.Cross(fwd, Vector3.up).normalized * R; var up1 = Vector3.up * R;
                        foreach (float sg in new[] { 1f, -1f })   // 앞뒤 양면(한쪽만 그리면 반대편에서 사라짐)
                        {
                            mb.Quad(P0 + up1, P1 + up1, P1 - up1, P0 - up1, UV_WIRE, side1 * sg);    // 세로 판(옆에서 보임)
                            mb.Quad(P0 + side1, P1 + side1, P1 - side1, P0 - side1, UV_WIRE, Vector3.up * sg);   // 가로 판(아래·위에서 보임)
                        }
                    }
                }
                AddMesh("Wire", mb, new Vector2((pa.x + pb.x) * 0.5f, (pa.z + pb.z) * 0.5f)); wires++;
            }
        }
        MukSetup.L($"REGION street meshes {meshN} props {streetProps} wires {wires}");
    }
    // v0.10b: Blender 상가 키트(tools_opt/v10/build_sangga_v10.py, sg_manifest.json) — 폭 w, 깊이 d, 높이 h(m)
    static readonly (string n, float w, float d, float h)[] SG = {
        ("kr_sg_0", 12, 12, 20.72f), ("kr_sg_1", 7.5f, 9, 21.8f), ("kr_sg_2", 13.5f, 10, 18.7f), ("kr_sg_3", 13.5f, 10, 16.1f), ("kr_sg_4", 7.5f, 12, 15.6f), ("kr_sg_5", 12, 12, 15.6f), ("kr_sg_6", 7.5f, 9, 16.1f), ("kr_sg_7", 7.5f, 12, 21.8f), ("kr_sg_8", 12, 10, 19.2f), ("kr_sg_9", 7.5f, 10, 13), ("kr_sg_10", 13.5f, 9, 18.7f), ("kr_sg_11", 10.5f, 9, 16.1f), ("kr_sg_12", 9, 9, 14.52f), ("kr_sg_13", 10.5f, 12, 16.1f), ("kr_sg_14", 7.5f, 9, 17.62f), ("kr_sg_15", 10.5f, 10, 13), ("kr_sg_16", 12, 12, 16.1f), ("kr_sg_17", 12, 9, 15.6f), ("kr_sg_18", 12, 12, 16.1f), ("kr_sg_19", 10.5f, 9, 12.5f) };   // v0.11 키트(build_sangga_v11.py) sg_manifest.json
    public static int downtownCount;
    static void Downtown()
    {
        var rnd = new System.Random(1010); downtownCount = 0; var placed = new List<(Vector2 c, float r)>();
        foreach (var sgm in Urban)
        {
            Vector2 a = sgm[0], b = sgm[1], dir = (b - a).normalized, nrm = new Vector2(-dir.y, dir.x); float L = Vector2.Distance(a, b);
            foreach (int side in new[] { -1, 1 })
            {
                float t = 6f; int last = -1, last2 = -1;
                while (t < L - 6f)
                {
                    int ki; do ki = rnd.Next(SG.Length); while (ki == last || ki == last2);   // 바로 옆·두 칸 옆에 같은 건물 안 둠
                    last2 = last; last = ki; var k = SG[ki];
                    if (t + k.w > L - 6f) break;
                    float back = 9f + k.d * 0.5f + (float)rnd.NextDouble() * 0.6f;   // 길 가운데에서 9m(차도 4.5 + 인도 4.5) 뒤가 건물 앞면
                    var c = a + dir * (t + k.w * 0.5f) + nrm * side * back;
                    var f = -nrm * side; float yaw = Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg;
                    float r = Mathf.Max(k.w, k.d) * 0.5f;
                    bool ok = Vector2.Distance(c, BaseC) > 92 + r && H(c.x, c.y) > 1.6f && RoadDist(c.x, c.y) > back - 1.5f;   // 기지 벽 밖, 물 밖, 다른 길을 막지 않음
                    foreach (var tw in Towers) if (Vector2.Distance(c, tw.p) < r + 20f) ok = false;   // v0.10d 아파트 자리
                    if (ok) { float hmin = 1e9f, hmax = -1e9f; for (int i = 0; i < 8; i++) { float an = i * Mathf.PI / 4; float hh = H(c.x + Mathf.Cos(an) * r, c.y + Mathf.Sin(an) * r); hmin = Mathf.Min(hmin, hh); hmax = Mathf.Max(hmax, hh); } ok = hmax - hmin < 3.5f; }
                    if (ok) { AddProp("Sangga", k.n, c.x, c.y, k.h, new Vector3(k.w, 0, k.d), yaw, 0.15f); downtownCount++; placed.Add((c, r)); }
                    t += k.w + (rnd.NextDouble() < 0.18 ? 3.5f + (float)rnd.NextDouble() * 2f : 0.2f + (float)rnd.NextDouble() * 0.6f);   // 가끔 골목
                }
            }
        }
        int front = downtownCount;
        // v0.10e 뒷골목 블록: 길에서 2·3번째 줄(골목 4m 사이). 큰길 한 줄만 있으면 뒤가 풀밭이라 '길 하나짜리 세트장'처럼 보였음
        var rnd2 = new System.Random(1011);
        foreach (var sgm in Urban)
        {
            Vector2 a = sgm[0], b = sgm[1], dir = (b - a).normalized, nrm = new Vector2(-dir.y, dir.x); float L = Vector2.Distance(a, b);
            for (int row = 1; row <= 2; row++)
                foreach (int side in new[] { -1, 1 })
                {
                    float t = 4f + (float)rnd2.NextDouble() * 6f; int last = -1;
                    while (t < L - 6f)
                    {
                        int ki; do ki = rnd2.Next(SG.Length); while (ki == last); last = ki; var k = SG[ki];
                        if (t + k.w > L - 4f) break;   // 구간 끝 너머(항구로 내려가는 길)를 막지 않음
                        float back = 9f + row * 16.5f + k.d * 0.5f;   // 앞줄 깊이 최대 12m + 골목 4.5m
                        var c = a + dir * (t + k.w * 0.5f) + nrm * side * back;
                        var f = -nrm * side; float yaw = Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg + (float)(rnd2.NextDouble() * 6 - 3);
                        float r = Mathf.Max(k.w, k.d) * 0.5f;
                        bool ok = rnd2.NextDouble() > 0.12 && Vector2.Distance(c, BaseC) > 92 + r && H(c.x, c.y) > 1.6f && RoadDist(c.x, c.y) > back - 1.5f && UrbanDist(c.x, c.y) > back - 1.5f;   // 12%는 빈 터
                        foreach (var tw in Towers) if (Vector2.Distance(c, tw.p) < r + 20f) ok = false;
                        if (ok) foreach (var (pc, pr) in placed) if (Vector2.Distance(c, pc) < (r + pr) * 0.85f) { ok = false; break; }   // 다른 구간 줄과 겹침(꺾이는 안쪽)
                        if (ok) { float hmin = 1e9f, hmax = -1e9f; for (int i = 0; i < 8; i++) { float an = i * Mathf.PI / 4; float hh = H(c.x + Mathf.Cos(an) * r, c.y + Mathf.Sin(an) * r); hmin = Mathf.Min(hmin, hh); hmax = Mathf.Max(hmax, hh); } ok = hmax - hmin < 4.5f; }
                        if (ok) { AddProp("Sangga", k.n, c.x, c.y, k.h, new Vector3(k.w, 0, k.d), yaw, 0.4f); downtownCount++; placed.Add((c, r)); }
                        t += k.w + (rnd2.NextDouble() < 0.3 ? 3.5f + (float)rnd2.NextDouble() * 3f : 0.4f + (float)rnd2.NextDouble() * 0.8f);
                    }
                }
        }
        MukSetup.L($"REGION downtown {downtownCount} (front {front}, back {downtownCount - front})");
    }
    static void AddProp(string n, string prop, float x, float z, float height, Vector3 foot, float yaw, float sink = 0.3f, bool col = true, float fixedY = float.NaN)
    {
        float r = Mathf.Max(foot.x, foot.z) * 0.5f, gy = H(x, z);
        if (float.IsNaN(fixedY)) { for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; gy = Mathf.Min(gy, H(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r)); } }
        else gy = fixedY;
        objs.Add(new Obj { name = n, prop = prop, ph = height, pos = new Vector3(x, gy - sink, z), size = new Vector3(foot.x, height, foot.z), yaw = yaw, col = col });
    }
    static void Spawn(Obj o, Transform parent)
    {
        if (o.mesh)   // v0.10c: 길·전선처럼 코드로 만든 그물(아틀라스 재질)
        {
            var mg = new GameObject(o.name); mg.transform.SetParent(parent, false);
            mg.AddComponent<MeshFilter>().sharedMesh = o.mesh;
            var mr = mg.AddComponent<MeshRenderer>(); mr.shadowCastingMode = o.name == "Wire" ? ShadowCastingMode.Off : ShadowCastingMode.On;
            mr.sharedMaterials = (o.mats ?? new[] { "atlas" }).Select(k => k == "atlas" ? MukWorld.SgMat() : k == "puddle" ? MukWorld.PuddleMat() : MukWorld.PbrMat(k)).ToArray();
            mg.isStatic = true; return;
        }
        if (o.probe)   // v0.11 반사 프로브: 유리·젖은 길에 주변이 비치게(불러올 때 한 번 찍음)
        {
            var pg = new GameObject("ReflProbe"); pg.transform.SetParent(parent, false); pg.transform.position = o.pos;
            var rp = pg.AddComponent<ReflectionProbe>(); rp.mode = ReflectionProbeMode.Realtime; rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; rp.size = new Vector3(70, 40, 70); rp.resolution = 128; rp.boxProjection = false; rp.importance = 1;
            rp.farClipPlane = 400f; rp.shadowDistance = 0f; rp.hdr = true;
            return;
        }
        if (o.prop != null)
        {
            var pg = MukWorld.Prop(o.prop, o.pos, o.ph, o.yaw, parent, o.col, 999f);
            if (pg) { pg.name = o.name; foreach (var t in pg.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true; return; }
            MukSetup.L("REGION missing prop " + o.prop);
            o.t = PrimitiveType.Cube; o.m = mHouse; o.pos.y += o.ph * 0.5f - o.size.y * 0.5f;
        }
        var go = GameObject.CreatePrimitive(o.t); go.name = o.name; go.transform.SetParent(parent, false);
        var s = o.size; float halfH = s.y * 0.5f;
        go.transform.position = o.pos + Vector3.up * halfH;
        go.transform.rotation = Quaternion.Euler(o.pitch, o.yaw, 0);
        go.transform.localScale = o.t == PrimitiveType.Cylinder ? new Vector3(s.x, s.y * 0.5f, s.z) : s;
        go.GetComponent<Renderer>().sharedMaterial = o.m;
        if (!o.col) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (o.hidden) Object.DestroyImmediate(go.GetComponent<Renderer>());
        go.isStatic = true;
    }

    // v0.9a: 지도 그림 굽기 — 지형 규칙(텍스처 평균색) + 음영 + 물 깊이 + 물체 발자국 → Resources/Map/dongnae.png
    // v0.9b: p 둘레에서 물체 발자국과 clear m 이상 떨어지고 물(높이<0.5)이 아닌 가장 가까운 자리(나선 탐색)
    static Vector2 FreeSpot(Vector2 p, float clear)
    {
        bool Free(Vector2 q)
        {
            if (H(q.x, q.y) < 0.5f) return false;
            foreach (var o in objs)
            {
                if (o.hidden || !o.col) continue;
                float yaw = o.yaw * Mathf.Deg2Rad, cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);
                float dx = q.x - o.pos.x, dz = q.y - o.pos.z, lx = dx * cs - dz * sn, lz = dx * sn + dz * cs;
                if (Mathf.Abs(lx) < o.size.x / 2 + clear && Mathf.Abs(lz) < o.size.z / 2 + clear) return false;
            }
            return true;
        }
        if (Free(p)) return p;
        for (float r = 2; r < 80; r += 2)
            for (int a = 0; a < 24; a++) { var q = p + new Vector2(Mathf.Cos(a * Mathf.PI / 12), Mathf.Sin(a * Mathf.PI / 12)) * r; if (Free(q)) return q; }
        return p;
    }

    static void BakeMap()
    {
        const int N = 1024; float size = TILE * NX, step = size / N;
        // 높이를 6m 격자로 먼저 구해 두고 보간(H를 픽셀마다 부르면 느림)
        const int G = 257; float gs = size / (G - 1); var hg = new float[G, G];
        for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) hg[j, i] = H(X0 + i * gs, Z0 + j * gs);
        float HF(float x, float z)
        {
            float fx = Mathf.Clamp((x - X0) / gs, 0, G - 1.001f), fz = Mathf.Clamp((z - Z0) / gs, 0, G - 1.001f);
            int i = (int)fx, j = (int)fz; float a = fx - i, c = fz - j;
            return Mathf.Lerp(Mathf.Lerp(hg[j, i], hg[j, i + 1], a), Mathf.Lerp(hg[j + 1, i], hg[j + 1, i + 1], a), c);
        }
        var px = new Color32[N * N]; var sun = new Vector3(-0.55f, 0.75f, 0.4f).normalized;
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                float x = X0 + (i + 0.5f) * step, z = Z0 + (j + 0.5f) * step, h = HF(x, z);
                Color c;
                if (h < -0.4f)
                {
                    float dep = Mathf.Clamp01(-h / 14f);
                    c = Color.Lerp(new Color(0.42f, 0.78f, 0.80f), new Color(0.12f, 0.33f, 0.52f), Mathf.Sqrt(dep));
                }
                else
                {
                    c = FarColor(x, z, HF).gamma;
                    float hx = HF(x + 4, z) - HF(x - 4, z), hz = HF(x, z + 4) - HF(x, z - 4);
                    var n = new Vector3(-hx, 8f, -hz).normalized; float sh = Mathf.Clamp01(Vector3.Dot(n, sun));
                    c *= Mathf.Lerp(0.62f, 1.12f, sh);
                    c = Color.Lerp(c, new Color(0.95f, 0.92f, 0.85f), 0.12f);   // 종이 느낌으로 살짝 바램
                    if (h < 0.6f) c = Color.Lerp(c, new Color(0.95f, 0.98f, 0.95f), 0.35f);   // 물가 흰 띠
                }
                // 높이 등고선(20m마다, 옅게)
                if (h > 1f) { float f = Mathf.Repeat(h, 20f); if (f < 0.6f) c *= 0.9f; }
                c.a = 1; px[j * N + i] = c;
            }
        // 물체 발자국(건물·벽·컨테이너): 회전 사각형을 진한 색으로
        foreach (var o in objs)
        {
            if (o.hidden || o.size.x * o.size.z < 6f || o.name == "Parasol" || o.name == "Boardwalk" || o.name == "Pole" || o.name == "Lamp" || o.name == "Crystal" || o.name == "Boat") continue;
            Color oc = o.name == "House" ? new Color(0.55f, 0.42f, 0.36f) : o.name == "Container" ? new Color(0.45f, 0.38f, 0.36f) : new Color(0.34f, 0.37f, 0.42f);
            float yaw = o.yaw * Mathf.Deg2Rad, cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw), hx = o.size.x / 2, hz = o.size.z / 2, ext = Mathf.Sqrt(hx * hx + hz * hz);
            int i0 = Mathf.FloorToInt((o.pos.x - ext - X0) / step), i1 = Mathf.CeilToInt((o.pos.x + ext - X0) / step);
            int j0 = Mathf.FloorToInt((o.pos.z - ext - Z0) / step), j1 = Mathf.CeilToInt((o.pos.z + ext - Z0) / step);
            for (int j = Mathf.Max(0, j0); j <= Mathf.Min(N - 1, j1); j++)
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(N - 1, i1); i++)
                {
                    float dx = X0 + (i + 0.5f) * step - o.pos.x, dz = Z0 + (j + 0.5f) * step - o.pos.z;
                    float lx = dx * cs - dz * sn, lz = dx * sn + dz * cs;   // 유니티 yaw(시계 방향)를 되돌림
                    if (Mathf.Abs(lx) <= hx && Mathf.Abs(lz) <= hz) px[j * N + i] = oc;
                }
        }
        var tex = new Texture2D(N, N, TextureFormat.RGB24, false); tex.SetPixels32(px); tex.Apply();
        Directory.CreateDirectory("Assets/Resources/Map");
        string path = "Assets/Resources/Map/dongnae.png";
        File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 1024; ti.sRGBTexture = true;
        ti.SaveAndReimport();
        MukSetup.L("REGION map baked " + path);
    }

    static void Layout()
    {
        // 전진기지: 외벽(남쪽 문), 지휘 탑, 막사, 이음문
        var b = BaseC;
        for (int k = 0; k < 44; k++)
        {
            float a = k / 44f * Mathf.PI * 2; float ad = a * Mathf.Rad2Deg; if (Mathf.Abs(Mathf.DeltaAngle(ad, Mathf.Round(ad / 90) * 90)) < 18) continue;   // 동서남북 문
            AddProp("BaseWall", "kr_basewall", b.x + Mathf.Cos(a) * 80, b.y + Mathf.Sin(a) * 80, 5.35f, new Vector3(12, 0, 2), 90 - a * Mathf.Rad2Deg, 0.6f);   // v0.8c Blender 방벽(12m)
        }
        // v0.8c: Tripo 모델(지휘탑·막사·이음문)
        AddProp("CommandTower", "kr_outpost_tower", b.x, b.y + 30, 21f, new Vector3(10, 0, 10), 180f, 0.2f);
        for (int k = 0; k < 4; k++) AddProp("Barrack", "kr_barracks", b.x - 45 + k * 20, b.y - 30, 5.5f, new Vector3(16, 0, 9), 90f, 0.2f);
        for (int k = 0; k < 3; k++) AddProp("Barrack", "kr_barracks", b.x + 42, b.y + 10 - k * 18, 5.0f, new Vector3(9, 0, 14), 180f + (k - 1) * 4f, 0.2f);
        foreach (var g in Gates) AddProp("Ieummun", "kr_ieummun", g.p.x, g.p.y, 7.5f, new Vector3(6, 0, 3), 0f, 0.15f);
        // v0.9a: 광장 의뢰판(1부 의뢰 받기·보고) — Story/part1.json의 board·report 위치와 같아야 함
        AddProp("Board", "kr_board", b.x + 12, b.y + 18, 2.76f, new Vector3(3, 0, 0.7f), 180f, 0.05f);   // Blender 의뢰판, 남쪽(광장 입구)을 봄
        // v0.9a 1부 의뢰 자리(Story/part1.json과 같은 좌표): 해변 3번 망루 옆 보급 상자, 산복도로 꼭대기 신호기
        AddProp("Supply", "kr_crates", 244, 266, 1.9f, new Vector3(2.4f, 0, 2), 20f, 0.05f);
        AddProp("Signal", "kr_signal", -427, 394, 5.75f, new Vector3(1, 0, 1), 200f, 0.2f);
        // v0.8c: 기지 채움(Blender 소품) — 문마다 깃대 2·방호벽·모래주머니, 광장 가로등 고리, 트럭, 보급 상자
        for (int gi = 0; gi < 4; gi++)
        {
            float a = gi * Mathf.PI / 2; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var lat = new Vector2(-dir.y, dir.x);
            float yawOut = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;   // 바깥을 봄
            foreach (int sd in new[] { -1, 1 })
            {
                var fp = b + dir * 74 + lat * sd * 16; AddProp("Flag", "kr_flagpole", fp.x, fp.y, 10.2f, new Vector3(1.2f, 0, 1.2f), yawOut + 90, 0.2f);
                var bp = b + dir * 86 + lat * sd * 11; AddProp("Barrier", "kr_barrier", bp.x, bp.y, 1.06f, new Vector3(3, 0, 0.6f), yawOut + 90, 0.05f);
                var sp = b + dir * 92 + lat * sd * 19; AddProp("Sandbag", "kr_sandbag", sp.x, sp.y, 0.9f, new Vector3(4, 0, 1), yawOut + 180 - sd * 12, 0.05f);
            }
        }
        for (int k = 0; k < 12; k++)
        {
            float a = (k + 0.5f) / 12f * Mathf.PI * 2; var lp = b + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 58;
            AddProp("Lamp", "kr_lamp", lp.x, lp.y, 7.05f, new Vector3(0.5f, 0, 0.5f), Mathf.Atan2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Rad2Deg, 0.2f);   // 팔이 광장 쪽
        }
        for (int k = 0; k < 3; k++) AddProp("Truck", "kr_truck", b.x + 28 + k * 5, b.y - 52, 3.38f, new Vector3(2.5f, 0, 7), 180f + (R() - 0.5f) * 6, 0.1f);
        for (int k = 0; k < 6; k++) { var cp = b + new Vector2(-55 + (k % 3) * 4.5f, 18 + (k / 3) * 4f); AddProp("Crates", "kr_crates", cp.x, cp.y, 1.9f + R() * 0.3f, new Vector3(2.4f, 0, 2), R() * 20 - 10, 0.05f); }
        // 해운대 해변: 망루·파라솔·데크
        for (int k = 0; k < 6; k++) { float z = 160 + k * 50; float x = 335 - 40 - (z > 200 && z < 400 ? 40 : 0) - 30; AddProp("Lifeguard", "kr_lifeguard", x, z, 6.5f, new Vector3(3, 0, 3), 90f, 0.1f); }   // 바다(동쪽)를 봄
        for (int k = 0; k < 30; k++) { float z = 150 + R() * 280, x = 250 + R() * 50; AddProp("Parasol", k % 2 == 0 ? "kr_parasol_red" : "kr_parasol_teal", x, z, 2.55f, new Vector3(3, 0, 3), R() * 360f, 0.05f, false); }
        for (int k = 0; k < 30; k++) { float bz = 140 + k * 10 - 15 + 5; AddProp("Boardwalk", "kr_boardwalk", 210, bz, 0.9f, new Vector3(4, 0, 10), 0f, 0f, false, H(210, bz) + 0.12f - 0.9f); }   // v0.8c 나무 데크(10m 칸)
        // 수영강 다리 2개(강 방향에 수직)
        Bridge(BridgeA); Bridge(BridgeB);
        // 이기대 절벽: 등대, 난간, 정자
        AddProp("Lighthouse", "kr_lighthouse", 280, -390, 16f, new Vector3(6, 0, 6), 210f, 0.3f);
        AddProp("Pavilion", "kr_pavilion", 200, -330, 7f, new Vector3(8, 0, 8), 200f, 0.25f);
        // 부산항: 창고 두 줄 사이 길, 컨테이너 더미, 크레인
        for (int k = 0; k < 6; k++) AddProp("Warehouse", "kr_warehouse", -520 + k * 80, -390, 12f, new Vector3(40, 0, 22), k % 2 == 0 ? 90f : 270f, 0.2f);   // 모델 긴 축이 z → 90°로 동서 방향
        for (int k = 0; k < 5; k++) AddProp("Warehouse", "kr_warehouse", -500 + k * 85, -270, 10.5f, new Vector3(36, 0, 20), k % 2 == 0 ? 90f : 270f, 0.2f);
        // 부두에 묶인 어선(물 위, 충돌 없음)
        for (int k = 0; k < 7; k++) { float x = -560 + k * 70 + R() * 15; float z = -440; for (int t = 0; t < 40 && Coast(x, z) > -6; t++) z -= 2; AddProp("Boat", "kr_boat", x, z - 4, 4.5f, new Vector3(9, 0, 3), 80f + R() * 20f, 0f, false, -0.6f); }
        var conts = new[] { mCont1, mCont2, mCont3 };
        for (int k = 0; k < 40; k++)
        {
            float x = -540 + (k % 10) * 46 + R() * 8, z = -318 - (k / 10) * 4.5f + (k / 20) * 30;
            int stack = 1 + (int)(R() * 3);
            string[] cn = { "kr_cont_red", "kr_cont_blue", "kr_cont_green" }; float g0 = H(x, z);
            for (int s = 0; s < stack; s++) AddProp("Container", cn[(k + s) % 3], x, z, 2.6f, new Vector3(12, 0, 2.5f), (R() - 0.5f) * 4f, 0f, true, g0 + s * 2.6f);
        }
        // v0.8c: 비어 보이던 동쪽·서쪽 항만에 컨테이너 무리 추가(창고 줄 z -390/-270 사이)
        for (int c = 0; c < 10; c++)
        {
            float cx = -580 + c * 55 + R() * 10, cz = -352 + R() * 8; string[] cn2 = { "kr_cont_red", "kr_cont_blue", "kr_cont_green" };
            for (int r = 0; r < 3; r++)
            {
                float x = cx, z = cz + r * 2.7f; float g0 = H(x, z); int st = 1 + (int)(R() * 3);
                for (int s2 = 0; s2 < st; s2++) AddProp("Container", cn2[(c + r + s2) % 3], x, z, 2.6f, new Vector3(12, 0, 2.5f), 90f * (c % 2) + (R() - 0.5f) * 3f, 0f, true, g0 + s2 * 2.6f);
            }
        }
        // v0.8c: 항만 가로등(창고 줄 사이 길 양쪽)·트럭·상자 더미
        for (int k = 0; k < 14; k++) { float x = -560 + k * 38; AddProp("Lamp", "kr_lamp", x, -306, 7.05f, new Vector3(0.5f, 0, 0.5f), 180f, 0.2f); AddProp("Lamp", "kr_lamp", x + 19, -372, 7.05f, new Vector3(0.5f, 0, 0.5f), 0f, 0.2f); }
        for (int k = 0; k < 6; k++) AddProp("Truck", "kr_truck", -545 + k * 82 + R() * 10, -292, 3.38f, new Vector3(2.5f, 0, 7), 90f + (R() - 0.5f) * 10, 0.1f);
        for (int k = 0; k < 16; k++) { float x = -560 + R() * 500, z = (k % 2 == 0 ? -376 : -284) + R() * 4; AddProp("Crates", "kr_crates", x, z, 1.8f + R() * 0.4f, new Vector3(2.4f, 0, 2), R() * 360f, 0.05f); }
        for (int k = 0; k < 3; k++)
        {
            float x = -450 + k * 170, z = -440;
            AddProp("Crane", "kr_crane", x, z, 34f, new Vector3(18, 0, 8), 180f, 0.3f, false);   // 붐이 바다(남쪽)로
        }
        // 산복도로 마을: 남북 큰 길(x=-430) 양옆 계단식 집
        // v0.14h: Tripo 집 3종 무작위 70채(툰 재질·같은 모양 반복) → PBR 집 키트 12종(tools_opt/v14/build_house_v14.py) 촘촘히 240채(150채는 듬성해 보였음)
        //   언덕 아래(바깥)를 보고, 서로 8.5m 이상 띄움. 모르는 키트가 없으면(파일이 없으면) 예전 Tripo 집
        var houses = new List<Vector2>();
        bool kitH = Has("kr_sgh_0");
        for (int k = 0, tries = 0; k < (kitH ? 240 : 70) && tries < 4000; tries++)
        {
            float a = R() * Mathf.PI * 2, r = 28 + Mathf.Sqrt(R()) * 205;
            float x = VillageC.x + Mathf.Cos(a) * r, z = VillageC.y + Mathf.Sin(a) * r;
            if (Mathf.Abs(x - VillageC.x) < 18) continue;   // 큰 길
            // v0.15: 집이 길을 막지 않게 — 모든 길에서 9m, 마을 가운데에서 동쪽 침식 구역으로 내려가는 길목에서 10m (240채 첫 판에서 순회 봇이 (-332,315)에 130초 갇힘)
            if (kitH && (RoadDist(x, z) < 9f || SegDist(new Vector2(x, z), new Vector2(-430, 255), new Vector2(-80, 485)) < 10f)) continue;
            float face = Mathf.Atan2(x - VillageC.x, z - VillageC.y) * Mathf.Rad2Deg + (R() - 0.5f) * 20f;
            if (kitH)
            {
                bool near = false; foreach (var q in houses) if ((q - new Vector2(x, z)).sqrMagnitude < 72f) { near = true; break; }
                if (near) continue;
                var hk = HouseKit[(int)(R() * HouseKit.Length) % HouseKit.Length];
                AddProp("House", hk.n, x, z, hk.h, new Vector3(hk.w, 0, hk.d), face, 0.2f);
                houses.Add(new Vector2(x, z)); k++; continue;
            }
            int kind = (int)(R() * 3);
            if (kind == 0) AddProp("House", "kr_house_a", x, z, 7.5f + R(), new Vector3(8, 0, 7), face, 0.4f);
            else if (kind == 1) AddProp("House", "kr_house_b", x, z, 5.5f + R() * 0.8f, new Vector3(8, 0, 6), face, 0.4f);
            else AddProp("House", "kr_house_c", x, z, 10f + R() * 1.5f, new Vector3(5, 0, 5), face, 0.4f);
            k++;
        }
        MukSetup.L($"REGION village houses {(kitH ? houses.Count : 70)} kit={kitH}");
        // 프롤로그 소품 재사용: 전봇대(길가), 포장마차(해변 입구), 스쿠터·쓰레기통(마을 큰길)
        foreach (var rd in Roads)
            for (int i = 0; i + 1 < rd.Length; i++)
            {
                var d = rd[i + 1] - rd[i]; int n = Mathf.FloorToInt(d.magnitude / 32f); var side = new Vector2(d.y, -d.x).normalized;
                for (int k = 1; k <= n; k++) { var p = rd[i] + d * (k / (float)(n + 1)) + side * 5.2f; if (RiverDist(p.x, p.y) < 30 || H(p.x, p.y) < 1 || UrbanDist(p.x, p.y) < 14) continue; AddProp("Pole", "kr_pole", p.x, p.y, 8.6f, new Vector3(1, 0, 1), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0.2f); }
            }
        AddProp("Pocha", "kr_pocha", 252, 268, 2.7f, new Vector3(4, 0, 3), 135f, 0.1f);
        for (int k = 0; k < 8; k++) { float z = VillageC.y - 240 + k * 30, x = VillageC.x + (k % 2 == 0 ? 11 : -11); AddProp(k % 3 == 0 ? "Scooter" : "Trash", k % 3 == 0 ? "kr_scooter" : "kr_trash", x, z, k % 3 == 0 ? 1.25f : 1.05f, new Vector3(1.5f, 0, 1.5f), (k % 2 == 0 ? -90 : 90) + R() * 20, 0.05f); }
        // 침식 구역: 붉은 결정 무리
        for (int k = 0; k < 40; k++)
        {
            float a = R() * Mathf.PI * 2, r = R() * 110;
            float x = ErosionC.x + Mathf.Cos(a) * r, z = ErosionC.y + Mathf.Sin(a) * r;
            float s = 1.5f + R() * 4;
            AddProp("Crystal", "kr_crystal", x, z, s * 1.6f, new Vector3(s, 0, s), R() * 360, 0.3f, s > 3f);
        }
        // 길은 v0.8c부터 상자가 아니라 지형 '흙길' 레이어로 칠함(Roads, Weights)
    }

    const float BridgeSegH = 11.81f, BridgeSegBelow = 10.5f;   // kr_bridge_seg 높이·상판 아래 길이(Blender 출력으로 확인)
    static void Bridge(Vector2 c)
    {
        var axis = BridgeAxis(c, out float yaw);   // 강에 수직
        float hA = H(c.x + axis.x * 45, c.y + axis.y * 45), hB = H(c.x - axis.x * 45, c.y - axis.y * 45);
        float deck = Mathf.Max(hA, hB, 1.5f) + 0.3f;
        objs.Add(new Obj { name = "BridgeCol", t = PrimitiveType.Cube, pos = new Vector3(c.x, deck - 0.8f, c.y), size = new Vector3(8, 0.8f, 96), yaw = yaw, m = mConcrete, col = true, hidden = true });
        for (int s = -1; s <= 1; s += 2) objs.Add(new Obj { name = "RailCol", t = PrimitiveType.Cube, pos = new Vector3(c.x + Mathf.Cos(yaw * Mathf.Deg2Rad) * 3.8f * s, deck, c.y - Mathf.Sin(yaw * Mathf.Deg2Rad) * 3.8f * s), size = new Vector3(0.3f, 1.3f, 96), yaw = yaw, m = mWhite, col = true, hidden = true });
        // v0.8c: 보이는 다리 = Blender 다리 칸(12m) 8개. 모델 원점은 상판 윗면, 아래로 교각 10.5m → 바닥 = deck - 10.5
        for (int k = 0; k < 8; k++)
        {
            var p = c + axis * (-42 + k * 12);
            objs.Add(new Obj { name = "BridgeSeg", prop = "kr_bridge_seg", ph = BridgeSegH, pos = new Vector3(p.x, deck - BridgeSegBelow, p.y), size = new Vector3(8, BridgeSegH, 12), yaw = yaw, col = false });
        }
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
        // v0.10d: 해 질 녘(목표 그림 street_b) — 낮은 금빛 해, 따뜻한 안개. 해는 기지→항구 길(남서)을 바라볼 때 앞쪽
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.9f, 0.78f); sun.intensity = 1.5f;   // v0.11: PBR 재질에선 v0.10 금빛이 너무 주황 → 조금 덜 붉게
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f; sun.transform.rotation = Quaternion.Euler(24f, 28f, 0f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.6f, 0.62f, 0.72f);
        RenderSettings.ambientEquatorColor = new Color(0.64f, 0.6f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.28f, 0.24f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 60; RenderSettings.fogEndDistance = 1100;
        RenderSettings.fogColor = new Color(0.84f, 0.78f, 0.7f);   // v0.11: 덜 주황(실사 재질에선 화면 전체가 갈색으로 뭉침)
        string sp = $"{Dir}/Sky2.mat";   // v0.8c: 툰 구름 하늘(Muk/Sky)
        AssetDatabase.DeleteAsset(sp);
        var sky = new Material(Shader.Find("Muk/Sky") ?? Shader.Find("Skybox/Procedural"));
        if (sky.HasProperty("_Zenith"))   // v0.10d 해 질 녘 하늘
        {
            sky.SetColor("_Zenith", new Color(0.34f, 0.46f, 0.68f)); sky.SetColor("_Horizon", new Color(0.98f, 0.8f, 0.58f)); sky.SetColor("_Below", new Color(0.86f, 0.74f, 0.6f));
            sky.SetColor("_SunColor", new Color(1f, 0.86f, 0.62f)); sky.SetFloat("_SunSize", 0.997f);
            sky.SetColor("_CloudLit", new Color(1f, 0.86f, 0.7f)); sky.SetColor("_CloudShade", new Color(0.6f, 0.54f, 0.6f)); sky.SetFloat("_CloudCover", 0.52f);
        }
        AssetDatabase.CreateAsset(sky, sp);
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
                var cl = new Color[N * N];
                for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { v[j * N + i] = new Vector3(i * step, H(x0 + i * step, z0 + j * step) - 0.3f, j * step); cl[j * N + i] = FarColor(x0 + i * step, z0 + j * step, H); }
                for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++) { int a = j * N + i; t.AddRange(new[] { a, a + N, a + 1, a + 1, a + N, a + N + 1 }); }
                var m = new Mesh { name = $"far_{tx}_{tz}" }; m.vertices = v; m.colors = cl; m.triangles = t.ToArray(); m.RecalculateNormals();
                m.RecalculateBounds();
                string p = $"{Dir}/Far/far_{tx}_{tz}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
                var go = new GameObject($"Far_{tx}_{tz}"); go.transform.SetParent(root, false); go.transform.position = new Vector3(x0, 0, z0);
                go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mFar; mr.shadowCastingMode = ShadowCastingMode.Off;
                go.isStatic = true;
                // v0.13: 먼 나무 = 교차 판 2장 임포스터(잎 카드 나무를 옆에서 찍은 그림). 예전 팔면체 덩어리는 "둥글기만 해서 짜친다"
                if (farTrees.TryGetValue(tz * NX + tx, out var trees) && trees.Count > 0 && mFarTree)
                {
                    var tg = new GameObject("FarTrees"); tg.transform.SetParent(go.transform, false);
                    var tm = FarTreeMesh(trees, new Vector3(x0, 0, z0)); tm.name = $"fartree_{tx}_{tz}";
                    string tp = $"{Dir}/Far/fartree_{tx}_{tz}.asset"; AssetDatabase.DeleteAsset(tp); AssetDatabase.CreateAsset(tm, tp);
                    tg.AddComponent<MeshFilter>().sharedMesh = tm; var tr2 = tg.AddComponent<MeshRenderer>(); tr2.sharedMaterial = mFarTree; tr2.shadowCastingMode = ShadowCastingMode.Off; tg.isStatic = true;
                    farTreeN += trees.Count;
                }
                res[tz * NX + tx] = go;
            }
        return res;
    }

    // 임포스터 아틀라스(tools_opt/v13/render_impostors.py): 4칸 = veg_tree_0,1,2,3, 칸 한 변(m) = ImpFrame
    static readonly float[] ImpFrame = { 9.96f, 8.08f, 12.37f, 5.49f };
    static Material mFarTree; static int farTreeN;
    static Mesh FarTreeMesh(List<Vector4> trees, Vector3 o)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        foreach (var tr in trees)
        {
            float sc = Mathf.Abs(tr.w); bool tall = tr.w > 0;
            int hsh = Mathf.Abs((int)(tr.x * 7.31f) ^ (int)(tr.z * 3.17f));
            int k = tall ? (hsh % 2 == 0 ? 2 : 0) : (hsh % 2 == 0 ? 1 : 3);   // 키 큰 자리(예전 소나무) = 12m·10m 나무, 활엽수 자리 = 8m·5.5m
            float f = ImpFrame[k] * sc * 0.95f, hw = f * 0.5f;
            var b = new Vector3(tr.x, tr.y - 0.25f, tr.z) - o;
            float a0 = (tr.x * 0.37f + tr.z * 0.11f) % 3.14f;
            for (int q = 0; q < 2; q++)
            {
                float a = a0 + q * 1.5708f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * hw; var fn = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                var nn = (Vector3.up + fn * 0.25f).normalized;   // 위를 보는 노멀: 판 방향과 상관없이 비슷한 밝기
                int i0 = v.Count;
                v.Add(b - d); v.Add(b + d); v.Add(b + d + Vector3.up * f); v.Add(b - d + Vector3.up * f);
                for (int z = 0; z < 4; z++) n.Add(nn);
                float u0 = k * 0.25f + 0.002f, u1 = (k + 1) * 0.25f - 0.002f;
                uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u1, 1)); uv.Add(new Vector2(u0, 1));
                t.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
            }
        }
        var m = new Mesh { indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
    }

    // v0.8b: 지역 바깥 둘레(가장자리가 낭떠러지 벽처럼 보이던 문제) — 산맥·해안선을 2km 바깥까지 이어 붙인 낮은 해상도 메시, 늘 켜 둠
    public static float HOuter(float x, float z)
    {
        float m = Mathf.Max(-x, z);   // 서·북으로 멀어질수록
        float ridge = Mathf.Abs(Fbm(x * 0.45f + 900, z * 0.45f - 300));          // 0~0.9, 능선 모양
        return H(x, z) + SS(768, 1300, m) * SS(0, 60, Coast(x, z)) * SS(20, 90, RiverDist(x, z)) * (40f + 260f * ridge);   // 강 골짜기는 산이 막지 않게
    }
    static float Hash01(float a, float b) { float h = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f; return h - Mathf.Floor(h); }
    static void Skirt()
    {
        const float S = 16f; const int R = 174;   // 16m 간격(768이 16의 배수라 경계에 정점이 맞음; 48m였을 땐 경계에서 틈이 보임), ±2784m
        int N = R * 2 + 1; var v = new Vector3[N * N]; var t = new List<int>();
        var cl = new Color[N * N];
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float x = (i - R) * S, z = (j - R) * S; v[j * N + i] = new Vector3(x, HOuter(x, z) - 0.6f, z); cl[j * N + i] = FarColor(x, z, HOuter); }
        bool Inside(float x, float z) => x > X0 - 1 && x < -X0 + 1 && z > Z0 - 1 && z < -Z0 + 1;
        for (int j = 0; j < N - 1; j++) for (int i = 0; i < N - 1; i++)
            {
                float x = (i - R) * S, z = (j - R) * S;
                if (Inside(x, z) && Inside(x + S, z + S)) continue;   // 안쪽은 지형 칸·먼 조각이 맡음
                int a = j * N + i; t.AddRange(new[] { a, a + N, a + 1, a + 1, a + N, a + N + 1 });
            }
        var mesh = new Mesh { name = "skirt", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = v; mesh.colors = cl; mesh.triangles = t.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string p = $"{Dir}/Far/skirt.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(mesh, p);
        var go = new GameObject("FarSkirt"); go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mFar; mr.shadowCastingMode = ShadowCastingMode.Off; go.isStatic = true;
        // v0.13: 바깥 산의 숲 — 지역 밖 900m 띠에 임포스터 나무(늘 켜 둠)
        if (mFarTree)
        {
            var tl = new List<Vector4>(); const float G = 21f;
            for (float gz = Z0 - 900; gz < -Z0 + 900; gz += G) for (float gx = X0 - 900; gx < -X0 + 900; gx += G)
                {
                    float jx = gx + (Hash01(gx, gz) - 0.5f) * G * 0.9f, jz = gz + (Hash01(gz + 7, gx - 3) - 0.5f) * G * 0.9f;
                    if (Inside(jx, jz)) continue;
                    float f = Forest(jx, jz, HOuter); if (f < 0.35f || Hash01(jx * 0.7f, jz * 1.3f) > f * 0.9f) continue;
                    float sc = 1.1f + Hash01(jz, jx) * 0.6f;
                    tl.Add(new Vector4(jx, HOuter(jx, jz) - 0.6f, jz, Hash01(jx + 5, jz) > 0.45f ? sc : -sc));
                }
            var tm = FarTreeMesh(tl, Vector3.zero); tm.name = "skirt_trees";
            string tp = $"{Dir}/Far/skirt_trees.asset"; AssetDatabase.DeleteAsset(tp); AssetDatabase.CreateAsset(tm, tp);
            var tg = new GameObject("FarSkirtTrees"); tg.AddComponent<MeshFilter>().sharedMesh = tm;
            var tr = tg.AddComponent<MeshRenderer>(); tr.sharedMaterial = mFarTree; tr.shadowCastingMode = ShadowCastingMode.Off; tg.isStatic = true;
            MukSetup.L($"REGION skirt trees {tl.Count}");
        }
    }

    static void Volume()
    {
        string p = "Assets/Settings/WorldVolume.asset";   // 프롤로그의 MukVolume과 따로(그쪽은 매번 지우고 다시 만들어서 공유하면 참조가 끊김)
        AssetDatabase.DeleteAsset(p);
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, p);
        var bloom = prof.Add<Bloom>(true); bloom.threshold.value = 1.1f; bloom.intensity.value = 0.5f;
        var ca = prof.Add<ColorAdjustments>(true); ca.contrast.value = 10f; ca.saturation.value = -8f; ca.colorFilter.value = new Color(1f, 0.98f, 0.95f);   // v0.10d: 조금 바랜 따뜻한 색(침식된 도시)
        var vig = prof.Add<Vignette>(true); vig.intensity.value = 0.18f;
        var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.Neutral;   // v0.11: 밝은 하늘·유리 반사가 하얗게 날아가지 않게(영화 같은 끝 처리)
        ca.postExposure.value = 0.25f;
        foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
        EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
        var vgo = new GameObject("PostVolume"); var v = vgo.AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = prof;
    }
}
