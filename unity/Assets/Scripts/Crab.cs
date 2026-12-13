using UnityEngine;

// v0.9b 일반 이형 '게딱지': 녹슨 등껍질 갑각류. 앞(집게 쪽)은 단단해서 피해 20%, 뒤는 150% + 크게 휘청 → 회피·뒤치기를 가르침.
// 느리게 옆걸음으로 다가와 → 집게 들기(예고 0.7초, 붉은 부채꼴) → 집게 내려찍기(앞 2.6m) → 회복.
// 모델(Blender kr_crab): 몸통·다리 6·집게 2(+움직이는 집게 손가락)가 따로 → 다리는 코드로 걸음, 집게는 들었다 내림.
public class Crab : Foe
{
    enum St { Idle, Chase, Wind, Snap, Rec, Stag, Dead }
    St st = St.Idle;
    float t, cd, face, walkPh;
    bool hitDone;
    Vector3 kbv;
    Transform model, body, clawL, clawR, pinL, pinR;
    Transform[] legs; Quaternion[] legRot; Quaternion clawLRot, clawRRot, pinLRot, pinRRot;
    Vector3 baseScale;
    FX.Tele tele;

    public static Crab Spawn(GameObject template, Vector3 pos, float yaw)
    {
        var go = Instantiate(template, pos, Quaternion.Euler(0, yaw, 0)); go.SetActive(true); go.name = "Crab";
        var c = go.GetComponent<Crab>(); c.face = yaw;
        FX.Burst(pos + Vector3.up * 0.5f, 22, 2.6f, 0.8f, FX.Crimson, 0.18f);
        return c;
    }

    protected override void Awake()
    {
        base.Awake();
        max = hp = 34; radius = 1.0f;
        model = transform.GetChild(0); baseScale = model.localScale;
        legs = new Transform[6]; legRot = new Quaternion[6];
        foreach (var tr in model.GetComponentsInChildren<Transform>(true))
        {
            string n = tr.name;
            if (n.StartsWith("Leg") && n.Length >= 5) { int i = (n[3] == 'L' ? 0 : 3) + (n[4] - '0'); if (i >= 0 && i < 6) { legs[i] = tr; legRot[i] = tr.localRotation; } }
            else if (n == "ClawL") { clawL = tr; clawLRot = tr.localRotation; }
            else if (n == "ClawR") { clawR = tr; clawRRot = tr.localRotation; }
            else if (n == "ClawLPin") { pinL = tr; pinLRot = tr.localRotation; }
            else if (n == "ClawRPin") { pinR = tr; pinRRot = tr.localRotation; }
            else if (n == "Body") body = tr;
        }
        cd = 0.5f + Random.value;
    }

    public override void SetAggro(bool on) { base.SetAggro(on); if (!dead) st = on ? St.Chase : St.Idle; }

    // 맞은 방향: 정면(집게 쪽 = +forward)에서 맞으면 단단함
    public override void Hit(float dmg, Vector3 from, float kb)
    {
        if (dead) return;
        var d = Flat(from - Pos); float front = d.sqrMagnitude > 1e-4f ? Vector3.Dot(d.normalized, transform.forward) : 1f;
        bool back = front < -0.2f, hard = front > 0.35f && st != St.Stag;
        if (hard)
        {
            dmg *= 0.2f;
            FX.Burst(Pos + Vector3.up * 0.9f + transform.forward * 0.8f, 10, 4f, 0.25f, new Color(1f, 0.85f, 0.6f), 0.1f);
            Sfx.Play("crystal", 0.35f, 1.4f);
            if (Director.I && !hintShown) { hintShown = true; Director.I.Tip("게딱지는 앞이 단단하다 — 회피(Shift)로 돌아 들어가 뒤를 쳐라", 4); }
        }
        else if (back) dmg *= 1.5f;
        if (!aggro) SetAggro(true);
        base.Hit(dmg, from, kb * (hard ? 0.2f : 1f));
        if (back && !dead) { st = St.Stag; t = 0.9f; ClearTele(); }
    }
    static bool hintShown;

    protected override void OnHit(Vector3 from, float kb)
    {
        var d = Flat(Pos - from); kbv = (d.sqrMagnitude > 0.001f ? d.normalized : -transform.forward) * kb * 0.5f;
    }

    protected override void OnDie()
    {
        st = St.Dead; t = 0; ClearTele();
        Sfx.Play("dogdie", 0.5f, 0.7f);
        FX.Burst(Pos + Vector3.up * 0.7f, 50, 3f, 1.3f, FX.Ash, 0.3f, 0.6f, false);
        FX.Burst(Pos + Vector3.up * 0.7f, 30, 3f, 0.8f, FX.Teal, 0.16f);
        if (WorldDirector.WI) WorldDirector.WI.OnFoeKilled(this, "게딱지 껍질");
    }

    void ClearTele() { if (tele != null && tele.root) Destroy(tele.root.gameObject); tele = null; }
    void OnDestroy() { ClearTele(); }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (st == St.Dead)
        {
            t += dt; model.localScale = baseScale * Mathf.Max(0.01f, 1 - t * 0.8f); transform.position += Vector3.down * 0.5f * dt;
            if (t > 1.2f) Destroy(gameObject);
            return;
        }
        var P = Player.I; if (!P) return;
        Vector3 to = Flat(P.transform.position - Pos); float d = to.magnitude;
        kbv *= Mathf.Pow(0.02f, dt);
        Vector3 pos = Pos + kbv * dt;
        float want = d > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : face;
        bool ctrl = Director.I && Director.I.ControlEnabled;
        float walk = 0, raise = 0, pinOpen = 0.2f, squash = 1;

        switch (st)
        {
            case St.Idle:
                walk = 0.15f; face = Mathf.LerpAngle(face, face + Mathf.Sin(Time.time * 0.4f + home.x) * 20f, dt * 0.5f);
                break;
            case St.Chase:
                cd -= dt; face = Mathf.MoveTowardsAngle(face, want, 70f * dt);   // 느리게 돎 → 뒤로 돌아 들어갈 틈
                if (d > 2.2f && ctrl && !P.dead)
                {
                    // 옆걸음 섞어 다가옴
                    var side = Vector3.Cross(Vector3.up, to / d) * Mathf.Sin(Time.time * 1.3f + home.z);
                    pos += (to / d * 1.9f + side * 1.2f) * dt; walk = 1;
                }
                if (d < 3.0f && cd <= 0 && ctrl && !P.dead && Mathf.Abs(Mathf.DeltaAngle(face, want)) < 35f)
                {
                    st = St.Wind; t = 0.7f; Sfx.Play("dog", 0.35f, 0.6f);
                    tele = FX.TeleRect(Pos, face, 2.9f, 2.4f, 0.7f);
                }
                break;
            case St.Wind:
                t -= dt; raise = 1 - t / 0.7f; pinOpen = 1; squash = 0.94f;
                if (tele != null && tele.root) tele.root.position = new Vector3(Pos.x, Pos.y + 0.08f, Pos.z);
                if (t <= 0) { st = St.Snap; t = 0.2f; hitDone = false; ClearTele(); Sfx.Play("slam", 0.5f, 1.3f); }
                break;
            case St.Snap:
                t -= dt; raise = -0.4f; pinOpen = 0;
                if (!hitDone)
                {
                    hitDone = true;
                    var lp = transform.InverseTransformPoint(P.transform.position);
                    if (lp.z > -0.3f && lp.z < 3.1f && Mathf.Abs(lp.x) < 1.4f) P.Hurt(14, Pos, 8f);
                    FX.Burst(Pos + transform.forward * 1.6f, 16, 3f, 0.4f, FX.Ash, 0.2f, 0.4f, false); FX.Shake(0.12f);
                }
                if (t <= 0) { st = St.Rec; t = 0.9f; }
                break;
            case St.Rec: t -= dt; raise = -0.2f; if (t <= 0) { st = St.Chase; cd = 1.0f + Random.value; } break;
            case St.Stag: t -= dt; squash = 0.9f; raise = 0.3f * Mathf.Sin(t * 30); if (t <= 0) { st = St.Chase; cd = 0.4f; } break;
        }
        // 서로 겹치지 않게
        foreach (var f in All)
        {
            if (f == this || f.dead || f.IsBoss) continue;
            var o = Flat(pos - f.Pos); float od = o.magnitude, need = radius + f.radius;
            if (od < need && od > 0.001f) pos += o / od * (need - od) * 0.5f;
        }
        transform.position = Clamp(pos);
        transform.rotation = Quaternion.Euler(0, face, 0);
        model.localScale = new Vector3(baseScale.x, baseScale.y * squash, baseScale.z);

        // 다리: 좌우 번갈아(삼각 보행) 들어 올리며 앞뒤로
        walkPh += dt * (3f + 7f * walk);
        for (int i = 0; i < 6; i++)
        {
            if (!legs[i]) continue;
            float ph = walkPh + ((i % 2 == 0) ^ (i >= 3) ? 0 : Mathf.PI);
            float side = i < 3 ? -1 : 1;
            legs[i].localRotation = legRot[i] * Quaternion.Euler(0, Mathf.Cos(ph) * 16f * walk, Mathf.Max(0, Mathf.Sin(ph)) * 18f * walk * side);   // 다리는 옆(±X)으로 뻗음 → Z축이 들기, Y축이 앞뒤
        }
        // 집게: 들기(x축 회전) + 손가락 벌리기
        float ca = -raise * 40f;
        if (clawL) clawL.localRotation = clawLRot * Quaternion.Euler(ca, 0, 0);
        if (clawR) clawR.localRotation = clawRRot * Quaternion.Euler(ca, 0, 0);
        if (pinL) pinL.localRotation = pinLRot * Quaternion.Euler(-pinOpen * 35f, 0, 0);
        if (pinR) pinR.localRotation = pinRRot * Quaternion.Euler(-pinOpen * 35f, 0, 0);
        if (body) body.localPosition = new Vector3(0, Mathf.Sin(walkPh * 2) * 0.02f * walk, 0);
    }
}
