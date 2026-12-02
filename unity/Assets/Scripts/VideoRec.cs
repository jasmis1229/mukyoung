using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

// 플레이 영상 녹화 (-aprec <폴더>). 실행 파일만으로(외부 녹화 프로그램 없이) 화면과 게임 소리를 저장한다.
// - 화면: 프레임 끝에 화면을 RenderTexture로 복사 → AsyncGPUReadback(메인 스레드를 멈추지 않음) → 작업 스레드에서 JPG로 저장.
//   실제 시간 기준 30fps 칸(f_000000.jpg…)에 맞춰 저장하고, 못 찍은 칸은 끝날 때 앞 프레임을 복사해 채움(소리와 길이가 맞게).
// - 소리: AudioListener에 OnAudioFilterRead를 붙여 최종 믹스를 WAV(16bit)로.
// - 합치기는 PC의 Blender(동영상 편집기, ffmpeg 내장)로: tools/video/assemble.py
public class VideoRec : MonoBehaviour
{
    public const int FPS = 30;
    string dir; int quality = 88;
    readonly Stopwatch sw = new Stopwatch();
    int lastIdx = -1, written, dropped, maxWritten = -1;
    int pending;
    RenderTexture[] pool; bool[] busy;
    AudioTap tap;
    static VideoRec inst;

    public static void TryStart()
    {
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == "-aprec")
            {
                var go = new GameObject("VideoRec"); DontDestroyOnLoad(go);
                inst = go.AddComponent<VideoRec>(); inst.dir = a[i + 1];
            }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => TryStart();

    IEnumerator Start()
    {
        Directory.CreateDirectory(Path.Combine(dir, "frames"));
        yield return null; yield return null;   // 화면 크기가 자리 잡을 때까지
        pool = new RenderTexture[6]; busy = new bool[6];
        for (int i = 0; i < pool.Length; i++) { pool[i] = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32); pool[i].Create(); }
        var lis = FindAnyObjectByType<AudioListener>();
        if (lis) { tap = lis.gameObject.AddComponent<AudioTap>(); tap.Begin(Path.Combine(dir, "audio.wav"), sw); }
        sw.Start();
        Debug.Log($"REC_START {Screen.width}x{Screen.height} -> jpg q{quality} fps{FPS} audio={(tap != null)} rate={AudioSettings.outputSampleRate}");
        var eof = new WaitForEndOfFrame();
        while (true)
        {
            yield return eof;
            int idx = (int)(sw.Elapsed.TotalSeconds * FPS);
            if (idx <= lastIdx) continue;                    // 이 칸은 이미 찍음(게임이 30fps보다 빠름)
            int slot = Array.IndexOf(busy, false);
            if (slot < 0 || Volatile.Read(ref pending) > 10) { dropped++; continue; }   // 밀리면 건너뜀(나중에 앞 프레임으로 채움)
            lastIdx = idx; busy[slot] = true;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(pool[slot]);
            int s = slot, fi = idx, w = pool[slot].width, h = pool[slot].height;
            AsyncGPUReadback.Request(pool[slot], 0, TextureFormat.RGBA32, r => OnRead(r, s, fi, w, h));
        }
    }

    void OnRead(AsyncGPUReadbackRequest r, int slot, int idx, int w, int h)
    {
        busy[slot] = false;
        if (r.hasError) { dropped++; return; }
        var bytes = r.GetData<byte>().ToArray();
        Interlocked.Increment(ref pending);
        string path = Path.Combine(dir, "frames", $"f_{idx:000000}.jpg");
        Task.Run(() =>
        {
            try
            {
                var jpg = ImageConversion.EncodeArrayToJPG(bytes, GraphicsFormat.R8G8B8A8_UNorm, (uint)w, (uint)h, 0, quality);
                File.WriteAllBytes(path, jpg);
                Interlocked.Increment(ref written);
                lock (this) if (idx > maxWritten) maxWritten = idx;
            }
            catch (Exception e) { Debug.LogWarning("REC_FRAME_FAIL " + e.Message); }
            finally { Interlocked.Decrement(ref pending); }
        });
    }

    void OnApplicationQuit() => Finish();

    bool done;
    void Finish()
    {
        if (done) return; done = true;
        double secs = sw.Elapsed.TotalSeconds; sw.Stop();
        tap?.End();
        var t0 = Stopwatch.StartNew();
        while (Volatile.Read(ref pending) > 0 && t0.ElapsedMilliseconds < 20000) Thread.Sleep(20);
        // 빈 칸 채우기: 못 찍은 칸은 바로 앞 프레임 복사
        string fd = Path.Combine(dir, "frames"); int filled = 0; string prev = null;
        for (int i = 0; i <= maxWritten; i++)
        {
            string p = Path.Combine(fd, $"f_{i:000000}.jpg");
            if (File.Exists(p)) { prev = p; continue; }
            if (prev != null) { File.Copy(prev, p); filled++; }
        }
        File.WriteAllLines(Path.Combine(dir, "rec_info.txt"), new[] {
            $"fps={FPS}", $"frames={maxWritten + 1}", $"written={written}", $"filled={filled}", $"dropped={dropped}",
            $"seconds={secs:F2}", $"audio_start={(tap != null ? tap.startSec : -1):F4}", $"audio_rate={AudioSettings.outputSampleRate}",
            $"audio_channels={(tap != null ? tap.channels : 0)}", $"audio_samples={(tap != null ? tap.frames : 0)}",
            $"size={(pool != null ? pool[0].width : 0)}x{(pool != null ? pool[0].height : 0)}" });
        Debug.Log($"REC_DONE frames={maxWritten + 1} written={written} filled={filled} dropped={dropped} secs={secs:F1}");
    }
}

// AudioListener에 붙어 최종 믹스를 받아 WAV로 씀(오디오 스레드 → 쓰기 스레드)
public class AudioTap : MonoBehaviour
{
    FileStream fs; Thread th; volatile bool run;
    readonly ConcurrentQueue<byte[]> q = new ConcurrentQueue<byte[]>();
    Stopwatch clock; public double startSec = -1; public int channels; public long frames;
    int rate;

    public void Begin(string path, Stopwatch sw)
    {
        clock = sw; rate = AudioSettings.outputSampleRate;
        fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        fs.Write(new byte[44], 0, 44);   // 헤더 자리(끝날 때 채움)
        run = true;
        th = new Thread(() => { while (run || !q.IsEmpty) { while (q.TryDequeue(out var b)) fs.Write(b, 0, b.Length); Thread.Sleep(5); } }) { IsBackground = true };
        th.Start();
    }

    void OnAudioFilterRead(float[] data, int ch)
    {
        if (!run || clock == null || !clock.IsRunning) return;
        if (startSec < 0) { startSec = clock.Elapsed.TotalSeconds; channels = ch; }
        var b = new byte[data.Length * 2];
        for (int i = 0; i < data.Length; i++) { short v = (short)(Mathf.Clamp(data[i], -1f, 1f) * 32767f); b[i * 2] = (byte)v; b[i * 2 + 1] = (byte)(v >> 8); }
        q.Enqueue(b); frames += data.Length / ch;
    }

    public void End()
    {
        if (fs == null) return;
        run = false; th.Join(3000);
        long dataLen = fs.Length - 44; int ch = Mathf.Max(1, channels);
        fs.Seek(0, SeekOrigin.Begin);
        var w = new BinaryWriter(fs);
        w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }); w.Write((int)(36 + dataLen));
        w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
        w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' }); w.Write((int)dataLen);
        w.Flush(); fs.Close(); fs = null;
    }
}
