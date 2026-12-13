using System.Collections.Generic;
using UnityEngine;

// 적 공통: 체력, 맞을 때 번쩍임, 목록.
public abstract class Foe : MonoBehaviour
{
    public static readonly List<Foe> All = new List<Foe>();
    public float hp, max, radius = 0.6f;
    public bool dead;
    public bool IsBoss;
    protected Renderer[] rends; MaterialPropertyBlock mpb; float flashT;
    static readonly int FlashId = Shader.PropertyToID("_FlashColor");

    public Vector3 Pos => transform.position;

    protected virtual void Awake() { rends = GetComponentsInChildren<Renderer>(); mpb = new MaterialPropertyBlock(); }
    protected virtual void OnEnable() { All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    public virtual void Hit(float dmg, Vector3 from, float kb)
    {
        if (dead) return;
        hp -= dmg; flashT = IsBoss ? 0.07f : 0.1f; SetFlash(new Color(0.75f, 1f, 0.95f, IsBoss ? 0.12f : 0.45f));   // 보스는 계속 맞으므로 약하게(전부 흰 실루엣이 되던 문제)
        bool poss = Player.I && Player.I.Possessed;
        FX.DmgNum(Pos + Vector3.up * (IsBoss ? 5.8f : 1.2f), dmg, dmg >= 60 ? new Color(1f, 0.85f, 0.3f) : (poss ? new Color(0.7f, 1f, 0.95f) : Color.white), dmg >= 60 ? 1.6f : 1f);
        FX.Burst(Pos + Vector3.up * (IsBoss ? 3f : 0.8f), 14, 4.5f, 0.4f, poss ? FX.Teal : Color.white, 0.16f);
        Sfx.Play(poss ? (dmg >= 60 ? "hit_heavy" : "hit") : "punch", poss ? 0.9f : 0.7f);
        FX.Hitstop(poss ? 0.06f : 0.02f); FX.Shake(poss ? 0.2f : 0.06f);
        if (poss && Player.I) Player.I.AddGauge(IsBoss ? 3 : 5);
        OnHit(from, kb);
        if (hp <= 0) { dead = true; OnDie(); }
    }
    protected abstract void OnHit(Vector3 from, float kb);
    protected abstract void OnDie();

    void SetFlash(Color c) { if (rends == null) return; foreach (var r in rends) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetColor(FlashId, c); r.SetPropertyBlock(mpb); } }

    protected virtual void Update()
    {
        if (flashT > 0) { flashT -= Time.deltaTime; if (flashT <= 0) SetFlash(new Color(0, 0, 0, 0)); }
    }

    // 프롤로그: 골목 안에 묶어 둠(높이 0). v0.9b 오픈월드: 지형 높이를 따라감
    protected static Vector3 Clamp(Vector3 p)
    {
        if (Game.I) { p.x = Mathf.Clamp(p.x, -6.2f, 6.2f); p.y = 0; return p; }
        p.y = GroundY(p, p.y); return p;
    }
    public static float GroundY(Vector3 p, float fallback)
    {
        foreach (var t in Terrain.activeTerrains)
        {
            var o = t.GetPosition(); var s = t.terrainData.size;
            if (p.x >= o.x && p.z >= o.z && p.x <= o.x + s.x && p.z <= o.z + s.z) return t.SampleHeight(p) + o.y;
        }
        return fallback;
    }
    // v0.9b: 오픈월드 무리 — 다가오기 전엔 제자리(aggro=false), 무리 이름(처치 판정)
    public string pack; public bool aggro = true; public Vector3 home;
    public virtual void SetAggro(bool on) { aggro = on; }

    public static Foe Nearest(Vector3 p, float range)
    {
        Foe best = null; float bd = range;
        foreach (var f in All) { if (f.dead) continue; float d = Vector3.Distance(Flat(f.Pos), Flat(p)) - f.radius; if (d < bd) { bd = d; best = f; } }
        return best;
    }
    public static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    public static int AliveCount(bool bossToo = false) { int n = 0; foreach (var f in All) if (!f.dead && (bossToo || !f.IsBoss)) n++; return n; }
}
