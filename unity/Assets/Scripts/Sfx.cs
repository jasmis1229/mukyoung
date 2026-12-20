using System.Collections.Generic;
using UnityEngine;

// 효과음·배경음. v0.7부터 실제 음원(CC0, Assets/Resources/Audio)을 쓴다.
// 이름으로 부른다: Sfx.Play("hit") → hit_1~hit_5 중 하나를 무작위로(같은 소리 연속 방지).
// 음원이 없는 이름(blip, drone)만 코드로 합성한다.
// 배경음은 Game 단계(phase)를 보고 알아서 고른다: 평온(calm) / 추격(chase) / 보스(boss) / 없음.
public class Sfx : MonoBehaviour
{
    public static Sfx I;
    public static string MusicOverride;
    const int SR = 44100;
    readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
    readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
    AudioSource[] pool; int next;
    AudioSource rain, night, siren;
    AudioSource[] mus = new AudioSource[2]; int musCur; string musName = "";
    float padMul = 0.6f, rainVol = 0.35f, sirenVol;

    // 단계별 배경음과 기준 볼륨
    static (string, float) MusicFor(Game.Ph p)
    {
        switch (p)
        {
            case Game.Ph.Title: return ("bgm_calm", 0.55f);
            case Game.Ph.Store: case Game.Ph.Walk: return ("bgm_calm", 0.45f);
            case Game.Ph.Alarm: return ("", 0f);
            case Game.Ph.Chase: case Game.Ph.Shrine: case Game.Ph.Fight1: return ("bgm_chase", 0.6f);
            case Game.Ph.ToBoss: return ("bgm_chase", 0.3f);
            case Game.Ph.BossIntro: case Game.Ph.Boss: return ("bgm_boss", 0.65f);
            default: return ("bgm_calm", 0.5f);
        }
    }

    void Awake()
    {
        I = this;
        pool = new AudioSource[20];
        for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }

        // Resources/Audio 의 이름_번호 를 묶는다
        foreach (var c in Resources.LoadAll<AudioClip>("Audio"))
        {
            string n = c.name; int u = n.LastIndexOf('_');
            if (u > 0 && int.TryParse(n.Substring(u + 1), out _)) n = n.Substring(0, u);
            if (!clips.TryGetValue(n, out var l)) clips[n] = l = new List<AudioClip>();
            l.Add(c);
        }
        int total = 0; foreach (var l in clips.Values) total += l.Count;
        Debug.Log($"SFX_LOADED groups={clips.Count} clips={total}");

        Synth("blip", Make(0.06f, (t, r) => Mathf.Sin(2 * Mathf.PI * 880 * t) * Env(t, 0.002f, 0.05f) * 0.15f));
        Synth("drone", Make(2f, (t, r) => (Mathf.Sin(2 * Mathf.PI * 140 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 143 * t) * 0.3f + Noise(r) * 0.15f) * 0.6f, lowpass: 0.3f, loop: true));
        // 음원이 빠졌을 때를 위한 대체음(빌드가 소리 없이 조용히 실패하지 않도록)
        Synth("rain", Make(3f, (t, r) => Noise(r) * 0.22f, lowpass: 0.55f, loop: true), "amb_rain");

        rain = Loop(First("amb_rain") ?? First("rain"), rainVol);
        night = Loop(First("amb_night"), 0f);
        siren = Loop(First("siren"), 0f);
        for (int i = 0; i < 2; i++) { mus[i] = gameObject.AddComponent<AudioSource>(); mus[i].loop = true; mus[i].playOnAwake = false; mus[i].volume = 0; }
    }

    void Synth(string n, AudioClip c, string unlessHave = null)
    {
        if (unlessHave != null && clips.ContainsKey(unlessHave)) return;
        if (!clips.ContainsKey(n)) clips[n] = new List<AudioClip> { c };
    }
    AudioClip First(string n) => clips.TryGetValue(n, out var l) && l.Count > 0 ? l[0] : null;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        var g = Game.I;
        var (want, baseVol) = MusicOverride != null ? (MusicOverride, 0.65f) : g ? MusicFor(g.phase) : ("bgm_calm", 0.5f);   // v0.9d: 오픈월드 보스전은 WorldDirector가 지정
        if (want != musName)
        {
            musName = want;
            var c = First(want);
            if (c) { musCur ^= 1; var a = mus[musCur]; a.clip = c; a.volume = 0; a.time = 0; a.Play(); }
            else musCur ^= 1;   // 무음 단계: 새 소스는 비어 있고, 이전 것은 페이드아웃
        }
        float target = string.IsNullOrEmpty(musName) ? 0 : baseVol * padMul;
        for (int i = 0; i < 2; i++)
        {
            var a = mus[i]; float tv = i == musCur && a.clip ? target : 0f;
            float speed = tv > a.volume ? 0.5f : 0.8f;   // 들어올 땐 2초, 나갈 땐 1.25초
            a.volume = Mathf.MoveTowards(a.volume, tv, dt * speed);
            if (a.volume <= 0 && i != musCur && a.isPlaying) a.Stop();
        }
        // 빗소리: 바깥(가게 밖)에서 크게, 밤 분위기음은 바깥에서만 낮게
        bool outside = g && g.phase != Game.Ph.Title && g.phase != Game.Ph.Store;
        if (rain) rain.volume = Mathf.MoveTowards(rain.volume, g && g.phase == Game.Ph.Title ? 0.15f : rainVol, dt * 0.5f);
        if (night) night.volume = Mathf.MoveTowards(night.volume, outside ? 0.35f : 0f, dt * 0.3f);
        if (siren) siren.volume = Mathf.MoveTowards(siren.volume, sirenVol, dt * (sirenVol > 0 ? 2f : 0.4f));
    }

    static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);
    static float Env(float t, float a, float d) => t < a ? t / a : Mathf.Max(0, 1 - (t - a) / d);

    AudioClip Make(float dur, System.Func<float, System.Random, float> f, float lowpass = 1f, bool loop = false)
    {
        int n = (int)(dur * SR); var data = new float[n]; var r = new System.Random(n);
        float y = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR; float x = f(t, r);
            y += (x - y) * lowpass; data[i] = Mathf.Clamp(y, -1, 1);
        }
        if (loop) { int fade = SR / 20; for (int i = 0; i < fade; i++) { float k = i / (float)fade; data[i] = data[i] * k + data[n - fade + i] * (1 - k); } System.Array.Resize(ref data, n - fade); n -= fade; }
        var c = AudioClip.Create("sfx", n, 1, SR, false); c.SetData(data, 0); return c;
    }

    AudioSource Loop(AudioClip c, float vol)
    {
        var a = gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.volume = vol; if (c) a.Play(); return a;
    }

    AudioClip Pick(string n)
    {
        if (!clips.TryGetValue(n, out var l) || l.Count == 0) return null;
        if (l.Count == 1) return l[0];
        lastPick.TryGetValue(n, out int last);
        int k = Random.Range(0, l.Count - 1); if (k >= last) k++;   // 직전과 다른 것
        lastPick[n] = k; return l[k];
    }

    public static void Play(string n, float vol = 1f, float pitch = 1f)
    {
        if (!I) return;
        var c = I.Pick(n); if (!c) { Debug.LogWarning("SFX_MISSING " + n); return; }
        var a = I.pool[I.next]; I.next = (I.next + 1) % I.pool.Length;
        a.pitch = pitch * Random.Range(0.95f, 1.05f); a.volume = 1f; a.PlayOneShot(c, vol);
    }
    public static bool Has(string n) => I && I.clips.ContainsKey(n);
    public static void Siren(bool on) { if (I) I.sirenVol = on ? 0.55f : 0f; }
    // 예전 합성 패드의 세기(0~0.45)를 배경음 크기 배율로 쓴다
    public static void Pad(float v) { if (I) I.padMul = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(v / 0.45f)); }
    public static void Rain(float v) { if (I) I.rainVol = v; }
    public static AudioSource LoopAt(string n, float vol) { if (!I) return null; var c = I.Pick(n); if (!c) return null; var a = I.gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.volume = vol; a.Play(); return a; }
}
