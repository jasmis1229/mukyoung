using System.Collections;
using System.IO;
using UnityEngine;

// v0.10b 풍경 사진(-viewshot <폴더>): 정해 둔 자리에 주인공을 세우고 카메라 방향을 돌려 찍는다.
// 목표 그림(concept/v10_targets)과 같은 눈높이로 견주려는 검사 — 진행 검사가 아님(적 없음 -nofoes와 함께 씀).
public class ViewShot : MonoBehaviour
{
    string dir = "viewshot";
    // x, z, 카메라 yaw, pitch, 이름
    static readonly (float x, float z, float yaw, float pitch, string n)[] Spots = {
        (-142, -92, 203, 8, "st1_south"),   // 기지 남문 아래 상가 거리, 항구 쪽을 봄
        (-142, -92, 23, 8, "st1_north"),    // 같은 자리, 기지 쪽
        (-150, -110, 110, 4, "st1_side"),   // 길 건너편 상가 정면
        (-232, -205, 236, 8, "st2_west"),   // 항구로 꺾이는 길
        (-265, 66, 290, 8, "st3_west"),     // 서문 → 마을 길
        (-195, -177, 235, 6, "st2_bus"),    // v0.10c 정류장·버스
        (-164, -104, 282, 6, "roof_tower0"),   // v0.10d 상가 옥상에서 무너진 아파트 쪽(서)
        (-136, -116, 123, 6, "roof_tower1"),   // 동쪽
        (-262, -198, 290, 8, "roof_tower2"),   // 항구 길 북쪽
        (-168, -150, 30, 8, "corner"),      // v0.10d 꺾이는 모퉁이 결정
        (-165, -86, 203, 10, "alley"),
        (-120, 150, 20, 4, "trees_n"),      // v0.12 기지 북쪽 숲(지형 나무·풀)
        (60, 120, 60, 4, "trees_e"),        // v0.12 다리 쪽 들판      // v0.10e 뒷골목(길에서 둘째 줄 사이)
        (-128, -60, 200, 28, "st_high"),    // 기지 남문 앞에서 내려다봄
        (60, 120, 60, 4, "trees_e2"),       // v0.14 같은 자리 다시: 앞 사진과 비교해 바람 흔들림 확인
        (-340, 300, -42, 4, "village"),     // v0.14c 산복도로 언덕 계단(축대·풀밭)
        (-395, 320, -25, 4, "village2"),    // v0.14c 언덕 계단 한가운데(마을 중심을 올려다봄)
        (-470, 300, 20, 4, "village3"),     // v0.14c 언덕 남서쪽 비탈
    };
    IEnumerator Start()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++) if (a[i] == "-viewshot" && i + 1 < a.Length) dir = a[i + 1];
        Directory.CreateDirectory(dir);
        var w = WorldDirector.WI;
        while (!w || !w.Ready) { yield return null; w = WorldDirector.WI; }
        GameInput.overrideOn = true;
        var p = Player.I; var cc = p.GetComponent<CharacterController>(); var cr = CamRig.I;
        int k = 0;
        foreach (var s in Spots)
        {
            cc.enabled = false; p.transform.position = new Vector3(s.x, 60, s.z); cc.enabled = true;
            for (float t = 0; t < 10f && (RegionStreamer.I == null || RegionStreamer.I.LoadingCount > 0 || t < 3f); t += Time.deltaTime) { cr.yaw = s.yaw; cr.pitch = s.pitch; yield return null; }
            if (Physics.Raycast(new Vector3(s.x, 200, s.z), Vector3.down, out var hit, 400f)) { cc.enabled = false; p.transform.position = hit.point + Vector3.up * 0.1f; cc.enabled = true; }
            p.transform.rotation = Quaternion.Euler(0, s.yaw, 0);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { cr.yaw = s.yaw; cr.pitch = s.pitch; yield return null; }
            Debug.Log($"VIEWSHOT {s.n} pos={p.transform.position.ToString("F1")} cam={cr.transform.position.ToString("F1")} fps={1f / Mathf.Max(Time.smoothDeltaTime, 1e-4f):F0}");
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{k++:00}_{s.n}.png"));
            yield return null; yield return null;
        }
        Debug.Log("VIEWSHOT_DONE");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }
}
