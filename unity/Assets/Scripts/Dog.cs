using UnityEngine;

// 재들개: 추격 → 웅크림(예고) → 덮침 → 회복. 맞으면 잠깐 휘청. 웹판 수치 그대로.
public class Dog : Foe
{
    enum St { Hold, Chase, Wind, Lunge, Rec, Stag, Dead }
    St st = St.Chase;
    float t, cd, spd, face;
    bool hitDone;
    Vector3 kbv, lungeDir;
    Animator anim; Transform model; Quaternion baseRot; Vector3 baseScale;

    public static Dog Spawn(GameObject template, Vector3 pos)
    {
        var go = Instantiate(template, pos, Quaternion.identity); go.SetActive(true); go.name = "Dog";
        var d = go.GetComponent<Dog>();
        FX.Burst(pos + Vector3.up * 0.6f, 24, 2.6f, 0.8f, FX.Crimson, 0.18f);
        FX.Burst(pos + Vector3.up * 0.6f, 18, 2f, 0.8f, FX.Ink, 0.3f, 0.5f, false);
        return d;
    }

    protected override void Awake()
    {
        base.Awake();
        max = hp = 16; radius = 0.6f;
        anim = GetComponentInChildren<Animator>();
        model = anim ? anim.transform : transform.GetChild(0);
        baseRot = model.localRotation; baseScale = model.localScale;
        spd = 4.7f + Random.value * 0.6f; cd = Random.value * 0.8f;
    }

    public void Hold(bool on) { if (dead) return; st = on ? St.Hold : St.Chase; }
    public override void SetAggro(bool on) { base.SetAggro(on); Hold(!on); }

    protected override void OnHit(Vector3 from, float kb)
    {
        var d = Flat(Pos - from); kbv = (d.sqrMagnitude > 0.001f ? d.normalized : -transform.forward) * kb;
        if (st != St.Lunge) { st = St.Stag; t = Player.I && Player.I.Possessed ? 0.35f : 0.15f; }
    }

    protected override void OnDie()
    { Sfx.Play("dogdie", 0.55f);
        st = St.Dead; t = 0;
        FX.Burst(Pos + Vector3.up * 0.8f, 50, 2.8f, 1.4f, FX.Ash, 0.3f, 0.6f, false);
        FX.Burst(Pos + Vector3.up * 0.8f, 30, 3f, 0.8f, FX.Teal, 0.16f);
        if (Director.I) Director.I.OnDogKilled(this);
    }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        if (st == St.Dead)
        {
            t += dt; transform.position += Vector3.down * 0.9f * dt; model.localScale = baseScale * Mathf.Max(0.01f, 1 - t * 0.85f);
            if (Random.value < 0.5f) FX.Emit(Pos + Random.insideUnitSphere * 0.5f + Vector3.up * 0.5f, Vector3.up, 1f, FX.Ash, 0.25f, false);
            if (t > 1.1f) Destroy(gameObject);
            return;
        }
        var P = Player.I; if (!P) return;
        Vector3 to = Flat(P.transform.position - Pos); float d = to.magnitude;
        kbv *= Mathf.Pow(0.02f, dt);
        Vector3 pos = Pos + kbv * dt;
        float want = d > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : face;
        float pitch = 0, ys = 1, aspd = 1.9f;
        bool ctrl = Director.I && Director.I.ControlEnabled;

        switch (st)
        {
            case St.Hold: face = Mathf.LerpAngle(face, want, dt * 4); aspd = 0.1f; break;
            case St.Chase:
                cd -= dt; face = Mathf.LerpAngle(face, want, dt * 8);
                if (d > 1.9f && !P.dead && ctrl) { pos += to / d * spd * dt; aspd = 2.4f; } else aspd = 0.15f;
                if (d < 2.8f && cd <= 0 && !P.dead && ctrl) { st = St.Wind; t = 0.45f; Sfx.Play("dog", 0.5f); }
                break;
            case St.Wind:
                t -= dt; face = Mathf.LerpAngle(face, want, dt * 10); aspd = 0.05f; pitch = -12f; ys = 0.86f;
                if (t <= 0) { st = St.Lunge; t = 0.26f; hitDone = false; lungeDir = Quaternion.Euler(0, face, 0) * Vector3.forward; }
                break;
            case St.Lunge:
                t -= dt; pos += lungeDir * 12f * dt; pitch = 10f; aspd = 3.5f;
                if (!hitDone && d < 1.2f) { hitDone = true; P.Hurt(P.Possessed ? 10 : 9, Pos); }
                if (t <= 0) { st = St.Rec; t = 0.6f; }
                break;
            case St.Rec: t -= dt; aspd = 0.2f; if (t <= 0) { st = St.Chase; cd = 0.5f + Random.value * 0.9f; } break;
            case St.Stag: t -= dt; aspd = 0.1f; pitch = -6f; if (t <= 0) st = St.Chase; break;
        }
        // 서로 겹치지 않게
        foreach (var f in All)
        {
            if (f == this || f.dead || !(f is Dog)) continue;
            var o = Flat(pos - f.Pos); float od = o.magnitude;
            if (od < 1.2f && od > 0.001f) pos += o / od * (1.2f - od) * 0.5f;
        }
        transform.position = Clamp(pos);
        transform.rotation = Quaternion.Euler(0, face, 0);
        model.localRotation = Quaternion.Euler(pitch, 0, 0) * baseRot;
        model.localScale = new Vector3(baseScale.x, baseScale.y * ys, baseScale.z);
        if (anim) anim.speed = aspd;
        if (Random.value < 0.08f) FX.Emit(Pos + Vector3.up * 0.9f, Vector3.up * 0.6f, 1f, FX.Ash, 0.2f, false);
    }
}
