using UnityEngine;
using UnityEngine.SceneManagement;

// v0.8b: 지역 칸 불러오기 — 플레이어에서 칸(사각형)까지 거리로 덧붙여 불러오고 내림.
// 불러오는 거리 < 내리는 거리(경계에서 왔다 갔다 해도 깜빡이지 않게). 칸이 들어오면 그 자리의 먼 경치 조각을 숨김.
public class RegionStreamer : MonoBehaviour
{
    public static RegionStreamer I;
    public string prefix = "T_Dongnae";
    public int nx = 6, nz = 6; public float tile = 256f; public Vector2 origin = new Vector2(-768, -768);
    public float loadDist = 300f, unloadDist = 420f;
    public GameObject[] farChunks;
    public Transform target;

    enum St { Out, Loading, In, Unloading }
    St[] st; AsyncOperation[] ops; float[] t0;
    public int InCount, LoadingCount; public float lastLoadMs, maxLoadMs; public int loadsDone;

    void Awake() { I = this; st = new St[nx * nz]; ops = new AsyncOperation[nx * nz]; t0 = new float[nx * nz]; }

    public float RectDist(int x, int z, Vector3 p)
    {
        float x0 = origin.x + x * tile, z0 = origin.y + z * tile;
        float dx = Mathf.Max(x0 - p.x, 0, p.x - (x0 + tile)), dz = Mathf.Max(z0 - p.z, 0, p.z - (z0 + tile));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
    public bool TileOf(Vector3 p, out int x, out int z)
    {
        x = Mathf.FloorToInt((p.x - origin.x) / tile); z = Mathf.FloorToInt((p.z - origin.y) / tile);
        return x >= 0 && z >= 0 && x < nx && z < nz;
    }
    public bool IsLoaded(Vector3 p) => TileOf(p, out int x, out int z) && st[z * nx + x] == St.In;

    void Update()
    {
        if (!target) return;
        var p = target.position; int inC = 0, ldC = 0;
        for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int i = z * nx + x; float d = RectDist(x, z, p); string name = $"{prefix}_{x}_{z}";
                if (st[i] == St.Out && d < loadDist)
                {
                    st[i] = St.Loading; t0[i] = Time.realtimeSinceStartup;
                    ops[i] = SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
                    if (ops[i] == null) { Debug.LogError("STREAM_FAIL " + name); st[i] = St.Out; continue; }
                    int ii = i; string nn = name;
                    ops[i].completed += _ =>
                    {
                        st[ii] = St.In; if (farChunks != null && farChunks[ii]) farChunks[ii].SetActive(false);
                        lastLoadMs = (Time.realtimeSinceStartup - t0[ii]) * 1000f; maxLoadMs = Mathf.Max(maxLoadMs, lastLoadMs); loadsDone++;
                        Debug.Log($"STREAM_IN {nn} {lastLoadMs:F0}ms");
                    };
                }
                else if (st[i] == St.In && d > unloadDist)
                {
                    st[i] = St.Unloading; if (farChunks != null && farChunks[i]) farChunks[i].SetActive(true);
                    var op = SceneManager.UnloadSceneAsync(name);
                    int ii = i; string nn = name;
                    if (op == null) st[i] = St.Out; else op.completed += _ => { st[ii] = St.Out; Debug.Log($"STREAM_OUT {nn}"); };
                }
                if (st[i] == St.In) inC++; else if (st[i] == St.Loading) ldC++;
            }
        InCount = inC; LoadingCount = ldC;
    }
}
