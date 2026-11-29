using System.Collections.Generic;
using UnityEngine;

// v0.7e R 필살기 '묵영파(墨影波)': 짧은 클로즈업(시간 느리게) → 두 손 모아 충전 → 앞으로 내밀며 굵은 광선.
// 광선 구성은 Harry Alisavakis의 'Anime Laser Beam' 분석(80.lv)을 따름: 겹친 원통 3겹(흰 심지·청록 겉·먹 소용돌이)
// + 흐르는 노이즈 + 정점 흔들림, 충전 구슬(커졌다 → 확 줄었다 → 발사 때 다시), 바닥 먼지 고리, 빛 세기가 광선 굵기를 따라감, 화면 흔들림.

// 팔 자세: 애니메이션이 끝난 뒤 두 팔을 2관절 IK로 덮어씀(충전 = 오른쪽 허리 옆에 두 손, 발사 = 앞으로 쭉)
[DefaultExecutionOrder(105)]
public class ArmAim : MonoBehaviour
{
    public float weight;          // 0이면 아무것도 안 함
    public float fire;            // 0 = 충전 자세, 1 = 발사 자세
    Animator a; Transform chest, lu, ll, lh, ru, rl, rh;

    void Awake()
    {
        a = GetComponent<Animator>();
        if (!a || !a.isHuman) { enabled = false; return; }
        chest = a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest) ?? a.GetBoneTransform(HumanBodyBones.Spine);
        lu = a.GetBoneTransform(HumanBodyBones.LeftUpperArm); ll = a.GetBoneTransform(HumanBodyBones.LeftLowerArm); lh = a.GetBoneTransform(HumanBodyBones.LeftHand);
        ru = a.GetBoneTransform(HumanBodyBones.RightUpperArm); rl = a.GetBoneTransform(HumanBodyBones.RightLowerArm); rh = a.GetBoneTransform(HumanBodyBones.RightHand);
    }

    public Vector3 HandsCenter => lh && rh ? (lh.position + rh.position) * 0.5f : transform.position + Vector3.up;

    void LateUpdate()
    {
        if (weight <= 0.001f || !chest) return;
        var root = transform.root; Vector3 f = root.forward, r = root.right, u = Vector3.up;
        float s = Vector3.Distance(lu.position, ru.position);                 // 어깨 폭으로 크기 맞춤
        Vector3 c = chest.position;
        // 충전: 오른쪽 허리 옆(살짝 뒤)에 손을 위아래로 겹침 / 발사: 가슴 앞으로 쭉, 손바닥 붙임
        Vector3 chargeC = c + r * s * 0.75f - u * s * 0.55f - f * s * 0.05f;
        Vector3 fireC = c + f * s * 1.55f - u * s * 0.08f;
        Vector3 tc = Vector3.Lerp(chargeC, fireC, fire);
        float gap = Mathf.Lerp(0.16f, 0.09f, fire) * s;
        Vector3 tl = tc + (fire > 0.5f ? -r * gap : u * gap), tr = tc + (fire > 0.5f ? r * gap : -u * gap);
        Vector3 poleL = Vector3.Lerp(-f * 0.6f - u * 0.4f + r * 0.2f, -u - r * 0.6f, fire);
        Vector3 poleR = Vector3.Lerp(-f * 0.4f - u * 0.6f + r * 0.6f, -u + r * 0.6f, fire);
        Solve(lu, ll, lh, tl, poleL); Solve(ru, rl, rh, tr, poleR);
    }

    void Solve(Transform up, Transform lo, Transform hand, Vector3 target, Vector3 pole)
    {
        Quaternion u0 = up.rotation, l0 = lo.rotation;
        float la = Vector3.Distance(up.position, lo.position), lb = Vector3.Distance(lo.position, hand.position);
        Vector3 to = target - up.position; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(la - lb) + 1e-3f, (la + lb) * 0.999f);
        Vector3 dir = to.normalized;
        float cosA = (la * la + d * d - lb * lb) / (2 * la * d);
        Vector3 side = Vector3.ProjectOnPlane(pole, dir); if (side.sqrMagnitude < 1e-6f) side = Vector3.ProjectOnPlane(Vector3.down, dir);
        side.Normalize();
        Vector3 elbow = up.position + dir * (cosA * la) + side * (Mathf.Sqrt(Mathf.Max(0, 1 - cosA * cosA)) * la);
        up.rotation = Quaternion.FromToRotation(lo.position - up.position, elbow - up.position) * up.rotation;
        lo.rotation = Quaternion.FromToRotation(hand.position - lo.position, up.position + dir * d - lo.position) * lo.rotation;
        up.rotation = Quaternion.Slerp(u0, up.rotation, weight);
        lo.rotation = Quaternion.Slerp(l0, lo.rotation, weight);
    }
}

public static class BeamFX
{
    static Texture2D noise; static Mesh tube; static Material baseMat;

    public static Texture2D Noise()
    {
        if (noise) return noise;
        int N = 128; noise = new Texture2D(N, N, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Repeat, name = "beamNoise" };
        var px = new Color[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float v = 0, amp = 0.5f, fr = 4;
            for (int o = 0; o < 4; o++) { v += amp * TileNoise(x / (float)N * fr, y / (float)N * fr, (int)fr); amp *= 0.5f; fr *= 2; }
            px[y * N + x] = new Color(v, v, v, 1);
        }
        noise.SetPixels(px); noise.Apply(); return noise;
    }
    // 이어지는(타일) 값 노이즈
    static float TileNoise(float x, float y, int per)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float xf = x - xi, yf = y - yi;
        float H(int a, int b) { a = ((a % per) + per) % per; b = ((b % per) + per) % per; uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xFFFF) / 65535f; }
        float sx = xf * xf * (3 - 2 * xf), sy = yf * yf * (3 - 2 * yf);
        return Mathf.Lerp(Mathf.Lerp(H(xi, yi), H(xi + 1, yi), sx), Mathf.Lerp(H(xi, yi + 1), H(xi + 1, yi + 1), sx), sy);
    }

    // 반지름 1, 길이 1(+Z) 원통, 뚜껑 없음
    public static Mesh Tube()
    {
        if (tube) return tube;
        int S = 32, L = 40; tube = new Mesh { name = "beamTube" };
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= L; j++) for (int i = 0; i <= S; i++)
        {
            float a = i / (float)S * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            v.Add(d + Vector3.forward * (j / (float)L)); n.Add(d); uv.Add(new Vector2(i / (float)S, j / (float)L));
        }
        for (int j = 0; j < L; j++) for (int i = 0; i < S; i++)
        {
            int k = j * (S + 1) + i; t.AddRange(new[] { k, k + S + 1, k + 1, k + 1, k + S + 1, k + S + 2 });
        }
        tube.SetVertices(v); tube.SetNormals(n); tube.SetUVs(0, uv); tube.SetTriangles(t, 0); tube.RecalculateBounds();
        tube.bounds = new Bounds(new Vector3(0, 0, 0.5f), new Vector3(3, 3, 2));
        return tube;
    }

    public static Material Mat(Color edge, Color core, bool add, Vector2 scroll, float disp, float fres)
    {
        if (!baseMat) baseMat = Resources.Load<Material>("Muk/Beam");
        var m = baseMat ? new Material(baseMat) : new Material(Shader.Find("Muk/Beam"));
        m.SetTexture("_NoiseTex", Noise()); m.SetColor("_Color", edge); m.SetColor("_Core", core);
        m.SetVector("_Scroll", scroll); m.SetFloat("_Disp", disp); m.SetFloat("_Fres", fres);
        m.SetFloat("_Src", add ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_Dst", add ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        return m;
    }

    public static Transform Part(string name, Mesh mesh, Material m, Transform parent)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return go.transform;
    }

    static Mesh sphere;
    public static Mesh Sphere()
    {
        if (sphere) return sphere;
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphere = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); return sphere;
    }
}
