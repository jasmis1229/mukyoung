using UnityEngine;

// 화면 UI 전부 (IMGUI). 1080p 기준으로 그리고 화면 크기에 맞춰 늘린다.
// 한글은 윈도우 '맑은 고딕'을 동적 폰트로 씀.
public class GameUI : MonoBehaviour
{
    Font font, brushFont;
    // v0.7b UI 텍스처(Resources/UI): 먹 붓 느낌 판넬·버튼·붓 획
    Texture2D tPanel, tBtn, tBtnHover, tBar, tToast, tBrushName, tBrushInk, tBrushTeal, tVignette, tDiamond, tInk, tGradL;
    float[] rainX, rainY, rainL; float[] moteX, moteY, moteS;
    GUIStyle sTitle, sSub, sBody, sName, sSmall, sCenter, sBtn, sField, sDmg, sObj, sKey;
    Texture2D white;
    string nameInput;
    const float RH = 1080f;
    float W => Screen.width / (Screen.height / RH);

    void Start()
    {
        // 웹(WebGL)에선 PC 글꼴을 못 쓰므로 게임에 넣은 Noto Sans KR(OFL)을, 윈도우에선 맑은 고딕을 빌려 씀
#if UNITY_WEBGL && !UNITY_EDITOR
        font = Resources.Load<Font>("Fonts/NotoSansKR"); brushFont = font;
#else
        font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Gulim", "Arial" }, 32);
        // 제목용 붓글씨체: 윈도우 한글 '궁서'(없으면 바탕 → 맑은 고딕)
        brushFont = Font.CreateDynamicFontFromOSFont(new[] { "Gungsuh", "궁서", "GungsuhChe", "Batang", "바탕", "Malgun Gothic" }, 64);
#endif
        white = Texture2D.whiteTexture;
        Texture2D L(string n) => Resources.Load<Texture2D>("UI/" + n);
        tPanel = L("ui_panel"); tBtn = L("ui_btn"); tBtnHover = L("ui_btn_hover"); tBar = L("ui_bar"); tToast = L("ui_toast");
        tBrushName = L("ui_brush_name"); tBrushInk = L("ui_brush_ink"); tBrushTeal = L("ui_brush_teal"); tVignette = L("ui_vignette"); tDiamond = L("ui_diamond"); tInk = L("ui_inkblot");
        tGradL = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int i = 0; i < 256; i++) { float k = i / 255f; tGradL.SetPixel(i, 0, new Color(0.01f, 0.01f, 0.03f, Mathf.Lerp(0.92f, 0f, Mathf.SmoothStep(0, 1, k)))); }
        tGradL.Apply();
        var r = new System.Random(3);
        rainX = new float[90]; rainY = new float[90]; rainL = new float[90];
        for (int i = 0; i < 90; i++) { rainX[i] = (float)r.NextDouble(); rainY[i] = (float)r.NextDouble(); rainL[i] = 30 + (float)r.NextDouble() * 60; }
        moteX = new float[28]; moteY = new float[28]; moteS = new float[28];
        for (int i = 0; i < 28; i++) { moteX[i] = (float)r.NextDouble(); moteY[i] = (float)r.NextDouble(); moteS[i] = 0.3f + (float)r.NextDouble(); }
        nameInput = PlayerPrefs.GetString("muk_name", "한결");
    }

    GUIStyle St(int size, Color c, TextAnchor a = TextAnchor.UpperLeft, FontStyle fs = FontStyle.Normal)
    {
        var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, alignment = a, fontStyle = fs, wordWrap = true, richText = true };
        s.normal.textColor = c; return s;
    }

    void Init()
    {
        if (sBody != null) return;
        sTitle = St(96, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        sSub = St(30, new Color(0.85f, 0.9f, 0.95f), TextAnchor.MiddleCenter);
        sBody = St(30, Color.white);
        sName = St(26, new Color(0.45f, 0.95f, 0.88f), TextAnchor.UpperLeft, FontStyle.Bold);
        sSmall = St(22, new Color(0.85f, 0.88f, 0.92f));
        sCenter = St(28, Color.white, TextAnchor.MiddleCenter);
        sObj = St(26, new Color(1f, 0.93f, 0.75f));
        sDmg = St(34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        sKey = St(22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        sBtn = new GUIStyle(GUI.skin.button) { font = font, fontSize = 30, border = new RectOffset(20, 20, 20, 20) };
        sBtn.normal.textColor = new Color(0.9f, 0.93f, 0.97f); sBtn.hover.textColor = new Color(0.6f, 1f, 0.93f); sBtn.active.textColor = Color.white;
        if (tBtn) { sBtn.normal.background = tBtn; sBtn.hover.background = tBtnHover; sBtn.active.background = tBtnHover; sBtn.focused.background = tBtn; }
        sField = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 34, alignment = TextAnchor.MiddleCenter, border = new RectOffset(16, 16, 16, 16) };
        sField.normal.textColor = Color.white; sField.focused.textColor = new Color(0.7f, 1f, 0.95f); sField.hover.textColor = Color.white;
        if (tBar) { sField.normal.background = tBar; sField.focused.background = tBar; sField.hover.background = tBar; }
    }

    // 9-slice: 모서리(b px)는 그대로, 가운데만 늘림
    void Slice(Rect r, Texture2D t, int b, Color? tint = null)
    {
        if (!t) { Rect(r, new Color(0.03f, 0.04f, 0.07f, 0.85f)); return; }
        var o = GUI.color; if (tint.HasValue) GUI.color = tint.Value;
        float tw = t.width, th = t.height, bu = b / tw, bv = b / th; float bx = Mathf.Min(b, r.width / 2), by = Mathf.Min(b, r.height / 2);
        float[] xs = { r.x, r.x + bx, r.xMax - bx, r.xMax }, ys = { r.y, r.y + by, r.yMax - by, r.yMax };
        float[] us = { 0, bu, 1 - bu, 1 }, vs = { 1, 1 - bv, bv, 0 };
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
            GUI.DrawTextureWithTexCoords(new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]), t, new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]));
        GUI.color = o;
    }
    void Tex(Rect r, Texture2D t, Color c) { if (!t) return; var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, t); GUI.color = o; }

    void Rect(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }
    void Shadow(Rect r, string s, GUIStyle st)
    {
        var c = st.normal.textColor; st.normal.textColor = new Color(0, 0, 0, 0.8f * c.a);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st); st.normal.textColor = c; GUI.Label(r, s, st);
    }
    void Img(Rect r, Texture t, bool cover = true)
    {
        if (!t) return;
        GUI.DrawTexture(r, t, cover ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit);
    }

    void OnGUI()
    {
        var d = Director.I; if (!d) return;   // v0.8a: 공통 화면은 Director로, 프롤로그 전용 화면(타이틀·오프닝·기억 조각·엔딩)만 Game으로
        var g = d as Game;
        Init();
        float s = Screen.height / RH;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        float w = W, h = RH;
        GUI.depth = 0;

        if (g && g.phase == Game.Ph.Title) { DrawTitle(g, w, h); return; }
        if (g && g.phase == Game.Ph.Intro) { DrawIntro(g, w, h); return; }
        bool showEnd = g && g.showEnd, showMemory = g && g.showMemory;

        // 레터박스
        if (d.lb > 0) { float bh = 110 * d.lb; Rect(new Rect(0, 0, w, bh), Color.black); Rect(new Rect(0, h - bh, w, bh), Color.black); }

        if (!showEnd && !showMemory) DrawHUD(d, w, h);
        DrawDamage(w, h, s);

        if (d.dlg != null) DrawDialogue(d, w, h);
        if (d.toastT > 0) DrawToast(d, w);
        if (Player.I && Player.I.ultNameT > 0) DrawUltName(Player.I.ultNameT, w, h);
        if (g && g.showPossessCut && g.possessTex) { float a = Mathf.Clamp01(g.possessCutT / 0.4f); var o = GUI.color; GUI.color = new Color(1, 1, 1, a); Img(new Rect(0, h * 0.18f, w, h * 0.64f), g.possessTex); GUI.color = o; }
        if (showMemory) DrawMemory(g, w, h);

        // 화면 효과
        if (FX.I && FX.I.flash > 0) { var c = FX.I.flashColor; c.a = Mathf.Clamp01(FX.I.flash) * 0.7f; Rect(new Rect(0, 0, w, h), c); }
        if (Player.I && d.ControlEnabled && Player.I.hp < Player.I.max * 0.25f) Rect(new Rect(0, 0, w, h), new Color(0.6f, 0, 0.05f, 0.18f + 0.08f * Mathf.Sin(Time.time * 6)));
        if (d.fade > 0) Rect(new Rect(0, 0, w, h), new Color(0, 0, 0, d.fade));

        if (showEnd) DrawEnd(g, w, h);
        if (Director.Paused) DrawPause(d, w, h);
    }

    // ---------------- 타이틀 ----------------
    void DrawTitle(Game g, float w, float h)
    {
        float t = Time.unscaledTime;
        // 1) 배경 그림: 아주 천천히 숨 쉬듯 확대·이동
        if (g.titleTex)
        {
            var tex = g.titleTex; float z = 1.06f + 0.03f * Mathf.Sin(t * 0.12f);
            float aspect = (w / h) / ((float)tex.width / tex.height); float vw = 1 / z, vh = 1 / z; if (aspect > 1) vh /= aspect; else vw *= aspect;
            float cx = 0.5f + 0.02f * Mathf.Sin(t * 0.07f), cy = 0.5f + 0.01f * Mathf.Cos(t * 0.09f);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), tex, new Rect(cx - vw / 2, cy - vh / 2, vw, vh));
        }
        Rect(new Rect(0, 0, w, h), new Color(0.03f, 0.03f, 0.08f, 0.25f));
        if (tGradL) GUI.DrawTexture(new Rect(0, 0, w * 0.62f, h), tGradL);            // 왼쪽을 어둡게 → 글자가 또렷
        if (tVignette) GUI.DrawTexture(new Rect(-w * 0.1f, -h * 0.1f, w * 1.2f, h * 1.2f), tVignette);
        // 2) 빗줄기
        for (int i = 0; i < rainX.Length; i++)
        {
            float y = ((rainY[i] + t * (0.9f + rainL[i] / 120f)) % 1f) * (h + 200) - 100, x = rainX[i] * w - (y * 0.12f);
            var piv = new Vector2(x, y); var m = GUI.matrix; GUIUtility.RotateAroundPivot(12f, piv);
            Rect(new Rect(x, y, 1.5f, rainL[i]), new Color(0.7f, 0.8f, 0.95f, 0.10f + rainL[i] / 900f)); GUI.matrix = m;
        }
        // 3) 떠오르는 청록 먹빛 입자
        for (int i = 0; i < moteX.Length; i++)
        {
            float y = h - ((moteY[i] + t * 0.025f * moteS[i]) % 1f) * h, x = moteX[i] * w + Mathf.Sin(t * 0.6f + i) * 18;
            float a = 0.25f + 0.25f * Mathf.Sin(t * 1.3f + i * 2.1f); float sz = 5 + 9 * moteS[i];
            Tex(new Rect(x, y, sz, sz), tDiamond, new Color(0.4f, 1f, 0.9f, a * 0.6f));
        }
        // 4) 로고: 먹 번짐 위에 붓글씨 '墨影' + 청록 빛
        float lx = 150, ly = 120;
        Tex(new Rect(lx - 160, ly - 120, 760, 560), tInk, new Color(1, 1, 1, 0.55f));
        var sLogo = new GUIStyle(GUI.skin.label) { font = brushFont, fontSize = 200, alignment = TextAnchor.UpperLeft };
        for (int k = 0; k < 10; k++)
        {
            float ang = k / 10f * Mathf.PI * 2, rr = 7 + 2 * Mathf.Sin(t * 2);
            sLogo.normal.textColor = new Color(0.3f, 1f, 0.9f, 0.07f);
            GUI.Label(new Rect(lx + Mathf.Cos(ang) * rr, ly + Mathf.Sin(ang) * rr, 700, 260), "墨影", sLogo);
        }
        sLogo.normal.textColor = new Color(0.02f, 0.03f, 0.05f, 1f); GUI.Label(new Rect(lx + 5, ly + 6, 700, 260), "墨影", sLogo);
        sLogo.normal.textColor = new Color(0.93f, 0.95f, 0.97f, 1f); GUI.Label(new Rect(lx, ly, 700, 260), "墨影", sLogo);
        Tex(new Rect(lx - 10, ly + 250, 560, 34), tBrushTeal, new Color(1, 1, 1, 0.85f));
        var sKo = St(44, new Color(0.88f, 0.95f, 0.98f), TextAnchor.MiddleLeft, FontStyle.Bold); sKo.font = brushFont;
        Shadow(new Rect(lx + 8, ly + 290, 600, 60), "묵   영", sKo);
        Shadow(new Rect(lx + 8, ly + 350, 700, 40), "프롤로그  ·  비 내리는 구시가", St(26, new Color(0.75f, 0.85f, 0.92f), TextAnchor.MiddleLeft));

        // 5) 메뉴
        float bw = 460, x0 = lx + 8, y0 = 600;
        Shadow(new Rect(x0, y0, bw, 34), "주인공 이름", St(22, new Color(0.6f, 0.95f, 0.88f), TextAnchor.MiddleLeft, FontStyle.Bold));
        GUI.SetNextControlName("nameField");
        nameInput = GUI.TextField(new Rect(x0, y0 + 38, bw, 64), nameInput ?? "", 8, sField);
        Input.imeCompositionMode = IMECompositionMode.On;
        if (GUI.Button(new Rect(x0, y0 + 124, bw, 70), "새로 시작", sBtn)) g.BeginIntro(nameInput);
        float yy = y0 + 206;
        if (g.HasSave) { if (GUI.Button(new Rect(x0, yy, bw, 70), "이어하기", sBtn)) g.Continue(); yy += 82; }
        if (GUI.Button(new Rect(x0, yy, bw, 60), "종료", sBtn)) Application.Quit();
        var e = Event.current;
        if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) { g.BeginIntro(nameInput); e.Use(); }
        Shadow(new Rect(0, h - 70, w - 50, 30), "WASD 이동 · Shift 달리기 · Space 회피 · 좌클릭/J 공격 · Q/E/R 기술 · F 대화 · Esc 메뉴", St(19, new Color(0.8f, 0.84f, 0.9f, 0.8f), TextAnchor.MiddleRight));
        Shadow(new Rect(0, h - 40, w - 50, 30), "초기 버전 v0.7", St(18, new Color(0.65f, 0.7f, 0.78f, 0.8f), TextAnchor.MiddleRight));
    }

    // ---------------- 오프닝 컷씬 ----------------
    // 그림은 천천히 확대·이동(켄 번스), 앞뒤 0.9초 검은 화면으로 넘어가고, 내레이션은 조금 늦게 떠오른다.
    void DrawIntro(Game g, float w, float h)
    {
        Rect(new Rect(0, 0, w, h), Color.black);
        var texs = g.introTex; int n = texs != null ? texs.Length : 0;
        int i = Mathf.Min(g.introIdx, Mathf.Max(0, Game.IntroText.Length - 1));
        float t = g.introT, T = Game.IntroSlide;
        float a = Mathf.Clamp01(t / 0.9f) * Mathf.Clamp01((T - t) / 0.9f) * (1f - Mathf.Clamp01(g.introFade));
        if (g.introIdx < n && texs[g.introIdx])
        {
            var tex = texs[g.introIdx];
            float k = Mathf.Clamp01(t / T);
            float zoom = Mathf.Lerp(1.0f, 1.12f, k);                         // 보이는 부분이 점점 좁아짐 = 확대
            float aspect = (w / h) / ((float)tex.width / tex.height);       // 화면을 꽉 채우도록 자르기
            float vw = 1f / zoom, vh = 1f / zoom;
            if (aspect > 1) vh /= aspect; else vw *= aspect;
            float dir = (g.introIdx % 2 == 0) ? 1 : -1;                     // 장마다 좌우 이동 방향을 바꿈
            float cx = 0.5f + dir * Mathf.Lerp(-0.04f, 0.04f, k), cy = 0.5f + Mathf.Lerp(0.02f, -0.02f, k);
            cx = Mathf.Clamp(cx, vw / 2, 1 - vw / 2); cy = Mathf.Clamp(cy, vh / 2, 1 - vh / 2);
            var o = GUI.color; GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), tex, new Rect(cx - vw / 2, cy - vh / 2, vw, vh));
            GUI.color = o;
        }
        // 아래쪽 자막 띠
        float ta = Mathf.Clamp01((t - 0.7f) / 0.8f) * Mathf.Clamp01((T - t) / 0.7f) * (1f - Mathf.Clamp01(g.introFade));
        Rect(new Rect(0, h - 250, w, 250), new Color(0, 0, 0, 0.55f * a));
        var st = St(34, new Color(0.95f, 0.95f, 0.97f, ta), TextAnchor.MiddleCenter);
        string line = Game.IntroText[i].Replace("\\n", "\n").Replace("{name}", g.PlayerName);
        Shadow(new Rect(w * 0.08f, h - 235, w * 0.84f, 200), line, st);
        Shadow(new Rect(0, 30, w - 40, 40), $"{Mathf.Min(g.introIdx + 1, Game.IntroText.Length)} / {Game.IntroText.Length}    Space 다음 · Esc 건너뛰기", St(20, new Color(0.75f, 0.78f, 0.82f, 0.8f), TextAnchor.MiddleRight));
        if (g.introFade > 0) Rect(new Rect(0, 0, w, h), new Color(0, 0, 0, Mathf.Clamp01(g.introFade)));
    }

    // ---------------- 전투 HUD ----------------
    void Bar(Rect r, float k, Color c, string label)
    {
        Slice(new Rect(r.x - 6, r.y - 6, r.width + 12, r.height + 12), tBar, 12);
        Rect(r, new Color(0.06f, 0.06f, 0.09f, 0.9f));
        float fw = r.width * Mathf.Clamp01(k);
        Rect(new Rect(r.x, r.y, fw, r.height), c);
        Rect(new Rect(r.x, r.y, fw, r.height * 0.4f), new Color(1, 1, 1, 0.16f));
        if (fw > 2) Rect(new Rect(r.x + fw - 2, r.y, 2, r.height), new Color(1, 1, 1, 0.6f));
        if (label != null) GUI.Label(new Rect(r.x + 8, r.y - 3, r.width, r.height + 6), label, St(20, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold));
    }

    void DrawHUD(Director g, float w, float h)
    {
        var p = Player.I; if (!p) return;
        float top = 30 + 110 * g.lb;
        bool showBars = g.ShowBars;
        if (showBars)
        {
            Bar(new Rect(40, top, 380, 26), p.hp / p.max, p.Possessed ? new Color(0.25f, 0.85f, 0.75f) : new Color(0.85f, 0.3f, 0.3f), $"{Mathf.CeilToInt(p.hp)} / {p.max:0}");
            if (p.Possessed)
            {
                bool full = p.gauge >= 100;
                Bar(new Rect(40, top + 38, 300, 16), p.gauge / 100f, full ? new Color(0.5f, 1f, 0.95f, 0.8f + 0.2f * Mathf.Sin(Time.time * 8)) : new Color(0.2f, 0.55f, 0.6f), null);
                GUI.Label(new Rect(350, top + 30, 200, 30), full ? "게이지 가득 · R" : "게이지", St(18, new Color(0.7f, 1f, 0.95f)));
            }
        }
        if (!string.IsNullOrEmpty(g.objective) && g.dlg == null)
        {
            float oy = top + (showBars ? 76 : 0);
            Tex(new Rect(26, oy - 6, 620, 52), tBrushInk, new Color(1, 1, 1, 0.55f));
            Tex(new Rect(44, oy + 12, 16, 16), tDiamond, new Color(1f, 0.85f, 0.5f, 0.95f));
            Shadow(new Rect(70, oy, 900, 40), g.objective, sObj);
        }

        // 기술 칸
        if (p.Possessed && showBars)
        {
            Skill(new Rect(w - 330, h - 150, 84, 84), "Q", "결정 가시", 1 - p.cq / Player.CQ);
            Skill(new Rect(w - 230, h - 150, 84, 84), "E", "부식 돌진", 1 - p.ce / Player.CE);
            Skill(new Rect(w - 130, h - 150, 84, 84), "R", Player.UltName, p.gauge / 100f);
        }
        // 보스 체력
        var boss = g.BossFoe;
        if (boss)
        {
            float bw = 760, x = (w - bw) / 2;
            Shadow(new Rect(x, top - 4, bw, 34), g.BossName, St(24, new Color(1f, 0.6f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Bold));
            Bar(new Rect(x, top + 34, bw, 18), boss.hp / boss.max, new Color(0.85f, 0.15f, 0.2f), null);
        }
        // 안내·상호작용
        if (g.tipT > 0 && !string.IsNullOrEmpty(g.tip) && g.dlg == null)
        {
            var c = new Color(1, 1, 1, Mathf.Clamp01(g.tipT));
            var st = St(24, c, TextAnchor.MiddleCenter);
            Slice(new Rect(w / 2 - 580, h - 256, 1160, 58), tPanel, 18, new Color(1, 1, 1, 0.85f * c.a));
            GUI.Label(new Rect(w / 2 - 560, h - 250, 1120, 46), g.tip, st);
        }
        if (g.prompt != null && g.dlg == null)
        {
            Slice(new Rect(w / 2 - 210, h - 336, 420, 64), tPanel, 18);
            Rect(new Rect(w / 2 - 190, h - 320, 34, 32), new Color(0.45f, 1f, 0.9f, 0.95f));
            GUI.Label(new Rect(w / 2 - 190, h - 320, 34, 32), "F", St(22, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold));
            GUI.Label(new Rect(w / 2 - 146, h - 330, 340, 52), g.prompt, St(26, Color.white, TextAnchor.MiddleLeft));
        }
        // 획득
        for (int i = 0; i < g.lootFeed.Count; i++)
        {
            var l = g.lootFeed[i]; float a = Mathf.Clamp01(l.t);
            Slice(new Rect(w - 366, 216 + i * 46, 330, 44), tPanel, 14, new Color(1, 1, 1, 0.8f * a));
            GUI.Label(new Rect(w - 350, 220 + i * 44, 310, 38), l.text, St(22, new Color(1f, 0.92f, 0.6f, a), TextAnchor.MiddleLeft));
        }
        if (!GameInput.Locked && g.ControlEnabled && !GameInput.overrideOn)
            Shadow(new Rect(0, h - 60, w, 40), "화면을 클릭하면 마우스로 시점 조작 · Esc 메뉴", St(20, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter));
    }

    void Skill(Rect r, string key, string label, float ready)
    {
        bool ok = ready >= 1f;
        Slice(r, ok ? tBtnHover : tBtn, 16);
        var inner = new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12);
        Rect(new Rect(inner.x, inner.y + inner.height * (1 - Mathf.Clamp01(ready)), inner.width, inner.height * Mathf.Clamp01(ready)), ok ? new Color(0.3f, 0.95f, 0.85f, 0.55f + 0.15f * Mathf.Sin(Time.time * 6)) : new Color(0.22f, 0.42f, 0.48f, 0.7f));
        Shadow(r, key, St(36, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
        GUI.Label(new Rect(r.x - 20, r.y + r.height + 4, r.width + 40, 30), label, St(18, Color.white, TextAnchor.UpperCenter));
    }

    void DrawDamage(float w, float h, float s)
    {
        if (!FX.I) return; var cam = Camera.main; if (!cam) return;
        foreach (var d in FX.I.dmgs)
        {
            var sp = cam.WorldToScreenPoint(d.p + Vector3.up * d.t * 1.2f); if (sp.z < 0) continue;
            float x = sp.x / s, y = (Screen.height - sp.y) / s;
            var c = d.c; c.a = Mathf.Clamp01((0.9f - d.t) * 3);
            var st = St(Mathf.RoundToInt(34 * d.size), c, TextAnchor.MiddleCenter, FontStyle.Bold);
            Shadow(new Rect(x - 100, y - 30, 200, 60), d.s, st);
        }
    }

    // ---------------- 대사창 ----------------
    void DrawDialogue(Director g, float w, float h)
    {
        var line = g.dlg[g.dlgIdx];
        string who = g.Fmt(line.who), text = g.Fmt(line.text);
        int n = Mathf.Min(text.Length, (int)g.dlgType);
        float bw = Mathf.Min(1300, w - 120), x = (w - bw) / 2, y = h - 270 - 110 * g.lb * 0.2f;
        var nameCol = who.StartsWith("???") ? new Color(0.78f, 0.68f, 1f) : who.Contains("빙의") || who == "묵영" ? new Color(0.45f, 0.95f, 0.88f) : who == "뉴스" ? new Color(0.6f, 0.8f, 1f) : new Color(1f, 0.86f, 0.62f);
        // 판넬(먹빛 9-slice) + 이름표(붓 획) + 글자 그림자
        Slice(new Rect(x, y, bw, 210), tPanel, 22);
        float nw = Mathf.Max(220, who.Length * 30 + 90);
        Tex(new Rect(x - 18, y - 34, nw, 64), tBrushName, new Color(nameCol.r * 0.55f, nameCol.g * 0.55f, nameCol.b * 0.55f, 0.95f));
        Shadow(new Rect(x + 30, y - 28, nw, 52), who, St(30, nameCol, TextAnchor.MiddleLeft, FontStyle.Bold));
        Shadow(new Rect(x + 40, y + 46, bw - 90, 140), text.Substring(0, n), sBody);
        if (n >= text.Length)
        {
            float bob = Mathf.Sin(Time.time * 5) * 4;
            Tex(new Rect(x + bw - 58, y + 168 + bob, 20, 20), tDiamond, new Color(0.45f, 1f, 0.9f, 0.9f));
        }
        GUI.Label(new Rect(x, y + 214, bw - 10, 30), "F · Space · 클릭으로 넘기기", St(18, new Color(1, 1, 1, 0.45f), TextAnchor.UpperRight));
    }

    // v0.7e 필살기 이름(클로즈업 동안 왼쪽 아래에서 붓자국과 함께 들어옴)
    void DrawUltName(float t, float w, float h)
    {
        float life = 1.3f, e = life - t;                                   // 지난 시간
        float a = Mathf.Clamp01(e / 0.12f) * Mathf.Clamp01(t / 0.25f);
        float slide = (1 - Mathf.Clamp01(e / 0.18f)); slide = slide * slide * 160;
        float x = 90 - slide, y = h - 110 * 1 - 250;
        Tex(new Rect(x - 40, y - 10, 760, 170), tBrushName, new Color(0.02f, 0.05f, 0.06f, 0.92f * a));
        Rect(new Rect(x - 10, y + 128, 520 * Mathf.Clamp01(e / 0.3f), 4), new Color(0.35f, 1f, 0.9f, a));
        GUI.Label(new Rect(x + 4, y + 4, 700, 110), Player.UltName, St(92, new Color(0f, 0f, 0f, 0.6f * a), TextAnchor.UpperLeft, FontStyle.Bold));
        GUI.Label(new Rect(x, y, 700, 110), Player.UltName, St(92, new Color(0.85f, 1f, 0.97f, a), TextAnchor.UpperLeft, FontStyle.Bold));
        GUI.Label(new Rect(x + 330, y + 40, 400, 60), "墨影波", St(40, new Color(0.4f, 1f, 0.9f, a)));
    }

    void DrawToast(Director g, float w)
    {
        float a = Mathf.Clamp01(g.toastT * 2) * (0.7f + 0.3f * Mathf.Sin(Time.time * 10));
        float bw = 820, x = (w - bw) / 2, y = 150;
        Slice(new Rect(x, y, bw, 110), tToast, 20, new Color(1, 1, 1, a));
        GUI.Label(new Rect(x, y + 8, bw, 56), "! " + g.toastTitle + " !", St(40, new Color(1, 1, 1, a), TextAnchor.MiddleCenter, FontStyle.Bold));
        GUI.Label(new Rect(x, y + 62, bw, 40), g.toastSub, St(24, new Color(1f, 0.85f, 0.85f, a), TextAnchor.MiddleCenter));
    }

    void DrawMemory(Game g, float w, float h)
    {
        Rect(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.92f));
        Img(new Rect(w * 0.1f, 70, w * 0.8f, h * 0.68f), g.memoryTex, false);
        Shadow(new Rect(0, h * 0.68f + 90, w, 50), "기억 조각 · 무너져 내리는 다른 세계의 하늘", St(32, new Color(1f, 0.9f, 0.7f), TextAnchor.MiddleCenter));
        if (GUI.Button(new Rect(w / 2 - 160, h - 150, 320, 66), "계속 (F)", sBtn) || GameInput.Advance()) g.CloseMemory();
    }

    void DrawEnd(Game g, float w, float h)
    {
        Rect(new Rect(0, 0, w, h), new Color(0.02f, 0.02f, 0.04f, 0.95f));
        Shadow(new Rect(0, 160, w, 100), "프롤로그 끝", St(72, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
        Shadow(new Rect(0, 260, w, 50), $"{g.PlayerName}와 묵영의 계약은 이제 막 시작되었다 — 1부에서 계속", sSub);
        float x = w / 2 - 260, y = 380;
        void Row(string a, string b, int i) { GUI.Label(new Rect(x, y + i * 56, 300, 50), a, St(30, new Color(0.75f, 0.8f, 0.9f))); GUI.Label(new Rect(x + 300, y + i * 56, 260, 50), b, St(30, Color.white, TextAnchor.UpperRight, FontStyle.Bold)); }
        Row("플레이 시간", g.endTime ?? "-", 0); Row("쓰러진 횟수", g.deaths.ToString(), 1); Row("획득한 소재", g.lootN.ToString(), 2);
        if (Game.WorldAvailable && GUI.Button(new Rect(w / 2 - 270, h - 350, 540, 70), "1부 · 동래 해안으로 (개발 중)", sBtn)) g.GoWorld();
        if (GUI.Button(new Rect(w / 2 - 270, h - 260, 250, 70), "처음부터", sBtn)) g.Restart();
        if (GUI.Button(new Rect(w / 2 + 20, h - 260, 250, 70), "종료", sBtn)) Application.Quit();
    }

    void DrawPause(Director g, float w, float h)
    {
        Rect(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.7f));
        Shadow(new Rect(0, 180, w, 80), "일시정지", St(56, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold));
        float x = w / 2 - 200;
        if (GUI.Button(new Rect(x, 330, 400, 70), "계속하기", sBtn)) g.TogglePause();
        if (GUI.Button(new Rect(x, 420, 400, 70), "타이틀로", sBtn)) g.Restart();
        if (GUI.Button(new Rect(x, 510, 400, 70), "게임 종료", sBtn)) Application.Quit();
        GUI.Label(new Rect(0, 640, w, 200), g.PauseHelp, St(24, new Color(0.85f, 0.88f, 0.92f), TextAnchor.UpperCenter));
    }
}
