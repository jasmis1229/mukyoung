using UnityEngine;

// v0.9a: 오픈월드 화면 — 미니맵(오른쪽 위), 전체 지도(M), 목표 표시(화면 마커·거리).
// 지도 그림은 편집기에서 지형 규칙으로 구운 Resources/Map/<지역>.png(MukRegion.BakeMap).
// GameUI(IMGUI)와 같은 방식: 1080p 기준으로 그리고 화면에 맞춰 늘림. GameUI보다 위에 그림(depth -1).
public class WorldUI : MonoBehaviour
{
    public string mapName = "dongnae";
    Texture2D map, white, diamond, panel, btn, btnHover;
    Font font; GUIStyle sBtn; Texture2D gradL;
    const float RH = 1080f;
    float W => Screen.width / (Screen.height / RH);

    void Start()
    {
        map = Resources.Load<Texture2D>("Map/" + mapName);
        if (!map) Debug.LogError("MAP_MISSING " + mapName);
        white = Texture2D.whiteTexture;
        diamond = Resources.Load<Texture2D>("UI/ui_diamond"); panel = Resources.Load<Texture2D>("UI/ui_panel");
        btn = Resources.Load<Texture2D>("UI/ui_btn"); btnHover = Resources.Load<Texture2D>("UI/ui_btn_hover");
#if UNITY_WEBGL && !UNITY_EDITOR
        font = Resources.Load<Font>("Fonts/NotoSansKR");
#else
        font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Gulim", "Arial" }, 32);
#endif
    }

    GUIStyle St(int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, FontStyle fs = FontStyle.Normal)
    {
        var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, alignment = a, fontStyle = fs, wordWrap = false, richText = true, clipping = TextClipping.Overflow };
        s.normal.textColor = c; return s;
    }
    void Rect(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }
    void Icon(Vector2 p, float size, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(p.x - size / 2, p.y - size / 2, size, size), diamond ? diamond : white); GUI.color = o; }
    void Label(Rect r, string s, GUIStyle st)
    {
        var c = st.normal.textColor; st.normal.textColor = new Color(0, 0, 0, 0.85f * c.a);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st); st.normal.textColor = c; GUI.Label(r, s, st);
    }
    void Frame(Rect r, float t, Color c) { Rect(new Rect(r.x - t, r.y - t, r.width + 2 * t, t), c); Rect(new Rect(r.x - t, r.yMax, r.width + 2 * t, t), c); Rect(new Rect(r.x - t, r.y, t, r.height), c); Rect(new Rect(r.xMax, r.y, t, r.height), c); }

    // 플레이어 화살표(바라보는 방향으로 돌린 삼각형 글자)
    void Arrow(Vector2 p, float yaw, float size, Color c)
    {
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(yaw, p);
        Label(new Rect(p.x - size, p.y - size, size * 2, size * 2), "▲", St((int)size, c, TextAnchor.MiddleCenter));
        GUI.matrix = m;
    }

    void OnGUI()
    {
        var w = WorldDirector.WI; if (!w) return;
        GUI.depth = -1;
        float s = Screen.height / RH;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        float sw = W, sh = RH;
        if (w.InCut) { DrawCut(w, sw, sh); return; }   // v0.9e 그림 장면은 불러오기 전에도 그림
        if (!w.Ready || Director.Paused) return;
        var p = Player.I; if (!p) return;
        if (w.endOpen) { DrawEnd(w, sw, sh); return; }
        if (w.fade > 0.6f) return;

        if (w.mapOpen) { DrawMap(w, p, sw, sh); return; }
        if (w.shopOpen) { DrawShop(w, sw, sh); return; }
        if (w.dlg == null) DrawMarker(w, sw, sh, s);
        DrawMini(w, p, sw, sh);
    }

    // ---------------- 그림 장면 (v0.9e) ----------------
    // 연결 그림: 프롤로그 오프닝과 같은 방식(천천히 확대·이동, 앞뒤 검은 화면, 자막 띠). 기억 조각: 가만히 둔 그림 + 숨 쉬듯 밝아짐, F로 넘김
    void DrawCut(WorldDirector w, float sw, float sh)
    {
        Rect(new Rect(0, 0, sw, sh), Color.black);
        int i = Mathf.Min(w.cutIdx, w.cut.Length - 1); var sl = w.cut[i];
        float t = w.cutT, T = WorldDirector.SlideT, fo = 1f - Mathf.Clamp01(w.cutFade);
        bool mem = w.cutMode == 1;
        float a = Mathf.Clamp01(t / 0.9f) * (mem ? 1f : Mathf.Clamp01((T - t) / 0.9f)) * fo;
        if (sl.tex)
        {
            var tex = sl.tex; float k = mem ? Mathf.Clamp01(t / 14f) : Mathf.Clamp01(t / T);
            float zoom = mem ? Mathf.Lerp(1.04f, 1.1f, k) : Mathf.Lerp(1.0f, 1.12f, k);
            float aspect = (sw / sh) / ((float)tex.width / tex.height);
            float vw = 1f / zoom, vh = 1f / zoom;
            if (aspect > 1) vh /= aspect; else vw *= aspect;
            float dir = (i % 2 == 0) ? 1 : -1;
            float cx = mem ? 0.5f : 0.5f + dir * Mathf.Lerp(-0.04f, 0.04f, k), cy = mem ? 0.5f : 0.5f + Mathf.Lerp(0.02f, -0.02f, k);
            cx = Mathf.Clamp(cx, vw / 2, 1 - vw / 2); cy = Mathf.Clamp(cy, vh / 2, 1 - vh / 2);
            float br = mem ? 0.9f + 0.1f * Mathf.Sin(t * 1.6f) : 1f;   // 종소리처럼 은은히 맥동
            var o = GUI.color; GUI.color = new Color(br, br, br, a);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, sw, sh), tex, new Rect(cx - vw / 2, cy - vh / 2, vw, vh));
            GUI.color = o;
        }
        float ta = Mathf.Clamp01((t - 0.7f) / 0.8f) * (mem ? 1f : Mathf.Clamp01((T - t) / 0.7f)) * fo;
        string line = (sl.text ?? "").Replace("\\n", "\n").Replace("{name}", w.PlayerName);
        if (mem)
        {
            Rect(new Rect(0, sh - 170, sw, 170), new Color(0, 0, 0, 0.55f * a));
            Label(new Rect(0, sh - 160, sw, 60), line, St(34, new Color(1f, 0.9f, 0.7f, ta), TextAnchor.MiddleCenter, FontStyle.Bold));
            Label(new Rect(0, sh - 90, sw, 40), "F / Space 계속", St(20, new Color(0.8f, 0.85f, 0.9f, 0.8f * ta), TextAnchor.MiddleCenter));
        }
        else
        {
            Rect(new Rect(0, sh - 250, sw, 250), new Color(0, 0, 0, 0.55f * a));
            var st = St(34, new Color(0.95f, 0.95f, 0.97f, ta), TextAnchor.MiddleCenter); st.wordWrap = true;
            Label(new Rect(sw * 0.08f, sh - 235, sw * 0.84f, 200), line, st);
            Label(new Rect(0, 30, sw - 40, 40), $"{i + 1} / {w.cut.Length}    Space 다음 · Esc 건너뛰기", St(20, new Color(0.75f, 0.78f, 0.82f, 0.8f), TextAnchor.MiddleRight));
        }
        if (w.cutFade > 0) Rect(new Rect(0, 0, sw, sh), new Color(0, 0, 0, Mathf.Clamp01(w.cutFade)));
    }

    // ---------------- 1부 끝 화면 (v0.9e) ----------------
    void DrawEnd(WorldDirector w, float sw, float sh)
    {
        Rect(new Rect(0, 0, sw, sh), Color.black);
        if (w.endTex) GUI.DrawTexture(new Rect(0, 0, sw, sh), w.endTex, ScaleMode.ScaleAndCrop);
        // 왼쪽을 어둡게(글자 자리) — 그림 오른쪽의 하린·녹 더미는 보이게
        if (!gradL)   // 띠를 여러 장 겹치면 이음매 줄무늬가 보였음(v0.9e 화면 확인) → 한 장짜리 가로 그라데이션
        {
            gradL = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int k = 0; k < 256; k++) gradL.SetPixel(k, 0, new Color(0.01f, 0.01f, 0.03f, Mathf.Lerp(0.88f, 0f, Mathf.SmoothStep(0, 1, k / 255f))));
            gradL.Apply();
        }
        GUI.DrawTexture(new Rect(0, 0, sw * 0.66f, sh), gradL);
        Rect(new Rect(0, sh - 120, sw, 120), new Color(0, 0, 0, 0.5f));
        float x = 110, y = 150;
        Label(new Rect(x, y, 900, 100), "1부 · 동래 해안 끝", St(76, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold)); y += 100;
        Label(new Rect(x, y, 900, 44), "불가사리는 잠들었고, 하린은 무언가를 보았다.", St(30, new Color(0.9f, 0.93f, 0.97f))); y += 44;
        Label(new Rect(x, y, 900, 44), "기억 조각 · 소리 획득 — 2부에서 계속", St(28, new Color(1f, 0.85f, 0.6f))); y += 80;
        void Row(string a, string b) { Label(new Rect(x, y, 300, 46), a, St(28, new Color(0.75f, 0.8f, 0.9f))); Label(new Rect(x + 300, y, 220, 46), b, St(28, Color.white, TextAnchor.MiddleRight, FontStyle.Bold)); y += 50; }
        Row("플레이 시간", w.endTime ?? "-"); Row("쓰러진 횟수", w.deaths.ToString()); Row("가진 돈", $"{w.money:N0}원"); Row("연결한 이음문", $"{System.Array.FindAll(w.gateFound, g => g).Length} / {w.gateFound.Length}");
        if (sBtn == null)
        {
            sBtn = new GUIStyle(GUI.skin.button) { font = font, fontSize = 28, border = new RectOffset(20, 20, 20, 20) };
            sBtn.normal.textColor = new Color(0.9f, 0.93f, 0.97f); sBtn.hover.textColor = new Color(0.6f, 1f, 0.93f); sBtn.active.textColor = Color.white;
            if (btn) { sBtn.normal.background = btn; sBtn.hover.background = btnHover ? btnHover : btn; sBtn.active.background = btnHover ? btnHover : btn; sBtn.focused.background = btn; }
        }
        y += 40;
        if (GUI.Button(new Rect(x, y, 520, 68), "계속 탐험하기 (F)", sBtn)) w.CloseEnd(); y += 84;
        if (GUI.Button(new Rect(x, y, 250, 68), "타이틀로", sBtn)) w.ToTitle();
        if (GUI.Button(new Rect(x + 270, y, 250, 68), "종료", sBtn)) Application.Quit();
    }

    Vector2 UV(WorldDirector w, Vector3 x) => new Vector2((x.x - w.mapMin.x) / w.mapSize, (x.z - w.mapMin.y) / w.mapSize);

    // ---------------- 미니맵 ----------------
    void DrawMini(WorldDirector w, Player p, float sw, float sh)
    {
        const float S = 240f, VIEW = 300f;   // 화면 240px에 300m
        var r = new Rect(sw - S - 40, 30, S, S);
        Rect(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), new Color(0.02f, 0.03f, 0.05f, 0.75f));
        var c = UV(w, p.transform.position); float k = VIEW / w.mapSize / 2;
        if (map) GUI.DrawTextureWithTexCoords(r, map, new Rect(c.x - k, c.y - k, 2 * k, 2 * k));
        Frame(r, 2, new Color(0.45f, 1f, 0.9f, 0.55f));
        Vector2 ToMini(Vector3 x, out bool inside)
        {
            var u = UV(w, x); float fx = (u.x - (c.x - k)) / (2 * k), fy = ((c.y + k) - u.y) / (2 * k);
            inside = fx >= 0.03f && fx <= 0.97f && fy >= 0.03f && fy <= 0.97f;
            return new Vector2(r.x + Mathf.Clamp(fx, 0.03f, 0.97f) * r.width, r.y + Mathf.Clamp(fy, 0.03f, 0.97f) * r.height);
        }
        for (int i = 0; i < w.gatePoints.Length; i++)
        {
            var g = ToMini(w.gatePoints[i], out bool inside); if (!inside) continue;
            Icon(g, 18, w.gateFound[i] ? new Color(0.45f, 1f, 0.9f) : new Color(0.6f, 0.6f, 0.65f));
        }
        var t = w.QuestTarget;
        if (t.HasValue) { var q = ToMini(t.Value, out bool inside); Icon(q, inside ? 20 : 16, new Color(1f, 0.82f, 0.35f, inside ? 1f : 0.75f + 0.25f * Mathf.Sin(Time.time * 5))); }
        Arrow(r.center, p.transform.eulerAngles.y, 26, Color.white);
        Label(new Rect(r.x, r.yMax + 6, r.width, 28), w.CurZone, St(20, new Color(0.9f, 0.94f, 1f), TextAnchor.MiddleCenter));
        Label(new Rect(r.x, r.yMax + 32, r.width, 24), "M  지도", St(17, new Color(0.8f, 0.85f, 0.9f, 0.8f), TextAnchor.MiddleCenter));
        Label(new Rect(r.x - 40, r.yMax + 58, r.width + 40, 26), $"{w.money:N0}원 · 회복약 {w.potions} (H)", St(18, new Color(1f, 0.92f, 0.7f, 0.9f), TextAnchor.MiddleRight));
        Label(new Rect(r.x + 4, r.y + 2, 30, 24), "N", St(18, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter, FontStyle.Bold));
    }

    // ---------------- 화면 목표 표시 ----------------
    void DrawMarker(WorldDirector w, float sw, float sh, float s)
    {
        var t = w.QuestTarget; var cam = Camera.main; if (!t.HasValue || !cam) return;
        var tp = t.Value + Vector3.up * (w.TargetIsGate ? 6f : 2.5f);
        var sp = cam.WorldToScreenPoint(tp);
        float dist = (t.Value - Player.I.transform.position).magnitude;
        if (dist < 6f) return;
        Vector2 g = new Vector2(sp.x / s, (Screen.height - sp.y) / s);
        bool behind = sp.z < 0;
        if (behind) g = new Vector2(sw - g.x, sh - g.y);
        const float M = 70f;
        bool edge = behind || g.x < M || g.x > sw - M || g.y < M || g.y > sh - M;
        if (edge)
        {
            // 화면 가운데에서 그 방향으로 가장자리에 붙임
            var cpt = new Vector2(sw / 2, sh / 2); var d = g - cpt;
            if (d.sqrMagnitude < 1) d = Vector2.down;
            float kx = (sw / 2 - M) / Mathf.Max(1e-3f, Mathf.Abs(d.x)), ky = (sh / 2 - M) / Mathf.Max(1e-3f, Mathf.Abs(d.y));
            g = cpt + d * Mathf.Min(kx, ky);
        }
        var col = new Color(1f, 0.82f, 0.35f, 0.92f);
        Icon(g, edge ? 26 : 30, col);
        Icon(g, edge ? 10 : 12, new Color(0.15f, 0.1f, 0.05f, 0.9f));
        Label(new Rect(g.x - 80, g.y + 18, 160, 30), $"{dist:0}m", St(22, new Color(1f, 0.93f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold));
    }

    // ---------------- 상점(v0.9c) ----------------
    void DrawShop(WorldDirector w, float sw, float sh)
    {
        var r = new Rect(sw / 2 - 360, sh / 2 - 250, 720, 500);
        Rect(new Rect(0, 0, sw, sh), new Color(0, 0, 0, 0.45f));
        Rect(r, new Color(0.04f, 0.06f, 0.09f, 0.94f)); Frame(r, 2, new Color(1f, 0.82f, 0.45f, 0.7f));
        float x = r.x + 40, y = r.y + 26;
        Label(new Rect(x, y, 640, 50), "상인 박 씨의 잡화 수레", St(34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold)); y += 56;
        Label(new Rect(x, y, 640, 30), "\"쓸 만한 껍데기면 다 사지. 대신 값은 내가 정해.\"", St(20, new Color(0.85f, 0.85f, 0.8f))); y += 50;
        int total = 0;
        foreach (var (name, price) in WorldDirector.SellPrice)
        {
            int c = w.LootOf(name); total += c * price;
            Label(new Rect(x, y, 400, 32), $"{name}", St(22, c > 0 ? Color.white : new Color(0.55f, 0.55f, 0.6f)));
            Label(new Rect(x + 330, y, 280, 32), $"{c}개 × {price}원", St(22, c > 0 ? new Color(1f, 0.9f, 0.7f) : new Color(0.55f, 0.55f, 0.6f), TextAnchor.MiddleRight));
            y += 36;
        }
        y += 18;
        Label(new Rect(x, y, 640, 34), $"1   소재 모두 팔기  (+{total}원)", St(24, total > 0 ? new Color(0.7f, 1f, 0.85f) : new Color(0.55f, 0.55f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold)); y += 42;
        Label(new Rect(x, y, 640, 34), $"2   회복약 사기  ({WorldDirector.PotionPrice}원 · 체력 절반 회복)", St(24, w.money >= WorldDirector.PotionPrice ? new Color(0.7f, 1f, 0.85f) : new Color(0.55f, 0.55f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold)); y += 56;
        Label(new Rect(x, y, 640, 30), $"가진 돈 {w.money:N0}원 · 회복약 {w.potions}개", St(22, new Color(1f, 0.92f, 0.7f)));
        Label(new Rect(r.x, r.yMax - 44, r.width, 30), "F / Esc 닫기", St(18, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter));
        // 알림(팔았다·샀다)은 화면 아래 기본 알림 상자에 이미 뜸 — 여기서 또 그리면 두 줄로 겹침(v0.9c 화면 확인)
    }

    // ---------------- 전체 지도 ----------------
    void DrawMap(WorldDirector w, Player p, float sw, float sh)
    {
        Rect(new Rect(0, 0, sw, sh), new Color(0.01f, 0.015f, 0.03f, 0.88f));
        float S = sh - 160; var r = new Rect((sw - S) / 2 - 140, 80, S, S);
        if (map) GUI.DrawTexture(r, map);
        Frame(r, 3, new Color(0.45f, 1f, 0.9f, 0.6f));
        Vector2 ToMap(Vector3 x) { var u = UV(w, x); return new Vector2(r.x + u.x * r.width, r.y + (1 - u.y) * r.height); }
        // 구역 이름
        var zs = St(20, new Color(1f, 0.95f, 0.85f, 0.9f), TextAnchor.MiddleCenter, FontStyle.Bold);
        for (int i = 0; i < w.zoneCenters.Length; i++) { var z = ToMap(w.zoneCenters[i]); Label(new Rect(z.x - 140, z.y - 40, 280, 30), w.zoneNames[i], zs); }
        // 목표
        var t = w.QuestTarget;
        if (t.HasValue) { var q = ToMap(t.Value); Icon(q, 34 + 4 * Mathf.Sin(Time.time * 4), new Color(1f, 0.82f, 0.35f)); Icon(q, 12, new Color(0.15f, 0.1f, 0.05f)); }
        // 이음문(번호, 누르면 이동)
        var gs = St(22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        for (int i = 0; i < w.gatePoints.Length; i++)
        {
            var g = ToMap(w.gatePoints[i]); bool f = w.gateFound[i];
            Icon(g, 30, f ? new Color(0.45f, 1f, 0.9f) : new Color(0.55f, 0.55f, 0.6f));
            Label(new Rect(g.x - 9, g.y - 14, 20, 28), $"{i + 1}", St(18, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold));
            if (f && GUI.Button(new Rect(g.x - 18, g.y - 18, 36, 36), GUIContent.none, GUIStyle.none)) w.TryTravel(i);
        }
        Arrow(ToMap(p.transform.position), p.transform.eulerAngles.y, 30, Color.white);

        // 오른쪽 목록
        float x = r.xMax + 40, y = r.y;
        Label(new Rect(x, y, 400, 50), w.regionName, St(40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold)); y += 60;
        var cur = w.Cur;
        if (cur != null && !string.IsNullOrEmpty(cur.obj)) { Label(new Rect(x, y, 420, 34), "◆ " + cur.obj, St(22, new Color(1f, 0.9f, 0.65f))); y += 50; }
        Label(new Rect(x, y, 400, 34), "이음문 (숫자 키 / 클릭)", St(22, new Color(0.7f, 1f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Bold)); y += 40;
        for (int i = 0; i < w.gatePoints.Length; i++)
        {
            bool f = w.gateFound[i];
            Label(new Rect(x, y, 420, 32), $"{i + 1}  {w.gateNames[i]}  {(f ? "· 이동 가능" : "· 미연결")}", St(22, f ? Color.white : new Color(0.6f, 0.6f, 0.65f)));
            y += 36;
        }
        y += 20;
        Label(new Rect(x, y, 420, 30), $"소재 {w.LootCount}개", St(20, new Color(0.85f, 0.88f, 0.92f))); y += 34;
        Label(new Rect(0, sh - 60, sw, 40), "M / Esc 닫기 · 숫자 키 또는 이음문 클릭으로 빠른 이동", St(20, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter));
    }
}
