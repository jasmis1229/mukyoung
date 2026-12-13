using System.Collections.Generic;
using UnityEngine;

// 이펙트 모음: 입자, 결정 가시, 퍼지는 고리, 바닥 경고, 피해 숫자, 화면 흔들림·번쩍임·히트스톱.
// 색 규칙(아트 바이블): 붉은 = 침식·적, 청록 = 묵영·우리 편.
public class FX : MonoBehaviour
{
    public static FX I;
    public static readonly Color Teal = new Color(0.30f, 0.95f, 0.86f);
    public static readonly Color Crimson = new Color(1f, 0.18f, 0.28f);
    public static readonly Color Ink = new Color(0.02f, 0.02f, 0.03f, 0.85f);
    public static readonly Color Ash = new Color(0.45f, 0.43f, 0.46f, 0.7f);
    public static readonly Color Warm = new Color(1f, 0.85f, 0.55f);

    Material addMat, alphaMat, spikeMat;
    ParticleSystem psAdd, psAlpha, psUn;
    public static float slowScale = 1f;   // v0.7e 필살기 클로즈업 동안 시간 느리게
    public static void Slow(float s) { slowScale = s; if (!Game.Paused) Time.timeScale = s; }
    Mesh octa, ringMesh, quad, quadXY;
    Texture2D soft;

    class Timed { public Transform t; public float time, life, delay, h, grow; public Material m; public int kind; public Color c; }
    readonly List<Timed> items = new List<Timed>();
    public class Tele { public Transform root, fill; public float t, d, len; public bool rect; }
    readonly List<Tele> teles = new List<Tele>();
    public IReadOnlyList<Tele> Teles => teles;

    public struct Dmg { public Vector3 p; public string s; public float t; public Color c; public float size; }
    public readonly List<Dmg> dmgs = new List<Dmg>();

    public float flash; public Color flashColor = Color.white;
    float hitstop;

    void Awake()
    {
        I = this;
        var baseAdd = Resources.Load<Material>("Muk/FX_Add");
        var baseAlpha = Resources.Load<Material>("Muk/FX_Alpha");
        spikeMat = Resources.Load<Material>("Muk/Toon_Spike");
        soft = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)) / 32f;
            float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
            soft.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        soft.Apply();
        addMat = new Material(baseAdd); addMat.SetTexture("_BaseMap", soft);
        alphaMat = new Material(baseAlpha); alphaMat.SetTexture("_BaseMap", soft);
        psAdd = MakePS("FX_Glow", addMat);
        psAlpha = MakePS("FX_Smoke", alphaMat);
        psUn = MakePS("FX_GlowUnscaled", addMat); { var mm = psUn.main; mm.useUnscaledTime = true; var lv = psUn.limitVelocityOverLifetime; lv.enabled = false; }
        slowScale = 1f;
        octa = MakeOcta(); ringMesh = MakeRing(0.92f, 1f, 64); quad = MakeQuad();
    }

    ParticleSystem MakePS(string n, Material m)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = false; main.playOnAwake = false; main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0; main.gravityModifier = 0;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0.1f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
        col.color = g;
        var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.dampen = 0.08f; lv.limit = 0.5f;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // ---------- 입자 ----------
    public static void Burst(Vector3 p, int n, float speed, float life, Color c, float size = 0.18f, float up = 0.5f, bool glow = true)
    {
        if (!I) return;
        var ps = glow ? I.psAdd : I.psAlpha;
        var ep = new ParticleSystem.EmitParams();
        for (int k = 0; k < n; k++)
        {
            var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * up + dir.y * (1 - up) * 0.5f;
            ep.position = p + Random.insideUnitSphere * 0.15f;
            ep.velocity = dir * speed * Random.Range(0.35f, 1f);
            ep.startLifetime = life * Random.Range(0.6f, 1.1f);
            ep.startSize = size * Random.Range(0.6f, 1.4f);
            ep.startColor = c;
            ps.Emit(ep, 1);
        }
    }
    // 실제 시간으로 움직이는 빛 알갱이(느린 시간 연출 중): from에서 to로 life초 동안 날아감
    public static void EmitUnscaled(Vector3 from, Vector3 to, float life, Color c, float size = 0.08f)
    {
        if (!I) return;
        I.psUn.Emit(new ParticleSystem.EmitParams { position = from, velocity = (to - from) / life, startLifetime = life, startSize = size, startColor = c }, 1);
    }
    public static void Emit(Vector3 p, Vector3 v, float life, Color c, float size = 0.15f, bool glow = true)
    {
        if (!I) return;
        var ep = new ParticleSystem.EmitParams { position = p, velocity = v, startLifetime = life, startSize = size, startColor = c };
        (glow ? I.psAdd : I.psAlpha).Emit(ep, 1);
    }

    // ---------- 결정 가시 (묵영의 침식 힘: 먹 검정 + 청록 빛) ----------
    public static void Spike(Vector3 p, float h, float life, float delay = 0)
    {
        if (!I) return;
        var go = new GameObject("Spike"); go.transform.SetParent(I.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = I.octa;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = I.spikeMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.position = new Vector3(p.x, -h, p.z);
        go.transform.localScale = new Vector3(0.26f, h, 0.26f);
        go.transform.rotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0, 360f), Random.Range(-14f, 14f));
        I.items.Add(new Timed { t = go.transform, time = -delay, life = life, h = h, kind = 0 });
    }

    // ---------- 바닥에 퍼지는 고리 ----------
    public static void Ring(Vector3 p, Color c, float grow, float dur)
    {
        if (!I) return;
        var go = new GameObject("Ring"); go.transform.SetParent(I.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = I.ringMesh;
        var m = new Material(I.addMat); m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", c * 1.6f);
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.position = new Vector3(p.x, 0.25f, p.z);
        I.items.Add(new Timed { t = go.transform, life = dur, grow = grow, m = m, kind = 1, c = c * 1.6f });
    }

    // ---------- 보스 공격 바닥 경고 (붉은 원·직사각형, 안쪽이 차오르면 맞음) ----------
    public static Tele TeleCircle(Vector3 p, float r, float d)
    {
        var root = new GameObject("TeleCircle").transform; root.SetParent(I.transform, false); root.position = new Vector3(p.x, Game.I ? 0.04f : p.y + 0.08f, p.z);   // v0.9b 오픈월드는 지면 높이
        I.Disc(root, r, new Color(1f, 0.15f, 0.12f, 0.20f), 0);
        var edge = new GameObject("edge"); edge.transform.SetParent(root, false); edge.transform.localPosition = Vector3.up * 0.02f; edge.transform.localScale = Vector3.one * r;
        edge.AddComponent<MeshFilter>().sharedMesh = I.ringMesh; var em = new Material(I.addMat); em.SetTexture("_BaseMap", Texture2D.whiteTexture); em.SetColor("_BaseColor", new Color(2.2f, 0.4f, 0.3f, 1));
        edge.AddComponent<MeshRenderer>().sharedMaterial = em;
        var fill = I.Disc(root, r, new Color(1f, 0.22f, 0.15f, 0.42f), 0.01f); fill.localScale = Vector3.one * 0.01f;
        var t = new Tele { root = root, fill = fill, d = d }; I.teles.Add(t); return t;
    }
    public static Tele TeleRect(Vector3 p, float yaw, float len, float w, float d)
    {
        var root = new GameObject("TeleRect").transform; root.SetParent(I.transform, false); root.position = new Vector3(p.x, Game.I ? 0.04f : p.y + 0.08f, p.z); root.rotation = Quaternion.Euler(0, yaw, 0);
        var back = I.QuadObj(root, new Color(1f, 0.15f, 0.12f, 0.22f)); back.localScale = new Vector3(w, 1, len); back.localPosition = new Vector3(0, 0, len / 2);
        var fill = I.QuadObj(root, new Color(1f, 0.22f, 0.15f, 0.45f)); fill.localScale = new Vector3(w, 1, 0.01f); fill.localPosition = new Vector3(0, 0.01f, 0);
        var t = new Tele { root = root, fill = fill, d = d, rect = true, len = len }; I.teles.Add(t); return t;
    }
    public static void ClearTeles() { if (!I) return; foreach (var t in I.teles) if (t.root) Destroy(t.root.gameObject); I.teles.Clear(); }

    Transform Disc(Transform parent, float r, Color c, float y)
    {
        var go = new GameObject("disc"); go.transform.SetParent(parent, false); go.transform.localPosition = Vector3.up * y;
        go.AddComponent<MeshFilter>().sharedMesh = MakeDisc(); var m = new Material(alphaMat); m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", c);
        go.AddComponent<MeshRenderer>().sharedMaterial = m; go.transform.localScale = Vector3.one * r; return go.transform;
    }
    Transform QuadObj(Transform parent, Color c)
    {
        var go = new GameObject("quad"); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = quad; var m = new Material(alphaMat); m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", c);
        go.AddComponent<MeshRenderer>().sharedMaterial = m; return go.transform;
    }

    // v0.9b: 빛나는 덩어리(도깨비불 심지·불덩이) — 가산 재질 팔면체
    // soft = true: 부드러운 원 텍스처를 붙인 세로 사각형(카메라를 보게 돌려서 씀 — 불꽃·빛무리). false: 딱딱한 팔면체
    public static Transform GlowBall(Transform parent, Color c, float size, bool soft = false)
    {
        var go = new GameObject("glow"); go.transform.SetParent(parent, false); go.transform.localScale = Vector3.one * size;
        if (soft && I.quadXY == null)
        {
            I.quadXY = new Mesh { name = "quadXY" };
            I.quadXY.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            I.quadXY.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            I.quadXY.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };   // 양면
            I.quadXY.RecalculateBounds();
        }
        go.AddComponent<MeshFilter>().sharedMesh = soft ? I.quadXY : Octa;
        var m = new Material(I.addMat); if (!soft) m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", c);
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // ---------- 피해 숫자 ----------
    public static void DmgNum(Vector3 p, float v, Color c, float size = 1f)
    {
        if (!I) return;
        I.dmgs.Add(new Dmg { p = p + Random.insideUnitSphere * 0.3f, s = Mathf.RoundToInt(v).ToString(), t = 0, c = c, size = size });
    }

    public static void Shake(float a) { if (CamRig.I) CamRig.I.shake = Mathf.Max(CamRig.I.shake, a); }
    public static void Flash(float a, Color? c = null) { if (!I) return; I.flash = Mathf.Max(I.flash, a); I.flashColor = c ?? Color.white; }
    public static void Hitstop(float t) { if (!I) return; I.hitstop = Mathf.Max(I.hitstop, t); }

    void Update()
    {
        float dt = Time.deltaTime;
        // 히트스톱: 아주 짧게 시간을 거의 멈춤(일시정지 중엔 건드리지 않음)
        if (!Game.Paused)
        {
            if (hitstop > 0) { hitstop -= Time.unscaledDeltaTime; Time.timeScale = hitstop > 0 ? 0.06f : slowScale; }
            else if (Time.timeScale != slowScale) Time.timeScale = slowScale;
        }
        flash = Mathf.Max(0, flash - Time.unscaledDeltaTime * 2.2f);

        for (int i = items.Count - 1; i >= 0; i--)
        {
            var it = items[i]; it.time += dt;
            if (!it.t) { items.RemoveAt(i); continue; }
            if (it.kind == 0)
            {
                if (it.time < 0) continue;
                float k = it.time < 0.08f ? it.time / 0.08f : it.time > it.life - 0.25f ? Mathf.Max(0, (it.life - it.time) / 0.25f) : 1f;
                var p = it.t.position; p.y = -it.h + it.h * 1.05f * k; it.t.position = p;
                if (it.time < 0.05f) Emit(new Vector3(p.x, 0.2f, p.z), Vector3.up * 2.5f, 0.4f, Teal, 0.2f);
            }
            else if (it.kind == 1)
            {
                float k = it.time / it.life;
                it.t.localScale = Vector3.one * (1 + k * it.grow);
                var c = it.c; c.a = Mathf.Max(0, 0.8f * (1 - k) * (1 - k)); it.m.SetColor("_BaseColor", c);
            }
            if (it.time >= it.life) { Destroy(it.t.gameObject); if (it.m) Destroy(it.m); items.RemoveAt(i); }
        }
        for (int i = teles.Count - 1; i >= 0; i--)
        {
            var t = teles[i]; t.t += dt; float k = Mathf.Clamp01(t.t / t.d);
            if (!t.root) { teles.RemoveAt(i); continue; }
            if (t.rect) { t.fill.localScale = new Vector3(t.root.GetChild(0).localScale.x, 1, Mathf.Max(0.01f, k * t.len)); t.fill.localPosition = new Vector3(0, 0.01f, t.len * k / 2); }
            else t.fill.localScale = Vector3.one * Mathf.Max(0.01f, k) * t.root.GetChild(0).localScale.x;
            if (t.t >= t.d + 0.05f) { Destroy(t.root.gameObject); teles.RemoveAt(i); }
        }
        for (int i = dmgs.Count - 1; i >= 0; i--) { var d = dmgs[i]; d.t += dt; dmgs[i] = d; if (d.t > 0.9f) dmgs.RemoveAt(i); }
    }

    // ---------- 메시 ----------
    static Mesh MakeOcta()
    {
        var m = new Mesh { name = "octa" };
        var v = new[] { Vector3.up, Vector3.forward * 0.5f, Vector3.right * 0.5f, Vector3.back * 0.5f, Vector3.left * 0.5f, Vector3.down };
        var tri = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4 };
        // 면마다 정점을 따로 둬서 각진 결정처럼 보이게
        var vv = new Vector3[tri.Length]; var tt = new int[tri.Length];
        for (int i = 0; i < tri.Length; i++) { vv[i] = v[tri[i]] * 0.5f + Vector3.up * 0.5f; tt[i] = i; }
        m.vertices = vv; m.triangles = tt; m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
    public static Mesh Octa => I ? I.octa : MakeOcta();
    static Mesh MakeRing(float r0, float r1, int n)
    {
        var m = new Mesh { name = "ring" }; var v = new Vector3[n * 2]; var uv = new Vector2[n * 2]; var t = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2 / n; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            v[i * 2] = d * r0; v[i * 2 + 1] = d * r1; uv[i * 2] = new Vector2(0.5f, 0.5f); uv[i * 2 + 1] = new Vector2(0.5f, 0.5f);
            int j = (i + 1) % n; t[i * 6] = i * 2; t[i * 6 + 1] = j * 2; t[i * 6 + 2] = i * 2 + 1; t[i * 6 + 3] = i * 2 + 1; t[i * 6 + 4] = j * 2; t[i * 6 + 5] = j * 2 + 1;
        }
        m.vertices = v; m.uv = uv; m.triangles = t; m.RecalculateNormals(); return m;
    }
    static Mesh disc;
    static Mesh MakeDisc()
    {
        if (disc) return disc; int n = 48; disc = new Mesh { name = "disc" };
        var v = new Vector3[n + 1]; var uv = new Vector2[n + 1]; var t = new int[n * 3];
        v[0] = Vector3.zero; uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; v[i + 1] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); uv[i + 1] = new Vector2(0.5f, 0.5f); t[i * 3] = 0; t[i * 3 + 1] = (i + 1) % n + 1; t[i * 3 + 2] = i + 1; }
        disc.vertices = v; disc.uv = uv; disc.triangles = t; disc.RecalculateNormals(); return disc;
    }
    static Mesh MakeQuad()
    {
        var m = new Mesh { name = "q" };
        m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
        m.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }; m.triangles = new[] { 0, 2, 1, 0, 3, 2 }; m.RecalculateNormals(); return m;
    }
}
