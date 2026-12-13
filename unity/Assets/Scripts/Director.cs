using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// v0.8a: 진행 담당의 공통 부분 — 대사, 화면 상태(목표·안내·알림·레터박스·암전·획득), 조작 가능 여부, 일시정지, 사망 처리 뼈대.
// Game(프롤로그)과 WorldDirector(오픈월드)가 물려받는다. Player·CamRig·GameUI·Dog 등은 Director.I만 보고,
// 프롤로그에만 있는 것(오니, 오프닝·기억 조각·엔딩 화면, 장면 번호 Ph)만 Game.I를 본다.
public abstract class Director : MonoBehaviour
{
    public static Director I;
    public static bool Paused;

    public string PlayerName = "한결";
    protected bool ctrl;
    public bool Talking => dlg != null;
    public virtual bool ControlEnabled => ctrl && !Paused && !Talking;
    public virtual bool FreeLook => !Paused && !Talking;

    // 화면(GameUI)이 장면마다 다르게 그릴 것
    public virtual bool ShowBars => true;            // 체력·게이지·기술 칸
    public virtual Foe BossFoe => null;              // 보스 체력바 대상
    public virtual string BossName => "";
    public virtual string PauseHelp => "WASD 이동 · Shift 달리기 · Space/우클릭 회피 · 좌클릭/J 공격\nQ 결정 가시 · E 부식 돌진 · R 필살기 '묵영파'(게이지) · F 대화 · 휠 확대/축소";
    public int SceneEpoch;                           // 장면이 바뀔 때마다 늘어남(필살기 연출이 도중 장면 전환을 알아챔)

    // 화면 상태 (UI가 읽음)
    public string objective = "", tip = ""; public float tipT;
    public string toastTitle, toastSub; public float toastT;
    public bool letterbox; public float lb;
    public float fade, fadeTarget;
    public readonly List<(string text, float t)> lootFeed = new List<(string, float)>();
    public string prompt;
    public int deaths, lootN;
    protected readonly Dictionary<string, int> loot = new Dictionary<string, int>();

    // 대사
    public class Line { public string who, text; public Line(string w, string t) { who = w; text = t; } }
    public List<Line> dlg; public int dlgIdx; public float dlgType; Action dlgCb;

    protected virtual void Awake()
    {
        I = this; Paused = false; Time.timeScale = 1;
        Foe.All.Clear();
    }

    // 매 프레임 공통 갱신(대사 넘기기, 안내·알림 시간, 획득 목록, 레터박스·암전)
    protected void UpdateCommon(float dt)
    {
        UpdateDialogue(dt);
        tipT -= dt; toastT -= dt;
        for (int i = lootFeed.Count - 1; i >= 0; i--) { var l = lootFeed[i]; l.t -= dt; lootFeed[i] = l; if (l.t <= 0) lootFeed.RemoveAt(i); }
        lb = Mathf.MoveTowards(lb, letterbox ? 1 : 0, Time.unscaledDeltaTime * 3);   // 필살기 느린 시간에도 같은 속도
        fade = Mathf.MoveTowards(fade, fadeTarget, dt * 2.2f);
    }

    // ================= 대사 =================
    protected static Line L(string w, string t) => new Line(w, t);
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
    protected void Toast(string a, string b, float t) { toastTitle = a; toastSub = b; toastT = t; }
    public void Letterbox(bool on) { letterbox = on; }
    protected void ReleaseCam() { CamRig.I.focus = null; CamRig.I.wantDist = null; CamRig.I.wantYaw = null; CamRig.I.wantPitch = null; }
    public void After(float t, Action f) { StartCoroutine(AfterCo(t, f)); }
    IEnumerator AfterCo(float t, Action f) { yield return new WaitForSeconds(t); f(); }

    protected void AddLoot(string n)
    {
        loot.TryGetValue(n, out int c); loot[n] = c + 1; lootN++;
        lootFeed.Add(($"획득 · {n}", 2.6f)); while (lootFeed.Count > 6) lootFeed.RemoveAt(0); Sfx.Play("loot", 0.6f);
    }

    public static void LockCursor(bool on)
    {
        if (GameInput.overrideOn) return;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on;
    }

    public virtual void TogglePause()
    {
        Paused = !Paused;
        Time.timeScale = Paused ? 0 : 1;
        AudioListener.pause = Paused;
        LockCursor(!Paused);
    }

    public void Restart()
    {
        Paused = false; Time.timeScale = 1; AudioListener.pause = false;
        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }

    // 장면마다 다르게 처리
    public virtual void OnPlayerDie() { }
    public virtual void OnDogKilled(Dog d) { }
}
