using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// v0.9a: 의뢰(이야기) 진행 검사 봇 (-storybot -shotdir <폴더> [-sbquitat <단계>]).
// 키 입력과 같은 경로(GameInput 덮어쓰기)로 목표 표시를 따라 달리고, 대사는 F로 넘기고, 말 걸기·이음문 조사는 F,
// 빠른 이동은 지도(M)를 열고 숫자 키. 단계가 바뀔 때·대사가 처음 뜰 때·지도를 열 때 촬영.
public class StoryBot : MonoBehaviour
{
    int cutKey = -1; float cutWait;
    bool on, shopTest, shopDone; string dir = "."; int quitAt = -1;
    readonly List<string> log = new List<string>();
    float total, advT, stuckT, legT, statT, frames, frameSum, worst; int shotN, lastStep = -99, talkShotStep = -99; bool mapShot, busy;
    Vector3 stuckPos; int sideSgn = 1, blockN; float sideT;
    // 길 찾기 대신 순회 경로(tourPoints, 성벽 문·다리를 지나는 검증된 길)를 따라감: 가까운 마디 → 목표에 가까운 마디(짧은 방향) → 목표
    readonly List<int> route = new List<int>(); int routeStep = -1;
    int travelTo = -1;   // 목표 가까이에 연결된 이음문이 있으면 사람처럼 빠른 이동부터

    // 길 그래프: 순회 경로(차례로 이어진 마디) + 순회에 없던 지름길(전진기지 남문 ↔ 항구 동쪽)
    // 막사 줄(z 2~18) 사이 틈 x=-115로 빠져 남문(-120,-40)으로(첫 판: x=-120 직선이 막사에 막힘)
    // v0.9g: 기지 서문 → 흙길 → 산복도로 마을(하린이 안내하는 길). 없어서 항구에서 서쪽으로 1km를 돌아갔음
    // v0.10e: 남문 → 항구는 상가 거리 가운데(MukRegion.Urban)를 따라감 — 예전 직선(남문 → 항구 동쪽)은 이제 상가 건물을 뚫고 지나감
    static readonly (string name, Vector2 p)[] Extra = { ("base_s_top", new Vector2(-115, 24)), ("base_s_in", new Vector2(-115, -5)), ("base_s_out", new Vector2(-131, -68)),
        ("st_corner", new Vector2(-170, -160)), ("st_end", new Vector2(-300, -250)),
        ("base_w_in", new Vector2(-175, 40)), ("base_w_out", new Vector2(-215, 42)), ("road_w1", new Vector2(-330, 90)), ("road_w2", new Vector2(-430, 150)) };
    static readonly (string a, string b)[] ExtraLinks = { ("base", "base_s_top"), ("home", "base_s_top"), ("base_s_top", "base_s_in"), ("base_s_in", "base_s_out"), ("base_s_out", "st_corner"), ("st_corner", "st_end"), ("st_end", "port"),
        ("home", "base_w_in"), ("base_w_in", "base_w_out"), ("base_w_out", "road_w1"), ("road_w1", "road_w2"), ("road_w2", "village_mid") };
    List<Vector3> nodes; List<string> names; List<List<int>> adj;
    void Graph(WorldDirector w)
    {
        if (nodes != null) return;
        nodes = new List<Vector3>(w.tourPoints); names = new List<string>(w.tourNames);
        foreach (var e in Extra) { nodes.Add(new Vector3(e.p.x, 0, e.p.y)); names.Add(e.name); }
        adj = new List<List<int>>(); for (int i = 0; i < nodes.Count; i++) adj.Add(new List<int>());
        void Link(int a, int b) { if (a < 0 || b < 0) return; adj[a].Add(b); adj[b].Add(a); }
        int n = w.tourPoints.Length; for (int i = 0; i < n; i++) Link(i, (i + 1) % n);
        foreach (var l in ExtraLinks) Link(names.IndexOf(l.a), names.IndexOf(l.b));
    }
    void MakeRoute(WorldDirector w, Vector3 from, Vector3 to)
    {
        route.Clear(); Graph(w); if (nodes.Count == 0) return;
        if (Flat(to - from).magnitude < 60f) return;   // 가까우면 바로
        int a = Near(nodes, from), b = Near(nodes, to);
        // 다익스트라(마디 20여 개라 단순하게)
        var dist = new float[nodes.Count]; var prev = new int[nodes.Count]; var done = new bool[nodes.Count];
        for (int i = 0; i < dist.Length; i++) { dist[i] = 1e9f; prev[i] = -1; }
        dist[a] = 0;
        for (int it = 0; it < nodes.Count; it++)
        {
            int u = -1; for (int i = 0; i < dist.Length; i++) if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0 || dist[u] >= 1e9f) break; done[u] = true;
            foreach (int v in adj[u]) { float nd = dist[u] + Flat(nodes[v] - nodes[u]).magnitude; if (nd < dist[v]) { dist[v] = nd; prev[v] = u; } }
        }
        for (int i = b; i >= 0; i = prev[i]) { route.Insert(0, i); if (i == a) break; }
        Log($"SB_ROUTE {string.Join(">", route.ConvertAll(i => names[i]))} ({dist[b]:F0}m)");
    }
    static int Near(List<Vector3> tp, Vector3 p) { int bi = 0; float bd = 1e9f; for (int i = 0; i < tp.Count; i++) { float d = Flat(tp[i] - p).magnitude; if (d < bd) { bd = d; bi = i; } } return bi; }
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    void Start()
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "-storybot") on = true;
            if (a[i] == "-shotdir" && i + 1 < a.Length) dir = a[i + 1];
            if (a[i] == "-sbquitat" && i + 1 < a.Length) int.TryParse(a[i + 1], out quitAt);
            if (a[i] == "-sbshop") shopTest = true;
        }
        if (!on) { enabled = false; return; }
        Directory.CreateDirectory(dir);
        GameInput.overrideOn = true;
        Log("SB_START");
    }

    void Log(string s) { string l = $"{total:F1} {s}"; log.Add(l); Debug.Log(l); File.WriteAllLines(Path.Combine(dir, "storybot.txt"), log); }
    void Shot(string n) { shotN++; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{shotN:00}_{n}.png")); }
    void Stop() { GameInput.oMove = Vector2.zero; GameInput.oRun = false; GameInput.oLook = Vector2.zero; }

    void Update()
    {
        float dt = Time.unscaledDeltaTime; total += dt;
        frames++; frameSum += dt; worst = Mathf.Max(worst, dt);
        var w = WorldDirector.WI; var p = Player.I;
        if (total > 900) { Log("SB_TIMEOUT"); Application.Quit(); return; }
        // v0.9e 그림 장면(연결 그림·기억 조각): 장마다 한 번 찍고 2초 뒤 넘김(키 입력과 같은 경로)
        if (w && !busy && w.InCut && w.cutIdx < w.cut.Length)
        {
            Stop(); int key = w.cutSerial * 100 + w.cutIdx;
            if (key != cutKey) { cutKey = key; cutWait = 0; Log($"SB_CUT serial={w.cutSerial} mode={w.cutMode} {w.cutIdx + 1}/{w.cut.Length}"); StartCoroutine(ShotAfter($"cut{w.cutSerial}_{w.cutIdx}", 1.6f)); return; }
            cutWait += dt; if (cutWait > 2.2f) { cutWait = 0; GameInput.oAdvance = true; }
            return;
        }
        if (!w || !p || !w.Ready || busy) return;
        var s = w.Cur; if (s == null) { Log("SB_NOSTORY"); Application.Quit(); enabled = false; return; }

        statT += dt;
        if (statT > 5f) { Log($"SB_STAT step={w.step} pos={p.transform.position.ToString("F0")} fps={frames / frameSum:F0} worst={worst * 1000:F0}ms"); statT = 0; frames = 0; frameSum = 0; worst = 0; }

        if (w.step != lastStep)
        {
            lastStep = w.step; legT = 0;
            Log($"SB_STEP {w.step} {s.id} {s.type} obj=\"{s.obj}\"");
            if (quitAt >= 0 && w.step >= quitAt && !w.Talking) { StartCoroutine(QuitSave()); return; }
            if (s.type == "end") { StartCoroutine(EndShots()); return; }
        }
        if (quitAt >= 0 && w.step >= quitAt && !w.Talking && w.ControlEnabled) { StartCoroutine(QuitSave()); return; }

        // 대사: 처음 뜰 때 촬영, 0.4초마다 넘김
        if (w.Talking)
        {
            Stop();
            if (talkShotStep != w.step) { talkShotStep = w.step; StartCoroutine(ShotAfter($"talk_{w.step}_{s.id}", 0.5f)); return; }
            advT += dt; if (advT > 0.4f) { advT = 0; GameInput.oAdvance = true; }
            return;
        }
        // 지도
        if (w.mapOpen)
        {
            Stop();
            if (!mapShot) { mapShot = true; StartCoroutine(ShotAfter("map", 0.6f)); return; }
            if (s.type == "travel") GameInput.oDigit = s.gate + 1;
            else if (travelTo >= 0) GameInput.oDigit = travelTo + 1;
            else GameInput.oMap = true;
            return;
        }
        if (!w.ControlEnabled) { Stop(); return; }
        if (shopTest && !shopDone && s.id == "report") { shopDone = true; StartCoroutine(ShopTest(w, p)); return; }   // v0.9c 상점·회복약 검사(-sbshop)
        if (s.type == "travel") { Stop(); GameInput.oMap = true; return; }
        if (!mapShot && w.step >= 2) { Stop(); GameInput.oMap = true; return; }   // 지도 화면 한 번 확인

        // v0.9b 싸움: 깨어난 적이 16m 안에 있으면 먼저 싸움(경로는 싸운 뒤 다시)
        if (FightTick(w, p, dt)) { routeStep = -1; return; }
        var tq = w.QuestTarget; if (!tq.HasValue) { Stop(); return; }
        var tgt = tq.Value; var pos = p.transform.position;
        if (routeStep != w.step)
        {
            routeStep = w.step; travelTo = -1;
            float direct = Flat(tgt - pos).magnitude, best = direct - 250f;   // v0.9g 300 → 250(항구→마을에서 기지 이음문을 안 썼음)
            for (int i = 0; i < w.gatePoints.Length; i++) if (w.gateFound[i]) { float d0 = Flat(tgt - w.gatePoints[i]).magnitude; if (d0 < best) { best = d0; travelTo = i; } }
            if (travelTo >= 0) Log($"SB_FASTTRAVEL → {w.gateNames[travelTo]}");
            else MakeRoute(w, pos, tgt);
        }
        if (travelTo >= 0)
        {
            if (Flat(w.gatePoints[travelTo] - pos).magnitude < 15f) { travelTo = -1; MakeRoute(w, pos, tgt); return; }
            Stop(); GameInput.oMap = true; return;   // 지도를 열면 위 지도 처리에서 숫자 키
        }
        // 경로 마디부터
        if (route.Count > 0)
        {
            int ni = route[0]; var np = nodes[ni];
            float nr = names[ni].StartsWith("bridge") ? 1.8f : 5f;
            if (Flat(np - pos).magnitude < nr || Flat(tgt - pos).magnitude < Flat(tgt - np).magnitude * 0.5f && Flat(tgt - pos).magnitude < 60f) { route.RemoveAt(0); legT = 0; blockN = 0; return; }   // 마디마다 구간 시간 새로(긴 경로를 '막힘'으로 잘못 봤음)
            tgt = np;
        }
        var d = tgt - pos; d.y = 0;
        float reach = route.Count > 0 ? 1f : s.type == "talk" ? Mathf.Min(s.r * 0.6f, 3f) : s.type == "gate" ? 4f : 2f;
        legT += dt;
        if (route.Count == 0 && d.magnitude < reach)
        {
            Stop();
            if (w.prompt != null) { GameInput.PressInteract(); }
            return;
        }
        var cam = CamRig.I; var dn = d.normalized;
        if (sideT > 0) { sideT -= dt; dn = (Vector3.Cross(Vector3.up, dn) * sideSgn * 0.9f + dn * (blockN >= 2 ? -0.6f : 0.35f)).normalized; }   // 두 번째부터는 뒤로 물러나며 옆으로(문 기둥 앞에서 제자리 왕복하던 문제)
        GameInput.oMove = new Vector2(Vector3.Dot(dn, cam.Right), Vector3.Dot(dn, cam.Forward));
        GameInput.oRun = d.magnitude > 6f;
        float want = Mathf.Atan2(dn.x, dn.z) * Mathf.Rad2Deg;
        GameInput.oLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(cam.yaw, want) * 0.6f, -20, 20), 0);
        stuckT += dt;
        if (stuckT > 4f) { if ((pos - stuckPos).magnitude < 1f) { blockN++; sideT = 1.5f + 0.5f * Mathf.Min(blockN, 4); if (blockN % 2 == 0) sideSgn = -sideSgn; Log($"SB_BLOCKED near {pos.ToString("F0")} step={w.step}"); } stuckT = 0; stuckPos = pos; }
        if (legT > 120f) { Log($"SB_STUCK step={w.step} at {pos.ToString("F0")}"); Shot($"stuck_{w.step}"); p.Teleport(tgt + Vector3.up, 0); legT = 0; }
    }

    // v0.9c: 상인 앞으로 걸어가 상점 열기 → 1 팔기 → 2 회복약 사기 → 닫기 → 체력 깎고 H. 각 단계 촬영.
    IEnumerator ShopTest(WorldDirector w, Player p)
    {
        busy = true; Stop();
        var m = w.NpcOf("merchant");
        if (!m) { Log("SB_SHOP no merchant"); busy = false; yield break; }
        // 순간이동 없이 키 입력 경로로 걸어감(테스트 원칙: 좌표 이동은 '플레이'가 아님)
        var front = m.transform.position + m.transform.forward * 2f; float wt = 0;
        while (Flat(front - p.transform.position).magnitude > 1.3f && wt < 40f)
        {
            var cam = CamRig.I; var dn = Flat(front - p.transform.position).normalized;
            GameInput.oMove = new Vector2(Vector3.Dot(dn, cam.Right), Vector3.Dot(dn, cam.Forward));
            GameInput.oRun = Flat(front - p.transform.position).magnitude > 6f;
            GameInput.oLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(cam.yaw, Mathf.Atan2(dn.x, dn.z) * Mathf.Rad2Deg) * 0.6f, -20, 20), 0);
            wt += Time.unscaledDeltaTime; yield return null;
        }
        Stop(); Log($"SB_SHOP walked {wt:F1}s dist={Flat(front - p.transform.position).magnitude:F1}");
        // 상인 쪽으로 돌아서기
        for (float k = 0; k < 0.8f; k += Time.unscaledDeltaTime) { var cam = CamRig.I; var dn = Flat(m.transform.position - p.transform.position).normalized; GameInput.oMove = new Vector2(Vector3.Dot(dn, cam.Right), Vector3.Dot(dn, cam.Forward)) * 0.2f; GameInput.oLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(cam.yaw, Mathf.Atan2(dn.x, dn.z) * Mathf.Rad2Deg) * 0.6f, -20, 20), 0); yield return null; }
        Stop();
        yield return new WaitForSecondsRealtime(1.2f);
        Log($"SB_SHOP before money={w.money} potions={w.potions} loot={w.LootCount} prompt={w.prompt}");
        Shot("shop_npc"); yield return new WaitForSecondsRealtime(0.3f);
        GameInput.PressInteract(); yield return new WaitForSecondsRealtime(0.8f);
        Log($"SB_SHOP open={w.shopOpen}"); Shot("shop_open"); yield return new WaitForSecondsRealtime(0.3f);
        GameInput.oDigit = 1; yield return new WaitForSecondsRealtime(0.8f);
        Log($"SB_SHOP sold money={w.money} loot={w.LootCount}");
        GameInput.oDigit = 2; yield return new WaitForSecondsRealtime(0.8f);
        Log($"SB_SHOP bought money={w.money} potions={w.potions}"); Shot("shop_after"); yield return new WaitForSecondsRealtime(0.3f);
        GameInput.oMap = true; yield return new WaitForSecondsRealtime(0.6f);
        Log($"SB_SHOP closed={!w.shopOpen}");
        p.hp = p.max * 0.4f; int pot0 = w.potions;
        GameInput.oPotion = true; yield return new WaitForSecondsRealtime(0.6f);
        Log($"SB_POTION hp={p.hp:F0}/{p.max:F0} potions {pot0}->{w.potions}");
        busy = false;
    }

    float atkT, dodgeT, fightShotT, bossLogT; bool drumLogged; int kills0 = -1;
    bool FightTick(WorldDirector w, Player p, float dt)
    {
        var pos = p.transform.position; atkT -= dt; dodgeT -= dt; fightShotT -= dt;
        Foe f = null; float bd = 16f;
        foreach (var o in Foe.All) { if (o.dead || !o.aggro) continue; float d0 = Flat(o.Pos - pos).magnitude; if (d0 < bd) { bd = d0; f = o; } }
        if (!f) return false;
        if (fightShotT <= 0 && p.Possessed) { fightShotT = 25f; StartCoroutine(ShotAfter($"fight_{w.step}_{f.GetType().Name}", 0.05f)); }
        var cam = CamRig.I; Vector3 move = Vector3.zero;
        // 바닥 경고 안이면 밖으로 + 회피
        foreach (var t in FX.I.Teles)
        {
            if (!t.root) continue;
            Vector3 local = t.root.InverseTransformPoint(pos);
            bool inside = t.rect ? (Mathf.Abs(local.x) < t.root.GetChild(0).localScale.x * 0.5f + 0.6f && local.z > -1f && local.z < t.len + 0.6f)
                                 : Flat(pos - t.root.position).magnitude < t.root.GetChild(0).localScale.x + 0.6f;
            if (inside)
            {
                move = t.rect ? t.root.right * Mathf.Sign(local.x == 0 ? 1 : local.x) : Flat(pos - t.root.position).normalized;
                if (move.sqrMagnitude < 0.01f) move = Vector3.right;
                if (t.t > t.d - 0.3f && dodgeT <= 0) { GameInput.oDodge = true; dodgeT = 0.7f; }
                break;
            }
        }
        // v0.9d 불가사리: 쇠를 먹는 중이면 그 곁 기름통부터 터뜨림(녹은 동안은 정면도 그냥 침)
        var bul = f as Bulgasari;
        if (bul && bul.Eating && !bul.Melted)
        {
            OilDrum dr = null; float dd = 1e9f;
            foreach (var o in OilDrum.Drums) { if (o.dead) continue; float db = Flat(o.Pos - bul.Pos).magnitude; if (db < 7.5f + bul.radius && Flat(o.Pos - pos).magnitude < dd) { dd = Flat(o.Pos - pos).magnitude; dr = o; } }
            if (dr) { f = dr; if (!drumLogged) { drumLogged = true; Log($"SB_BOSS drum target at {dr.Pos.ToString("F0")}"); } }
        }
        if (bul && bossLogT <= 0) { bossLogT = 5f; Log($"SB_BOSS hp={bul.hp:F0}/{bul.max:F0} st={bul.State} me={p.hp:F0} poss={p.Possessed}"); }
        bossLogT -= dt;
        float dist = Flat(f.Pos - pos).magnitude - f.radius;
        Vector3 goal = f.Pos;
        if (bul && f == bul && !bul.Melted)
        {
            // 앞 갑주: 옆·뒤로 돌아 들어감(몸이 크니 게딱지보다 멀리)
            var toMe = Flat(pos - f.Pos).normalized;
            if (Vector3.Dot(toMe, f.transform.forward) > -0.1f) goal = f.Pos - f.transform.forward * (f.radius + 2.2f) + Vector3.Cross(Vector3.up, f.transform.forward) * Mathf.Sign(Vector3.Dot(toMe, Vector3.Cross(Vector3.up, f.transform.forward)) + 0.01f) * 3.5f;
            // 목표점은 싸움터 안으로(보스가 바다를 등지면 등 뒤가 바다 — 첫 전체 검사에서 빠졌음)
            goal.x = Mathf.Clamp(goal.x, bul.arenaC.x - bul.arenaHalf.x, bul.arenaC.x + bul.arenaHalf.x);
            goal.z = Mathf.Clamp(goal.z, bul.arenaC.z - bul.arenaHalf.y - 2f, bul.arenaC.z + bul.arenaHalf.y + 6f);
        }
        if (f is Crab)
        {
            // 게딱지: 정면이면 뒤로 돌아 들어감
            var toMe = Flat(pos - f.Pos).normalized;
            if (Vector3.Dot(toMe, f.transform.forward) > 0.2f) goal = f.Pos - f.transform.forward * 2.2f + Vector3.Cross(Vector3.up, f.transform.forward) * 2.5f;
        }
        if (move == Vector3.zero)
        {
            var dg = Flat(goal - pos);
            if (dg.magnitude > 1.4f) move = dg.normalized;
            else move = Flat(f.Pos - pos).normalized * 0.15f;
        }
        GameInput.oMove = new Vector2(Vector3.Dot(move, cam.Right), Vector3.Dot(move, cam.Forward));
        GameInput.oRun = dist > 5f;
        float want = Mathf.Atan2(f.Pos.x - pos.x, f.Pos.z - pos.z) * Mathf.Rad2Deg;
        GameInput.oLook = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(cam.yaw, want) * 0.5f, -20, 20), 0);
        bool behindCrab = !(f is Crab) || Vector3.Dot(Flat(pos - f.Pos).normalized, f.transform.forward) < 0.3f;
        if (bul && f == bul && !bul.Melted && Vector3.Dot(Flat(pos - f.Pos).normalized, f.transform.forward) > 0.35f && dist > 0.8f) behindCrab = false;   // 정면이면 돌아가는 중엔 치지 않음(바로 붙어 있으면 침)
        if (dist < 2.4f && atkT <= 0 && behindCrab) { GameInput.oAttack = true; atkT = 0.18f; }
        int near = 0; foreach (var o in Foe.All) if (!o.dead && o.aggro && Flat(o.Pos - pos).magnitude < 4.5f + o.radius) near++;
        if (p.Possessed)
        {
            if (p.cq <= 0 && near >= 2) GameInput.oQ = true;
            if (p.ce <= 0 && dist > 4f && dist < 9f) GameInput.oE = true;
            if (p.gauge >= 100 && dist < 6f) GameInput.oR = true;
        }
        return true;
    }

    IEnumerator ShotAfter(string n, float t) { busy = true; Stop(); yield return new WaitForSecondsRealtime(t); Shot(n); yield return new WaitForSecondsRealtime(0.3f); busy = false; }
    IEnumerator EndShots()
    {
        busy = true; Stop(); var w = WorldDirector.WI;
        // v0.9e 1부 끝 화면: 찍고 F로 닫은 뒤 자유 탐험 화면도 찍음
        float t0 = total; while (!w.endOpen && total - t0 < 5f) yield return null;
        yield return new WaitForSecondsRealtime(1.2f); Shot("end_screen");
        Log($"SB_ENDSCREEN open={w.endOpen} time={w.endTime}");
        GameInput.PressF(); yield return new WaitForSecondsRealtime(1.5f);
        Log($"SB_ENDSCREEN closed={!w.endOpen} ctrl={w.ControlEnabled}");
        Shot("end");
        Log($"SB_DONE step={w.step} time={total:F0}s deaths={w.deaths} gates={string.Join(",", w.gateFound)}");
        yield return new WaitForSecondsRealtime(1.5f); Application.Quit();
    }
    IEnumerator QuitSave()
    {
        busy = true; Stop(); var w = WorldDirector.WI;
        yield return new WaitForSecondsRealtime(0.5f);
        w.Save("bot_quit"); Log($"SB_QUIT step={w.step} pos={Player.I.transform.position.ToString("F0")}");
        yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
}
