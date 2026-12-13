using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 프롤로그 진행 전체: 장면 순서, 대사, 체크포인트, 세이브, 통계.
// 장면 흐름은 세계관 설정서 '프롤로그 시나리오' 9장면 + 웹 프로토타입 v0.5에서 다듬은 대사.
public class Game : MonoBehaviour
{
    public static Game I;
    public static bool Paused;

    public enum Ph { Title, Store, Walk, Alarm, Chase, Shrine, Fight1, ToBoss, BossIntro, Boss, After, Memory, Drone, End, Intro }
    public Ph phase = Ph.Title;

    [Header("장면 참조 (MukSetup이 채움)")]
    public Player player;
    public GameObject dogTemplate;
    public Oni oni;
    public Follower muk;
    public Transform trueMuk;
    public Transform erosion;
    public Light erosionLight, shrineLight, moon;
    public Collider storeDoorBlock;
    public Transform backWall;
    public Transform granny, tv;
    public GameObject droneModel;   // v0.7j: 씬에 숨겨 둔 드론 모델(MukWorld)
    public Texture2D titleTex, memoryTex, possessTex;
    public Texture2D[] introTex;   // 오프닝 세계관 컷씬 그림(Assets/UI/intro_1~6)

    public const float EZ = -14f;           // 침식점 중심 z
    public string PlayerName = "한결";

    bool ctrl;
    public bool Talking => dlg != null;
    public bool ControlEnabled => ctrl && !Paused && !Talking && phase != Ph.Title && phase != Ph.Intro;
    public bool FreeLook => phase != Ph.Title && phase != Ph.Intro && !Paused && !Talking;

    // ================= 오프닝 컷씬 (v0.7) =================
    // 이름 입력 → 세계관 역사를 그림 6장 + 내레이션으로 보여 주고 → 주인공 시점(가게)으로.
    // Space/Enter/클릭 = 다음 장, Esc = 전부 건너뛰기.
    public static readonly string[] IntroText = {
        "40년 전, 하늘이 갈라졌다.\n사람들은 그날을 '침식'이라 부른다. 땅은 이계로 물들고, 틈에서 '이형'이 쏟아졌다.",
        "총도 미사일도 이형을 막지 못했다.\n남쪽 바다부터, 도시가 하나씩 지도에서 지워졌다.",
        "침식 3년째. 이형의 힘에 눈뜬 사람들, '각성자'가 나타났다.\n인류의 반격이 시작되었다.",
        "옛 청구와 옛 아키츠는 손을 잡고 새 나라 '하나(HANA)'를 세웠다.\n수도는 해협의 섬, 연도시.",
        "각성자들은 침식된 땅을 '정화'한다.\n하지만 정화된 땅은 잿빛 황무지로 남을 뿐, 다시는 원래 모습으로 돌아오지 않는다.",
        "그리고 지금, 연도시 구시가.\n각성 검사에서 또 '0'을 받은 청년 {name}의 평범한 밤이 저물고 있었다.",
    };
    public const float IntroSlide = 7.5f;
    public int introIdx; public float introT, introFade;
    string pendingName; bool introEnding;
    public void BeginIntro(string name)
    {
        pendingName = name; PlayerName = string.IsNullOrWhiteSpace(name) ? "한결" : name.Trim();
        phase = Ph.Intro; introIdx = 0; introT = 0; introEnding = false; ctrl = false;
        LockCursor(false);
    }
    void UpdateIntro()
    {
        float dt = Time.unscaledDeltaTime; introT += dt;
        int n = introTex != null && introTex.Length > 0 ? introTex.Length : IntroText.Length;
        if (!introEnding)
        {
            if (GameInput.Pause()) introEnding = true;
            else if ((GameInput.Advance() && introT > 0.4f) || introT > IntroSlide) { introIdx++; introT = 0; if (introIdx >= n) introEnding = true; }
        }
        if (introEnding)
        {
            introFade += dt * 1.5f;
            if (introFade >= 1f) { introFade = 0; StartNew(pendingName); fade = 1f; fadeTarget = 0; }
        }
    }

    // 진행 상태
    bool doorOpen, fight1Done, orbDone, ambush1, ambush2, wave2;
    float spawnT;
    Vector3 cpPos; float cpYaw;
    float startTime; public int deaths; public int lootN;
    readonly Dictionary<string, int> loot = new Dictionary<string, int>();
    float eroScale, eroTarget;
    Transform orb, drone;
    AudioSource droneSnd;

    // 화면 상태 (UI가 읽음)
    public string objective = "", tip = ""; public float tipT;
    public string toastTitle, toastSub; public float toastT;
    public bool letterbox; public float lb;
    public float fade, fadeTarget;
    public readonly List<(string text, float t)> lootFeed = new List<(string, float)>();
    public string prompt;
    public bool showMemory, showEnd, showPossessCut; public float possessCutT;
    public string endTime;

    // 대사
    public class Line { public string who, text; public Line(string w, string t) { who = w; text = t; } }
    public List<Line> dlg; public int dlgIdx; public float dlgType; Action dlgCb;

    void Awake()
    {
        I = this; Paused = false; Time.timeScale = 1;
        Foe.All.Clear();
    }

    void Start()
    {
        PlayerName = PlayerPrefs.GetString("muk_name", "한결");
        if (muk) muk.gameObject.SetActive(false);
        if (trueMuk) trueMuk.gameObject.SetActive(false);
        if (oni) oni.gameObject.SetActive(false);
        if (dogTemplate) dogTemplate.SetActive(false);
        SetErosion(0, true);
        if (shrineLight) shrineLight.intensity = 0;
        player.Teleport(new Vector3(3f, 0, 12f), 180f);
        CamRig.I.SnapBehind(180f); CamRig.I.pitch = 22f;
        CamRig.I.focus = new Vector3(0, 2.4f, -6f); CamRig.I.wantDist = 16f; CamRig.I.wantYaw = 160f; CamRig.I.wantPitch = 8f;
        Sfx.Pad(0.25f);
    }

    // ================= 타이틀 =================
    public bool HasSave => PlayerPrefs.HasKey("muk_cp");

    public void StartNew(string name)
    {
        PlayerName = string.IsNullOrWhiteSpace(name) ? "한결" : name.Trim();
        if (PlayerName.Length > 8) PlayerName = PlayerName.Substring(0, 8);
        PlayerPrefs.SetString("muk_name", PlayerName); PlayerPrefs.DeleteKey("muk_cp"); PlayerPrefs.Save();
        startTime = Time.time; deaths = 0; lootN = 0; loot.Clear();
        CamRig.I.focus = null; CamRig.I.wantDist = 5.2f; CamRig.I.wantYaw = null; CamRig.I.wantPitch = null; CamRig.I.SnapBehind(200f); CamRig.I.pitch = 30f;   // v0.7c: 180°면 카메라가 뒷벽 냉장고 모델 속에 들어감
        phase = Ph.Store; ctrl = true;
        Objective("단골 할머니와 이야기하기 (F)");
        Tip("WASD 이동 · Shift 달리기 · 화면을 클릭하면 마우스로 시점 조작", 7);
        Sfx.Pad(0.15f);
        LockCursor(true);
    }

    public void Continue()
    {
        string cp = PlayerPrefs.GetString("muk_cp", "");
        PlayerName = PlayerPrefs.GetString("muk_name", "한결");
        deaths = PlayerPrefs.GetInt("muk_deaths", 0); lootN = PlayerPrefs.GetInt("muk_loot", 0);
        startTime = Time.time - PlayerPrefs.GetFloat("muk_time", 0);
        CamRig.I.focus = null; CamRig.I.wantDist = null; CamRig.I.wantYaw = null; CamRig.I.wantPitch = null;
        doorOpen = true; if (storeDoorBlock) storeDoorBlock.enabled = false;
        SetErosion(1, true); SetBack(-9.5f);
        player.SetPossessed(true, false); player.ResetState();
        if (cp == "boss")
        {
            fight1Done = true;
            player.Teleport(new Vector3(0, 0, -62f), 0); CamRig.I.SnapBehind(0); CamRig.I.dist = 7.5f;
            phase = Ph.ToBoss; ctrl = true; cpPos = new Vector3(0, 0, -62f); cpYaw = 0;
            Objective("침식의 중심으로: 골목 입구 쪽으로 돌아가기");
        }
        else
        {
            player.Teleport(new Vector3(0, 0, -100f), 0); CamRig.I.SnapBehind(0); CamRig.I.dist = 7.5f;
            phase = Ph.Fight1; ctrl = true; cpPos = new Vector3(0, 0, -100f); cpYaw = 0; wave2 = false;
            for (int k = 0; k < 5; k++) SpawnDog(new Vector3(-4 + k * 2, 0, -92 + UnityEngine.Random.value * 2));
            Tip("좌클릭/J 공격(연타로 3연격) · Q 결정 가시 · E 부식 돌진 · 게이지가 차면 R", 9);
        }
        Sfx.Pad(0.2f);
        LockCursor(true);
    }

    void SaveCp(string cp)
    {
        PlayerPrefs.SetString("muk_cp", cp); PlayerPrefs.SetString("muk_name", PlayerName);
        PlayerPrefs.SetInt("muk_deaths", deaths); PlayerPrefs.SetInt("muk_loot", lootN); PlayerPrefs.SetFloat("muk_time", Time.time - startTime);
        PlayerPrefs.Save();
        Tip("저장했어요", 2);
    }

    public static void LockCursor(bool on)
    {
        if (GameInput.overrideOn) return;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on;
    }

    // ================= 메인 루프 =================
    void Update()
    {
        float dt = Time.deltaTime;
        if (phase == Ph.Intro) { UpdateIntro(); return; }
        if (phase != Ph.Title && !showEnd && GameInput.Pause()) TogglePause();
        if (Paused) return;
        if (ctrl && !Talking && !showMemory && GameInput.ClickToLock() && !GameInput.Locked) LockCursor(true);

        UpdateDialogue(dt);
        tipT -= dt; toastT -= dt;
        for (int i = lootFeed.Count - 1; i >= 0; i--) { var l = lootFeed[i]; l.t -= dt; lootFeed[i] = l; if (l.t <= 0) lootFeed.RemoveAt(i); }
        lb = Mathf.MoveTowards(lb, letterbox ? 1 : 0, Time.unscaledDeltaTime * 3);   // 필살기 느린 시간에도 같은 속도
        fade = Mathf.MoveTowards(fade, fadeTarget, dt * 2.2f);
        if (possessCutT > 0) { possessCutT -= dt; showPossessCut = possessCutT > 0; }

        UpdateErosion(dt);
        UpdatePhase(dt);
        UpdateOrb(dt);
    }

    void UpdatePhase(float dt)
    {
        var p = player.transform.position;
        prompt = null;
        switch (phase)
        {
            case Ph.Store:
                if (ControlEnabled)
                {
                    if (granny && Flat(p - granny.position).magnitude < 2.2f) { prompt = "할머니와 이야기하기"; if (GameInput.Interact()) TalkGranny(); }
                    else if (tv && Flat(p - tv.position).magnitude < 2.4f) { prompt = "뉴스 보기"; if (GameInput.Interact()) WatchNews(); }
                    else Extras(p, false);
                }
                if (doorOpen && p.z < 5.0f) LeaveStore();
                break;
            case Ph.Walk:
                if (ControlEnabled) Extras(p, true);
                if (p.z < -27f) StartAlarm(); break;
            case Ph.Chase:
                spawnT -= dt;
                // 뒤에서 계속 쫓아옴: 플레이어 바로 뒤(9m)에 나타남
                if (spawnT <= 0 && Foe.AliveCount() < 6) { spawnT = 3.2f; SpawnDog(new Vector3(UnityEngine.Random.Range(-4f, 4f), 0, Mathf.Min(EZ - 6, p.z + 9f))); }
                // 옆 골목 매복: 도망만 치면 끝나지 않게, 회피를 쓰게 만듦
                if (!ambush1 && p.z < -50f) { ambush1 = true; Ambush(p.z - 8f); }
                if (!ambush2 && p.z < -72f) { ambush2 = true; Ambush(p.z - 8f); }
                if (p.z < -96.5f) StartShrine();
                break;
            case Ph.Fight1:
                {
                    int left = Foe.AliveCount();
                    objective = $"재들개를 모두 쓰러뜨려라 (남은 수 {left})";
                    if (left == 0 && !fight1Done)
                    {
                        fight1Done = true;
                        if (!wave2)
                        {
                            wave2 = true;
                            After(0.8f, () => Say(new[] { L("{name}(빙의)", "…아직이야. 냄새가 더 몰려와.") }, () =>
                            {
                                for (int k = 0; k < 5; k++) SpawnDog(new Vector3(-5f + k * 2.5f, 0, -78f - k * 1.5f));
                                fight1Done = false;
                                Tip("몰려 있으면 Q, 멀리 있으면 E로 파고들어", 5);
                            }));
                        }
                        else After(1f, AfterFight1);
                    }
                }
                break;
            case Ph.ToBoss: if (p.z > -40f) StartBoss(); break;
            case Ph.Drone: if (drone) { CamRig.I.focus = Vector3.Lerp(player.transform.position + Vector3.up * 1.2f, drone.position, 0.75f); CamRig.I.wantYaw = 180f; CamRig.I.wantPitch = -8f; } break;
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    // ================= 장면 1: 편의점 =================
    void TalkGranny()
    {
        if (granny) granny.rotation = Quaternion.LookRotation(Flat(player.transform.position - granny.position));
        // 대화 중엔 두 사람을 가까이 비춤
        var mid = (player.transform.position + granny.position) * 0.5f + Vector3.up * 1.35f;
        // 가게 문 쪽(-z)에서 안쪽을 보게: 그쪽은 바닥이 비어 있어 카메라가 벽·진열대에 걸리지 않음
        CamRig.I.focus = mid; CamRig.I.wantDist = 3.6f; CamRig.I.wantYaw = 0f; CamRig.I.wantPitch = 10f;
        Say(new[] {
            L("단골 할머니", "{name} 씨, 오늘도 야간이야? 젊은 사람이 고생이 많네."),
            L("{name}", "괜찮아요. 오늘 받은 각성 검사도 또 0이었는걸요. 저는 그쪽이랑 인연이 없나 봐요."),
            L("단골 할머니", "에이, 그게 무슨 상관이야. 침식 전에 동래 바닷가는 말이야, 물빛이 이렇게나 파랬어."),
            L("단골 할머니", "죽기 전에 한 번만 더 보고 싶은데… 그건 욕심이겠지."),
            L("단골 할머니", "어여 마치고 들어가. 오늘은 밤바람이 좀 이상해."),
        }, () =>
        {
            ReleaseCam();
            if (!doorOpen) { doorOpen = true; if (storeDoorBlock) storeDoorBlock.enabled = false; Sfx.Play("door"); }
            Objective("퇴근하기: 가게 문으로 나가기"); Tip("문은 가게 앞쪽(계산대 반대편)에 있어요", 5);
        });
    }

    // 세계관을 조금씩 보여 주는 작은 조사 지점 (필수 아님)
    class Spot { public Vector3 p; public string label; public Line[] lines; public bool outside; }
    static readonly Spot[] spots =
    {
        new Spot { p = new Vector3(-2.8f, 0, 14.4f), label = "냉장고 보기", lines = new[] { L("{name}", "(우유 칸이 또 비었네. 동래 목장 우유는 이제 안 들어온다더니…)"), L("{name}", "(바다 건너 땅이 다 침식돼서, 우유도 쌀도 전부 섬 안에서 겨우 만든대.)") } },
        new Spot { p = new Vector3(-0.6f, 0, 8.2f), label = "진열대 보기", lines = new[] { L("{name}", "(컵라면 '청구 얼큰맛'이랑 '아키츠 간장맛'. 둘 다 반값 스티커.)"), L("{name}", "(…나도 오늘 이걸로 때우자.)") } },
        new Spot { p = new Vector3(5.0f, 0, 4.7f), label = "전단지 보기", outside = true, lines = new[] { L("전단지", "[개척 사무소 운반원 모집] 각성 여부 무관 · 이음문 이용 가능 · 위험수당 별도"), L("{name}", "(각성자 아니어도 된다고? …위험수당이라는 말이 마음에 걸리지만.)") } },
        new Spot { p = new Vector3(-5.0f, 0, -12f), label = "예보판 보기", outside = true, lines = new[] { L("예보판", "[구시가 침식점 예보] 오늘 밤: 낮음 · 억제 방벽 출력 98%"), L("{name}", "(40년 동안 이 섬은 괜찮았어. 오늘도 괜찮겠지.)") } },
    };
    void Extras(Vector3 p, bool outside)
    {
        foreach (var s in spots)
        {
            if (s.outside != outside || Flat(p - s.p).magnitude > 1.8f) continue;
            prompt = s.label;
            if (GameInput.Interact()) Say(s.lines, null);
            return;
        }
    }

    void WatchNews()
    {
        Say(new[] {
            L("뉴스", "[연도시 밤 뉴스] 오늘 밤 구시가의 침식점 발생 확률은 '낮음'입니다. 억제 방벽 출력도 정상입니다."),
            L("뉴스", "한편 개척청은 동래 해안 전진기지의 정화 작업이 3년째를 맞았다고 밝혔습니다. 정화된 땅은 여전히 잿빛 황무지로 남아…"),
        }, null);
    }

    // ================= 장면 2: 퇴근길 =================
    void LeaveStore()
    {
        phase = Ph.Walk; SetBack(5.3f);
        Sfx.Rain(0.5f);
        Say(new[] { L("{name}", "(비 오네… 오늘도 무사히 끝. 얼른 집에 가서 자자.)") }, () => Objective("집으로: 골목 안쪽으로 걸어가기"));
    }

    // ================= 장면 3: 경보 → 도망 =================
    void StartAlarm()
    {
        phase = Ph.Alarm; ctrl = false; tip = "";
        Sfx.Siren(true); Sfx.Play("erosion", 1f); FX.Shake(0.4f); Toast("침식점 발생 경보", "구시가 3번 골목 · 시민은 즉시 대피하십시오", 3.4f);
        letterbox = true; eroTarget = 1; SetBack(-9.5f);
        // v0.7f: 카메라를 낮게(위에서 내려다보면 결정에 가려 재들개가 안 보였음) — 개들이 서는 자리를 바라보고, 침식은 그 뒤에
        CamRig.I.focus = new Vector3(0, 1.0f, EZ - 6.5f); CamRig.I.wantDist = 8.5f; CamRig.I.wantYaw = 0f; CamRig.I.wantPitch = 5f;
        After(2.2f, () => { for (int k = 0; k < 3; k++) SpawnDog(new Vector3(-2.6f + k * 2.6f, 0, EZ - 7.5f - UnityEngine.Random.value * 1.5f)).Hold(true); });
        After(3.4f, () => Say(new[] {
            L("{name}", "…침식점? 확률 낮음이라며!"),
            L("{name}", "재들개다…! 여기 있으면 죽어. 뛰어야 해!"),
        }, () =>
        {
            ReleaseCam(); letterbox = false; CamRig.I.SnapBehind(180f);
            foreach (var f in Foe.All) if (f is Dog d) d.Hold(false);
            phase = Ph.Chase; ctrl = true; spawnT = 4; cpPos = new Vector3(0, 0, -36); cpYaw = 180;
            Objective("도망쳐라: 골목 끝까지 달려라");
            Tip("Shift 달리기 · Space 회피(무적) · 맨손으로는 상처 하나 내기 어렵다", 8);
            Sfx.Siren(false); Sfx.Pad(0.3f);
        }));
    }

    // ================= 장면 4: 사당 · 계약 =================
    void StartShrine()
    {
        phase = Ph.Shrine; ctrl = false; tip = ""; letterbox = true;
        player.down = 99;
        var pp = player.transform.position;
        foreach (var f in Foe.All)
            if (f is Dog d && !d.dead)
            {
                d.Hold(true);
                float a = -90 + UnityEngine.Random.Range(-45f, 45f);
                var q = Quaternion.Euler(0, a, 0) * Vector3.forward * 3.6f;
                d.transform.position = new Vector3(Mathf.Clamp(pp.x + q.x, -6, 6), 0, pp.z + Mathf.Abs(q.z) + 1.5f);
            }
        CamRig.I.focus = new Vector3(0, 1.4f, -104f); CamRig.I.wantDist = 8f; CamRig.I.wantYaw = 180f; CamRig.I.wantPitch = 14f;
        After(0.8f, () =>
        {
            if (shrineLight) StartCoroutine(LerpLight(shrineLight, 6f, 1.2f));
            Say(new[] {
                L("{name}", "막다른 골목… 사당?"),
                L("???", "…시끄럽네. 오랜만에 눈을 떴더니 이게 무슨 소란이야."),
                L("{name}", "누, 누구야?!"),
                L("???", "여기. 사당 안. …너, 살고 싶어?"),
                L("???", "나도 이대로 사라지기는 싫거든. 네 몸, 잠깐 빌리자."),
                L("{name}", "…빌려 가! 뭐든 좋으니까!"),
                L("???", "좋아. 계약이다."),
            }, Possess);
        });
    }

    void Possess()
    {
        showPossessCut = true; possessCutT = 1.6f;
        FX.Flash(1f, new Color(0.7f, 1f, 0.95f)); FX.Shake(0.7f);
        player.SetPossessed(true); player.down = 0; player.ResetState(); gaugeHint = true;
        CamRig.I.focus = player.transform.position + Vector3.up * 1.2f; CamRig.I.wantDist = 4.6f; CamRig.I.wantYaw = 180f;
        After(1.8f, () => Say(new[] { L("{name}(빙의)", "흐응. 약해 빠진 몸이네. …뭐, 이 정도면 쓸 만해.") }, () =>
        {
            ReleaseCam(); letterbox = false; CamRig.I.SnapBehind(0f); CamRig.I.dist = 7.5f;
            phase = Ph.Fight1; ctrl = true; fight1Done = false; cpPos = new Vector3(0, 0, -100); cpYaw = 0;
            foreach (var f in Foe.All) if (f is Dog d) d.Hold(false);
            SpawnDog(new Vector3(-3, 0, -93)); SpawnDog(new Vector3(3, 0, -92));
            Tip("좌클릭/J 공격(연타로 3연격) · Q 결정 가시 · E 부식 돌진 · 게이지가 차면 R", 10);
            SaveCp("fight1");
            Sfx.Pad(0.35f);
        }));
    }
    bool gaugeHint;

    // ================= 장면 5~6: 첫 빙의 전투 → 본체 =================
    void AfterFight1()
    {
        Say(new[] {
            L("{name}(빙의)", "잔챙이는 끝. 진짜는 저 침식의 한가운데에 있어."),
            L("{name}(빙의)", "본체를 쓰러뜨리지 않으면 이 골목 전체가 먹혀."),
        }, () => { phase = Ph.ToBoss; Objective("침식의 중심으로: 골목 입구 쪽으로 돌아가기"); SaveCp("boss"); });
    }

    void StartBoss()
    {
        phase = Ph.BossIntro; ctrl = false; tip = ""; letterbox = true;
        oni.transform.position = new Vector3(0, 0, EZ - 4); oni.transform.rotation = Quaternion.Euler(0, 180, 0);
        oni.gameObject.SetActive(true);
        Sfx.Play("roar_big"); FX.Shake(0.5f);
        CamRig.I.focus = new Vector3(0, 4.6f, EZ - 4); CamRig.I.wantDist = 17f; CamRig.I.wantYaw = 0f; CamRig.I.wantPitch = 12f;
        After(3.2f, () => Say(new[] {
            L("{name}(빙의)", "나왔다. 이 땅을 붙잡고 있는 본체…"),
            L("{name}(빙의)", "바닥에 붉은 표시가 뜨면 피해. 회피(Space) 중에는 공격이 닿지 않아."),
        }, () =>
        {
            ReleaseCam(); letterbox = false; CamRig.I.SnapBehind(0f); CamRig.I.dist = 10.5f; CamRig.I.pitch = 22f;
            phase = Ph.Boss; ctrl = true; oni.Begin(); CamRig.I.pivotH = 2.4f; cpPos = new Vector3(0, 0, -46); cpYaw = 0;
            Objective("본체 · 오니를 쓰러뜨려라");
            Sfx.Pad(0.45f);
        }));
    }

    void Ambush(float z)
    {
        var pz = player.transform.position.z;
        // 옆 골목(가게 틈)에서 길 가운데로 튀어나옴
        SpawnDog(new Vector3(-3.6f, 0, z)); SpawnDog(new Vector3(3.6f, 0, z - 1.5f)); SpawnDog(new Vector3(0.5f, 0, z - 4f));
        Sfx.Play("dog", 0.9f); FX.Shake(0.2f);
        Tip("옆 골목에서도 튀어나온다! Space 회피(무적)로 빠져나가", 4);
    }

    public void OniSummon(Vector3 pos, float yaw)
    {
        for (int k = 0; k < 3; k++)
        {
            var off = Quaternion.Euler(0, yaw, 0) * new Vector3((k - 1) * 3f, 0, 3f);
            SpawnDog(pos + off);
        }
        Tip("본체가 재들개를 불러냈다", 3);
    }

    // ================= 장면 7~9: 해제 · 기억 조각 · 드론 =================
    public void OnOniDead(Oni o)
    {
        phase = Ph.After; ctrl = false; letterbox = true; objective = ""; CamRig.I.pivotH = 1.45f;
        Sfx.Play("big"); FX.Flash(0.7f); FX.Shake(0.9f); FX.Hitstop(0.3f);
        FX.Burst(o.Pos + Vector3.up * 2, 300, 5f, 1.4f, FX.Ash, 0.4f, 0.6f, false);
        foreach (var f in Foe.All.ToArray()) if (!f.dead && f is Dog) f.Hit(999, f.Pos, 0);
        AddLoot("본체의 핵"); eroTarget = 0; After(1.2f, () => Sfx.Play("crystal", 0.8f, 0.75f));
        After(2.6f, () =>
        {
            CamRig.I.focus = player.transform.position + Vector3.up * 1.2f; CamRig.I.wantDist = 5.5f;
            Say(new[] { L("{name}(빙의)", "…끝났어. 번짐은 멈췄고.") }, Release);
        });
    }

    void Release()
    {
        player.SetPossessed(false); player.hp = Mathf.Min(player.hp, 40); player.down = 99;
        muk.transform.position = player.transform.position + player.transform.right * 1.2f + Vector3.up * 0f;
        muk.gameObject.SetActive(true);
        FX.Burst(muk.transform.position + Vector3.up * 0.4f, 80, 3f, 1.1f, FX.Ink, 0.3f, 0.5f, false);
        After(1f, () => Say(new[] {
            L("{name}", "으윽… 온몸이 부서질 것 같아…"),
            L("???", "네 몸은 약해서 오래는 못 빌려. 그래도… 덕분에 살았어."),
            L("{name}", "너… 대체 뭐야?"),
            L("???", "몰라. 이름도, 어디서 왔는지도 기억이 안 나."),
            L("{name}", "…그럼 묵영이라고 부를게. 먹물 같은 그림자니까."),
            L("묵영", "묵영이라. …나쁘지 않네."),
        }, OrbScene));
    }

    void OrbScene()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(go.GetComponent<Collider>());
        go.name = "MemoryOrb"; go.transform.localScale = Vector3.one * 0.35f;
        go.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Muk/Orb");
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.88f, 0.65f); l.range = 6; l.intensity = 4;
        go.transform.position = new Vector3(0, 1.6f, EZ - 3);
        orb = go.transform; orbDone = false;
        CamRig.I.focus = Vector3.Lerp(player.transform.position, orb.position, 0.5f) + Vector3.up; CamRig.I.wantDist = 7f;
        Say(new[] { L("묵영", "저 빛… 이상하게 그리워.") }, () => orbFly = true);
    }
    bool orbFly;
    public bool OrbFlying => orbFly && !orbDone;

    void UpdateOrb(float dt)
    {
        if (!orb) return;
        orb.position += Vector3.up * Mathf.Sin(Time.time * 3) * 0.002f;
        if (UnityEngine.Random.value < 0.6f) FX.Emit(orb.position, UnityEngine.Random.insideUnitSphere * 0.4f, 0.8f, FX.Warm, 0.15f);
        if (orbFly && !orbDone)
        {
            // v0.7f: 카메라가 빛을 따라가다 묵영 몸 속으로 빨려 들어가는 순간을 가까이서 보여 줌
            var target = muk.transform.position + Vector3.up * 0.35f;
            float dist = Vector3.Distance(orb.position, target);
            orb.position = Vector3.MoveTowards(orb.position, target, dt * Mathf.Lerp(1.6f, 3.2f, Mathf.Clamp01(dist / 4f)));
            orb.localScale = Vector3.one * 0.35f * Mathf.Clamp01(dist / 0.9f + 0.15f);       // 가까워질수록 작아지며 스며듦
            var dir = target - orb.position; dir.y = 0;
            if (dir.sqrMagnitude > 0.01f) CamRig.I.wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 70f;   // 진행 방향 옆에서
            CamRig.I.focus = Vector3.Lerp(orb.position, target, 0.25f);
            CamRig.I.wantDist = Mathf.Lerp(2.6f, 4.2f, Mathf.Clamp01(dist / 4f)); CamRig.I.wantPitch = 8f;
            if (dist < 1.2f && UnityEngine.Random.value < 0.8f) FX.Emit(target + UnityEngine.Random.onUnitSphere * 0.6f, (target - orb.position).normalized * 0.5f - UnityEngine.Random.onUnitSphere * 0.4f, 0.4f, FX.Warm, 0.08f);
            if (Vector3.Distance(orb.position, target) < 0.1f)
            {
                orbDone = true; FX.Flash(0.5f, FX.Warm); FX.Burst(target, 120, 2.5f, 1f, FX.Warm, 0.14f); Sfx.Play("possess", 0.7f, 1.5f);
                StartCoroutine(MukGlow());
                Destroy(orb.gameObject); orb = null;
                After(0.8f, () => { phase = Ph.Memory; showMemory = true; LockCursor(false); });
            }
        }
    }

    // 빛을 삼킨 묵영이 잠깐 따뜻하게 빛남
    System.Collections.IEnumerator MukGlow()
    {
        var l = new GameObject("MukGlow").AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.85f, 0.6f); l.range = 3.5f;
        for (float t = 0; t < 1.2f; t += Time.deltaTime)
        {
            if (!muk) break; l.transform.position = muk.transform.position + Vector3.up * 0.4f; l.intensity = 6 * (1 - t / 1.2f);
            if (UnityEngine.Random.value < 0.5f) FX.Emit(muk.transform.position + Vector3.up * 0.35f + UnityEngine.Random.insideUnitSphere * 0.3f, Vector3.up * 0.4f, 0.6f, FX.Warm, 0.06f);
            yield return null;
        }
        Destroy(l.gameObject);
    }

    public void CloseMemory()
    {
        if (!showMemory) return;
        showMemory = false; LockCursor(true);
        Say(new[] {
            L("묵영", "방금… 뭔가 보였어. 하늘이, 부서지고 있었어."),
            L("{name}", "하늘이?"),
        }, DroneScene);
    }

    void DroneScene()
    {
        phase = Ph.Drone;
        drone = MakeDrone(); drone.position = new Vector3(0, 9, -70); if (!droneModel) drone.localScale = Vector3.one * 1.8f;
        droneSnd = Sfx.LoopAt("drone", 0.5f);
        CamRig.I.focus = new Vector3(0, 4f, player.transform.position.z - 6f); CamRig.I.wantDist = 10f;
        After(2.6f, () => Say(new[] {
            L("묵영", "쉿. 개척청 드론이다. 들키면 너도 나도 끝이야."),
            L("{name}", "(…일단 집으로 가자. 이야기는 거기서 하자.)"),
        }, () =>
        {
            muk.gameObject.SetActive(false);
            FX.Burst(muk.transform.position + Vector3.up * 0.4f, 40, 2f, 0.6f, FX.Ink, 0.25f, 0.5f, false);
            After(1.4f, EndGame);
        }));
    }

    Transform MakeDrone()
    {
        var root = new GameObject("Drone").transform;
        if (droneModel)
        {
            // 모델 중심을 뿌리 원점에 맞춤(프로펠러·탐조등 위치 기준)
            droneModel.SetActive(true);
            var rs = droneModel.GetComponentsInChildren<Renderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            root.position = bb.center; droneModel.transform.SetParent(root, true);
            var spot = new GameObject("Spot").AddComponent<Light>(); spot.transform.SetParent(root, false);
            spot.transform.localPosition = new Vector3(0, -bb.extents.y * 0.6f, 0); spot.transform.localRotation = Quaternion.Euler(90, 0, 0);
            spot.type = LightType.Spot; spot.color = new Color(0.85f, 0.94f, 1f); spot.range = 18; spot.spotAngle = 40; spot.intensity = 30;
            // 표시등 빛은 코 둘레만(범위 2m였을 땐 몸 전체가 분홍으로 물들었음 — 예전 상자 드론이 분홍이었던 원인도 이것)
            var red = new GameObject("Led").AddComponent<Light>(); red.transform.SetParent(root, false); red.transform.localPosition = new Vector3(0, bb.extents.y * 0.25f, bb.extents.z * 0.5f + 0.35f);
            red.type = LightType.Point; red.color = Color.red; red.range = 0.4f; red.intensity = 1.2f;   // 앞판에서 35cm 띄움
            // 탐조등 빛줄기(가산 원뿔, 아래로 갈수록 옅어짐)
            // 한 겹은 흰 천막처럼 딱딱했음 → 좁을수록 밝은 3겹을 겹쳐 가장자리를 부드럽게
            var bmat = new Material(Resources.Load<Material>("Muk/FX_Add")); bmat.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.72f, 1f));
            foreach (var (half, k) in new[] { (7f, 0.07f), (13f, 0.05f), (20f, 0.035f) })
            {
                var beam = new GameObject("Beam"); beam.transform.SetParent(spot.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = BeamCone(7.5f, half, 28, k);
                var bmr = beam.AddComponent<MeshRenderer>(); bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bmr.receiveShadows = false; bmr.sharedMaterial = bmat;
            }
            var mv = root.gameObject.AddComponent<DroneMover>(); mv.target = player.transform; mv.led = red;
            mv.props = droneModel.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Prop_")).ToArray();
            Debug.Log($"DRONE model props={mv.props.Length} size={bb.size}");
            return root;
        }
        var mat = Resources.Load<Material>("Muk/Toon_Metal");
        void Box(Vector3 p, Vector3 s) { var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>()); b.transform.SetParent(root, false); b.transform.localPosition = p; b.transform.localScale = s; b.GetComponent<Renderer>().sharedMaterial = mat; }
        Box(Vector3.zero, new Vector3(0.7f, 0.25f, 0.7f));
        Box(new Vector3(0.45f, 0, 0.45f), new Vector3(0.6f, 0.06f, 0.08f)); Box(new Vector3(-0.45f, 0, 0.45f), new Vector3(0.6f, 0.06f, 0.08f));
        Box(new Vector3(0.45f, 0, -0.45f), new Vector3(0.6f, 0.06f, 0.08f)); Box(new Vector3(-0.45f, 0, -0.45f), new Vector3(0.6f, 0.06f, 0.08f));
        var sl = new GameObject("Spot").AddComponent<Light>(); sl.transform.SetParent(root, false); sl.transform.localRotation = Quaternion.Euler(90, 0, 0);
        sl.type = LightType.Spot; sl.color = new Color(0.85f, 0.94f, 1f); sl.range = 18; sl.spotAngle = 40; sl.intensity = 30;
        var led = new GameObject("Led").AddComponent<Light>(); led.transform.SetParent(root, false); led.transform.localPosition = new Vector3(0, -0.2f, 0.35f);
        led.type = LightType.Point; led.color = Color.red; led.range = 2; led.intensity = 3;
        root.gameObject.AddComponent<DroneMover>().target = player.transform;
        return root;
    }

    // 탐조등 빛줄기: 꼭짓점(렌즈)에서 +Z로 len만큼, 반각 halfDeg. 정점 색으로 밝기(가산이라 rgb = 세기), 양면
    static Mesh BeamCone(float len, float halfDeg, int seg, float bright)
    {
        float r1 = len * Mathf.Tan(halfDeg * Mathf.Deg2Rad);
        float[] zs = { 0f, len * 0.35f, len }; float[] rs = { 0.1f, 0.1f + (r1 - 0.1f) * 0.35f, r1 }; float[] br = { bright, bright * 0.45f, 0f };
        var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>();
        for (int k = 0; k < 3; k++) for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2 / seg; v.Add(new Vector3(Mathf.Cos(a) * rs[k], Mathf.Sin(a) * rs[k], zs[k]));
            c.Add(new Color(br[k], br[k], br[k], 1)); uv.Add(new Vector2(0.5f, 0.5f));
        }
        var t = new List<int>();
        for (int k = 0; k < 2; k++) for (int i = 0; i < seg; i++)
        {
            int a = k * (seg + 1) + i, b = a + 1, d = a + seg + 1, e = d + 1;
            t.AddRange(new[] { a, d, b, b, d, e, a, b, d, b, e, d });   // 앞뒤 둘 다
        }
        var m = new Mesh { name = "DroneBeam" }; m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    void EndGame()
    {
        phase = Ph.End; fadeTarget = 1;
        After(0.9f, () =>
        {
            float s = Time.time - startTime; endTime = $"{(int)(s / 60)}분 {(int)(s % 60)}초";
            showEnd = true; fadeTarget = 0; letterbox = false; LockCursor(false);
            if (droneSnd) droneSnd.Stop();
            PlayerPrefs.DeleteKey("muk_cp"); PlayerPrefs.Save();
            Debug.Log($"GAME_END time={endTime} deaths={deaths} loot={lootN}");
        });
    }

    // ================= 죽음 · 다시 시작 =================
    public void OnPlayerDie()
    {
        ctrl = false; deaths++;
        After(1f, () => fadeTarget = 1);
        After(2f, () =>
        {
            FX.ClearTeles();
            player.Teleport(cpPos, cpYaw); player.ResetState(); CamRig.I.SnapBehind(cpYaw);
            if (phase == Ph.Chase)
            {
                ambush1 = ambush2 = false;
                foreach (var f in Foe.All.ToArray()) if (f is Dog) Destroy(f.gameObject);
                Foe.All.RemoveAll(f => f is Dog);
                for (int k = 0; k < 3; k++) SpawnDog(new Vector3(-3 + k * 3, 0, EZ - 5 - UnityEngine.Random.value * 2));
                Tip("다시 한 번. Shift로 달리고 Space로 피해 거리를 벌려라", 5);
            }
            else if (phase == Ph.Fight1)
            {
                foreach (var f in Foe.All) if (f is Dog) f.transform.position = new Vector3(UnityEngine.Random.Range(-4f, 4f), 0, -95 + UnityEngine.Random.value * 2);
            }
            else if (phase == Ph.Boss)
            {
                foreach (var f in Foe.All.ToArray()) if (f is Dog) Destroy(f.gameObject);
                Foe.All.RemoveAll(f => f is Dog);
                oni.transform.position = new Vector3(0, 0, -18); oni.Begin();
                Tip("붉은 표시가 차오르기 전에 밖으로! 회피 중엔 무적", 5);
            }
            fadeTarget = 0; ctrl = true;
            Debug.Log($"GAME_RESPAWN phase={phase} deaths={deaths}");
        });
    }

    public void OnDogKilled(Dog d)
    {
        AddLoot(UnityEngine.Random.value < 0.5f ? "재들개의 가죽" : "재들개의 뼈");
        if (UnityEngine.Random.value < 0.35f) After(0.3f, () => AddLoot("작은 이형의 핵"));
    }

    void AddLoot(string n)
    {
        loot.TryGetValue(n, out int c); loot[n] = c + 1; lootN++;
        lootFeed.Add(($"획득 · {n}", 2.6f)); while (lootFeed.Count > 6) lootFeed.RemoveAt(0); Sfx.Play("loot", 0.6f);
    }

    // R 기술 연출: 묵영의 본모습(큰 해태)이 잠깐 솟았다 사라짐
    public void SummonTrueMuk(Vector3 p, float yaw)
    {
        if (!trueMuk) return;
        StartCoroutine(TrueMukRoutine(p, yaw));
    }
    IEnumerator TrueMukRoutine(Vector3 p, float yaw)
    {
        trueMuk.gameObject.SetActive(true);
        var back = Quaternion.Euler(0, yaw, 0) * Vector3.back * 2.5f;
        float t = 0; Vector3 baseS = Vector3.one;
        while (t < 1.4f)
        {
            t += Time.deltaTime;
            float k = t < 0.3f ? t / 0.3f : t > 1.0f ? Mathf.Max(0, (1.4f - t) / 0.4f) : 1f;
            trueMuk.position = p + back + Vector3.up * (-2.5f + 2.5f * Mathf.Min(1, t / 0.3f));
            trueMuk.rotation = Quaternion.Euler(0, yaw, 0);
            trueMuk.localScale = baseS * Mathf.Lerp(0.6f, 1f, k);
            if (UnityEngine.Random.value < 0.9f) FX.Emit(trueMuk.position + UnityEngine.Random.insideUnitSphere * 1.5f + Vector3.up * 1.5f, Vector3.up * 1.5f, 0.8f, FX.Ink, 0.5f, false);
            yield return null;
        }
        trueMuk.gameObject.SetActive(false);
    }

    // ================= 침식점 =================
    void SetErosion(float s, bool instant)
    {
        eroTarget = s; if (instant) eroScale = s;
        ApplyErosion();
    }
    void UpdateErosion(float dt)
    {
        eroScale = Mathf.MoveTowards(eroScale, eroTarget, dt * (eroTarget > eroScale ? 0.5f : 0.35f));
        ApplyErosion();
        if (eroScale > 0.1f && UnityEngine.Random.value < 0.9f)
            FX.Emit(new Vector3(UnityEngine.Random.Range(-6f, 6f) * eroScale, 0.1f, EZ + UnityEngine.Random.Range(-5f, 5f) * eroScale), Vector3.up * UnityEngine.Random.Range(1f, 2.5f), 2f, FX.Crimson, 0.14f);
    }
    void ApplyErosion()
    {
        if (!erosion) return;
        erosion.gameObject.SetActive(eroScale > 0.01f);
        erosion.localScale = Vector3.one * Mathf.Max(0.001f, eroScale);
        if (erosionLight) erosionLight.intensity = eroScale * 9f + Mathf.Sin(Time.time * 3) * eroScale;
    }

    void SetBack(float z) { if (backWall) backWall.position = new Vector3(0, 2, z + 0.5f); }

    // ================= 대사 =================
    static Line L(string w, string t) => new Line(w, t);
    public string Fmt(string s) => s.Replace("{name}", PlayerName);

    public void Say(Line[] lines, Action cb)
    {
        dlg = new List<Line>(lines); dlgIdx = 0; dlgType = 0; dlgCb = cb;
        Sfx.Play("blip");
    }
    void UpdateDialogue(float dt)
    {
        if (dlg == null) return;
        dlgType += dt * 38f;
        if (GameInput.Advance())
        {
            int len = Fmt(dlg[dlgIdx].text).Length;
            if (dlgType < len) dlgType = len;
            else
            {
                dlgIdx++; dlgType = 0; Sfx.Play("blip");
                if (dlgIdx >= dlg.Count) { dlg = null; var cb = dlgCb; dlgCb = null; cb?.Invoke(); }
            }
        }
    }

    // ================= 도우미 =================
    public void Objective(string s) { objective = s; }
    public void Tip(string s, float t) { tip = s; tipT = t; }
    void Toast(string a, string b, float t) { toastTitle = a; toastSub = b; toastT = t; }
    public void Letterbox(bool on) { letterbox = on; }
    void ReleaseCam() { CamRig.I.focus = null; CamRig.I.wantDist = null; CamRig.I.wantYaw = null; CamRig.I.wantPitch = null; }
    public void After(float t, Action f) { StartCoroutine(AfterCo(t, f)); }
    IEnumerator AfterCo(float t, Action f) { yield return new WaitForSeconds(t); f(); }
    IEnumerator LerpLight(Light l, float to, float dur) { float a = l.intensity, t = 0; while (t < dur) { t += Time.deltaTime; l.intensity = Mathf.Lerp(a, to, t / dur); yield return null; } }

    Dog SpawnDog(Vector3 p) => Dog.Spawn(dogTemplate, p);

    public void TogglePause()
    {
        Paused = !Paused;
        Time.timeScale = Paused ? 0 : 1;
        AudioListener.pause = Paused;
        LockCursor(!Paused && !showMemory);
    }

    public void Restart()
    {
        Paused = false; Time.timeScale = 1; AudioListener.pause = false;
        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }
}

// 드론: 플레이어 위쪽으로 천천히 다가와 탐조등을 비춤
public class DroneMover : MonoBehaviour
{
    public Transform target; public Transform[] props; public Light led;
    Vector3 vel;
    void Update()
    {
        if (!target) return;
        // v0.7j: 제자리에서 빙빙 돌던 것 → 플레이어 위로 다가와 멈칫거리며 떠 있고, 몸은 플레이어 쪽을 보고 이동 방향으로 기울어짐
        float t = Time.time;
        var want = target.position + new Vector3(Mathf.Sin(t * 0.7f) * 0.6f, 5.5f + Mathf.Sin(t * 1.9f) * 0.12f, -4.5f);
        var prev = transform.position;
        transform.position = Vector3.Lerp(prev, want, 1 - Mathf.Exp(-0.8f * Time.deltaTime));
        vel = Vector3.Lerp(vel, (transform.position - prev) / Mathf.Max(Time.deltaTime, 1e-4f), 1 - Mathf.Exp(-4f * Time.deltaTime));
        var to = target.position - transform.position; to.y = 0;
        float yaw = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to).eulerAngles.y : transform.eulerAngles.y;
        var local = Quaternion.Euler(0, -yaw, 0) * vel;
        var rot = Quaternion.Euler(Mathf.Clamp(local.z * 6f, -18f, 18f), yaw, Mathf.Clamp(-local.x * 6f, -18f, 18f));
        transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1 - Mathf.Exp(-3f * Time.deltaTime));
        if (props != null) for (int i = 0; i < props.Length; i++) props[i].Rotate(0, (i % 2 == 0 ? 1 : -1) * 1500f * Time.deltaTime, 0, Space.Self);
        if (led) led.intensity = Mathf.Repeat(t, 1.2f) < 0.15f ? 6f : 0.6f;
    }
}
