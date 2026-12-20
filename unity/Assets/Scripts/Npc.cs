using UnityEngine;

// v0.9c 거점·동료 NPC(하린·접수원·상인): 제자리 대기, 가까이 오면 고개(몸)를 플레이어 쪽으로, 상태 전환(손 흔들기·쓰러짐).
// 애니메이터: Loco(대기·걷기·달리기 블렌드, 'Speed') + Wave + Down 상태(있으면).
public class Npc : MonoBehaviour
{
    public string id, displayName;
    public float lookRange = 7f;
    public bool down { get; private set; }
    Animator anim; float baseYaw, waveT, diagT = -1; Vector3 moveTo; bool moving; float speed;

    void Awake() { anim = GetComponentInChildren<Animator>(); baseYaw = transform.eulerAngles.y; }

    public void Place(Vector3 p, float yaw)
    {
        p.y = Foe.GroundY(p, p.y);
        transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); baseYaw = yaw; moving = false;
        SetDown(false);
    }
    public void Wave() { if (Has("Wave") && !down) { anim.CrossFadeInFixedTime("Wave", 0.2f); waveT = 2.6f; } }
    public void SetDown(bool on)
    {
        down = on;
        if (!anim) return;
        if (on && Has("Down")) { anim.CrossFadeInFixedTime("Down", 0.15f); diagT = 3f; }
        else if (!on && Has("Loco")) anim.CrossFadeInFixedTime("Loco", 0.2f);
    }
    public void WalkTo(Vector3 p, float spd) { moveTo = p; moving = true; speed = spd; }

    bool Has(string st) => anim && anim.runtimeAnimatorController && anim.HasState(0, Animator.StringToHash(st));

    void Update()
    {
        if (diagT > 0) { diagT -= Time.deltaTime; if (diagT <= 0) { var r = GetComponentInChildren<SkinnedMeshRenderer>(); Debug.Log($"NPC_DIAG {id} root={transform.position.ToString("F1")} body={(anim ? anim.bodyPosition.ToString("F1") : "-")} rend={(r ? r.bounds.center.ToString("F1") + " vis=" + r.isVisible + " en=" + r.enabled : "none")} active={gameObject.activeInHierarchy}"); } }
        if (down) return;
        float dt = Time.deltaTime, sp = 0;
        if (moving)
        {
            var d = moveTo - transform.position; d.y = 0;
            if (d.magnitude < 0.3f) moving = false;
            else
            {
                var step = d.normalized * Mathf.Min(d.magnitude, speed * dt);
                var p = transform.position + step; p.y = Foe.GroundY(p, p.y);
                transform.position = p; sp = speed;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), 1 - Mathf.Exp(-8 * dt));
            }
        }
        else
        {
            // 가까우면 플레이어 쪽으로 몸을 돌림(대화 중엔 더 빨리)
            var P = Player.I; float want = baseYaw;
            if (P)
            {
                var to = P.transform.position - transform.position; to.y = 0;
                if (to.magnitude < lookRange && to.sqrMagnitude > 0.01f) want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }
            float k = Director.I && Director.I.Talking ? 6f : 2.5f;
            transform.rotation = Quaternion.Euler(0, Mathf.LerpAngle(transform.eulerAngles.y, want, 1 - Mathf.Exp(-k * dt)), 0);
        }
        if (waveT > 0) { waveT -= dt; if (waveT <= 0 && Has("Loco")) anim.CrossFadeInFixedTime("Loco", 0.3f); }
        if (anim) anim.SetFloat("Speed", sp, 0.15f, dt);
    }
}
