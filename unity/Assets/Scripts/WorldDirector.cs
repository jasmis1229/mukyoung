using System.Linq;
using UnityEngine;

// v0.8b: 오픈월드 진행 담당(첫 지역 '동래 해안' 그레이박스).
// 지금 하는 일: 칸이 불러와질 때까지 암전으로 기다렸다 시작, 구역 이름 표시, 이음문 발견(F), 깊은 물에 들어가면 마지막 안전한 곳으로.
// 다음(v0.8c): 지도·빠른 이동, 적 무리, 세이브.
public class WorldDirector : Director
{
    public static WorldDirector WI;
    public Player player;
    public GameObject dogTemplate;
    public string regionName = "동래 해안";
    public Vector3 spawnPos; public float spawnYaw;
    public string[] zoneNames, zoneSubs; public Vector3[] zoneCenters; public float[] zoneRadii;
    public string[] tourNames; public Vector3[] tourPoints;
    public string[] gateNames; public Vector3[] gatePoints;
    public Vector2 mapMin; public float mapSize;

    public bool Ready { get; private set; }
    public bool[] gateFound;
    int zone = -1; float zoneCheckT;
    Vector3 lastSafe; float safeT;
    float startT;

    protected override void Awake() { base.Awake(); WI = this; }

    void Start()
    {
        // 넓은 지형: 그림자를 멀리까지(프롤로그 골목은 45m, Game.Start가 되돌림)
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) urp.shadowDistance = 150f;
        PlayerName = PlayerPrefs.GetString("muk_name", "한결");
        gateFound = new bool[gatePoints?.Length ?? 0];
        player.SetPossessed(true, false); player.ResetState();
        player.Teleport(spawnPos, spawnYaw); CamRig.I.SnapBehind(spawnYaw);
        player.enabled = false;              // 발밑 칸이 불러와질 때까지 떨어지지 않게
        lastSafe = spawnPos;
        fade = 1; fadeTarget = 1; ctrl = false; startT = Time.realtimeSinceStartup;
        Objective($"{regionName} · 둘러보기");
        Sfx.Pad(0.2f);
    }

    public override bool ControlEnabled => Ready && base.ControlEnabled;
    public override string PauseHelp => base.PauseHelp + "\n오픈월드 그레이박스(개발 중) · 이음문 앞에서 F로 발견";

    void Update()
    {
        float dt = Time.deltaTime;
        if (!Ready)
        {
            var p0 = player.transform.position;
            // 주변 칸을 모두 불러온 뒤 시작(v0.8b 첫 판: 발밑 칸만 보고 시작했더니 나머지 칸이 들어오며 0.5초 끊김)
            if (RegionStreamer.I && RegionStreamer.I.IsLoaded(p0) && RegionStreamer.I.LoadingCount == 0 && Time.realtimeSinceStartup - startT > 0.5f && Physics.Raycast(p0 + Vector3.up * 50, Vector3.down, out var hit, 200, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                player.Teleport(hit.point + Vector3.up * 0.1f, spawnYaw); player.enabled = true;
                Ready = true; ctrl = true; fadeTarget = 0;
                Debug.Log($"WORLD_READY {(Time.realtimeSinceStartup - startT):F1}s tiles={RegionStreamer.I.InCount}");
                Toast(regionName, "침식 40년 · 개척청 남쪽 최전선", 3.5f);
                LockCursor(true);
            }
            UpdateCommon(dt);
            return;
        }
        if (GameInput.Pause()) TogglePause();
        if (Paused) return;
        if (ctrl && !Talking && GameInput.ClickToLock() && !GameInput.Locked) LockCursor(true);
        UpdateCommon(dt);

        var p = player.transform.position;
        prompt = null;
        // 구역 이름
        zoneCheckT -= dt;
        if (zoneCheckT <= 0 && zoneCenters != null)
        {
            zoneCheckT = 0.5f; int best = -1; float bd = 1e9f;
            for (int i = 0; i < zoneCenters.Length; i++) { float d = Flat(p - zoneCenters[i]).magnitude; if (d < zoneRadii[i] && d < bd) { bd = d; best = i; } }
            if (best >= 0 && best != zone) { zone = best; toastTitle = zoneNames[best]; toastSub = zoneSubs[best]; toastT = 2.6f; Debug.Log($"WORLD_ZONE {zoneNames[best]}"); }
            else if (best < 0) zone = -1;
        }
        // 이음문 발견
        if (ControlEnabled && gatePoints != null)
            for (int i = 0; i < gatePoints.Length; i++)
                if (Flat(p - gatePoints[i]).magnitude < 4.5f)
                {
                    prompt = gateFound[i] ? $"이음문 · {gateNames[i]}" : $"이음문 조사하기";
                    if (!gateFound[i] && GameInput.Interact()) { gateFound[i] = true; Tip($"이음문 '{gateNames[i]}' 발견 — 빠른 이동은 다음 업데이트에서", 4); Sfx.Play("loot", 0.8f); Debug.Log($"WORLD_GATE {gateNames[i]}"); }
                }
        // 깊은 물: 마지막 안전한 곳으로(헤엄은 아직 없음)
        safeT -= dt;
        if (safeT <= 0 && ControlEnabled && p.y > 0.4f) { safeT = 1f; lastSafe = p; }
        if (p.y < -0.9f && ctrl)
        {
            ctrl = false; Tip("깊은 물에는 들어갈 수 없어요", 3); fadeTarget = 1;
            Debug.Log($"WORLD_WATER at {p.ToString("F0")} → {lastSafe.ToString("F0")}");
            After(0.7f, () => { player.Teleport(lastSafe + Vector3.up * 0.2f, player.transform.eulerAngles.y); player.ResetState(player.hp / player.max); fadeTarget = 0; ctrl = true; });
        }
    }
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    public override void OnPlayerDie()
    {
        ctrl = false; deaths++;
        After(1f, () => fadeTarget = 1);
        After(2f, () => { player.Teleport(spawnPos, spawnYaw); player.ResetState(); CamRig.I.SnapBehind(spawnYaw); fadeTarget = 0; ctrl = true; });
    }

    public override void OnDogKilled(Dog d)
    {
        AddLoot(Random.value < 0.5f ? "재들개의 가죽" : "재들개의 뼈");
    }
}
