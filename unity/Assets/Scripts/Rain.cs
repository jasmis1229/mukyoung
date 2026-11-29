using UnityEngine;

// 카메라를 따라다니는 비. 세로로 늘인 입자.
public class Rain : MonoBehaviour
{
    void Start()
    {
        var go = new GameObject("Rain"); go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(0, 6, 6);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.startLifetime = 0.9f; main.startSpeed = 16f; main.startSize = 0.03f; main.maxParticles = 3000;
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(0.75f, 0.82f, 1f, 0.35f);
        var em = ps.emission; em.rateOverTime = 2200;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26, 0.5f, 26);
        go.transform.rotation = Quaternion.identity;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1.5f); vel.y = new ParticleSystem.MinMaxCurve(-16f); vel.z = new ParticleSystem.MinMaxCurve(0.5f);
        main.startSpeed = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.5f;
        var m = new Material(Resources.Load<Material>("Muk/Rain"));
        r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    ParticleSystem ps;
    void LateUpdate()
    {
        if (!ps) ps = GetComponentInChildren<ParticleSystem>();
        var g = Game.I; var p = Player.I;
        bool indoor = g && (g.phase == Game.Ph.Title || (p && p.transform.position.z > 6.3f && Mathf.Abs(p.transform.position.x) < 5.6f));
        var em = ps.emission; em.rateOverTime = indoor ? 0 : 2200;
        // 회전은 따라가지 않고 위치만 (비는 항상 아래로)
        var c = transform.GetChild(0);
        if (c) c.rotation = Quaternion.identity;
    }
}
