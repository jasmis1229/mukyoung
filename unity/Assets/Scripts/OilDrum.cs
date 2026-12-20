using System.Collections.Generic;
using UnityEngine;

// v0.9d 부두 기름통: 한 대 치면 터져 불이 번짐 → 7.5m 안의 불가사리 갑주가 녹음(Bulgasari.Ignite). 22초 뒤 다시 놓임.
// Foe로 만들어 플레이어 공격·자동 조준에 그대로 걸리게 함. aggro=false라 빙의·봇 전투 판정에는 안 잡힘.
public class OilDrum : Foe
{
    public static readonly List<OilDrum> Drums = new List<OilDrum>();
    public Bulgasari boss;
    float respawnT; Renderer[] rs; Collider[] cs;

    protected override void Awake()
    {
        base.Awake(); max = hp = 1; radius = 0.55f; aggro = false;
        rs = GetComponentsInChildren<Renderer>(); cs = GetComponentsInChildren<Collider>();
    }
    protected override void OnEnable() { base.OnEnable(); Drums.Add(this); }
    protected override void OnDisable() { base.OnDisable(); Drums.Remove(this); }
    public bool Ready => !dead;

    public override void Hit(float dmg, Vector3 from, float kb)
    {
        if (dead) return;
        if (boss == null || !boss.Engaged) { FX.Burst(Pos + Vector3.up * 0.8f, 6, 2f, 0.2f, FX.Ash, 0.1f); return; }   // 싸움 전에는 그냥 쇠통
        base.Hit(dmg, from, 0);
    }
    protected override void OnHit(Vector3 from, float kb) { }
    protected override void OnDie()
    {
        var p = Pos + Vector3.up * 0.6f;
        Sfx.Play("slam", 1f, 0.6f); Sfx.Play("roar", 0.4f, 2f); FX.Shake(0.5f); FX.Flash(0.25f, new Color(1f, 0.6f, 0.2f));
        FX.Burst(p, 90, 7f, 0.9f, new Color(1f, 0.55f, 0.12f), 0.3f, 0.8f);
        FX.Burst(p, 40, 3f, 1.6f, new Color(0.15f, 0.12f, 0.1f, 0.8f), 0.45f, 0.9f, false);
        FX.Ring(p, new Color(1f, 0.5f, 0.15f), 7.5f, 0.45f);
        Debug.Log($"DRUM_BOOM at {Pos.ToString("F0")} bossDist={(boss ? Flat(boss.Pos - Pos).magnitude : -1):F1}");
        if (boss) boss.Ignite(Pos);
        foreach (var r in rs) if (r) r.enabled = false;
        foreach (var c in cs) if (c) c.enabled = false;
        respawnT = 22f;
    }
    public void Restore()
    {
        dead = false; hp = max; respawnT = 0;
        foreach (var r in rs) if (r) r.enabled = true;
        foreach (var c in cs) if (c) c.enabled = true;
    }
    protected override void Update()
    {
        base.Update();
        if (dead) { respawnT -= Time.deltaTime; if (respawnT <= 0) { Restore(); FX.Burst(Pos + Vector3.up * 0.6f, 12, 2f, 0.5f, FX.Ash, 0.15f); } }
        else if (boss && boss.Engaged && Random.value < 0.04f) FX.Emit(Pos + Vector3.up * 1.15f, Vector3.up * 0.6f, 0.8f, new Color(1f, 0.6f, 0.2f), 0.08f);   // 기름 냄새 같은 작은 불티 — 눈에 띄게
    }
}
