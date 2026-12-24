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

    Vector3 pivot; float curDist, lift;   // lift: 등 뒤가 막혔을 때 카메라를 위로 들어 넘겨 보는 추가 각도(v0.9g)
    Camera cam;
    // v0.9g 진단: 카메라가 충돌체 속에 들어간 프레임 수(봇 로그로 개선 확인). -camold = 예전 방식(비교용)
    public static int insideFrames, frameCount; static float logT; static bool old;
    int mask, crystalMask; readonly Collider[] buf = new Collider[16];

    void Awake() { I = this; cam = GetComponent<Camera>(); mask = LayerMask.GetMask("Default"); crystalMask = 1 << 2; curDist = dist; old = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-camold") >= 0; }
    float Clear(float pt, float wd, float minD)
    {
        var b = Quaternion.Euler(pt, yaw, 0) * Vector3.back;
        return Physics.SphereCast(pivot, 0.25f, b, out var h, wd, mask, QueryTriggerInteraction.Ignore) ? Mathf.Max(minD, h.distance - 0.1f) : wd;
    }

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

        // v0.9g: 등 뒤가 컨테이너·벽으로 막혀 1.6m도 안 나오면, 위로 20·35·50° 들어 넘겨 보는 자리를 찾음(머리 속·벽 속에 끼지 않게)
        float wantLift = 0;
        if (!old && !focus.HasValue && Clear(pitch, wd, 0.3f) < Mathf.Min(1.6f, wd * 0.5f))
            foreach (float l in new[] { 20f, 35f, 50f }) { float pp = Mathf.Min(pitch + l, 80f); if (Clear(pp, wd, 0.3f) >= Mathf.Min(2.6f, wd * 0.6f)) { wantLift = pp - pitch; break; } }
        lift = Mathf.Lerp(lift, wantLift, 1 - Mathf.Exp(-(wantLift > lift ? 8f : 2.5f) * dt));
        var rot = Quaternion.Euler(pitch + lift, yaw, 0);
        Vector3 back = rot * Vector3.back;
        // 벽에 막히면 당겨옴. 예전엔 최소 0.8m로 붙잡아 벽에 등을 대면 카메라가 벽 속에 들어갔음 → 0.3m까지
        float allowed = wd;
        if (Physics.SphereCast(pivot, 0.25f, back, out var hit, wd, mask, QueryTriggerInteraction.Ignore)) allowed = Mathf.Max(old ? 0.8f : 0.3f, hit.distance - 0.1f);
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
        // v0.9g: 그래도 충돌체 속이면(구체 캐스트는 시작점이 이미 겹친 물체를 못 봄) 조금씩 앞으로 당김
        if (!old) for (int k = 0; k < 6 && curDist > 0.3f && Physics.CheckSphere(pos, 0.12f, mask, QueryTriggerInteraction.Ignore); k++) { curDist = Mathf.Max(0.3f, curDist - 0.35f); pos = pivot + back * curDist; }
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pivot - pos, Vector3.up));
        frameCount++; if (Physics.CheckSphere(pos, 0.06f, mask, QueryTriggerInteraction.Ignore)) insideFrames++;
        if (Time.unscaledTime - logT > 30f) { logT = Time.unscaledTime; Debug.Log($"CAM_STAT inside={insideFrames}/{frameCount} lift={lift:F0} dist={curDist:F1}{(old ? " old" : "")}"); }
    }

    // 카메라 기준 앞/오른쪽(수평)
    public Vector3 Forward { get { var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; return f; } }
    public Vector3 Right { get { return Quaternion.Euler(0, yaw, 0) * Vector3.right; } }
}
