using UnityEngine;

// 3인칭 카메라: 마우스로 돌리고, 연출 때는 Game이 초점·거리·방향을 지정한다.
// 골목 벽을 뚫지 않게 구체 캐스트로 거리를 줄인다.
public class CamRig : MonoBehaviour
{
    public static CamRig I;
    public Transform target;
    public float yaw, pitch = 18f, dist = 6.5f, zoom = 1f;
    public float sensitivity = 0.11f;
    public float pivotH = 1.45f;     // 바라보는 높이(보스전에선 높여서 5.5m 오니가 화면에 들어오게)
    public float shake;

    // 연출용
    public Vector3? focus;           // 플레이어 대신 바라볼 점
    public float? wantDist;          // 원하는 거리
    public float? wantYaw;           // 원하는 방향(도)
    public float? wantPitch;
    public float minPitch = -10f, maxPitch = 62f;

    // v0.7e 필살기 클로즈업: 켜져 있으면 카메라를 이 자리·방향에 바로 둔다(벽 검사 없음)
    bool cine; Vector3 cinePos, cineLook; float cineFov, baseFov;
    public void Cine(Vector3 pos, Vector3 look, float fov) { if (!cine) baseFov = cam.fieldOfView; cine = true; cinePos = pos; cineLook = look; cineFov = fov; }
    public void EndCine() { if (cine) cam.fieldOfView = baseFov; cine = false; }
    public bool InCine => cine;

    Vector3 pivot; float curDist;
    Camera cam;
    int mask, crystalMask; readonly Collider[] buf = new Collider[16];

    void Awake() { I = this; cam = GetComponent<Camera>(); mask = LayerMask.GetMask("Default"); crystalMask = 1 << 2; curDist = dist; }

    public void SnapBehind(float yawDeg) { yaw = yawDeg; if (target) pivot = target.position + Vector3.up * pivotH; }

    void LateUpdate()
    {
        if (!target) return;
        if (cine)
        {
            var p = cinePos; if (shake > 0) { p += Random.insideUnitSphere * shake * 0.12f; shake = Mathf.Max(0, shake - Time.unscaledDeltaTime * 2.4f); }
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(cineLook - p, Vector3.up)); cam.fieldOfView = cineFov;
            pivot = target.position + Vector3.up * pivotH; return;
        }
        float dt = Time.unscaledDeltaTime;
        if (!Director.Paused)
        {
            var d = GameInput.Look();
            if (Director.I == null || Director.I.ControlEnabled || Director.I.FreeLook)
            {
                yaw += d.x * sensitivity;
                pitch = Mathf.Clamp(pitch - d.y * sensitivity, minPitch, maxPitch);
            }
            zoom = Mathf.Clamp(zoom - GameInput.Zoom() * 0.0012f, 0.6f, 1.5f);
        }
        if (wantYaw.HasValue) yaw = Mathf.LerpAngle(yaw, wantYaw.Value, 1 - Mathf.Exp(-2.5f * dt));
        if (wantPitch.HasValue) pitch = Mathf.LerpAngle(pitch, wantPitch.Value, 1 - Mathf.Exp(-2.5f * dt));

        Vector3 want = focus ?? (target.position + Vector3.up * pivotH);
        pivot = Vector3.Lerp(pivot, want, 1 - Mathf.Exp(-(focus.HasValue ? 3.5f : 12f) * dt));
        float wd = (wantDist ?? dist) * (focus.HasValue ? 1f : zoom);

        var rot = Quaternion.Euler(pitch, yaw, 0);
        Vector3 back = rot * Vector3.back;
        // 벽에 막히면 당겨옴
        float allowed = wd;
        if (Physics.SphereCast(pivot, 0.25f, back, out var hit, wd, mask, QueryTriggerInteraction.Ignore)) allowed = Mathf.Max(0.8f, hit.distance - 0.1f);
        // v0.7g: 침식 결정(레이어 2)은 평소엔 통과(카메라가 덜컥거리지 않게). 단, 카메라가 결정 속에 들어가면 화면이 검게 가려지므로
        // 원하는 자리가 결정과 겹칠 때만 결정 앞까지 당긴다.
        Vector3 cp = pivot + back * allowed;   // 원하는 자리(현재 자리로 하면 당겼다 풀었다 떨림)
        bool inCrystal = false; int nc = Physics.OverlapSphereNonAlloc(cp, 0.35f, buf, crystalMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < nc; i++) if (buf[i].name == "Crystal") { inCrystal = true; break; }   // 레이어 2엔 플레이어·적도 있으므로 이름으로 거름
        if (inCrystal)
        {
            float best = allowed;
            foreach (var h in Physics.SphereCastAll(pivot, 0.3f, back, allowed, crystalMask, QueryTriggerInteraction.Ignore))
                if (h.collider.name == "Crystal" && h.distance > 0f) best = Mathf.Min(best, h.distance - 0.1f);
            allowed = Mathf.Max(0.8f, best);
        }
        curDist = allowed < curDist ? allowed : Mathf.Lerp(curDist, allowed, 1 - Mathf.Exp(-3f * dt));
        Vector3 pos = pivot + back * curDist;
        if (pos.y < 0.3f) pos.y = 0.3f;
        if (shake > 0)
        {
            pos += Random.insideUnitSphere * shake * 0.35f;
            shake = Mathf.Max(0, shake - dt * 2.4f);
        }
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pivot - pos, Vector3.up));
    }

    // 카메라 기준 앞/오른쪽(수평)
    public Vector3 Forward { get { var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; return f; } }
    public Vector3 Right { get { return Quaternion.Euler(0, yaw, 0) * Vector3.right; } }
}
