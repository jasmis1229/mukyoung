using System.Collections.Generic;
using UnityEngine;

// v0.9d 1부 본체 '불가사리'(不可殺): 쇠를 먹고 자라는 한국 설화의 짐승. 곰 몸·코끼리 코·바늘 털, 묵영에 녹슨 컨테이너 갑주.
// 1페이즈: 코 휘두르기(앞 넓은 직사각형) / 뒷발로 서서 내려찍기(원) / 소처럼 돌진(긴 직사각형) / 바늘털 날리기(원 3개)
//   갑주: 앞에서 치면 30%, 뒤는 130%. 녹은 동안(meltT)은 어디든 180%.
// 2페이즈(체력 60% 아래): 부두의 쇠(컨테이너·크레인 다리)를 먹으러 감 → 먹는 동안 회복·몸이 커짐.
//   부두 기름통(OilDrum)을 터뜨려 불이 닿으면(7.5m) 갑주가 8초 녹고 휘청 — 설화의 '불은 쇠를 이긴다'(화극금).
// 쓰러뜨려도 죽지 않는다: 녹물로 무너져 흩어짐(onDown) → 의뢰 완료.
// 모델: Tripo 4족(기타) 리깅 + 걷기 하나뿐 → 나머지 자세는 몸 전체 기울기·밀기·비틀기를 코드로.
public class Bulgasari : Foe
{
    enum St { Wait, Intro, Move, Atk, Eat, Stag, Down }
    St st = St.Wait;
    float t, cd = 2f, face;
    Animator anim; Transform model; Vector3 baseScale, baseLocal;
    public Vector3 arenaC; public Vector2 arenaHalf = new Vector2(32, 16);
    public Vector3[] eatSpots;
    public System.Action onDown;
    string kind; float at, ad; bool hitDone; float atYaw;
    readonly List<Vector3> needlePts = new List<Vector3>();
    float meltT, eatCD = 4f, grow = 1f, farT; int eatN; Vector3 eatTarget; bool phase2, eatArrived;
    float pitch, lunge, twist, sinkY, shake;   // 코드 자세
    static bool armorTip, eatTip, meltTip;

    public bool Engaged => st != St.Wait && st != St.Down;
    public bool Eating => st == St.Eat;
    public bool Melted => meltT > 0;
    public string State => st.ToString() + (st == St.Atk ? ":" + kind : "");

    protected override void Awake()
    {
        base.Awake();
        // 체력: 첫 판 900은 봇이 55초 만에 잠재움(녹았을 때 한꺼번에 깎임) → 1400
        IsBoss = true; max = hp = 1400; radius = 2.6f; aggro = false;
        anim = GetComponentInChildren<Animator>();
        model = transform.GetChild(0); baseScale = model.localScale; baseLocal = model.localPosition;
        home = transform.position;
    }

    public void Begin()
    {
        if (st != St.Wait) return;
        st = St.Intro; t = 0; aggro = true; face = transform.eulerAngles.y;
        Sfx.Play("roar", 1f, 0.7f); FX.Shake(0.6f);
        FX.Burst(Pos + Vector3.up * 2f, 80, 6f, 1.2f, new Color(0.85f, 0.45f, 0.2f), 0.3f, 0.6f, false);
        Debug.Log("BOSS_BEGIN bulgasari");
    }

    public void ResetBoss()
    {
        gameObject.SetActive(true);   // 꺼진 채 만들어졌으면 여기서 Awake가 먼저 돎
        hp = max; dead = false; grow = 1f; eatN = 0; phase2 = false; meltT = 0; eatCD = 4f; cd = 2f;
        st = St.Wait; aggro = false; pitch = lunge = twist = sinkY = shake = 0;
        transform.position = home; FX.ClearTeles();
        model.localScale = baseScale; model.localPosition = baseLocal; model.localRotation = Quaternion.identity;
        Debug.Log("BOSS_RESET bulgasari");
    }

    // 맞은 방향으로 갑주 판정
    public override void Hit(float dmg, Vector3 from, float kb)
    {
        if (dead || st == St.Wait || st == St.Down) return;
        var d = Flat(from - Pos); float front = d.sqrMagnitude > 1e-4f ? Vector3.Dot(d.normalized, transform.forward) : 1f;
        if (meltT > 0) dmg *= 1.5f;
        else if (front > 0.35f && st != St.Stag)
        {
            dmg *= 0.3f;
            FX.Burst(Pos + Vector3.up * 2.4f + transform.forward * 2.2f, 10, 5f, 0.25f, new Color(1f, 0.7f, 0.4f), 0.12f);
            Sfx.Play("crystal", 0.35f, 1.1f);
            if (!armorTip && Director.I) { armorTip = true; Director.I.Tip("녹슨 갑주가 칼을 튕겨 낸다 — 옆이나 뒤로 돌아라. 불이 있으면 녹일 수 있을지도", 4); }
        }
        else if (front < -0.2f) dmg *= 1.3f;
        base.Hit(dmg, from, 0);
    }

    protected override void OnHit(Vector3 from, float kb) { }

    protected override void OnDie()
    {
        st = St.Down; t = 0; aggro = false; FX.ClearTeles();
        Sfx.Play("roar", 1f, 0.5f); FX.Shake(0.8f); FX.Flash(0.4f, new Color(1f, 0.6f, 0.3f));
        Debug.Log("BOSS_DOWN bulgasari");
        onDown?.Invoke();
    }

    // 기름통 폭발이 닿음
    public void Ignite(Vector3 at)
    {
        if (!Engaged || Flat(at - Pos).magnitude > 7.5f + radius) return;
        meltT = 6f;
        if (st == St.Eat) eatCD = 12f;   // 먹다 끊기면 한동안 다시 안 감(첫 판: 휘청이 끝나자마자 또 먹으러 감)
        if (st == St.Eat || st == St.Atk) { st = St.Stag; t = 2.2f; FX.ClearTeles(); }
        FX.Burst(Pos + Vector3.up * 2.5f, 90, 6f, 1.0f, new Color(1f, 0.55f, 0.15f), 0.25f);
        Sfx.Play("roar", 0.9f, 1.3f);
        Debug.Log($"BOSS_MELT eatN={eatN} hp={hp:F0}");
        if (!meltTip && Director.I) { meltTip = true; Director.I.Tip("불이 붙었다 — 갑주가 녹는 동안은 어디를 쳐도 깊게 박힌다!", 4); }
    }

    Vector3 ClampArena(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, arenaC.x - arenaHalf.x, arenaC.x + arenaHalf.x);
        p.z = Mathf.Clamp(p.z, arenaC.z - arenaHalf.y, arenaC.z + arenaHalf.y);
        p.y = GroundY(p, p.y); return p;
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        var P = Player.I; if (!P) return;
        Vector3 to = Flat(P.transform.position - Pos); float d = to.magnitude;
        float want = d > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : face;
        bool ctrl = Director.I && Director.I.ControlEnabled;
        float spd = 0; float wPitch = 0, wLunge = 0, wTwist = 0, wSink = 0;
        if (meltT > 0) { meltT -= dt; if (Random.value < 0.6f) FX.Emit(Pos + new Vector3(Random.Range(-2f, 2f), 1.5f + Random.value * 2.5f, Random.Range(-2f, 2f)), Vector3.up * 2f, 0.8f, new Color(1f, 0.5f, 0.15f), 0.2f); }

        // 플레이어가 멀리 떠나면(쓰러져 이음문으로 돌아감 등) 처음으로
        if (Engaged)
        {
            if (Flat(P.transform.position - arenaC).magnitude > 60f) { farT += dt; if (farT > 3f) { farT = 0; ResetBoss(); return; } } else farT = 0;
        }

        switch (st)
        {
            case St.Wait: face = transform.eulerAngles.y; wSink = 0; spd = 0; break;
            case St.Intro:
                t += dt; face = Mathf.LerpAngle(face, want, dt * 2); wPitch = Mathf.Sin(Mathf.Clamp01(t / 1.6f) * Mathf.PI) * 18f;
                if (t > 2.2f) { st = St.Move; cd = 1.0f; }
                break;
            case St.Move:
                if (!ctrl || P.dead) break;
                face = Mathf.MoveTowardsAngle(face, want, (phase2 ? 75f : 60f) * dt); cd -= dt; eatCD -= dt;
                if (d > 7f) { transform.position = ClampArena(Pos + to / d * (phase2 ? 3.6f : 3.0f) * dt); spd = 1; }
                if (!phase2 && hp < max * 0.6f) { phase2 = true; eatCD = 0.5f; Debug.Log("BOSS_PHASE2"); }
                if (phase2 && eatCD <= 0 && eatN < 3 && eatSpots != null && eatSpots.Length > 0) { StartEat(); break; }
                if (cd <= 0)
                {
                    string k;
                    bool behind = Vector3.Dot(to / Mathf.Max(d, 0.01f), transform.forward) < -0.3f;
                    if (behind && d < 7.5f) k = Random.value < 0.7f ? "tail" : "stomp";   // 등 뒤에 붙으면 꼬리로 쳐냄(뒤치기만 하면 안 맞던 첫 판)
                    else if (d < 8.5f) k = Random.value < 0.55f ? "sweep" : "stomp";
                    else k = Random.value < 0.5f ? "charge" : "needles";
                    StartAttack(k, P);
                }
                break;
            case St.Atk: UpdateAttack(dt, P, d, ref wPitch, ref wLunge, ref wTwist); break;
            case St.Eat:
                {
                    var te = Flat(eatTarget - Pos); float de = te.magnitude;
                    if (!eatArrived)
                    {
                        face = Mathf.MoveTowardsAngle(face, Mathf.Atan2(te.x, te.z) * Mathf.Rad2Deg, 120f * dt);
                        transform.position = ClampArena(Pos + te / Mathf.Max(de, 0.01f) * 5f * dt); spd = 1.4f; t += dt;
                        if (de < 4.5f || t > 8f) { eatArrived = true; t = 0; Sfx.Play("crystal", 0.8f, 0.5f); Debug.Log($"BOSS_EAT start n={eatN} hp={hp:F0}"); }
                    }
                    else
                    {
                        t += dt; wPitch = -14f - Mathf.Sin(t * 9f) * 4f; wLunge = 0.6f;
                        hp = Mathf.Min(max, hp + max * 0.022f * dt); grow = Mathf.Min(1f + 0.06f * (eatN + 1), grow + 0.013f * dt);
                        if (Random.value < 0.5f) FX.Emit(eatTarget + Vector3.up * (1 + Random.value * 2), Random.insideUnitSphere * 3 + Vector3.up * 2, 0.6f, new Color(1f, 0.75f, 0.35f), 0.12f);
                        if (Random.value < 0.06f) Sfx.Play("crystal", 0.5f, 0.6f + Random.value * 0.3f);
                        if (t > 4.5f) { eatN++; eatCD = 15f; st = St.Move; cd = 1.2f; Debug.Log($"BOSS_EAT end n={eatN} hp={hp:F0} grow={grow:F2}"); }
                    }
                }
                break;
            case St.Stag:
                t -= dt; wPitch = Mathf.Sin(t * 25f) * 3f; wSink = 0.25f;
                if (t <= 0) { st = St.Move; cd = 0.6f; }
                break;
            case St.Down:
                t += dt; wSink = t * 0.9f; wPitch = -t * 6f;
                if (Random.value < 0.9f) FX.Emit(Pos + new Vector3(Random.Range(-3f, 3f), 0.5f + Random.value * 3f, Random.Range(-3f, 3f)), Vector3.down * 0.5f + Random.insideUnitSphere, 1.5f, new Color(0.6f, 0.3f, 0.15f), 0.35f, false);
                if (t > 4.5f) gameObject.SetActive(false);
                break;
        }

        // 코드 자세: 부드럽게 따라감
        float k2 = 1 - Mathf.Exp(-dt * 10f);
        pitch = Mathf.Lerp(pitch, wPitch, k2); lunge = Mathf.Lerp(lunge, wLunge, k2); twist = Mathf.Lerp(twist, wTwist, k2); sinkY = Mathf.Lerp(sinkY, wSink, k2);
        transform.rotation = Quaternion.Euler(0, face, 0);
        model.localPosition = baseLocal + new Vector3(0, -sinkY, lunge);
        model.localRotation = Quaternion.Euler(-pitch, twist, 0);   // 앞이 +Z: 음수 X 회전 = 앞이 들림(뒷발로 섬)
        model.localScale = baseScale * grow;
        if (anim) anim.speed = st == St.Down ? 0f : spd > 0 ? 0.9f * spd : 0.18f;   // 4족 리깅은 걷기 하나 → 멈춰 있을 땐 느리게 숨쉬듯
        // 녹슨 갑주 틈의 청록 빛(묵영 침식)
        if (st != St.Down && st != St.Wait && Random.value < 0.25f) FX.Emit(Pos + new Vector3(Random.Range(-2f, 2f), 2 + Random.value * 2.5f, Random.Range(-2f, 2f)), Vector3.up * 0.8f, 0.9f, FX.Teal, 0.1f);
    }

    void StartEat()
    {
        st = St.Eat; t = 0; eatArrived = false;
        Vector3 best = eatSpots[0]; float bd = 1e9f;
        foreach (var e in eatSpots) { float dd = Flat(e - Pos).magnitude; if (dd < bd) { bd = dd; best = e; } }
        eatTarget = best;
        Sfx.Play("roar", 0.8f, 0.8f);
        if (!eatTip && Director.I) { eatTip = true; Director.I.Tip("불가사리가 쇠를 먹으며 커진다! — 근처 기름통을 쳐서 불을 붙여라", 5); }
        Debug.Log($"BOSS_EAT go {eatTarget.ToString("F0")}");
    }

    void StartAttack(string k, Player P)
    {
        st = St.Atk; kind = k; at = 0; hitDone = false;
        float enr = phase2 ? 0.85f : 1f;
        atYaw = Mathf.Atan2(P.transform.position.x - Pos.x, P.transform.position.z - Pos.z) * Mathf.Rad2Deg;
        if (k == "tail") { ad = 0.7f * enr; atYaw = face + 180f; FX.TeleRect(Pos, atYaw, 7f * grow, 5f, ad); Sfx.Play("dog", 0.5f, 0.6f); }
        else if (k == "sweep") { face = atYaw; ad = 0.9f * enr; FX.TeleRect(Pos, atYaw, 7.5f * grow, 9f, ad); Sfx.Play("dog", 0.6f, 0.5f); }
        else if (k == "stomp") { ad = 1.25f * enr; FX.TeleCircle(Flat(Pos) + Vector3.up * Pos.y, 6.5f * grow, ad); Sfx.Play("roar", 0.6f, 0.9f); }
        else if (k == "charge") { face = atYaw; ad = 1.1f * enr; FX.TeleRect(Pos, atYaw, 18f, 4.2f, ad); }
        else
        {
            ad = 1.3f * enr; needlePts.Clear();
            for (int i = 0; i < 3; i++)
            {
                var pp = P.transform.position + (i == 0 ? Vector3.zero : new Vector3(Random.Range(-4f, 4f), 0, Random.Range(-4f, 4f)));
                pp = ClampArena(pp); needlePts.Add(pp); FX.TeleCircle(pp, 2.2f, ad);
            }
            Sfx.Play("crystal", 0.7f, 0.5f);
        }
        Debug.Log($"BOSS_ATK {k} hp={hp:F0}");
    }

    void End(float c) { st = St.Move; cd = 1.1f * c * (0.7f + Random.value * 0.6f) * (phase2 ? 0.8f : 1f); }

    void UpdateAttack(float dt, Player P, float d, ref float wPitch, ref float wLunge, ref float wTwist)
    {
        at += dt; float u = Mathf.Clamp01(at / ad);
        var f = Quaternion.Euler(0, atYaw, 0) * Vector3.forward;
        if (kind == "tail")
        {
            wTwist = at < ad ? 15f * u : Mathf.Lerp(-35f, 0f, (at - ad) / 0.5f); wPitch = at < ad ? -4f : 2f;
            if (at >= ad && !hitDone)
            {
                hitDone = true; Sfx.Play("slam", 0.6f, 1.2f); FX.Shake(0.25f);
                FX.Burst(Pos + f * 4f + Vector3.up * 0.8f, 24, 5f, 0.4f, FX.Ash, 0.25f, 0.4f, false);
                var lp = Quaternion.Euler(0, -atYaw, 0) * Flat(P.transform.position - Pos);
                if (lp.z > -0.5f && lp.z < 7.3f * grow && Mathf.Abs(lp.x) < 2.8f) P.Hurt(13, Pos, 12f);
            }
            if (at > ad + 0.6f) End(0.8f);
        }
        else if (kind == "sweep")
        {
            wTwist = at < ad ? -25f * u : Mathf.Lerp(40f, 0f, (at - ad) / 0.6f); wLunge = at < ad ? -0.3f : 0.8f;
            if (at >= ad && !hitDone)
            {
                hitDone = true; Sfx.Play("slam", 0.8f, 0.8f); FX.Shake(0.35f);
                FX.Burst(Pos + f * 4f + Vector3.up, 40, 6f, 0.5f, FX.Ash, 0.3f, 0.4f, false);
                var lp = Quaternion.Euler(0, -atYaw, 0) * Flat(P.transform.position - Pos);
                if (lp.z > -0.5f && lp.z < 7.8f * grow && Mathf.Abs(lp.x) < 4.7f) P.Hurt(16, Pos, 10f);
            }
            if (at > ad + 0.8f) End(1f);
        }
        else if (kind == "stomp")
        {
            wPitch = at < ad ? 32f * Mathf.SmoothStep(0, 1, u) : Mathf.Lerp(-6f, 0f, (at - ad) / 0.8f);
            if (at >= ad && !hitDone)
            {
                hitDone = true; Sfx.Play("slam"); FX.Shake(0.7f);
                FX.Burst(Pos + Vector3.up * 0.3f, 70, 6f, 0.9f, FX.Ash, 0.35f, 0.7f, false);
                FX.Ring(Pos, new Color(1f, 0.55f, 0.3f), 6.5f * grow, 0.4f);
                for (int i = 0; i < 10; i++) { float a = i / 10f * Mathf.PI * 2; FX.Spike(Pos + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 4.5f * grow, 1.4f + Random.value, 1.2f, i * 0.02f); }
                if (Flat(P.transform.position - Pos).magnitude < 6.5f * grow) P.Hurt(18, Pos, 9f);
            }
            if (at > ad + 1.0f) End(1.1f);
        }
        else if (kind == "charge")
        {
            wPitch = at < ad ? -8f : -4f; wLunge = at < ad ? -0.6f : 0.4f;
            if (at >= ad && at < ad + 0.62f)
            {
                if (!hitDone && at - dt < ad) Sfx.Play("roar", 0.7f, 1.4f);
                transform.position = ClampArena(Pos + f * 28f * dt);
                FX.Emit(Pos + Vector3.up * 0.3f, Vector3.up, 0.6f, FX.Ash, 0.5f, false);
                if (!hitDone && Flat(P.transform.position - Pos).magnitude < radius + 1.3f) { hitDone = true; P.Hurt(20, Pos, 12f); }
            }
            if (at > ad + 1.7f) End(1f);   // 돌진 뒤 숨 고르기 = 뒤치기 틈
        }
        else
        {
            shake = at < ad ? u : 0; wPitch = at < ad ? Mathf.Sin(at * 40f) * 2f : 0;
            if (at < ad && Random.value < 0.7f) FX.Emit(Pos + Vector3.up * 3.2f + Random.insideUnitSphere * 1.5f, Vector3.up * 6f + Random.insideUnitSphere * 2f, 0.5f, new Color(0.55f, 0.55f, 0.6f), 0.1f, false);
            if (at >= ad && !hitDone)
            {
                hitDone = true; Sfx.Play("slam", 0.6f, 1.5f); FX.Shake(0.3f);
                foreach (var pp in needlePts)
                {
                    for (int i = 0; i < 6; i++) FX.Spike(pp + new Vector3(Random.Range(-1.4f, 1.4f), 0, Random.Range(-1.4f, 1.4f)), 1.2f + Random.value * 0.8f, 1.0f, i * 0.015f);
                    if (Flat(P.transform.position - pp).magnitude < 2.2f) { P.Hurt(12, pp, 5f); break; }
                }
            }
            if (at > ad + 0.8f) End(0.9f);
        }
    }
}
