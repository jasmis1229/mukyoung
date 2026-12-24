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
    // v0.9b 적 무리: 이름·중심·종류(0 재들개, 1 게딱지, 2 도깨비불)·수·의뢰 전용 여부(그 단계일 때만 나옴)
    public GameObject crabTemplate, wispTemplate;
    public string[] packNames; public Vector3[] packPos; public int[] packKind, packCount; public bool[] packStory;
    // v0.9c NPC(하린·접수원·상인)와 돈·회복약
    public Npc[] npcs; public Vector3 harinBasePos, harinDownPos; public float harinBaseYaw, harinDownYaw;
    public int money, potions = 2; public bool shopOpen; bool harinWaved; float witnessTipT;
    public Npc NpcOf(string id) { if (npcs != null) foreach (var n in npcs) if (n && n.id == id) return n; return null; }
    public static readonly (string name, int price)[] SellPrice = { ("재들개의 가죽", 12), ("재들개의 뼈", 8), ("게딱지 껍질", 20), ("도깨비불 재", 15) };
    public const int PotionPrice = 40;
    // v0.9d 본체 불가사리(부두)와 기름통
    public Bulgasari boss; public OilDrum[] drums;
    // v0.9e 그림 장면: 프롤로그→1부 연결 그림(새 게임 시작 전), 보스 뒤 기억 조각(소리), 1부 끝 화면
    public Texture2D[] linkTex; public Texture2D memorySoundTex, endTex;
    public static readonly string[] LinkText = {
        "그 밤으로부터 열흘 뒤, 연도시 지하철.\n개척청 드론이 찍은 흐릿한 영상이 모두의 휴대폰에서 돌고 있었다.\n'각성자도 아닌 누군가가 본체를 쓰러뜨렸다.'",
        "묵영을 옷 속에 숨긴 채 찾아간 곳은 개척 사무소 운반원 면접장.\n각성자가 아니어도 되는 일. 게다가 이음문을 공짜로 타고 바다 건너 본토까지 갈 수 있다.",
    };
    public const string MemoryCaption = "기억 조각 · 소리 — 바다 위로 퍼지던 종소리, 사슬이 끊긴 검은 짐승";
    public class Slide { public Texture2D tex; public string text; }
    public Slide[] cut; public int cutIdx, cutMode, cutSerial; public float cutT, cutFade; bool cutEnding; System.Action cutCb;   // cutMode 0 = 넘어가는 그림(8초), 1 = 기억 조각(직접 넘김)
    public bool InCut => cut != null;
    public const float SlideT = 8f;
    public bool endOpen; public string endTime; bool readyPending;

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
    class Pack { public readonly System.Collections.Generic.List<Foe> foes = new System.Collections.Generic.List<Foe>(); public bool active, aggro; public float respawnT; public int killed; }
    Pack[] packs; float packT; bool noFoes;
    float combatT, calmT; bool possTipShown, unpossTipShown;
    public string lastCleared;   // 의뢰 'clear' 단계가 봄

    protected override void Awake() { base.Awake(); WI = this; }

    void Start()
    {
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) urp.shadowDistance = 150f;
        PlayerName = PlayerPrefs.GetString("muk_name", "한결");
        gateFound = new bool[gatePoints?.Length ?? 0];
        if (gateFound.Length > 0) gateFound[0] = true;   // v0.9a: 전진기지 이음문으로 도착하므로 처음부터 연결(첫 판에서 귀환 이동이 막혔음)
        var args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-camtest") >= 0) gameObject.AddComponent<CamTest>();   // v0.9g 카메라 검사
        if (System.Array.IndexOf(args, "-viewshot") >= 0) gameObject.AddComponent<ViewShot>();   // v0.10b 풍경 사진
        bool tour = args.Contains("-worldtour");
        noSave = tour || args.Contains("-nosave");
        noFoes = tour || args.Contains("-nofoes");   // 순회 봇은 적 없이(싸움 논리가 없음)
        packs = new Pack[packNames?.Length ?? 0]; for (int i = 0; i < packs.Length; i++) packs[i] = new Pack();
        if (args.Contains("-newworld")) WorldSave.Delete();
        if (!tour) story = StoryData.Load(storyName);
        if (boss) { boss.onDown = () => { lastCleared = "boss"; }; boss.gameObject.SetActive(false); }

        // 세이브 불러오기
        var sv = noSave ? null : WorldSave.Read();
        Vector3 pos = spawnPos; float yaw = spawnYaw;
        if (sv != null)
        {
            step = Mathf.Clamp(sv.step, 0, story != null ? story.steps.Length - 1 : 0);
            pos = new Vector3(sv.px, sv.py, sv.pz); yaw = sv.yaw;
            if (sv.gates != null) for (int i = 0; i < gateFound.Length && i < sv.gates.Length; i++) gateFound[i] = sv.gates[i];
            for (int i = 0; i < sv.lootK.Count && i < sv.lootV.Count; i++) loot[sv.lootK[i]] = sv.lootV[i];
            lootN = sv.lootN; playTime = sv.playTime; money = sv.money; potions = sv.potions;
            loaded = true;
            Debug.Log($"SAVE_LOADED step={step} pos={pos.ToString("F0")} gates={string.Join(",", gateFound)}");
        }
        // 개발용: -startstep N → 새 게임을 N단계부터(그 목표에서 가장 가까운 이음문 앞). 보스 같은 뒷부분을 빨리 시험할 때만. 최종 확인은 처음부터 돌림
        int si = System.Array.IndexOf(args, "-startstep");
        if (si >= 0 && si + 1 < args.Length && story != null && int.TryParse(args[si + 1], out var sn) && sv == null)
        {
            step = Mathf.Clamp(sn, 0, story.steps.Length - 1); for (int i = 0; i < gateFound.Length; i++) gateFound[i] = true;
            var st0 = story.steps[step]; var tg = new Vector3(st0.x, 0, st0.z); float bd = 1e9f;
            for (int i = 0; i < gatePoints.Length; i++) { float dd = Flat(gatePoints[i] - tg).magnitude; if (dd < bd) { bd = dd; pos = gatePoints[i] + Vector3.back * 5f; } }
            loaded = false; Debug.Log($"DEV_STARTSTEP {step} pos={pos.ToString("F0")}");
        }
        player.SetPossessed(tour, false); player.ResetState();   // 1부: 평소엔 주인공 모습(묵영은 옷 속에 숨음), 순회 봇만 빙의체
        player.Teleport(pos, yaw); CamRig.I.SnapBehind(yaw);
        player.enabled = false;
        lastSafe = pos;
        fade = 1; fadeTarget = 1; ctrl = false; startT = Time.realtimeSinceStartup;
        Objective($"{regionName} · 둘러보기");
        Sfx.Pad(0.2f);
        // v0.9e: 새 게임이면 프롤로그와 1부를 잇는 그림 두 장을 먼저(그 사이 지형을 불러옴). 이어하기·개발용 시작 단계·순회 봇은 건너뜀
        if (story != null && !loaded && si < 0 && step == 0 && linkTex != null && linkTex.Length > 0)
            PlayCut(linkTex.Select((t, k) => new Slide { tex = t, text = LinkText[Mathf.Min(k, LinkText.Length - 1)] }).ToArray(), 0, () => { if (readyPending) { readyPending = false; BeginRegion(); } });
    }

    // ================= 그림 장면 (v0.9e) =================
    void PlayCut(Slide[] s, int mode, System.Action cb)
    {
        cut = s; cutIdx = 0; cutT = 0; cutFade = 0; cutEnding = false; cutMode = mode; cutCb = cb; cutSerial++; prompt = null;
        LockCursor(false);
        Debug.Log($"WORLD_CUT start mode={mode} n={s.Length} tex={string.Join(",", s.Select(x => x.tex ? x.tex.name : "none"))}");
    }
    void UpdateCut(float dt)
    {
        cutT += dt;
        if (!cutEnding)
        {
            if (GameInput.Pause()) { cutEnding = true; Debug.Log("WORLD_CUT skip"); }
            else if ((GameInput.Advance() && cutT > 0.6f) || (cutMode == 0 && cutT > SlideT))
            {
                cutIdx++; cutT = 0; Sfx.Play("blip", 0.5f);
                if (cutIdx >= cut.Length) cutEnding = true; else Debug.Log($"WORLD_CUT next {cutIdx}");
            }
        }
        if (cutEnding)
        {
            cutFade += dt * 1.5f;
            if (cutFade >= 1f) { var cb = cutCb; cut = null; cutCb = null; cutFade = 0; Debug.Log("WORLD_CUT end"); cb?.Invoke(); }
        }
    }
    void BeginRegion()
    {
        Toast(regionName, "침식 40년 · 개척청 남쪽 최전선", 3.5f);
        LockCursor(true);
        if (story != null) StartStep(step, loaded);   // 새 게임이면 첫 대사부터(v0.9a 봇: 새 게임도 '이어하기'로 처리돼 도착 대사가 빠졌음)
    }
    void OpenEnd()
    {
        endOpen = true; LockCursor(false);
        int m = (int)playTime; endTime = $"{m / 3600}:{m / 60 % 60:00}:{m % 60:00}";
        Sfx.Play("loot", 0.6f, 0.8f);
        Debug.Log($"WORLD_END open time={endTime} deaths={deaths} loot={lootN} money={money}");
    }
    public void CloseEnd() { if (!endOpen) return; endOpen = false; LockCursor(true); Tip("1부 끝 · 동래 해안은 계속 돌아다닐 수 있어요 (2부는 개발 중)", 5f); Debug.Log("WORLD_END close"); }
    public void ToTitle() { Save("title"); Restart(); }

    public override bool ControlEnabled => Ready && !mapOpen && !traveling && !shopOpen && !InCut && !endOpen && base.ControlEnabled;
    public override bool FreeLook => !mapOpen && !InCut && !endOpen && base.FreeLook;
    public override string PauseHelp => base.PauseHelp + "\nM/Tab 지도 · 지도에서 숫자 키로 이음문 빠른 이동 · 진행은 자동 저장";

    void Update()
    {
        float dt = Time.deltaTime;
        if (InCut) UpdateCut(Time.unscaledDeltaTime);
        if (!Ready)
        {
            var p0 = player.transform.position;
            if (RegionStreamer.I && RegionStreamer.I.IsLoaded(p0) && RegionStreamer.I.LoadingCount == 0 && Time.realtimeSinceStartup - startT > 0.5f && Ground(p0, out var g, p0.y + 3f))   // 저장 위치가 나무 밑이어도 나무 위로 올라가지 않게
            {
                player.Teleport(g + Vector3.up * 0.1f, player.transform.eulerAngles.y); player.enabled = true;
                Ready = true; ctrl = true; fadeTarget = 0;
                Debug.Log($"WORLD_READY {(Time.realtimeSinceStartup - startT):F1}s tiles={RegionStreamer.I.InCount}");
                if (InCut) readyPending = true; else BeginRegion();   // 연결 그림이 아직이면 끝난 뒤에 시작
            }
            UpdateCommon(dt);
            return;
        }
        if (InCut) { UpdateCommon(dt); return; }
        if (endOpen) { if (GameInput.Interact()) CloseEnd(); UpdateCommon(dt); return; }   // 끝 화면: F 또는 버튼(클릭은 버튼과 겹치므로 넘기기로 받지 않음)
        if (shopOpen) { UpdateCommon(dt); UpdateShop(); return; }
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
            if (best >= 0 && best != zone) { zone = best; if (toastT < 0.6f) { toastTitle = zoneNames[best]; toastSub = zoneSubs[best]; toastT = 2.6f; } Debug.Log($"WORLD_ZONE {zoneNames[best]}"); }   // 의뢰 제목 띠가 떠 있으면 덮지 않음
            else if (best < 0) zone = -1;
        }

        // 의뢰 진행(대화 대상이 이음문보다 먼저). 지도 열기보다 먼저 — 빠른 이동 도착 직후 같은 프레임에 지도를 다시 열면 도착 완료가 안 됐음(v0.9a 봇)
        bool used = UpdateStory(p);
        if (!used) used = UpdateNpcs(p);
        if (ControlEnabled && GameInput.Potion()) UsePotion();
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

        UpdatePacks(dt, p);
        if (Sfx.MusicOverride != null && boss && !boss.Engaged && !boss.dead) Sfx.MusicOverride = null;
        UpdatePossession(dt, p);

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
        lastCleared = null;
        arrivedGate = -1;   // 이전 단계에서 한 빠른 이동이 '귀환' 단계를 바로 끝내던 버그(v0.9a 봇)
        var s = Cur;
        if (packs != null && s.type == "clear") { int pi = PackIndex(s.pack); if (pi >= 0) packs[pi].respawnT = 0; }   // 이 단계의 의뢰 무리는 새로
        PlaceHarin(resume);
        if (boss) { if (s.type == "boss") boss.ResetBoss(); else if (!boss.dead) boss.gameObject.SetActive(false); }
        Sfx.MusicOverride = null;
        Objective(s.obj ?? "");
        Debug.Log($"STORY_STEP {step} {s.id} {s.type}{(resume ? " (resume)" : "")}");
        if (!string.IsNullOrEmpty(s.toast) && !resume) Toast(s.toast, s.toastSub ?? "", 3.5f);
        if (s.type == "say")
        {
            if (resume) { Next(); return; }      // 이어하기: 이미 본 대사는 건너뜀
            Show(s.lines, Next);
            return;
        }
        if (s.type == "end" && !resume) OpenEnd();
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
        // v0.9e: 대사 중간의 "#memory" 줄 = 기억 조각 그림을 보여 주고 나머지 대사로
        int mi = System.Array.FindIndex(lines, l => l.w == "#memory");
        if (mi >= 0)
        {
            var before = lines.Take(mi).ToArray(); var after = lines.Skip(mi + 1).ToArray();
            System.Action mem = () => { if (memorySoundTex) PlayCut(new[] { new Slide { tex = memorySoundTex, text = MemoryCaption } }, 1, () => Show(after, cb)); else Show(after, cb); };
            if (before.Length > 0) Say(before.Select(l => L(l.w == "{name}" ? PlayerName : l.w, l.t)).ToArray(), mem); else mem();
            return;
        }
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
            case "clear":
                if (lastCleared == s.pack) { lastCleared = null; Complete(); }
                break;
            case "boss":
                if (boss && !boss.Engaged && !boss.dead && Flat(p - boss.arenaC).magnitude < 30f)
                {
                    boss.Begin(); Sfx.MusicOverride = "bgm_boss";
                    Toast("불가사리 · 不可殺", "쇠를 먹고 자라는, 죽일 수 없는 짐승", 3.5f);
                }
                if (lastCleared == "boss") { lastCleared = null; After(3.5f, () => { Sfx.MusicOverride = null; Complete(); }); stepBusy = true; }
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
            if (s.type == "clear") { int pi = PackIndex(s.pack); if (pi >= 0) { if (targetStep == step) return targetCache; var tp = packPos[pi]; targetStep = step; targetCache = tp; return tp; } }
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
    public bool CanTravel => Ready && !traveling && !Talking && ctrl && (BossFoe == null) && !InCombat;
    public void TryTravel(int i)
    {
        if (i < 0 || i >= gatePoints.Length) return;
        if (!gateFound[i]) { Tip("아직 연결하지 않은 이음문이에요 — 직접 가서 조사(F)하세요", 3); return; }
        if (InCombat) { Tip("싸우는 중에는 이음문을 쓸 수 없어요", 2.5f); return; }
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
        var sv = new WorldSave { step = step, px = p.x, py = p.y, pz = p.z, yaw = player.transform.eulerAngles.y, gates = (bool[])gateFound.Clone(), lootN = lootN, playTime = playTime, money = money, potions = potions };
        foreach (var kv in loot) { sv.lootK.Add(kv.Key); sv.lootV.Add(kv.Value); }
        sv.Write();
        Debug.Log($"SAVE_WRITE {why} step={step} pos={p.ToString("F0")}");
    }
    void OnApplicationQuit() { if (Ready && ctrl) Save("quit"); }

    // ================= 적 무리 =================
    public int PackIndex(string n) { if (packNames == null || string.IsNullOrEmpty(n)) return -1; return System.Array.IndexOf(packNames, n); }
    bool PackWanted(int i)
    {
        if (!packStory[i]) return true;
        var s = Cur; return s != null && s.type == "clear" && s.pack == packNames[i];   // 의뢰 전용은 그 단계일 때만
    }
    void UpdatePacks(float dt, Vector3 p)
    {
        if (noFoes || packs == null) return;
        packT -= dt; if (packT > 0) return; packT = 0.5f; dt = 0.5f;
        for (int i = 0; i < packs.Length; i++)
        {
            var k = packs[i]; float d = Flat(p - packPos[i]).magnitude;
            k.respawnT -= dt;
            if (!k.active)
            {
                if (d < 95f && k.respawnT <= 0 && PackWanted(i) && !traveling) SpawnPack(i);
                continue;
            }
            k.foes.RemoveAll(f => !f);
            int alive = 0; foreach (var f in k.foes) if (!f.dead) alive++;
            if (alive == 0)
            {
                k.active = false; k.respawnT = packStory[i] ? 1e9f : 150f; k.foes.Clear();   // 의뢰 무리는 처치 후 그 단계 대사 중에 다시 나오지 않게(v0.9b 봇: 바로 재등장)
                Debug.Log($"WORLD_PACK_CLEAR {packNames[i]}");
                lastCleared = packNames[i];
                if (!packStory[i]) Tip("이형 무리를 정리했다 — 잠시 뒤 다시 모여들 것 같다", 3);
                continue;
            }
            // 다가오면 무리 전체가 깨어남(22m), 멀리 가면 거두어들임(170m, 처치로 치지 않음)
            if (!k.aggro && d < 22f) { k.aggro = true; foreach (var f in k.foes) if (!f.dead) f.SetAggro(true); Debug.Log($"WORLD_PACK_AGGRO {packNames[i]}"); }
            if (d > 170f || (packStory[i] && !PackWanted(i)))
            {
                foreach (var f in k.foes) if (f) Destroy(f.gameObject);
                k.foes.Clear(); k.active = false; k.aggro = false; Debug.Log($"WORLD_PACK_DESPAWN {packNames[i]}");
            }
        }
    }
    void SpawnPack(int i)
    {
        var k = packs[i]; k.active = true; k.aggro = false; k.foes.Clear();
        int n = packCount[i];
        for (int j = 0; j < n; j++)
        {
            float a = j * Mathf.PI * 2 / n + i, r = n == 1 ? 0 : 3.5f;
            var pos = packPos[i] + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
            pos.y = Foe.GroundY(pos, packPos[i].y);
            Foe f = null;
            switch (packKind[i])
            {
                case 0: if (dogTemplate) f = Dog.Spawn(dogTemplate, pos); break;
                case 1: if (crabTemplate) f = Crab.Spawn(crabTemplate, pos, Random.Range(0, 360f)); break;
                case 2: if (wispTemplate) f = Wisp.Spawn(wispTemplate, pos + Vector3.up * 1.6f); break;
            }
            if (!f) continue;
            f.pack = packNames[i]; f.home = pos; f.SetAggro(false);
            k.foes.Add(f);
        }
        Debug.Log($"WORLD_PACK_SPAWN {packNames[i]} n={k.foes.Count}");
    }
    public void OnFoeKilled(Foe f, string lootName)
    {
        if (Random.value < 0.8f) AddLoot(lootName);
        foreach (var k in packs) if (k.active && k.foes.Contains(f)) { k.killed++; }
    }
    public override void OnDogKilled(Dog d) { AddLoot(Random.value < 0.5f ? "재들개의 가죽" : "재들개의 뼈"); }

    // ================= 몰래 빙의 =================
    // 깨어난 적이 14m 안에 있으면 묵영이 몸을 빌림, 30m 안에 적이 없는 채로 3초 지나면 돌려줌(체력 비율 유지)
    public bool InCombat { get; private set; }
    void UpdatePossession(float dt, Vector3 p)
    {
        if (noFoes) return;
        bool near = false, any = false;
        foreach (var f in Foe.All)
        {
            if (f.dead || !f.aggro) continue;
            float d = Flat(f.Pos - p).magnitude;
            if (d < 14f) near = true; if (d < 30f) any = true;
        }
        InCombat = any;
        var hr = NpcOf("harin"); bool watched = hr && hr.gameObject.activeInHierarchy && !hr.down && Flat(hr.transform.position - p).magnitude < 30f;
        if (near && watched && !player.Possessed) { witnessTipT -= dt; if (witnessTipT <= 0) { witnessTipT = 6f; Tip("하린이 보고 있다 — 지금은 빙의할 수 없다. 거리를 벌려라", 3f); } }
        if (near && !watched && !player.Possessed && ControlEnabled && !player.dead)
        {
            player.SetPossessed(true, true, true); calmT = 0;
            Debug.Log("WORLD_POSSESS on");
            if (!possTipShown) { possTipShown = true; Say(new[] { L("묵영", "주위에 사람 눈은 없군. 몸 빌린다 — 들키기 전에 끝내자.") }, () => { }); }
        }
        if (player.Possessed && !any)
        {
            calmT += dt;
            if (calmT > 3f && ControlEnabled && !player.Busy)
            {
                player.SetPossessed(false, true, true); calmT = 0;
                Debug.Log("WORLD_POSSESS off");
                if (!unpossTipShown) { unpossTipShown = true; Tip("묵영이 다시 옷 속으로 숨었다 — 싸움이 끝나면 빙의가 풀린다", 3.5f); }
            }
        }
        else calmT = 0;
    }

    // ================= NPC·상점·회복약 (v0.9c) =================
    // 의뢰 단계의 harin 값에 따라 하린을 옮김(이어하기 때는 마지막으로 정해진 값을 앞 단계에서 찾아 씀)
    void PlaceHarin(bool resume)
    {
        var h = NpcOf("harin"); if (!h || story == null) return;
        string at = null;
        for (int i = step; i >= 0 && at == null; i--) if (!string.IsNullOrEmpty(story.steps[i].harin)) at = story.steps[i].harin;
        at = at ?? "hide";
        h.gameObject.SetActive(at != "hide");
        if (at == "base") h.Place(harinBasePos, harinBaseYaw);
        else if (at == "port_down") { h.Place(harinDownPos, harinDownYaw); h.SetDown(true); }
        Debug.Log($"WORLD_HARIN {at}");
    }

    bool UpdateNpcs(Vector3 p)
    {
        if (npcs == null || !ControlEnabled) return false;
        var h = NpcOf("harin");
        if (h && h.gameObject.activeInHierarchy && !harinWaved && !h.down && Flat(h.transform.position - p).magnitude < 32f) { harinWaved = true; h.Wave(); }
        var m = NpcOf("merchant");
        if (m && Flat(m.transform.position - p).magnitude < 3.2f)
        {
            prompt = "상인 박 씨 · 거래하기";
            if (GameInput.Interact()) { shopOpen = true; prompt = null; LockCursor(false); Sfx.Play("blip"); Debug.Log("WORLD_SHOP open"); }
            return true;
        }
        var c = NpcOf("clerk");
        if (c && Flat(c.transform.position - p).magnitude < 3.2f)
        {
            prompt = "접수원 강 주임 · 말 걸기";
            if (GameInput.Interact())
            {
                var lines = new[] {
                    new[] { L("강 주임", "운반원은 각성자가 아니니까 무리하지 마세요. 이형을 보면 도망치는 게 일입니다."), L("강 주임", "…라고 규정엔 적혀 있죠. 요즘 해변 쪽 개들은 이상하게 빨리 정리되더군요.") },
                    new[] { L("강 주임", "이음문은 한 번 연결해 두면 지도(M)에서 언제든 탈 수 있어요. 싸우는 중만 아니면요.") },
                    new[] { L("강 주임", "소재는 박 씨 아저씨한테 팔면 됩니다. 회복약도 거기서 사요. H 키로 마시고요.") },
                };
                Say(lines[Random.Range(0, lines.Length)], () => { });
            }
            return true;
        }
        return false;
    }

    void UpdateShop()
    {
        if (GameInput.Pause() || GameInput.Interact() || GameInput.Map()) { shopOpen = false; LockCursor(true); return; }
        int d = GameInput.Digit();
        if (d == 1)
        {
            int got = 0, n = 0;
            foreach (var (name, price) in SellPrice) if (loot.TryGetValue(name, out int c) && c > 0) { got += c * price; n += c; loot[name] = 0; }
            lootN = Mathf.Max(0, lootN - n);
            if (got > 0) { money += got; Sfx.Play("loot"); Tip($"소재 {n}개를 팔아 {got}원을 받았다", 2.5f); Debug.Log($"WORLD_SHOP sell {n} +{got}"); Save("shop"); }
            else Tip("팔 소재가 없다", 2f);
        }
        else if (d == 2)
        {
            if (money >= PotionPrice) { money -= PotionPrice; potions++; Sfx.Play("loot"); Tip($"회복약을 샀다 (가진 것 {potions}개)", 2f); Debug.Log($"WORLD_SHOP potion {potions}"); Save("shop"); }
            else Tip("돈이 모자라다", 2f);
        }
    }
    public int LootOf(string n) => loot.TryGetValue(n, out int c) ? c : 0;

    void UsePotion()
    {
        if (potions <= 0) { Tip("회복약이 없다 — 기지 상인에게서 살 수 있다", 2.5f); return; }
        if (player.hp >= player.max - 0.5f) { Tip("체력이 가득하다", 1.5f); return; }
        potions--; player.hp = Mathf.Min(player.max, player.hp + player.max * 0.5f);
        FX.Burst(player.transform.position + Vector3.up, 40, 2.5f, 0.8f, new Color(0.5f, 1f, 0.6f), 0.15f); Sfx.Play("loot", 0.6f, 1.3f);
        Debug.Log($"WORLD_POTION left={potions}");
    }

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

}
