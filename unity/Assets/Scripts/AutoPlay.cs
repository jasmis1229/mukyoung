using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 자동 플레이 검수 (-autoplay -shotdir <폴더>).
// 순간이동·직접 호출 없이 '키 입력과 같은 경로'(GameInput override)로만 타이틀 → 엔딩까지 진행한다.
// 장면이 바뀔 때마다 촬영하고, 같은 장면에서 오래 멈추면 STUCK을 남긴다.
public class AutoPlay : MonoBehaviour
{
    string dir; bool on, naive, video, realF, wasTalking, cont; int pauseStep; float pauseT; string quitAt; int frames; float fpsT;
    int introShot = -1;
    Game.Ph last = (Game.Ph)(-1); float phaseT, total, advT, atkT, dodgeT, shotT, stuckT;
    Vector3 stuckPos; int shotN; int wp;
    Vector3 nudgePos; float nudgeT, sideT; int sideSgn = 1;
    readonly List<string> log = new List<string>();

    void Awake()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "-autoplay") on = true;
            if (a[i] == "-apnaive") naive = true;
            if (a[i] == "-aprealf") { realF = true; GameInput.realKeys = true; }   // 대사 넘기기를 실제 F키 입력(입력 시스템)으로 — 대화 반복 버그 재현·확인용
            if (a[i] == "-apvideo") video = true;                         // 영상용: 처음 하는 사람처럼 읽고 둘러보며 진행(촬영 없음)
            if (a[i] == "-apcontinue") cont = true;                       // 타이틀에서 '이어하기'
            if (a[i] == "-apquitat" && i + 1 < a.Length) quitAt = a[i + 1]; // 이 장면에 들어가면 종료(세이브 검사용)   // 회피·경고 피하기를 하지 않는 서툰 플레이어(죽음·부활 검사용)
            if (a[i] == "-shotdir" && i + 1 < a.Length) dir = a[i + 1];
        }
        if (!on) { enabled = false; return; }
        if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Application.dataPath, "../autoplay");
        Directory.CreateDirectory(dir);
        GameInput.overrideOn = true;
        Application.runInBackground = true;
        Log("AP_START naive=" + naive + " video=" + video);
    }

    void Log(string s) { string l = $"{total:F1} {s}"; log.Add(l); Debug.Log(l); File.WriteAllLines(Path.Combine(dir, "autoplay.txt"), log); }

    void Shot(string name) { if (video) return; shotN++; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{shotN:00}_{name}.png")); }

    int ultLast; bool orbShot;
    void Update()
    {
        var g = Game.I; var p = Player.I; if (!g || !p) return;
        float dt = Time.unscaledDeltaTime; total += dt; phaseT += dt;
        GameInput.ClearOverrides();

        frames++; fpsT += dt;
        if (g.phase != last)
        {
            if (fpsT > 0.5f && last >= 0) Log($"AP_FPS {last} {frames / fpsT:F0}");
            frames = 0; fpsT = 0;
            Log($"AP_PHASE {g.phase} pos={p.transform.position.ToString("F1")} hp={p.hp:F0} deaths={g.deaths} save={PlayerPrefs.GetString("muk_cp", "-")}");
            if (quitAt != null && g.phase.ToString() == quitAt) { Log("AP_QUITAT " + quitAt); StartCoroutine(QuitLater()); }
            last = g.phase; phaseT = 0; wp = 0; stuckT = 0; stuckPos = p.transform.position;
            StartCoroutine(ShotLater(0.6f, g.phase.ToString()));
        }
        // v0.7e 필살기: 단계가 바뀔 때마다 찍음(클로즈업 0.5초 뒤, 발사 0.35초 뒤)
        if (p.UltStage != ultLast)
        {
            if (p.UltStage == 1) { Log("AP_ULT start"); StartCoroutine(ShotLater(0.25f, "ult_cine_a")); StartCoroutine(ShotLater(0.9f, "ult_cine_b")); }
            if (p.UltStage == 2) { Log("AP_ULT fire"); StartCoroutine(ShotLater(0.35f, "ult_beam")); StartCoroutine(ShotLater(0.9f, "ult_beam2")); }
            ultLast = p.UltStage;
        }
        if (g.OrbFlying && !orbShot) { orbShot = true; StartCoroutine(ShotLater(0.5f, "orb_a")); StartCoroutine(ShotLater(1.3f, "orb_b")); StartCoroutine(ShotLater(2.1f, "orb_c")); }
        if (total > 1500) { Log("AP_TIMEOUT"); Application.Quit(); return; }
        if (phaseT > 420 && g.phase != Game.Ph.End) { Log($"AP_STUCK_PHASE {g.phase}"); Shot("stuck"); Application.Quit(); return; }

        if (g.phase == Game.Ph.Title)
        {
            if (phaseT > (video ? 5f : 1.5f))
            {
                Shot("title");
                if (cont) { Log("AP_CONTINUE hasSave=" + g.HasSave + " cp=" + PlayerPrefs.GetString("muk_cp", "-")); if (g.HasSave) g.Continue(); else g.StartNew("한결"); }
                else g.BeginIntro("한결");
            }
            return;
        }
        if (g.phase == Game.Ph.Intro)
        {
            // 컷씬: 장마다 2.5초 뒤 촬영 → 다음 장(전부 확인하되 오래 기다리지 않음)
            // (촬영은 프레임 끝에 일어나므로 같은 프레임에 넘기면 다음 장의 검은 첫 화면이 찍힘 → 촬영 후 0.6초 뒤에 넘김)
            if (video) return;   // 영상: 컷씬은 손대지 않고 자동으로 넘어가게(장당 7.5초)
            if (g.introIdx != introShot && g.introT > 2.5f) { introShot = g.introIdx; Shot("intro_" + (g.introIdx + 1)); }
            else if (g.introIdx == introShot && g.introT > 3.1f) GameInput.oAdvance = true;
            return;
        }
        if (g.showEnd) { if (phaseT > (video ? 10f : 1.5f) && shotT >= 0) { Shot("end"); shotT = -1; Log($"AP_DONE deaths={g.deaths} loot={g.lootN} time={g.endTime}"); StartCoroutine(QuitLater()); } return; }
        if (g.showMemory) { if (phaseT > 1.2f && shotT >= 0) { Shot("memory"); shotT = -1; } if (phaseT > (video ? 8f : 2.5f)) GameInput.oAdvance = true; return; }
        shotT = Mathf.Max(0, shotT);
        // 일시정지 메뉴 검사: 퇴근길에서 Esc → 촬영 → 다시 Esc
        if (g.phase == Game.Ph.Walk && !g.Talking && pauseStep < 3 && !video)
        {
            pauseT += dt;
            if (pauseStep == 0 && pauseT > 1f) { GameInput.oPause = true; pauseStep = 1; pauseT = 0; return; }
            if (pauseStep == 1) { if (pauseT > 0.8f) { Log("AP_PAUSE paused=" + Game.Paused + " timeScale=" + Time.timeScale); Shot("pause"); pauseStep = 2; pauseT = 0; } return; }
            if (pauseStep == 2) { if (pauseT > 0.5f) { GameInput.oPause = true; pauseStep = 3; } return; }
        }
        if (g.Talking && !wasTalking)
        {
            StartCoroutine(ShotLater(0.9f, "talk_" + g.phase));
            advT = 0.45f;
            if (video && g.dlg != null) { int len = g.Fmt(g.dlg[0].text).Length; advT = 1.0f + len / 38f + len * 0.05f; }
        }
        wasTalking = g.Talking;
        // 실제 F키처럼 '넘기기'와 '말 걸기'를 같이 누름 → 대사 끝 프레임에 대화가 다시 열리는 버그(v0.7g 웹에서 발견)를 봇도 잡게
        if (g.Talking)
        {
            advT -= dt;
            if (advT <= 0)
            {
                if (realF) StartCoroutine(TapF()); else GameInput.PressF();
                // 영상: 다음 줄을 사람이 읽는 시간만큼(글자 찍히는 시간 + 글자당 0.05초 + 1초)
                advT = 0.45f;
                if (video && g.dlg != null) { int ni = Mathf.Min(g.dlgIdx + 1, g.dlg.Count - 1); int len = g.Fmt(g.dlg[ni].text).Length; advT = 1.0f + len / 38f + len * 0.05f; }
            }
            return;
        }
        if (!g.ControlEnabled) return;

        // 주기 촬영(전투 중)
        if ((g.phase == Game.Ph.Boss || g.phase == Game.Ph.Fight1 || g.phase == Game.Ph.Chase) && (int)(phaseT / 8f) != (int)((phaseT - dt) / 8f)) Shot(g.phase + "_" + (int)phaseT);

        Vector3 pos = p.transform.position; Vector3? target = null; bool run = false;
        switch (g.phase)
        {
            case Game.Ph.Store when video:
            case Game.Ph.Walk when video:
                Tour(g, pos, ref target); break;
            case Game.Ph.Store:
                {
                    var pts = new List<Vector3> { new Vector3(3f, 0, 8.6f) };
                    bool talked = g.objective.Contains("퇴근");
                    if (!talked)
                    {
                        if (wp == 0 && Flat(pos - pts[0]).magnitude < 0.6f) wp = 1;
                        target = wp == 0 ? pts[0] : g.granny.position + Vector3.right * 1.2f;
                        if (wp == 1 && Flat(pos - g.granny.position).magnitude < 2f && phaseT > 2) { GameInput.PressInteract(); }
                    }
                    else target = pos.z > 6.5f && Mathf.Abs(pos.x) > 0.6f ? new Vector3(0, 0, 7f) : new Vector3(0, 0, 3f);
                }
                break;
            case Game.Ph.Walk: target = new Vector3(0, 0, -32); break;
            case Game.Ph.Chase:
                target = new Vector3(0, 0, -100); run = true;
                if (!naive && NearestDog(pos, 2.4f) && dodgeT <= 0) { GameInput.oDodge = true; dodgeT = 1.2f; }
                break;
            case Game.Ph.Fight1: Fight(p, pos, ref target, false); break;
            case Game.Ph.ToBoss: target = new Vector3(0, 0, -36); run = true; break;
            case Game.Ph.Boss: Fight(p, pos, ref target, true); break;
        }
        dodgeT -= dt; atkT -= dt;

        if (target.HasValue && p.UltStage == 0)   // 필살기 연출 중엔 봇이 카메라를 돌리지 않음(실제 플레이처럼)
        {
            var d = Flat(target.Value - pos);
            if (d.magnitude > 0.4f)
            {
                var cam = CamRig.I; var dn = d.normalized;
                // 장애물에 막히면 옆으로 비켜 걷기(좌우 번갈아)
                nudgeT += dt;
                if (nudgeT > 1.5f) { if (Flat(pos - nudgePos).magnitude < 0.4f && d.magnitude > 2f) { sideT = 1f; sideSgn = -sideSgn; } nudgeT = 0; nudgePos = pos; }
                if (sideT > 0) { sideT -= dt; dn = (Vector3.Cross(Vector3.up, dn) * sideSgn * 0.9f + dn * 0.35f).normalized; }
                GameInput.oMove = new Vector2(Vector3.Dot(dn, cam.Right), Vector3.Dot(dn, cam.Forward));
                GameInput.oRun = run;
                // 카메라도 진행 방향으로 천천히 돌림(촬영용)
                float want = Mathf.Atan2(dn.x, dn.z) * Mathf.Rad2Deg; float diff = Mathf.DeltaAngle(cam.yaw, want);
                GameInput.oLook = new Vector2(Mathf.Clamp(diff * 0.6f, -20, 20), 0);
            }
            // 멈춤 감지
            stuckT += dt;
            if (stuckT > 6f)
            {
                if (Flat(pos - stuckPos).magnitude < 0.8f && d.magnitude > 2f) { Log($"AP_STUCK {g.phase} at {pos.ToString("F1")} target={target.Value.ToString("F1")}"); Shot("stuck_" + g.phase); }
                stuckT = 0; stuckPos = pos;
            }
        }
    }

    // ---- 영상용 둘러보기: 처음 하는 사람처럼 냉장고·진열대·뉴스를 보고 할머니와 이야기, 밖에선 전단지·예보판 ----
    int tourI; float tourT; Game.Ph tourPh;
    void Tour(Game g, Vector3 pos, ref Vector3? target)
    {
        if (tourPh != g.phase) { tourPh = g.phase; tourI = 0; tourT = 0; }
        tourT += Time.unscaledDeltaTime;
        bool talked = g.objective != null && g.objective.Contains("퇴근");
        // (지점, 그 앞에서 뜨는 안내 문구, 거쳐 가는 점)
        var list = new List<(Vector3 p, string label)>();
        if (g.phase == Game.Ph.Store)
        {
            if (!talked)
            {
                list.Add((new Vector3(-2.4f, 0, 13.4f), "냉장고 보기"));
                list.Add((new Vector3(-0.2f, 0, 9.4f), "진열대 보기"));
                if (g.tv) list.Add((g.tv.position, "뉴스 보기"));
                list.Add((new Vector3(3f, 0, 8.6f), null));
                list.Add((g.granny.position + Vector3.right * 1.2f, "할머니와 이야기하기"));
            }
            else { target = pos.z > 6.5f && Mathf.Abs(pos.x) > 0.6f ? new Vector3(0, 0, 7f) : new Vector3(0, 0, 3f); return; }
        }
        else
        {
            list.Add((new Vector3(4.6f, 0, 4.0f), "전단지 보기"));
            list.Add((new Vector3(-4.4f, 0, -11.4f), "예보판 보기"));
            list.Add((new Vector3(0, 0, -32f), null));
        }
        if (tourI >= list.Count) { target = list[list.Count - 1].p; return; }
        var (tp, label) = list[tourI];
        target = tp;
        bool there = label != null ? g.prompt == label : Flat(tp - pos).magnitude < 0.7f;
        if (there && tourT > 0.6f)
        {
            if (label != null) { if (label == "할머니와 이야기하기" && tourT < 1.2f) return; GameInput.PressInteract(); Log("AP_TOUR " + label); }
            tourI++; tourT = 0; target = null;
        }
        else if (tourT > 14f) { Log("AP_TOUR_SKIP " + (label ?? tp.ToString("F1"))); tourI++; tourT = 0; }   // 못 가면 건너뜀
        if (target.HasValue && label != null && g.prompt == label) target = null;   // 안내가 뜨면 멈춰 섬
    }

    void Fight(Player p, Vector3 pos, ref Vector3? target, bool boss)
    {
        // 바닥 경고 안에 있으면 바깥쪽으로 + 회피
        foreach (var t in FX.I.Teles)
        {
            if (naive) break;
            if (!t.root) continue;
            Vector3 local = t.root.InverseTransformPoint(pos);
            bool inside = t.rect ? (Mathf.Abs(local.x) < t.root.GetChild(0).localScale.x * 0.5f + 0.6f && local.z > -1f && local.z < t.len + 0.6f)
                                 : Flat(pos - t.root.position).magnitude < t.root.GetChild(0).localScale.x + 0.6f;
            if (inside)
            {
                Vector3 away = t.rect ? t.root.right * Mathf.Sign(local.x == 0 ? 1 : local.x) : Flat(pos - t.root.position).normalized;
                if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                target = pos + away * 4f;
                if (t.t > t.d - 0.25f && dodgeT <= 0) { GameInput.oDodge = true; dodgeT = 0.7f; }
                return;
            }
        }
        var f = Foe.Nearest(pos, 200f);
        if (!f) { target = null; return; }
        float dist = Flat(f.Pos - pos).magnitude - f.radius;
        target = dist > 1.6f ? f.Pos : (Vector3?)null;
        if (target == null)
        {
            var cam = CamRig.I; var dn = Flat(f.Pos - pos).normalized;
            GameInput.oMove = new Vector2(Vector3.Dot(dn, cam.Right), Vector3.Dot(dn, cam.Forward)) * 0.2f;
        }
        if (dist < 2.4f && atkT <= 0) { GameInput.oAttack = true; atkT = 0.18f; }
        int near = 0; foreach (var o in Foe.All) if (!o.dead && Flat(o.Pos - pos).magnitude < 4.5f + o.radius) near++;
        if (p.cq <= 0 && (near >= 2 || (boss && dist < 3f))) GameInput.oQ = true;
        if (p.ce <= 0 && dist > 4f && dist < 9f) GameInput.oE = true;
        if (p.gauge >= 100 && dist < 6f) GameInput.oR = true;
        // 체력 낮으면 가끔 회피
        if (!naive && p.hp < p.max * 0.3f && dodgeT <= 0 && Random.value < 0.02f) { GameInput.oDodge = true; dodgeT = 1f; }
    }

    int realTalks;
    IEnumerator TapF()
    {
        var k = UnityEngine.InputSystem.Keyboard.current; if (k == null) { Log("AP_REALF no keyboard"); yield break; }
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F));
        yield return null; yield return null;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState());
    }

    static bool NearestDog(Vector3 p, float r) { foreach (var f in Foe.All) if (!f.dead && f is Dog && Flat(f.Pos - p).magnitude < r) return true; return false; }
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    IEnumerator ShotLater(float t, string n) { yield return new WaitForSecondsRealtime(t); Shot(n); }
    IEnumerator QuitLater() { yield return new WaitForSecondsRealtime(1.5f); Application.Quit(); }
}
