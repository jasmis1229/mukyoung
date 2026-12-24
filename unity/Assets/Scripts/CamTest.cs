using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

// v0.9g 카메라 검사(-camtest <폴더>): 항만 컨테이너 옆에 주인공을 세우고(진행 검사가 아니라 카메라만 보는 검사라 자리를 직접 정함)
// 카메라 방향 8개마다 0.7초 뒤 '카메라가 컨테이너 모양 안에 있나'(렌더러 상자 기준)를 기록하고 찍는다. -camold와 비교.
public class CamTest : MonoBehaviour
{
    string dir = "camtest";
    IEnumerator Start()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++) if (a[i] == "-camtest" && i + 1 < a.Length) dir = a[i + 1];
        Directory.CreateDirectory(dir);
        var w = WorldDirector.WI;
        while (!w || !w.Ready) { yield return null; w = WorldDirector.WI; }
        GameInput.overrideOn = true;
        var p = Player.I; var cc = p.GetComponent<CharacterController>(); var cr = CamRig.I;
        Vector2[] spots = { new Vector2(-540, -318), new Vector2(-448, -318), new Vector2(-258, -406) };   // 항만 서쪽 컨테이너 줄, 가운데 줄, 보스 자리 먹이 컨테이너
        int inside = 0, total = 0, shot = 0;
        foreach (var sp in spots)
        {
            cc.enabled = false; p.transform.position = new Vector3(sp.x, 30, sp.y - 6); cc.enabled = true;
            for (float t = 0; t < 8f && (RegionStreamer.I == null || RegionStreamer.I.LoadingCount > 0 || t < 3f); t += Time.deltaTime) yield return null;
            var cont = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => (x.name == "Container" || x.name == "EatContainer") && Vector2.Distance(new Vector2(x.position.x, x.position.z), sp) < 30f)
                .OrderBy(x => Vector2.Distance(new Vector2(x.position.x, x.position.z), sp)).FirstOrDefault();
            if (!cont) { Debug.Log($"CAMTEST no container near {sp}"); continue; }
            var rs = cont.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            // 긴 쪽 면에 등을 대고 섬(면에서 0.45m, 몸 반지름 정도)
            bool longX = b.size.x > b.size.z;
            Vector3 face = longX ? new Vector3(b.center.x, 0, b.min.z - 0.45f) : new Vector3(b.min.x - 0.45f, 0, b.center.z);
            Vector3 outDir = longX ? Vector3.back : Vector3.left;
            cc.enabled = false; p.transform.position = new Vector3(face.x, b.min.y + 0.1f, face.z); p.transform.rotation = Quaternion.LookRotation(outDir); cc.enabled = true;
            for (float t = 0; t < 1f; t += Time.deltaTime) yield return null;
            // 컨테이너만(크레인·창고처럼 속이 빈 큰 물체는 상자 기준으로 보면 늘 '안'이 됨)
            var near = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.bounds.SqrDistance(p.transform.position) < 400f && r.GetComponentsInParent<Transform>().Any(t => t.name == "Container" || t.name == "EatContainer")).ToArray();
            for (int k = 0; k < 8; k++)
            {
                float yaw = Quaternion.LookRotation(outDir).eulerAngles.y + k * 45f;
                cr.yaw = yaw; cr.pitch = 18f;
                for (float t = 0; t < 0.7f; t += Time.deltaTime) { cr.yaw = yaw; yield return null; }
                var cp = cr.transform.position; string inName = "-";
                foreach (var r in near) { var bb = r.bounds; bb.Expand(-0.04f); if (bb.Contains(cp)) { inName = r.name; break; } }
                total++; if (inName != "-") inside++;
                Debug.Log($"CAMTEST spot={sp} yaw={k * 45} cam={cp.ToString("F1")} dist={Vector3.Distance(cp, p.transform.position + Vector3.up * 1.45f):F2} in={inName}");
                if (k % 2 == 0 || inName != "-") ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{shot++:00}_s{System.Array.IndexOf(spots, sp)}_y{k * 45}{(inName != "-" ? "_IN" : "")}.png"));
                yield return null;
            }
        }
        Debug.Log($"CAMTEST_DONE inside={inside}/{total}");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }
}
