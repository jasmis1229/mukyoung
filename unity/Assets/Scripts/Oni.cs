using UnityEngine;

// 본체 '오니': 땅에서 솟아오름 → 다가와 4가지 패턴.
// 내려찍기(원형 경고) / 발차기(앞 직사각형) / 돌진(긴 직사각형) / 포효(60%·30%에서 재들개 소환)
// 체력 35% 아래에선 예고 시간과 쉬는 시간이 짧아짐.
public class Oni : Foe
{
    enum St { Rise, Idle, Move, Atk, Dead }
    St st = St.Rise;
    float t, cd = 2f, face;
    Animator anim; Transform model;
    bool[] roared = new bool[2];
    // 공격
    string kind; float at, ad; bool hitDone; Vector3 atPos; float atYaw;
    public float height = 5.5f;   // v0.7: 3.2m → 5.5m (사용자 피드백: 보스가 너무 작음)
    const float S = 1.4f;          // 공격 범위 배율(키 배율 1.72보다 작게: 피할 여지 유지)

    protected override void Awake()
    {
        base.Awake();
        IsBoss = true; max = hp = 1050; radius = 2.4f;   // v0.7b: 튜토리얼 보스라 1500 → 1050. v0.7i: radius가 주석 안에 들어가 0.6으로 남아 있던 것 바로잡음(공격이 보스 몸에 파고들어야 닿던 문제)
        anim = GetComponentInChildren<Animator>(); model = anim.transform;
    }

    public void Begin() { st = St.Move; cd = 1.2f; }
    public bool Rising => st == St.Rise || st == St.Idle;
    public string Kind => st == St.Atk ? kind : null;
    bool Enraged => hp < max * 0.25f;

    protected override void OnHit(Vector3 from, float kb) { }
    protected override void OnDie()
    {
        st = St.Dead; t = 0; FX.ClearTeles();
        anim.CrossFadeInFixedTime("Loco", 0.2f); anim.speed = 0.2f;
        if (Game.I) Game.I.OnOniDead(this);
    }

    void Play(string s, float spd) { anim.speed = 1; anim.SetFloat("ASpd", spd); anim.CrossFadeInFixedTime(s, 0.1f, 0, 0f); }
    float ClipLen(string key) { foreach (var c in anim.runtimeAnimatorController.animationClips) if (c.name.ToLowerInvariant().Contains(key)) return c.length; return 1f; }

    protected override void Update()
    {
        base.Update();
        float dt = Time.deltaTime;
        var P = Player.I; if (!P) return;
        Vector3 to = Flat(P.transform.position - Pos); float d = to.magnitude;
        float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        bool ctrl = Game.I && Game.I.ControlEnabled;
        float moveSpd = 0;

        switch (st)
        {
            case St.Rise:
                t += dt; model.localPosition = new Vector3(0, Mathf.Min(0, -height * 1.9f + t * height * 0.9f), 0);
                if (Random.value < 0.9f) FX.Emit(Pos + new Vector3(Random.Range(-3.5f, 3.5f), 0.2f, Random.Range(-3.5f, 3.5f)), Vector3.up * 3f, 1f, FX.Crimson, 0.25f);
                if (t > 2.2f) { st = St.Idle; model.localPosition = Vector3.zero; Play("Roar", 1.1f); Sfx.Play("roar"); FX.Shake(0.5f); }
                break;
            case St.Idle: face = Mathf.LerpAngle(face, want, dt * 2); break;
            case St.Move:
                if (!ctrl) break;
                face = Mathf.LerpAngle(face, want, dt * 3); cd -= dt;
                if (d > 6f && !P.dead) { transform.position = ClampBoss(Pos + to / d * 3.2f * dt); moveSpd = 2.2f; }
                if (cd <= 0 && !P.dead)
                {
                    string k;
                    if (!roared[0] && hp < max * 0.6f) { roared[0] = true; k = "roar"; }
                    else if (!roared[1] && hp < max * 0.3f) { roared[1] = true; k = "roar"; }
                    else if (d < 7.5f) k = Random.value < 0.5f ? "kick" : "slam";
                    else k = Random.value < 0.5f ? "charge" : "slam";
                    StartAttack(k, P);
                }
                break;
            case St.Atk: UpdateAttack(dt, P, d, to); break;
            case St.Dead:
                t += dt; transform.position += Vector3.down * 1.3f * dt;
                if (Random.value < 0.7f) FX.Emit(Pos + new Vector3(Random.Range(-2f, 2f), 1 + Random.value * 6, Random.Range(-2f, 2f)), Vector3.up * 1.6f, 1.6f, FX.Ash, 0.4f, false);
                if (t > 3.2f) gameObject.SetActive(false);
                break;
        }
        if (st != St.Atk || kind != "charge") anim.SetFloat("Speed", moveSpd, 0.1f, dt);
        transform.rotation = Quaternion.Euler(0, face, 0);
        if (st != St.Dead && Random.value < 0.3f)
            FX.Emit(Pos + new Vector3(Random.Range(-1.6f, 1.6f), 1 + Random.value * 5f, Random.Range(-1.1f, 1.1f)), Vector3.up * 1.1f, 1f, new Color(1f, 0.35f, 0.25f), 0.12f);
    }

    void StartAttack(string k, Player P)
    {
        st = St.Atk; kind = k; at = 0; hitDone = false;
        float enr = Enraged ? 0.8f : 1f;
        if (k == "slam")
        {
            atPos = Flat(P.transform.position); ad = 1.25f * enr; FX.TeleCircle(atPos, 3f * S, ad);
            Play("Slam", ClipLen("chop") * 0.42f / ad);
        }
        else if (k == "kick")
        {
            atYaw = Mathf.Atan2(P.transform.position.x - Pos.x, P.transform.position.z - Pos.z) * Mathf.Rad2Deg; face = atYaw;
            ad = 1.05f * enr; FX.TeleRect(Pos, atYaw, 6f * S, 3.4f * S, ad);
            Play("Kick", ClipLen("kick") * 0.46f / ad);
        }
        else if (k == "charge")
        {
            atYaw = Mathf.Atan2(P.transform.position.x - Pos.x, P.transform.position.z - Pos.z) * Mathf.Rad2Deg; face = atYaw;
            ad = 1.0f * enr; FX.TeleRect(Pos, atYaw, 15f, 2.8f * S, ad);
            anim.SetFloat("Speed", 0f); anim.speed = 0.3f;
        }
        else { ad = 0.9f; Sfx.Play("roar"); Play("Roar", 1.2f); }
    }

    void End(float c) { st = St.Move; cd = 1.3f * c * (0.7f + Random.value * 0.6f) * (Enraged ? 0.75f : 1f); anim.speed = 1; anim.CrossFadeInFixedTime("Loco", 0.2f); }

    void UpdateAttack(float dt, Player P, float d, Vector3 to)
    {
        at += dt;
        if (kind == "slam")
        {
            if (at < ad) face = Mathf.LerpAngle(face, Mathf.Atan2(atPos.x - Pos.x, atPos.z - Pos.z) * Mathf.Rad2Deg, dt * 5);
            if (at >= ad && !hitDone)
            {
                hitDone = true; Sfx.Play("slam"); FX.Shake(0.6f);
                FX.Burst(atPos + Vector3.up * 0.3f, 60, 5f, 0.9f, FX.Ash, 0.35f, 0.7f, false);
                FX.Ring(atPos, new Color(1f, 0.4f, 0.35f), 3f * S, 0.4f);
                for (int k = 0; k < 9; k++) { float a = k / 9f * Mathf.PI * 2; ErosionSpike(atPos + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 2.1f * S, (1.3f + Random.value) * S); }
                if (Vector3.Distance(Flat(P.transform.position), atPos) < 3f * S) P.Hurt(18, atPos);
            }
            if (at > ad + 0.9f) End(1.2f);
        }
        else if (kind == "kick")
        {
            if (at >= ad && !hitDone)
            {
                hitDone = true; Sfx.Play("slam", 0.8f, 1.2f); FX.Shake(0.45f);
                var f = Quaternion.Euler(0, atYaw, 0) * Vector3.forward;
                FX.Burst(Pos + f * 3 * S + Vector3.up * 0.5f, 50, 6f, 0.6f, FX.Ash, 0.35f, 0.5f, false);
                FX.Ring(Pos + f * 3 * S, new Color(1f, 0.4f, 0.35f), 3f * S, 0.35f);
                var rel = Flat(P.transform.position - Pos); float along = Vector3.Dot(rel, f), side = Mathf.Abs(Vector3.Dot(rel, Quaternion.Euler(0, 90, 0) * f));
                if (along > -0.5f && along < 6f * S + 0.3f && side < 1.7f * S + 0.4f) P.Hurt(15, Pos, 11f);
            }
            if (at > ad + 0.9f) End(1.1f);
        }
        else if (kind == "charge")
        {
            var f = Quaternion.Euler(0, atYaw, 0) * Vector3.forward;
            if (at >= ad && at < ad + 0.5f)
            {
                if (anim.speed < 1f) { anim.speed = 2.2f; anim.SetFloat("Speed", 5.5f); Sfx.Play("roar", 0.6f, 1.4f); }
                transform.position = ClampBoss(Pos + f * 30f * dt);
                FX.Emit(Pos + Vector3.up * 0.3f, Vector3.up, 0.6f, FX.Ash, 0.4f, false);
                if (!hitDone && d < 1.4f * S + 1.1f) { hitDone = true; P.Hurt(20, Pos, 10f); }
            }
            else if (at >= ad + 0.5f) { anim.SetFloat("Speed", 0f); anim.speed = 0.6f; if (at > ad + 1.6f) End(1.0f); }
        }
        else // roar
        {
            if (at > ad && !hitDone)
            {
                hitDone = true; FX.Shake(0.6f); FX.Flash(0.25f, new Color(1f, 0.4f, 0.4f)); FX.Ring(Pos, new Color(1f, 0.5f, 0.5f), 6f * S, 0.6f);
                if (d < 6f * S) P.Knock(Pos, 14f);
                if (Game.I) Game.I.OniSummon(Pos, face);
            }
            if (at > ad + 0.9f) End(1.4f);
        }
    }

    // 덩치가 커져서 벽(건물 안쪽 x=±6.9)에 파묻히지 않게 더 좁게 가둔다
    static Vector3 ClampBoss(Vector3 p) { p.x = Mathf.Clamp(p.x, -4.3f, 4.3f); p.y = 0; return p; }

    // 오니 쪽 결정(침식색: 진홍)
    static Material crimsonMat;
    static void ErosionSpike(Vector3 p, float h)
    {
        if (!crimsonMat) crimsonMat = Resources.Load<Material>("Muk/Toon_Crystal");
        var go = new GameObject("ESpike"); go.AddComponent<MeshFilter>().sharedMesh = FX.Octa;
        go.AddComponent<MeshRenderer>().sharedMaterial = crimsonMat;
        go.transform.position = p; go.transform.localScale = new Vector3(0.3f, h, 0.3f);
        go.transform.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.value * 360, Random.Range(-15f, 15f));
        Destroy(go, 1.2f);
    }
}
