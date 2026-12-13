using System.Collections;
using System.Linq;
using UnityEngine;

// v0.8b: 오픈월드 진행 담당(첫 지역 '동래 해안').
// v0.9a: 의뢰 진행(Story JSON), 목표 위치, 지도(M)·미니맵(WorldUI), 이음문 빠른 이동, JSON 세이브.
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
    public string storyName = "part1";

    public bool Ready { get; private set; }
    public bool[] gateFound;
    int zone = -1; float zoneCheckT;
    Vector3 lastSafe; float safeT;
    float startT;

    // v0.9a 상태
    public StoryData story; public int step;
    public bool mapOpen; public bool traveling;
    public string CurZone => zone >= 0 ? zoneNames[zone] : regionName;
    float playTime, autoSaveT;
    bool stepBusy;              // 완료 대사를 보여 주는 중
    int arrivedGate = -1;       // 방금 빠른 이동으로 도착한 이음문
    Vector3? targetCache; int targetStep = -1;
    bool noSave, loaded;

    protected override void Awake() { base.Awake(); WI = this; }

    void Start()
    {
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) urp.shadowDistance = 150f;
        PlayerName = PlayerPrefs.GetString("muk_name", "한결");
        gateFound = new bool[gatePoints?.Length ?? 0];
        if (gateFound.Length > 0) gateFound[0] = true;   // v0.9a: 전진기지 이음문으로 도착하므로 처음부터 연결(첫 판에서 귀환 이동이 막혔음)
        var args = System.Environment.GetCommandLineArgs();
        bool tour = args.Contains("-worldtour");
        noSave = tour || args.Contains("-nosave");
        if (args.Contains("-newworld")) WorldSave.Delete();
        if (!tour) story = StoryData.Load(storyName);

        // 세이브 불러오기
        var sv = noSave ? null : WorldSave.Read();
        Vector3 pos = spawnPos; float yaw = spawnYaw;
        if (sv != null)
        {
            step = Mathf.Clamp(sv.step, 0, story != null ? story.steps.Length - 1 : 0);
            pos = new Vector3(sv.px, sv.py, sv.pz); yaw = sv.yaw;
            if (sv.gates != null) for (int i = 0; i < gateFound.Length && i < sv.gates.Length; i++) gateFound[i] = sv.gates[i];
            for (int i = 0; i < sv.lootK.Count && i < sv.lootV.Count; i++) loot[sv.lootK[i]] = sv.lootV[i];
            lootN = sv.lootN; playTime = sv.playTime;
            loaded = true;
            Debug.Log($"SAVE_LOADED step={step} pos={pos.ToString("F0")} gates={string.Join(",", gateFound)}");
        }
        player.SetPossessed(tour, false); player.ResetState();   // 1부: 평소엔 주인공 모습(묵영은 옷 속에 숨음), 순회 봇만 빙의체
        player.Teleport(pos, yaw); CamRig.I.SnapBehind(yaw);
        player.enabled = false;
        lastSafe = pos;
        fade = 1; fadeTarget = 1; ctrl = false; startT = Time.realtimeSinceStartup;
        Objective($"{regionName} · 둘러보기");
        Sfx.Pad(0.2f);
    }

    public override bool ControlEnabled => Ready && !mapOpen && !traveling && base.ControlEnabled;
    public override bool FreeLook => !mapOpen && base.FreeLook;
    public override string PauseHelp => base.PauseHelp + "\nM/Tab 지도 · 지도에서 숫자 키로 이음문 빠른 이동 · 진행은 자동 저장";

    void Update()
    {
        float dt = Time.deltaTime;
        if (!Ready)
        {
            var p0 = player.transform.position;
            if (RegionStreamer.I && RegionStreamer.I.IsLoaded(p0) && RegionStreamer.I.LoadingCount == 0 && Time.realtimeSinceStartup - startT > 0.5f && Ground(p0, out var g, p0.y + 3f))   // 저장 위치가 나무 밑이어도 나무 위로 올라가지 않게
            {
                player.Teleport(g + Vector3.up * 0.1f, player.transform.eulerAngles.y); player.enabled = true;
                Ready = true; ctrl = true; fadeTarget = 0;
                Debug.Log($"WORLD_READY {(Time.realtimeSinceStartup - startT):F1}s tiles={RegionStreamer.I.InCount}");
                Toast(regionName, "침식 40년 · 개척청 남쪽 최전선", 3.5f);
                LockCursor(true);
                if (story != null) StartStep(step, loaded);   // 새 게임이면 첫 대사부터(v0.9a 봇: 새 게임도 '이어하기'로 처리돼 도착 대사가 빠졌음)
            }
            UpdateCommon(dt);
            return;
        }
        // 지도가 열려 있으면 Esc는 지도를 닫음
        if (mapOpen && (GameInput.Pause() || GameInput.Map())) { CloseMap(); UpdateCommon(dt); return; }
        if (GameInput.Pause()) TogglePause();
        if (Paused) return;
        if (ctrl && !Talking && !mapOpen && GameInput.ClickToLock() && !GameInput.Locked) LockCursor(true);
        UpdateCommon(dt);
        playTime += dt;

        var p = player.transform.position;
        prompt = null;

        if (mapOpen) { UpdateMap(); return; }

        // 구역 이름
        zoneCheckT -= dt;
        if (zoneCheckT <= 0 && zoneCenters != null)
        {
            zoneCheckT = 0.5f; int best = -1; float bd = 1e9f;
            for (int i = 0; i < zoneCenters.Length; i++) { float d = Flat(p - zoneCenters[i]).magnitude; if (d < zoneRadii[i] && d < bd) { bd = d; best = i; } }
            if (best >= 0 && best != zone) { zone = best; toastTitle = zoneNames[best]; toastSub = zoneSubs[best]; toastT = 2.6f; Debug.Log($"WORLD_ZONE {zoneNames[best]}"); }
            else if (best < 0) zone = -1;
        }

        // 의뢰 진행(대화 대상이 이음문보다 먼저). 지도 열기보다 먼저 — 빠른 이동 도착 직후 같은 프레임에 지도를 다시 열면 도착 완료가 안 됐음(v0.9a 봇)
        bool used = UpdateStory(p);
        if (ctrl && !Talking && !traveling && GameInput.Map()) { OpenMap(); return; }

        // 이음문: 처음이면 발견, 발견한 곳이면 지도(빠른 이동) 열기
        if (!used && ControlEnabled && gatePoints != null)
            for (int i = 0; i < gatePoints.Length; i++)
                if (Flat(p - gatePoints[i]).magnitude < 4.5f)
                {
                    prompt = gateFound[i] ? $"이음문 · {gateNames[i]} (빠른 이동)" : "이음문 조사하기";
                    if (GameInput.Interact())
                    {
                        if (!gateFound[i]) { gateFound[i] = true; Tip($"이음문 '{gateNames[i]}' 연결 — 지도(M)에서 언제든 빠른 이동", 4); Sfx.Play("loot", 0.8f); Debug.Log($"WORLD_GATE {gateNames[i]}"); Save("gate"); }
                        else OpenMap();
                    }
                    break;
                }

        // 깊은 물: 마지막 안전한 곳으로(헤엄은 아직 없음)
        safeT -= dt;
        if (safeT <= 0 && ControlEnabled && p.y > 0.4f) { safeT = 1f; lastSafe = p; }
        if (p.y < -0.9f && ctrl && !traveling)
        {
            ctrl = false; Tip("깊은 물에는 들어갈 수 없어요", 3); fadeTarget = 1;
            Debug.Log($"WORLD_WATER at {p.ToString("F0")} → {lastSafe.ToString("F0")}");
            After(0.7f, () => { player.Teleport(lastSafe + Vector3.up * 0.2f, player.transform.eulerAngles.y); player.ResetState(player.hp / player.max); fadeTarget = 0; ctrl = true; });
        }

        // 자동 저장(30초마다, 이동 중일 때만 의미 있음)
        autoSaveT += dt;
        if (autoSaveT > 30f && ControlEnabled) Save("auto");
    }

    // ================= 의뢰 =================
    public StoryStep Cur => story != null && step >= 0 && step < story.steps.Length ? story.steps[step] : null;

    void StartStep(int i, bool resume = false)
    {
        if (story == null) return;
        step = Mathf.Clamp(i, 0, story.steps.Length - 1); targetCache = null; targetStep = -1; stepBusy = false;
        arrivedGate = -1;   // 이전 단계에서 한 빠른 이동이 '귀환' 단계를 바로 끝내던 버그(v0.9a 봇)
        var s = Cur;
        Objective(s.obj ?? "");
        Debug.Log($"STORY_STEP {step} {s.id} {s.type}{(resume ? " (resume)" : "")}");
        if (!string.IsNullOrEmpty(s.toast) && !resume) Toast(s.toast, s.toastSub ?? "", 3.5f);
        if (s.type == "say")
        {
            if (resume) { Next(); return; }      // 이어하기: 이미 본 대사는 건너뜀
            Show(s.lines, Next);
            return;
        }
        if (!resume) Save("step");
    }

    void Next() { if (step + 1 < story.steps.Length) StartStep(step + 1); }

    void Complete()
    {
        var s = Cur; stepBusy = true;
        Debug.Log($"STORY_DONE {step} {s.id}");
        Sfx.Play("loot", 0.5f);
        Show(s.lines, Next);
    }

    void Show(StoryLine[] lines, System.Action cb)
    {
        if (lines == null || lines.Length == 0) { cb(); return; }
        Say(lines.Select(l => L(l.w == "{name}" ? PlayerName : l.w, l.t)).ToArray(), cb);
    }

    // 반환값: F 입력을 의뢰가 썼는지
    bool UpdateStory(Vector3 p)
    {
        var s = Cur; if (s == null || stepBusy || Talking || !ctrl) return false;
        switch (s.type)
        {
            case "goto":
                if (Flat(p - new Vector3(s.x, 0, s.z)).magnitude < s.r) Complete();
                break;
            case "talk":
                if (Flat(p - new Vector3(s.x, 0, s.z)).magnitude < s.r)
                {
                    prompt = string.IsNullOrEmpty(s.prompt) ? "말 걸기" : s.prompt;
                    if (GameInput.Interact()) { Complete(); return true; }
                    return true;
                }
                break;
            case "gate":
                if (s.gate >= 0 && s.gate < gateFound.Length && gateFound[s.gate]) Complete();
                break;
            case "travel":
                if (arrivedGate == s.gate) { arrivedGate = -1; Complete(); }
                break;
        }
        return false;
    }

    // 목표 위치(화면 표시·지도·봇이 씀). 없으면 null
    public Vector3? QuestTarget
    {
        get
        {
            var s = Cur; if (s == null || s.type == "say" || s.type == "end") return null;
            if (targetStep == step) return targetCache;
            Vector3 t;
            if ((s.type == "gate" || s.type == "travel") && s.gate >= 0 && s.gate < gatePoints.Length) t = gatePoints[s.gate];
            else t = new Vector3(s.x, 0, s.z);
            if (Ground(t, out var g)) { t = g; targetStep = step; targetCache = t; }   // 칸이 아직 없으면 높이를 다음에 다시 잼
            else t.y = player.transform.position.y;
            return t;
        }
    }
    public bool TargetIsGate { get { var s = Cur; return s != null && (s.type == "gate" || s.type == "travel"); } }

    // ================= 지도·빠른 이동 =================
    void OpenMap() { mapOpen = true; LockCursor(false); Sfx.Play("blip"); Debug.Log("WORLD_MAP open"); }
    void CloseMap() { mapOpen = false; LockCursor(true); Sfx.Play("blip"); }
    void UpdateMap()
    {
        int d = GameInput.Digit();
        if (d > 0) TryTravel(d - 1);
    }
    public bool CanTravel => Ready && !traveling && !Talking && ctrl && (BossFoe == null);
    public void TryTravel(int i)
    {
        if (i < 0 || i >= gatePoints.Length) return;
        if (!gateFound[i]) { Tip("아직 연결하지 않은 이음문이에요 — 직접 가서 조사(F)하세요", 3); return; }
        if (!CanTravel) return;
        StartCoroutine(TravelCo(i));
    }
    IEnumerator TravelCo(int i)
    {
        mapOpen = false; traveling = true; ctrl = false; fadeTarget = 1; Sfx.Play("possess", 0.5f);
        Debug.Log($"WORLD_TRAVEL → {gateNames[i]}");
        yield return new WaitForSeconds(0.55f);
        var gp = gatePoints[i]; var back = (zoneCenters != null && zoneCenters.Length > 0) ? Flat(zoneCenters[0] - gp) : Vector3.forward;
        var dest = gp + (back.sqrMagnitude > 1 ? back.normalized : Vector3.forward) * 5f;   // 문 바로 앞(문 안쪽에 끼지 않게)
        float yaw = Mathf.Atan2(gp.x - dest.x, gp.z - dest.z) * Mathf.Rad2Deg + 180f;
        player.enabled = false; player.Teleport(dest + Vector3.up * 40f, yaw); CamRig.I.SnapBehind(yaw);
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 15f)
        {
            var rs = RegionStreamer.I;
            if (rs && rs.IsLoaded(dest) && rs.LoadingCount == 0 && Ground(dest, out _)) break;
            yield return null;
        }
        Ground(dest, out var g); player.Teleport(g + Vector3.up * 0.1f, yaw); player.enabled = true; CamRig.I.SnapBehind(yaw);
        lastSafe = g;
        Debug.Log($"WORLD_ARRIVE {gateNames[i]} {(Time.realtimeSinceStartup - t0):F1}s");
        yield return new WaitForSeconds(0.25f);
        fadeTarget = 0; traveling = false; ctrl = true; LockCursor(true);
        Toast($"이음문 · {gateNames[i]}", regionName, 2.4f);
        arrivedGate = i;
        Save("travel");
    }

    // ================= 세이브 =================
    public void Save(string why)
    {
        autoSaveT = 0;
        if (noSave || !Ready || traveling) return;
        var p = player.transform.position;
        var sv = new WorldSave { step = step, px = p.x, py = p.y, pz = p.z, yaw = player.transform.eulerAngles.y, gates = (bool[])gateFound.Clone(), lootN = lootN, playTime = playTime };
        foreach (var kv in loot) { sv.lootK.Add(kv.Key); sv.lootV.Add(kv.Value); }
        sv.Write();
        Debug.Log($"SAVE_WRITE {why} step={step} pos={p.ToString("F0")}");
    }
    void OnApplicationQuit() { if (Ready && ctrl) Save("quit"); }

    // ================= 도우미 =================
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    public static bool Ground(Vector3 p, out Vector3 g, float fromY = 400f)
    {
        if (Physics.Raycast(new Vector3(p.x, fromY, p.z), Vector3.down, out var hit, 800, ~(1 << 2), QueryTriggerInteraction.Ignore)) { g = hit.point; return true; }
        g = p; return false;
    }
    public int LootCount => lootN;

    public override void OnPlayerDie()
    {
        ctrl = false; deaths++;
        After(1f, () => fadeTarget = 1);
        After(2f, () =>
        {
            // 가장 가까운 연결된 이음문(없으면 시작 지점)에서 다시
            var p = player.transform.position; Vector3 best = spawnPos; float bd = 1e9f;
            for (int i = 0; i < gatePoints.Length; i++) if (gateFound[i]) { float d = Flat(gatePoints[i] - p).magnitude; if (d < bd) { bd = d; best = gatePoints[i] + Vector3.back * 5f; } }
            player.Teleport(best + Vector3.up * 0.3f, spawnYaw); player.ResetState(); CamRig.I.SnapBehind(spawnYaw); fadeTarget = 0; ctrl = true;
        });
    }

    public override void OnDogKilled(Dog d)
    {
        AddLoot(Random.value < 0.5f ? "재들개의 가죽" : "재들개의 뼈");
    }
}
