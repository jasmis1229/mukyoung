using UnityEngine;

// 간판 글자: 실행할 때 윈도우 글꼴(맑은 고딕, 일본어는 Yu Gothic/Meiryo 대체)로 3D 글자를 만든다.
// 재질은 우리 셰이더(Muk/Text). 내장 GUI/Text Shader를 빌드에 억지로 넣으면 빌드가 실패해서 바꿈(11-29).
// 주의: 배포판에서는 무료 글꼴(Noto Sans KR/JP, OFL)로 바꿀 것 — 지금은 OS 글꼴을 게임에 포함하지 않으므로 문제없음.
public class Sign : MonoBehaviour
{
    public string text = "";
    public Color color = Color.white;
    public float size = 0.05f;
    public bool vertical;
    static Font font;
    static Material mat;

    void Awake()
    {
        if (!font)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            font = Resources.Load<Font>("Fonts/NotoSansKR");   // 웹: 게임에 넣은 글꼴
#else
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Yu Gothic", "Meiryo", "MS Gothic", "Arial" }, 64);
#endif
            mat = new Material(Resources.Load<Material>("Muk/Text"));
            Font.textureRebuilt += f => { if (f == font && mat) mat.mainTexture = font.material.mainTexture; };
        }
        var tm = gameObject.AddComponent<TextMesh>();
        tm.font = font; tm.fontSize = 64; tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
        tm.color = color;
        tm.text = vertical ? string.Join("\n", text.ToCharArray()) : text;
        mat.mainTexture = font.material.mainTexture;
        var mr = GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
