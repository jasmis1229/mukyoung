using System.Collections;
using UnityEngine;

// v0.9b 일반 이형 '도깨비불': 떠다니는 불꽃(침식색 적자 불). 모델 없이 빛 덩어리 + 불티.
// 거리를 두고(7~11m) 맴돌다가 → 충전(0.8초, 플레이어 발밑에 붉은 원) → 불덩이를 던져 원 안이면 피해.
// 가까이 오면(3m) 흩어졌다가 6~8m 떨어진 곳에 다시 모임(쿨 4초) → 연속기·돌진(E)으로 잡는 법을 가르침.
public class Wisp : Foe
{
    enum St { Idle, Keep, Charge, Blink, Stag, Dead }
    St st = St.Idle;
    float t, cd = 1.5f, blinkCd, orbit, bob;
    Transform core, halo; Vector3 kbv;
    FX.Tele tele; Vector3 aim;
    static readonly Color Fire = new Color(1.6f, 0.28f, 0.5f), Deep = new Color(0.5f, 0.05f, 0.3f);

    public static Wisp Spawn(GameObject template, Vector3 pos)
    {
        var go = Instantiate(template, pos, Quaternion.identity); go.SetActive(true); go.name = "Wisp";
        return go.GetComponent<Wisp>();
    }

    protected override void Awake()
    {
        base.Awake();
        max = hp = 12; radius = 0.5f;
        // v0.9b: 딱딱한 팔면체는 침식 결정처럼 보였음 → 카메라를 보는 부드러운 빛(심지 + 큰 빛무리) + 위로 날리는 불티
        halo = FX.GlowBall(transform, Deep * 1.4f, 2.2f, true); core = FX.GlowBall(transform, Fire, 0.9f, true);
        rends = GetComponentsInChildren<Renderer>();
        orbit = Random.value * 6.28f; bob = Random.value * 6.28f;
    }

    public override void SetAggro(bool on) { base.SetAggro(on); if (!dead) st = on ? St.Keep : St.Idle; }

    protected override void OnHit(Vector3 from, float kb)
    {
        var d = Flat(Pos - from); kbv = (d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward) * kb * 0.8f;
        if (!aggro) SetAggro(true);
        if (st == St.Charge) ClearTele();
        if (st != St.Blink) { st = St.Stag; t = 0.4f; }
    }

    protected override void OnDie()
    {
        st = St.Dead; t = 0; ClearTele();
        Sfx.Play("crystal", 0.5f, 0.8f);
        FX.Burst(Pos, 60, 4f, 0.9f, Fire, 0.2f); FX.Burst(Pos, 30, 2.5f, 1.2f, FX.Ink, 0.3f, 0.5f, false); FX.Ring(Pos, Fire, 3, 0.4f);
        if (WorldDirector.WI) WorldDirector.WI.OnFoeKilled(this, "도깨비불 재");
    }

    void ClearTele() { if (tele != null && tele.root) Destroy(tele.root.gameObject); tele = null; }
    void OnDestroy() { ClearTele(); }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        bob += dt * 2.2f;
        float pulse = 1 + 0.12f * Mathf.Sin(Time.time * 9f + orbit);
        if (st == St.Dead) { t += dt; core.localScale = Vector3.one * 0.9f * Mathf.Max(0, 1 - t * 3); halo.localScale = Vector3.one * 2.2f * Mathf.Max(0, 1 - t * 3); if (t > 0.5f) Destroy(gameObject); return; }
        // 불꽃 혀: 위로 좁게 치솟는 불티 여러 개 + 가끔 먹색 연기
        for (int k = 0; k < 2; k++) FX.Emit(Pos + Random.insideUnitSphere * 0.25f, Vector3.up * Random.Range(1.2f, 2.4f) + Random.insideUnitSphere * 0.25f, Random.Range(0.3f, 0.55f), Fire, Random.Range(0.18f, 0.32f));
        if (Random.value < 0.25f) FX.Emit(Pos + Vector3.up * 0.4f, Vector3.up * 0.8f, 0.8f, FX.Ink, 0.3f, false);

        var P = Player.I; if (!P) return;
        Vector3 pp = P.transform.position; Vector3 to = Flat(pp - Pos); float d = to.magnitude;
        bool ctrl = Director.I && Director.I.ControlEnabled;
        kbv *= Mathf.Pow(0.03f, dt);
        Vector3 pos = Flat(Pos) + kbv * dt;
        float charge = 0;
        blinkCd -= dt;

        switch (st)
        {
            case St.Idle:
                orbit += dt * 0.4f; pos = Vector3.Lerp(pos, Flat(home) + new Vector3(Mathf.Cos(orbit), 0, Mathf.Sin(orbit)) * 3f, dt * 0.8f);
                break;
            case St.Keep:
                cd -= dt;
                // 7~11m 고리를 돌며 거리 유지
                orbit += dt * 0.6f;
                float want = Mathf.Clamp(d, 7f, 11f);
                var dir = d > 0.01f ? -to / d : Vector3.forward;
                var goal = Flat(pp) + Quaternion.Euler(0, Mathf.Sin(orbit) * 50f, 0) * dir * want;
                pos = Vector3.MoveTowards(pos, goal, 4.2f * dt);
                if (d < 3f && blinkCd <= 0 && ctrl) { st = St.Blink; t = 0.45f; blinkCd = 4f; FX.Burst(Pos, 40, 3f, 0.5f, Fire, 0.15f); Sfx.Play("dodge", 0.4f, 1.4f); }
                else if (cd <= 0 && d < 16f && ctrl && !P.dead)
                {
                    st = St.Charge; t = 0.8f; aim = pp; aim.y = GroundY(aim, pp.y);
                    tele = FX.TeleCircle(aim, 1.7f, 0.8f + 0.55f);
                }
                break;
            case St.Charge:
                t -= dt; charge = 1 - t / 0.8f;
                if (t <= 0) { st = St.Keep; cd = 2.2f + Random.value * 1.5f; FX.I.StartCoroutine(Fireball(Pos, aim, tele)); tele = null; Sfx.Play("skill_q", 0.35f, 1.6f); }   // FX에서 돌림: 도깨비불이 죽어도 불덩이·경고가 남지 않게
                break;
            case St.Blink:
                t -= dt;
                if (t <= 0)
                {
                    var away = d > 0.01f ? -to / d : Vector3.forward;
                    pos = Flat(pp) + Quaternion.Euler(0, Random.Range(-70f, 70f), 0) * away * Random.Range(6.5f, 8.5f);
                    FX.Burst(new Vector3(pos.x, Pos.y, pos.z), 40, 3f, 0.5f, Fire, 0.15f);
                    st = St.Keep; cd = Mathf.Max(cd, 0.8f);
                }
                break;
            case St.Stag: t -= dt; if (t <= 0) st = aggro ? St.Keep : St.Idle; break;
        }
        float gy = GroundY(pos, Pos.y - 1.6f);
        transform.position = new Vector3(pos.x, gy + 1.6f + Mathf.Sin(bob) * 0.25f, pos.z);
        bool hide = st == St.Blink;
        core.localScale = Vector3.one * (hide ? 0.01f : 0.9f * pulse * (1 + charge * 0.8f));
        halo.localScale = Vector3.one * (hide ? 0.01f : 2.2f * pulse * (1 + charge * 0.5f));
        var cam = Camera.main; if (cam) { var q = Quaternion.LookRotation(cam.transform.forward); core.rotation = q; halo.rotation = q; }
    }

    static IEnumerator Fireball(Vector3 from, Vector3 to, FX.Tele tl)
    {
        var ball = new GameObject("Fireball").transform; var bg = FX.GlowBall(ball, Fire, 0.9f, true);
        float dur = 0.55f, k = 0;
        while (k < 1)
        {
            k += Time.deltaTime / dur;
            var p = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 3f;
            ball.position = p; if (Camera.main) bg.rotation = Quaternion.LookRotation(Camera.main.transform.forward);
            if (Random.value < 0.8f) FX.Emit(p, Random.insideUnitSphere * 0.5f, 0.3f, Fire, 0.14f);
            yield return null;
        }
        Destroy(ball.gameObject);
        if (tl != null && tl.root) Destroy(tl.root.gameObject);
        FX.Burst(to + Vector3.up * 0.3f, 40, 4f, 0.5f, Fire, 0.18f); FX.Ring(to, Fire, 2.2f, 0.35f); Sfx.Play("slam", 0.4f, 1.5f);
        var P = Player.I;
        if (P && !P.dead && Flat(P.transform.position - to).magnitude < 1.9f) P.Hurt(11, to, 5f);
    }
}
