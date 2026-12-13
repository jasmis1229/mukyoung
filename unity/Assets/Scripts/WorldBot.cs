using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// v0.8b: 오픈월드 순회 검사 봇 (-worldtour -shotdir <폴더>).
// 키 입력과 같은 경로(GameInput 덮어쓰기)로 구역을 차례로 달려서 지나감 → 칸 불러오기·FPS·끊김·막힘·물에 빠짐을 기록.
// 시작할 때 지역 전체를 위에서 찍은 지도(map_top.png)와 비스듬한 전경(map_oblique.png)을 남김.
public class WorldBot : MonoBehaviour
{
    bool on; string dir = "."; readonly List<string> log = new List<string>();
    float total, legT, stuckT, statT, frames, frameSum, worstFrame; int idx, shotN;
    Vector3 stuckPos; bool mapDone; int sideSgn = 1; float sideT;

    void Start()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "-worldtour") on = true;
            if (a[i] == "-shotdir" && i + 1 < a.Length) dir = a[i + 1];
        }
        if (!on) { enabled = false; return; }
        Directory.CreateDirectory(dir);
        GameInput.overrideOn = true;
        Log("WB_START");
    }

    void Log(string s) { string l = $"{total:F1} {s}"; log.Add(l); Debug.Log(l); File.WriteAllLines(Path.Combine(dir, "worldtour.txt"), log); }
    void Shot(string n) { shotN++; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{shotN:00}_{n}.png")); }

    void Update()
    {
        float dt = Time.unscaledDeltaTime; total += dt;
        frames++; frameSum += dt; worstFrame = Mathf.Max(worstFrame, dt);
        var w = WorldDirector.WI; var p = Player.I; var rs = RegionStreamer.I;
        if (total > 900) { Log("WB_TIMEOUT"); Application.Quit(); return; }
        if (!w || !p || !w.Ready) return;
        if (!mapDone) { mapDone = true; StartCoroutine(MapShots(w)); return; }
        if (busy) return;

        statT += dt;
        if (statT > 5f)
        {
            Log($"WB_STAT pos={p.transform.position.ToString("F0")} fps={frames / frameSum:F0} worst={worstFrame * 1000:F0}ms tiles={rs.InCount}+{rs.LoadingCount} loads={rs.loadsDone} lastLoad={rs.lastLoadMs:F0}ms");
            statT = 0; frames = 0; frameSum = 0; worstFrame = 0;
        }

        if (idx >= w.tourPoints.Length) { Log($"WB_DONE legs={idx} time={total:F0}s deaths={w.deaths}"); StartCoroutine(QuitLater()); enabled = false; return; }
        var tgt = w.tourPoints[idx]; var pos = p.transform.position;
        var d = tgt - pos; d.y = 0;
        legT += dt;
        float reach = w.tourNames[idx].StartsWith("bridge") ? 1.8f : 5f;   // 다리 끝은 축에 정확히 맞춰야 옆으로 떨어지지 않음
        if (d.magnitude < reach)
        {
            Log($"WB_REACH {w.tourNames[idx]} in {legT:F0}s at {pos.ToString("F0")}");
            StartCoroutine(PoiShot(w.tourNames[idx])); idx++; legT = 0; return;
        }
        // 이동(카메라 기준 입력)
        var cam = CamRig.I; var dn = d.normalized;
        if (sideT > 0) { sideT -= dt; dn = (Vector3.Cross(Vector3.up, dn) * sideSgn * 0.9f + dn * 0.35f).normalized; }
        GameInput.oMove = new Vector2(Vector3.Dot(dn, cam.Right), Vector3.Dot(dn, cam.Forward));
        GameInput.oRun = true;
        float want = Mathf.Atan2(dn.x, dn.z) * Mathf.Rad2Deg;
        GameInput.oLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(cam.yaw, want) * 0.6f, -20, 20), 0);
        // 막힘: 4초에 1m도 못 가면 옆으로 비켜 걷기, 그래도 20초 넘게 같은 구간이면 기록하고 다음 지점으로 순간이동
        stuckT += dt;
        if (stuckT > 4f) { if ((pos - stuckPos).magnitude < 1f) { sideT = 1.5f; sideSgn = -sideSgn; Log($"WB_BLOCKED near {pos.ToString("F0")} → {w.tourNames[idx]}"); } stuckT = 0; stuckPos = pos; }
        if (legT > 150f)
        {
            Log($"WB_STUCK leg={w.tourNames[idx]} at {pos.ToString("F0")} — 다음 지점으로 옮김"); Shot("stuck_" + w.tourNames[idx]);
            p.Teleport(tgt + Vector3.up * 1f, p.transform.eulerAngles.y); legT = 0;
        }
    }

    bool busy;
    IEnumerator PoiShot(string n)
    {
        busy = true; GameInput.oMove = Vector2.zero; GameInput.oRun = false; GameInput.oLook = Vector2.zero;
        yield return new WaitForSecondsRealtime(0.6f);
        Shot(n);
        yield return new WaitForSecondsRealtime(0.4f);
        busy = false;
    }

    // 지역 전체 지도(위에서) + 비스듬한 전경: 임시 카메라로 렌더 → PNG
    IEnumerator MapShots(WorldDirector w)
    {
        busy = true;
        yield return new WaitForSecondsRealtime(1.5f);
        var go = new GameObject("MapCam"); var c = go.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.Skybox; c.farClipPlane = 4000; c.nearClipPlane = 1;
        var mid = new Vector3(w.mapMin.x + w.mapSize / 2, 0, w.mapMin.y + w.mapSize / 2);
        bool fog = RenderSettings.fog; RenderSettings.fog = false;   // 안개를 끄고 찍어야 지도가 뿌옇지 않음
        // 1) 위에서(정사영)
        c.orthographic = true; c.orthographicSize = w.mapSize / 2 * 1.02f;
        go.transform.position = mid + Vector3.up * 1500; go.transform.rotation = Quaternion.Euler(90, 0, 0);
        Render(c, 1600, 1600, "map_top.png");
        // 2) 남서쪽 하늘에서 북동쪽을 비스듬히
        c.orthographic = false; c.fieldOfView = 50;
        go.transform.position = mid + new Vector3(-900, 650, -1100); go.transform.LookAt(mid + new Vector3(0, -50, 100));
        Render(c, 1920, 1080, "map_oblique.png");
        RenderSettings.fog = fog; Destroy(go);
        Log("WB_MAP saved");
        busy = false;
    }
    void Render(Camera c, int wpx, int hpx, string file)
    {
        var rt = new RenderTexture(wpx, hpx, 24, RenderTextureFormat.ARGB32); c.targetTexture = rt; c.Render();
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(wpx, hpx, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, wpx, hpx), 0, 0); tex.Apply();
        RenderTexture.active = prev; c.targetTexture = null;
        File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToPNG()); Destroy(tex); rt.Release();
    }

    IEnumerator QuitLater() { yield return new WaitForSecondsRealtime(2f); Application.Quit(); }
}
