using UnityEngine;

// 주인공. 평상시(약함: 피해 1, 도망과 회피)와 빙의 상태(3연격, Q·E·R 기술)를 한 컴포넌트에서.
// 수치는 웹 프로토타입 v0.5에서 맞춰 둔 값을 옮김.
[RequireComponent(typeof(CharacterController))]
public class Player : MonoBehaviour
{
    public static Player I;
    public Animator normalModel, possModel;

    public float hp = 100, max = 100, gauge;
    public bool Possessed { get; private set; }
    public bool dead;
    public float down;            // 쓰러져 있는 시간(연출)
    public float CurrentSpeed { get; private set; }
    public int AttackCount { get; private set; }
    public float cq, ce;          // 스킬 대기시간
    public const float CQ = 6f, CE = 8f;

    CharacterController cc; float vy;
    float inv, dodge, dcd, dash, cast, hurtT, stepT;
    Vector3 dodgeDir, dashDir, kb;
    readonly System.Collections.Generic.HashSet<Foe> dashHit = new System.Collections.Generic.HashSet<Foe>();
    class Atk { public int i, hn; public float t, dur, hitT; public float[] hits; public bool hit, queued; }
    Atk atk;
    // 예전 3연격(동작 클립이 없을 때): 피해, 넉백, 길이, 맞는 시점, 클립 안의 타격 위치(정규화)
    static readonly float[] DMG = { 18, 18, 32 }, KB = { 5, 5, 9 }, DUR = { 0.5f, 0.55f, 0.8f }, HIT = { 0.22f, 0.26f, 0.4f }, IMP = { 0.42f, 0.42f, 0.46f };
    static readonly string[] ST = { "A1", "A2", "A3", "A4" };
    // v0.9f 빙의체 4연격(Mixamo 동작): 잽 → 뒷손 훅 → 돌려차기 → 회오리차기(돌면서 3번).
    // 타격 순간은 Blender로 잰 값(손·발이 몸에서 가장 멀리 뻗는 프레임): 잽 0.57초, 훅 0.40초, 돌려차기 0.83초 → 클립 시작 위치(CLIP0)와 속도(CSPD)로 HIT에 맞춤
    static readonly float[] MDMG = { 14, 16, 26, 13 }, MKB = { 3, 4, 8, 9 }, MDUR = { 0.45f, 0.5f, 0.76f, 1.25f }, MHIT = { 0.18f, 0.23f, 0.3f, 0.3f };
    static readonly float[] CLIP0 = { 0.33f, 0.1f, 0.35f, 0f }, CSPD = { 1.35f, 1.3f, 1.6f, 1.4f }, LUNGE = { 2.5f, 2.5f, 3.2f, 3.5f };
    static readonly float[][] MULTI = { null, null, null, new[] { 0.3f, 0.62f, 0.94f } };
    static readonly HumanBodyBones[] LIMB = { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot };
    bool MxCombo => Possessed && Has(possModel, "A4");
    int MaxAtk => MxCombo ? 3 : 2;

    Animator Anim => Possessed ? possModel : normalModel;
    Quaternion baseRotN = Quaternion.identity, baseRotP = Quaternion.identity;
    Quaternion BaseRot => Possessed ? baseRotP : baseRotN;
    public bool Invulnerable => inv > 0;
    public bool Busy => atk != null || dodge > 0 || dash > 0 || cast > 0;

    void Awake()
    {
        I = this; cc = GetComponent<CharacterController>();
        if (normalModel) baseRotN = normalModel.transform.localRotation;
        if (possModel) baseRotP = possModel.transform.localRotation;
        SetPossessed(false, false);
    }

    public void SetPossessed(bool on, bool fx = true, bool keepFrac = false)
    {
        float frac = max > 0 ? hp / max : 1f;
        Possessed = on;
        if (normalModel) normalModel.gameObject.SetActive(!on);
        if (possModel) possModel.gameObject.SetActive(on);
        max = on ? 160 : 100; hp = keepFrac ? Mathf.Max(1, frac * max) : (on ? max : Mathf.Min(hp, max));   // v0.9b 오픈월드: 빙의를 오가도 체력 비율 유지(빙의로 회복하는 꼼수 방지)
        atk = null;
        if (fx)
        {
            FX.Burst(transform.position + Vector3.up, 160, 6f, 1.4f, FX.Ink, 0.35f, 0.6f, false);
            FX.Burst(transform.position + Vector3.up, 140, 7f, 1.1f, FX.Teal, 0.2f);
            FX.Ring(transform.position, FX.Teal, 7, 0.8f);
            Sfx.Play("possess");
        }
    }

    public void AddGauge(float v) { if (Possessed) gauge = Mathf.Min(100, gauge + v); }
    public void ResetState(float hpFrac = 1f)
    {
        dead = false; hp = max * hpFrac; inv = 1.5f; kb = Vector3.zero; atk = null; dash = dodge = cast = hurtT = 0; down = 0;
        if (normalModel) normalModel.transform.localRotation = baseRotN;
        if (possModel) possModel.transform.localRotation = baseRotP;
        if (Anim) Anim.CrossFadeInFixedTime("Locomotion", 0.1f);
    }

    public void Teleport(Vector3 p, float yaw)
    {
        cc.enabled = false; transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; vy = 0;
    }

    bool CanAct => Director.I && Director.I.ControlEnabled && !dead && down <= 0 && hurtT <= 0;

    void Update()
    {
        float dt = Time.deltaTime;
        ultNameT -= Time.unscaledDeltaTime;
        inv -= dt; dcd -= dt; cq = Mathf.Max(0, cq - dt); ce = Mathf.Max(0, ce - dt); down -= dt; hurtT -= dt; cast -= dt;
        kb *= Mathf.Pow(0.01f, dt);

        // v0.7b: 대화 중에 서 있으면 '대화 대기' 동작(전투 대기 자세 대신 편하게 선 자세)
        if (Has(Anim, "Talk") && !Possessed && !dead)
        {
            bool talking = Director.I && Director.I.Talking && CurrentSpeed < 0.2f && !Busy;
            var info = Anim.GetCurrentAnimatorStateInfo(0); bool inTalk = info.IsName("Talk");
            if (talking && !inTalk && !Anim.IsInTransition(0)) { Anim.SetFloat("ASpd", 1f); Anim.CrossFadeInFixedTime("Talk", 0.35f); }
            else if (!talking && inTalk && !Anim.IsInTransition(0)) Anim.CrossFadeInFixedTime("Locomotion", 0.3f);
        }

        Vector3 move = kb;
        float speed = 0;
        Vector2 inp = GameInput.Move();
        var cam = CamRig.I;
        Vector3 dir = cam ? cam.Forward * inp.y + cam.Right * inp.x : new Vector3(inp.x, 0, inp.y);

        if (CanAct)
        {
            if (GameInput.Dodge()) TryDodge(dir);
            if (GameInput.Attack()) TryAttack();
            if (Possessed)
            {
                if (GameInput.SkillQ()) SkillQ();
                if (GameInput.SkillE()) SkillE();
                if (GameInput.SkillR()) SkillR();
            }
        }

        if (dash > 0)
        {
            dash -= dt; move += dashDir * 30f;
            FX.Emit(transform.position + Vector3.up, Random.insideUnitSphere * 0.5f, 0.7f, FX.Ink, 0.3f, false);
            FX.Emit(transform.position + Vector3.up, Random.insideUnitSphere, 0.5f, FX.Teal, 0.09f);
            foreach (var f in Foe.All.ToArray())
                if (!f.dead && !dashHit.Contains(f) && Vector3.Distance(Foe.Flat(f.Pos), Foe.Flat(transform.position)) < 1.9f + f.radius) { dashHit.Add(f); f.Hit(36, transform.position, 8); }
        }
        else if (dodge > 0)
        {
            dodge -= dt; move += dodgeDir * 11f;
            if (Possessed) FX.Emit(transform.position + Vector3.up * 0.9f, Vector3.up * 0.3f, 0.6f, FX.Ink, 0.3f, false);
        }
        else if (CanAct && atk == null && cast <= 0 && dir.sqrMagnitude > 0.01f)
        {
            bool run = GameInput.Run();
            speed = Possessed ? (run ? 8.5f : 5.5f) : (run ? 6.2f : 3.2f);
            move += dir.normalized * speed;
            var look = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-12f * dt));
        }

        if (atk != null) UpdateAttack(dt, ref move);

        vy = cc.isGrounded ? -2f : vy - 20f * dt;
        cc.Move((move + Vector3.up * vy) * dt);
        // v0.7i: 보스(오니)엔 충돌체가 없어 몸속으로 걸어 들어가 화면에서 가려졌음 → 반경 70% 밖으로 밀어냄
        foreach (var f in Foe.All)
        {
            if (f.dead || !f.IsBoss || !f.isActiveAndEnabled) continue;
            var v = Foe.Flat(transform.position - f.Pos); float min = f.radius * 0.7f, m = v.magnitude;
            if (m < min) cc.Move((m > 0.01f ? v / m : -transform.forward) * (min - m));
        }
        CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, speed, 20f * dt);

        // 애니메이션
        var a = Anim;
        if (a)
        {
            bool realRoll = dodge > 0 && Has(a, "Dodge");
            float animSpeed = dodge > 0 && !realRoll ? 9f : CurrentSpeed;
            a.SetFloat("Speed", Mathf.Min(animSpeed, 5.5f), 0.06f, dt);
            a.speed = animSpeed > 5.5f ? animSpeed / 5.5f : 1f;
        }
        // 회피 중에는 앞으로 기울여 구르는 느낌, 쓰러짐/사망은 옆으로 눕힘
        var model = a ? a.transform : null;
        if (model)
        {
            Quaternion want = Quaternion.identity;
            // 진짜 구르기·쓰러짐 동작이 있으면 모델을 억지로 기울이지 않는다(v0.6의 어색함 원인)
            if (dodge > 0 && !Has(a, "Dodge")) want = Quaternion.Euler(28f, 0, 0);
            else if (dead && !Has(a, "Die")) want = Quaternion.Euler(-80f, 0, 0);
            else if (down > 0) want = Quaternion.Euler(-12f, 0, 0);
            model.localRotation = Quaternion.Slerp(model.localRotation, want * BaseRot, 1 - Mathf.Exp(-14f * dt));
        }
        if (speed > 0) { stepT -= dt * speed; if (stepT <= 0) { stepT = 2.3f; Sfx.Play("step", 0.5f); } }
        if (Possessed && Random.value < 0.5f)
            FX.Emit(transform.position + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.3f, 1.8f), Random.Range(-0.3f, 0.3f)), Vector3.up * 0.7f, 0.9f, FX.Ink, 0.22f, false);
    }

    void TryDodge(Vector3 dir)
    {
        if (dodge > 0 || dcd > 0 || dash > 0) return;
        dodgeDir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        dodge = 0.36f; inv = 0.38f; dcd = 0.55f; atk = null; cast = 0;
        transform.rotation = Quaternion.LookRotation(dodgeDir);
        Sfx.Play("dodge");
        // 구르기 동작(있으면): 0.5초 안에 한 바퀴 → 끝나면 이동 상태로
        if (Has(Anim, "Dodge"))
        {
            var a = Anim; float len = ClipLen(a, "Dodge");
            a.SetFloat("ASpd", len > 0 ? len / 0.5f : 2f); a.CrossFadeInFixedTime("Dodge", 0.04f, 0, 0.06f);
            StartCoroutine(Delay(0.46f, () => { if (!dead && atk == null && cast <= 0 && dash <= 0) Anim.CrossFadeInFixedTime("Locomotion", 0.12f); }));
        }
    }
    static bool Has(Animator a, string st) => a && a.runtimeAnimatorController && a.HasState(0, Animator.StringToHash(st));

    void TryAttack()
    {
        if (dash > 0 || dodge > 0 || cast > 0) return;
        if (atk != null) { if (Possessed && atk.i < MaxAtk && atk.t > atk.dur * 0.3f) atk.queued = true; return; }
        StartAtk(0);
    }

    void FaceNearest(float range)
    {
        var n = Foe.Nearest(transform.position, range);
        if (n) { var d = Foe.Flat(n.Pos - transform.position); if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d); }
    }

    void StartAtk(int i)
    {
        FaceNearest(4.8f);
        AttackCount++;
        var a = Anim;
        if (MxCombo)
        {
            atk = new Atk { i = i, dur = MDUR[i], hitT = MHIT[i], hits = MULTI[i] ?? new[] { MHIT[i] } };
            a.SetFloat("ASpd", CSPD[i]); a.CrossFadeInFixedTime(ST[i], i == 3 ? 0.1f : 0.07f, 0, CLIP0[i]);
            Sfx.Play(i >= 2 ? "swing_heavy" : "swing", i == 3 ? 0.85f : 0.7f, i == 0 ? 1.15f : 1f);
            return;
        }
        if (Possessed) atk = new Atk { i = i, dur = DUR[i], hitT = HIT[i], hits = new[] { HIT[i] } };
        else atk = new Atk { i = 0, dur = 0.55f, hitT = 0.25f, hits = new[] { 0.25f } };
        string st = Possessed ? ST[i] : "Punch";
        float len = ClipLen(a, st); float imp = Possessed ? IMP[i] : 0.35f;
        a.SetFloat("ASpd", len > 0 ? Mathf.Clamp(len * imp / atk.hitT, 0.5f, 4f) : 1.5f);
        a.CrossFadeInFixedTime(st, 0.06f, 0, 0f);
        if (Possessed) Sfx.Play(i == 2 ? "swing_heavy" : "swing", 0.75f); else Sfx.Play("swing", 0.45f, 1.15f);
    }

    static float ClipLen(Animator a, string state)
    {
        // 상태 이름과 클립 이름이 달라서, 상태별 클립 길이를 MukSetup이 이름 규칙으로 맞춰 둠(A1/A2=chop, A3=kick, Punch/Cast=angry)
        if (!a || !a.runtimeAnimatorController) return 0;
        // v0.7: Quaternius 범용 애니메이션(CC0)을 쓰는 상태가 늘어서, 상태마다 후보 이름을 차례로 찾는다
        string[] keys = state == "A3" ? new[] { "kick" } : (state == "A1" || state == "A2") ? new[] { "chop" }
            : state == "Punch" ? new[] { "punch_cross", "angry" } : state == "Cast" ? new[] { "spell_simple_shoot", "angry" }
            : state == "Dodge" ? new[] { "roll" } : state == "Hit" ? new[] { "hit_chest" } : state == "Die" ? new[] { "death" } : new[] { "angry" };
        foreach (var k in keys)
            foreach (var c in a.runtimeAnimatorController.animationClips) if (c.name.ToLowerInvariant().Contains(k)) return c.length;
        return 0;
    }

    void UpdateAttack(float dt, ref Vector3 move)
    {
        atk.t += dt;
        bool mx = MxCombo;
        if (mx)
        {
            // 들어가며 치기: 타격 순간까지 앞으로 조금 밀고(회오리차기는 끝까지), 치는 팔·다리에 청록 궤적
            if (atk.t < atk.hitT || atk.i == 3) move += transform.forward * LUNGE[atk.i] * (atk.i == 3 ? 1f : 1.4f);
            var limb = possModel ? possModel.GetBoneTransform(LIMB[atk.i]) : null;
            bool active = atk.i == 3 ? atk.t > 0.15f && atk.t < 1.05f : atk.t > atk.hitT - 0.09f && atk.t < atk.hitT + 0.06f;
            if (limb && active)
            {
                var lp = limb.position;
                FX.Emit(lp, Vector3.zero, 0.22f, FX.Teal, 0.16f);
                FX.Emit(lp + Random.insideUnitSphere * 0.08f, Random.insideUnitSphere * 0.4f, 0.4f, FX.Ink, 0.22f, false);
            }
        }
        while (atk.hn < atk.hits.Length && atk.t >= atk.hits[atk.hn])
        {
            atk.hn++; atk.hit = true;
            int i = atk.i; bool spin = mx && i == 3;
            float rng = Possessed ? (spin ? 3.0f : 2.7f) : 1.6f;
            float dmg = Possessed ? (mx ? MDMG[i] : DMG[i]) : 1, k = Possessed ? (mx ? MKB[i] * (spin && atk.hn < atk.hits.Length ? 0.3f : 1f) : KB[i]) : 1.2f;
            bool any = false;
            foreach (var f in Foe.All.ToArray())
            {
                if (f.dead) continue;
                var v = Foe.Flat(f.Pos - transform.position); float dd = v.magnitude - f.radius;
                if (dd > rng) continue;
                float ang = Vector3.Angle(transform.forward, v);
                if (spin || ang < 78f || dd < 0.9f) { f.Hit(dmg, transform.position, k); any = true; }
            }
            if (any && mx && i >= 2) { StartCoroutine(HitStop(i == 3 && atk.hn == atk.hits.Length ? 0.09f : 0.05f)); FX.Shake(i == 3 ? 0.22f : 0.15f); }
            if (spin) { FX.Ring(transform.position, FX.Teal, 3.5f, 0.35f); Sfx.Play("swing", 0.5f, 0.8f + 0.1f * atk.hn); }
            if (Possessed)
            {
                var fp = transform.position + transform.forward * 1.5f + Vector3.up * 1.1f;
                FX.Burst(fp, 12, 2.6f, 0.3f, FX.Teal, 0.16f);
                for (int s = 0; s < 6; s++) FX.Emit(transform.position + Vector3.up * 1.1f + Quaternion.Euler(0, -60 + s * 24, 0) * transform.forward * 1.6f, Vector3.zero, 0.25f, FX.Teal, 0.12f);
            }
            if (!any && !Possessed) Sfx.Play("swing", 0.3f, 0.7f);
            if (!mx) move += transform.forward * 3f;
        }
        if (atk.t >= atk.dur)
        {
            if (atk.queued && atk.i < MaxAtk) StartAtk(atk.i + 1);
            else { atk = null; Anim.CrossFadeInFixedTime("Locomotion", 0.15f); }
        }
    }

    // Q 결정 가시: 주변에 먹빛 결정이 솟아 4.8m 안을 친다
    void SkillQ()
    {
        if (cq > 0 || Busy) return;
        cq = CQ; atk = null; cast = 0.45f;
        Anim.SetFloat("ASpd", 2.2f); Anim.CrossFadeInFixedTime("Cast", 0.05f, 0, 0.25f);
        Sfx.Play("skill_q");
        StartCoroutine(Delay(0.18f, () =>
        {
            FX.Shake(0.3f);
            float yaw = transform.eulerAngles.y;
            for (int k = 0; k < 14; k++)
            {
                float a = (yaw + k / 14f * 360f) * Mathf.Deg2Rad, r = 1.6f + (k % 2) * 1.7f;
                FX.Spike(transform.position + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r), 1.4f + Random.value * 1.3f, 0.9f, k * 0.015f);
            }
            foreach (var f in Foe.All.ToArray()) if (!f.dead && Vector3.Distance(Foe.Flat(f.Pos), Foe.Flat(transform.position)) < 4.8f + f.radius) f.Hit(42, transform.position, 7);
            Anim.CrossFadeInFixedTime("Locomotion", 0.2f);
        }));
    }

    // E 부식 돌진: 가장 가까운 적 쪽으로 먹물처럼 뚫고 지나감
    void SkillE()
    {
        if (ce > 0 || Busy) return;
        ce = CE; atk = null; FaceNearest(9f);
        dashDir = transform.forward; dash = 0.28f; inv = 0.4f; dashHit.Clear();
        Anim.SetFloat("ASpd", 1.6f); Anim.CrossFadeInFixedTime("A3", 0.04f, 0, 0.2f);
        Sfx.Play("skill_e");
        StartCoroutine(Delay(0.3f, () => Anim.CrossFadeInFixedTime("Locomotion", 0.15f)));
    }

    // R 게이지 기술 '묵영파(墨影波)' (v0.7e): 본모습 소환 대신 광선. 짧은 클로즈업 → 충전 → 발사.
    // 시간은 느리게(0.05배) 흘리고 연출은 실제 시간으로 진행 → 적은 거의 멈춰 있음(원신 원소폭발 클로즈업과 같은 방식)
    public int UltStage { get; private set; }     // 0 없음, 1 클로즈업·충전, 2 발사, 3 끝나는 중 (자동 플레이 스크린샷용)
    // v0.9f 묵직한 타격에 아주 짧은 멈춤(히트스톱). 필살기·일시정지 중엔 건드리지 않음
    System.Collections.IEnumerator HitStop(float t)
    {
        if (UltStage != 0 || Director.Paused || Time.timeScale < 0.99f) yield break;
        FX.Slow(0.06f);
        yield return new WaitForSecondsRealtime(t);
        if (UltStage == 0 && !Director.Paused && Time.timeScale < 0.99f) FX.Slow(1f);
    }

    public const string UltName = "묵영파";
    public float ultNameT;                        // 화면 이름 표시 시간
    void SkillR()
    {
        if (gauge < 100 || Busy) return;
        gauge = 0; atk = null; cast = 99f; inv = 99f;
        StartCoroutine(UltRoutine());
    }

    System.Collections.IEnumerator UltRoutine()
    {
        var an = Anim; var aim = an ? an.GetComponent<ArmAim>() : null;
        // v0.7f: 전용 발사 동작(Blender 제작 'beam' 클립: 0~1.2초 충전, 1.33초 발사, 2.8초까지 유지, 3.2초 복귀)이 있으면 그것을, 없으면 예전 IK 자세
        bool mxUlt = Has(an, "Ult2");   // v0.9f: Mixamo 양손 기 모으기→내뿜기(0~1.5초 끌어모음, 1.83초 양팔 뻗음)
        bool clip = mxUlt || Has(an, "Beam");
        FaceNearest(22f);
        Vector3 fwd = transform.forward, right = transform.right;
        var prevMode = an.updateMode; an.updateMode = AnimatorUpdateMode.UnscaledTime;
        an.SetFloat("Speed", 0);
        if (mxUlt) { an.SetFloat("ASpd", 1.83f / 1.3f); an.CrossFadeInFixedTime("Ult2", 0.1f, 0, 0f); }   // 충전 1.3초 끝에 양팔이 뻗도록
        else if (clip) { an.SetFloat("ASpd", 1f); an.CrossFadeInFixedTime("Beam", 0.12f, 0, 0f); } else an.CrossFadeInFixedTime("Locomotion", 0.1f);
        var ph0 = Director.I ? Director.I.SceneEpoch : 0;
        if (Director.I) Director.I.Letterbox(true);
        FX.Slow(0.05f);
        UltStage = 1; ultNameT = 1.3f;
        // v0.7g: 묵영파 전용 효과음(모으기→발사→광선 유지). 음원이 없으면 예전 소리 조합
        bool ultSfx = Sfx.Has("ult_charge") && Sfx.Has("ult_fire") && Sfx.Has("ult_beam");
        if (ultSfx) { Sfx.Play("ult_charge", 0.95f); Sfx.Play("possess", 0.3f, 0.75f); }
        else { Sfx.Play("possess", 0.9f, 0.75f); Sfx.Play("skill_q", 0.5f, 0.6f); }

        // 연출 오브젝트
        var root = new GameObject("Ult_Mukyoungpa").transform;
        var teal = new Color(0.25f, 1.7f, 1.45f); var core = new Color(1.7f, 2.4f, 2.3f);
        var mCore = BeamFX.Mat(teal, core, true, new Vector2(0.3f, -6f), 0.04f, 1.6f);
        var mOuter = BeamFX.Mat(new Color(0.15f, 1.2f, 1.1f), new Color(0.2f, 0.9f, 0.85f), true, new Vector2(0.9f, -3.5f), 0.22f, 2.4f);
        var mInk = BeamFX.Mat(new Color(0.01f, 0.02f, 0.03f, 1f), Color.black, false, new Vector2(-1.4f, -2.2f), 0.35f, 1f);
        mInk.SetFloat("_Cut", 0.35f);
        var orb = new GameObject("Orb").transform; orb.SetParent(root, false);
        var orbCore = BeamFX.Part("OrbCore", BeamFX.Sphere(), mCore, orb);
        var orbOut = BeamFX.Part("OrbOut", BeamFX.Sphere(), mOuter, orb); orbOut.localScale = Vector3.one * 1.5f;
        var light = new GameObject("UltLight").AddComponent<Light>(); light.transform.SetParent(root, false);
        light.type = LightType.Point; light.color = new Color(0.45f, 1f, 0.92f); light.range = 9; light.intensity = 0; light.shadows = LightShadows.None;

        // ---- 1) 클로즈업 + 충전 (실제 시간 1.25초) ----
        var cr = CamRig.I;
        float T1 = clip ? 1.3f : 1.25f;
        // 클로즈업 카메라는 충전 구슬이 보이는 오른쪽 앞이 기본, 그쪽이 막혀 있으면 왼쪽 앞
        float camSide = 1f, camFace = 1f;   // camFace 1 = 얼굴 앞(기본), 0 = 옆얼굴(앞이 보스 몸이라 막힐 때)
        // 클로즈업 카메라 자리(머리 기준): k=0 시작 → k=1 끝(다가감)
        Vector3 CamOff(float sd, float face, float k) => face > 0.5f
            ? fwd * Mathf.Lerp(2.0f, 1.55f, k) + right * sd * Mathf.Lerp(1.0f, 0.75f, k)
            : fwd * Mathf.Lerp(0.8f, 0.6f, k) + right * sd * Mathf.Lerp(1.9f, 1.6f, k);
        {
            // v0.7h: 침식 결정(레이어 2)도 막힘으로 봄 — 결정 속에 카메라가 들어가 클로즈업 전체가 붉은 면으로 가려졌음(플레이 영상에서 발견)
            // v0.7i: 보스(충돌체 없음) 몸도 막힘으로 봄 — 보스 반경을 바로잡자 플레이어가 보스 바로 앞에 서서 카메라가 오니 몸속에 들어갔음
            Vector3 hd = transform.position + Vector3.up * 1.6f;
            bool InBoss(Vector3 a, Vector3 b)
            {
                foreach (var f in Foe.All)
                {
                    if (f.dead || !f.IsBoss || !f.isActiveAndEnabled) continue;
                    Vector3 c = Foe.Flat(f.Pos), pa = Foe.Flat(a), pb = Foe.Flat(b), ab = pb - pa;
                    float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(c - pa, ab) / ab.sqrMagnitude) : 0f;
                    if (Vector3.Distance(c, pa + ab * t) < f.radius * 0.85f) return true;
                }
                return false;
            }
            bool Blocked(float sd, float face)
            {
                Vector3 c0 = hd + CamOff(sd, face, 0f) - Vector3.up * 0.15f, c1 = hd + CamOff(sd, face, 1f) - Vector3.up * 0.15f;
                if (Physics.Linecast(hd, c0, ~(1 << 2), QueryTriggerInteraction.Ignore)) return true;
                foreach (var h in Physics.SphereCastAll(hd, 0.25f, (c0 - hd).normalized, (c0 - hd).magnitude + 0.2f, 1 << 2, QueryTriggerInteraction.Ignore)) if (h.collider.name == "Crystal") return true;
                foreach (var c in Physics.OverlapCapsule(c0, c1, 0.35f, 1 << 2, QueryTriggerInteraction.Ignore)) if (c.name == "Crystal") return true;
                if (InBoss(c0, c1) || InBoss(hd + fwd * 0.3f, c0)) return true;
                return false;
            }
            var cands = new[] { (1f, 1f), (-1f, 1f), (0f, 1f), (1f, 0f), (-1f, 0f) };
            camSide = -1f; camFace = 0f;   // 모두 막히면 왼쪽 옆얼굴(앞은 보스 몸일 가능성이 큼)
            foreach (var (sd, fc) in cands) if (!Blocked(sd, fc)) { camSide = sd; camFace = fc; break; }
            Debug.Log($"ULT_CLOSE side={camSide} face={camFace}");
        }
        for (float t = 0; t < T1; t += Time.unscaledDeltaTime)
        {
            float k = t / T1;
            if (aim && !clip) { aim.weight = Mathf.Clamp01(t / 0.25f); aim.fire = 0; }
            Vector3 hc = aim ? aim.HandsCenter : transform.position + Vector3.up * 1.2f;
            orb.position = hc;
            float os = (k < 0.85f ? Mathf.Lerp(0.05f, 0.42f, k / 0.85f) : Mathf.Lerp(0.42f, 0.5f, (k - 0.85f) / 0.15f));
            orb.localScale = Vector3.one * os * (1 + 0.06f * Mathf.Sin(t * 40));
            light.transform.position = hc; light.intensity = 2 + 10 * k;
            // 모여드는 빛 알갱이(느린 시간이라 직접 위치를 정해 그림)
            if (Random.value < 0.9f) FX.EmitUnscaled(hc + Random.onUnitSphere * Random.Range(0.8f, 1.6f), hc, 0.35f, FX.Teal, 0.07f);
            if (cr)
            {
                // 얼굴 앞 비스듬히(오른쪽 앞) 낮은 각도에서 → 천천히 다가감
                Vector3 head = transform.position + Vector3.up * 1.75f;
                Vector3 camP = head + CamOff(camSide, camFace, k) + Vector3.down * 0.3f;
                cr.Cine(camP, Vector3.Lerp(head, hc, 0.35f) + Vector3.up * 0.05f, 40f);
            }
            yield return null;
        }

        // ---- 2) 발사: 카메라는 어깨 뒤로, 시간 정상 ----
        bool fireCine = false, forceFixCam = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-apfixcam") >= 0;
        // 광선이 화면을 비스듬히 가로지르게: 뒤에서 38° 옆, 조금 위, 7m
        if (cr)
        {
            // 좌우 중 벽에 덜 막히는 쪽으로(골목 벽에 붙어 있으면 카메라가 당겨져 광선이 화면을 덮음)
            // v0.7g: 길을 가로질러 쏘면(벽을 등짐) 좌우 38°가 모두 막혀 카메라가 어깨에 붙고 광선이 화면을 덮었음
            // → 38°·20°·0° 순서로 보고, 그래도 4.5m가 안 나오면 위에서 내려다보는 각도(35°)까지 후보에 넣어 가장 멀리 빠지는 자리
            Vector3 pv = transform.position + Vector3.up * cr.pivotH; float bestD = -1, bestYaw = transform.eulerAngles.y + 38f, bestPitch = 14f;
            string firstHit = "-";
            float FreeDist(float yw, float pt) { Vector3 bk = Quaternion.Euler(pt, yw, 0) * Vector3.back; if (Physics.SphereCast(pv, 0.25f, bk, out var hh, 7f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) { if (firstHit == "-") firstHit = hh.collider.name; return hh.distance; } return 7f; }
            foreach (float pt in new[] { 14f, 35f })
            {
                if (pt > 14f && bestD >= 4.5f) break;
                // 마지막 후보 ±65°: 바로 뒤에 오니 같은 큰 몸이 붙어 있으면 옆에서 광선을 가로로 보는 구도
                foreach (float off in new[] { 38f * camSide, -38f * camSide, 20f * camSide, -20f * camSide, 0f, 65f * camSide, -65f * camSide })
                {
                    float yw = transform.eulerAngles.y + off, dd = FreeDist(yw, pt);
                    if (dd > bestD + 0.5f) { bestD = dd; bestYaw = yw; bestPitch = pt; }
                }
            }
            cr.EndCine(); cr.SnapBehind(transform.eulerAngles.y); cr.yaw = bestYaw; cr.pitch = bestPitch; cr.wantDist = 7f;
            // 건물 벽에 바짝 붙어 쏘면 어느 방향으로도 2.5m가 안 나옴(카메라가 건물 속으로) → 길 가운데 쪽 옆에서 광선을 가로로 보는 고정 카메라
            if (bestD < 2.5f || forceFixCam)   // -apfixcam: 이 구도를 자동 플레이로 확인하는 시험용
            {
                Vector3 toMid = Mathf.Abs(transform.position.x) > 1.5f ? new Vector3(-Mathf.Sign(transform.position.x), 0, 0) : right;
                Vector3 side = Vector3.Dot(toMid, right) >= 0 ? right : -right;   // 광선과 직각, 길 가운데 쪽
                Vector3 cpos = transform.position + side * 5.5f - fwd * 2.5f + Vector3.up * 2.6f;
                if (Physics.Linecast(pv, cpos, out var lh, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) cpos = Vector3.Lerp(pv, lh.point, 0.85f);
                fireCine = true; cr.Cine(cpos, transform.position + fwd * 5f + Vector3.up * 1.3f, 55f);
            }
            Debug.Log($"ULT_CAM fixed={fireCine} free={bestD:F1} yawOff={Mathf.DeltaAngle(transform.eulerAngles.y, bestYaw):F0} pitch={bestPitch:F0} firstHit={firstHit}");
        }
        FX.Slow(1f); an.updateMode = prevMode;
        UltStage = 2;
        if (mxUlt) an.SetFloat("ASpd", 0.25f);   // 광선 내내 팔을 뻗은 채로(뻗은 구간 0.4초를 1.5초로 늘림)
        bool mxBack = false;
        AudioSource beamSnd = null;
        if (ultSfx) { Sfx.Play("ult_fire", 1f); Sfx.Play("big", 0.45f, 0.9f); beamSnd = Sfx.LoopAt("ult_beam", 0.5f); if (beamSnd) Object.Destroy(beamSnd, 2.6f); }   // 도중에 끊겨도 소리가 남지 않게 안전 삭제
        else { Sfx.Play("big", 1f, 0.9f); Sfx.Play("skill_e", 0.8f, 0.6f); }
        FX.Flash(0.55f, new Color(0.6f, 1f, 0.95f)); FX.Shake(0.9f);
        FX.Ring(transform.position, FX.Teal, 7, 0.6f);
        var beam = new GameObject("Beam").transform; beam.SetParent(root, false);
        var bCore = BeamFX.Part("Core", BeamFX.Tube(), mCore, beam);
        var bOut = BeamFX.Part("Outer", BeamFX.Tube(), mOuter, beam);
        var bInk = BeamFX.Part("Ink", BeamFX.Tube(), mInk, beam);
        const float LEN = 26f, RAD = 0.95f, DUR = 1.5f;
        foreach (var m in new[] { mCore, mOuter, mInk }) m.SetFloat("_Len", LEN);
        var hitT = new System.Collections.Generic.Dictionary<Foe, float>(); float tick = 0, rumble = 0;
        var mid = new GameObject("BeamLight").AddComponent<Light>(); mid.transform.SetParent(root, false);
        mid.type = LightType.Point; mid.color = light.color; mid.range = 14; mid.shadows = LightShadows.None;
        for (float t = 0; t < DUR + 0.35f; t += Time.deltaTime)
        {
            if (aim && !clip) { aim.weight = 1; aim.fire = Mathf.Clamp01(t / 0.12f); }
            Vector3 o = (aim ? aim.HandsCenter : transform.position + Vector3.up * 1.3f) + fwd * 0.25f;
            // 굵기: 0.12초에 확 → 유지(맥동) → 끝 0.35초에 줄어듦
            float w = t < 0.12f ? t / 0.12f : t < DUR ? 1f + 0.08f * Mathf.Sin(t * 38) + 0.05f * Mathf.Sin(t * 13) : Mathf.Max(0, 1 - (t - DUR) / 0.35f);
            float len = LEN * Mathf.Clamp01(t / 0.18f);
            beam.SetPositionAndRotation(o, Quaternion.LookRotation(fwd));
            bCore.localScale = new Vector3(RAD * 0.42f * w, RAD * 0.42f * w, len);
            bOut.localScale = new Vector3(RAD * w, RAD * w, len);
            bInk.localScale = new Vector3(RAD * 1.25f * w, RAD * 1.25f * w, len);
            orb.position = o; orb.localScale = Vector3.one * 0.6f * w;
            light.transform.position = o; light.intensity = 14 * w;
            mid.transform.position = o + fwd * len * 0.5f; mid.intensity = 6 * w;
            if (t > DUR) foreach (var m in new[] { mCore, mOuter }) m.SetFloat("_Cut", (t - DUR) / 0.35f);
            if (mxUlt && !mxBack && t > DUR) { mxBack = true; an.SetFloat("ASpd", 1.6f); }
            if (beamSnd) { beamSnd.volume = 0.5f * Mathf.Clamp01(w); beamSnd.pitch = 1f + 0.03f * Mathf.Sin(t * 13); }
            // 불꽃·먼지
            if (w > 0.3f)
            {
                FX.Emit(o + fwd * Random.Range(0, len) + Random.insideUnitSphere * RAD * w, Random.insideUnitSphere * 3f + fwd * 6f, 0.35f, FX.Teal, 0.1f);
                FX.Emit(new Vector3(o.x, 0.15f, o.z) + fwd * Random.Range(0.5f, len) + right * Random.Range(-1.5f, 1.5f), Vector3.up * 1.6f + right * Random.Range(-2f, 2f), 0.7f, FX.Ash, 0.35f, false);
                FX.Emit(transform.position + Vector3.up * 0.1f + Random.insideUnitSphere * 0.4f, -fwd * 4f + Random.insideUnitSphere * 2f, 0.5f, FX.Ash, 0.4f, false);
                CamRig.I.shake = Mathf.Max(CamRig.I.shake, 0.22f);
                if (!beamSnd) { rumble -= Time.deltaTime; if (rumble <= 0) { rumble = 0.28f; Sfx.Play("skill_q", 0.35f, 0.55f); } }
            }
            // 피해: 0.1초마다, 광선 안(반지름 1.7m + 적 크기)
            tick -= Time.deltaTime;
            if (tick <= 0 && t < DUR)
            {
                tick = 0.1f;
                foreach (var f in Foe.All.ToArray())
                {
                    if (f.dead) continue;
                    Vector3 rel = Foe.Flat(f.Pos - o); float along = Vector3.Dot(rel, Foe.Flat(fwd).normalized);
                    if (along < -0.5f || along > len) continue;
                    float side = (rel - Foe.Flat(fwd).normalized * along).magnitude;
                    if (side > 1.7f + f.radius) continue;
                    f.Hit(12f, transform.position, 2.5f);
                    if (!hitT.ContainsKey(f)) { hitT[f] = t; FX.Burst(f.Pos + Vector3.up * 1.2f, 50, 6f, 0.5f, FX.Teal, 0.16f); Sfx.Play("slam", 0.6f, 1.2f); }
                }
            }
            yield return null;
        }
        // ---- 3) 마무리 ----
        UltStage = 3;
        if (cr) { cr.wantDist = null; if (fireCine) { cr.EndCine(); cr.SnapBehind(transform.eulerAngles.y); } }
        if (beamSnd) Object.Destroy(beamSnd);
        Object.Destroy(root.gameObject); Object.Destroy(mCore); Object.Destroy(mOuter); Object.Destroy(mInk);
        if (aim && !clip) for (float t = 0; t < 0.25f; t += Time.deltaTime) { aim.weight = 1 - t / 0.25f; yield return null; }
        if (aim) aim.weight = 0;
        if (Director.I && Director.I.SceneEpoch == ph0) Director.I.Letterbox(false);   // 도중에 장면이 바뀌었으면(보스 처치 연출 등) 건드리지 않음
        cast = 0; inv = 0.4f; UltStage = 0;
        if (!dead) Anim.CrossFadeInFixedTime("Locomotion", 0.2f);
        Debug.Log($"ULT_DONE hits={hitT.Count} sfx={ultSfx}");
    }

    System.Collections.IEnumerator Delay(float t, System.Action f) { yield return new WaitForSeconds(t); f(); }

    public void Knock(Vector3 from, float f) { var k = Foe.Flat(transform.position - from); if (k.sqrMagnitude > 0.001f) kb = k.normalized * f; }

    public void Hurt(float d, Vector3 from, float knock = 7f)
    {
        if (inv > 0 || dead || !(Director.I && Director.I.ControlEnabled)) return;
        hp = Mathf.Max(0, hp - d); inv = 0.6f;
        Sfx.Play("hurt"); FX.Shake(0.32f); FX.DmgNum(transform.position + Vector3.up * 1.9f, d, new Color(1f, 0.35f, 0.35f));
        FX.Flash(0.25f, new Color(0.8f, 0.05f, 0.08f));
        var k = Foe.Flat(transform.position - from); if (k.sqrMagnitude > 0.001f) kb = k.normalized * knock;
        if (Possessed) AddGauge(4);
        atk = null; cast = 0;
        if (hp <= 0)
        {
            dead = true;
            if (Has(Anim, "Die")) { Anim.SetFloat("ASpd", 1.1f); Anim.CrossFadeInFixedTime("Die", 0.08f); }
            if (Director.I) Director.I.OnPlayerDie(); return;
        }
        hurtT = 0.28f;
        if (Has(Anim, "Hit") && dodge <= 0 && dash <= 0)
        {
            Anim.SetFloat("ASpd", 1.2f); Anim.CrossFadeInFixedTime("Hit", 0.04f, 0, 0f);
            StartCoroutine(Delay(0.34f, () => { if (!dead && atk == null && cast <= 0 && dodge <= 0 && dash <= 0) Anim.CrossFadeInFixedTime("Locomotion", 0.15f); }));
        }
    }
}
