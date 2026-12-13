// 묵영 풀 셰이더 (v0.8c): 지형 디테일(인스턴싱)용 풀 덤불.
// - 뿌리 → 끝 색 그러데이션(uv.y = 높이 0~1), 월드 위치 잡음으로 덤불마다 색 차이
// - 빛은 위쪽 법선으로 계산해 바닥 지형과 같은 밝기(풀이 땅에서 떠 보이지 않게), 끝은 살짝 밝게
// - 바람: 끝으로 갈수록 크게 흔들림
// - 실시간 그림자를 받음, 거리 끝에서 아래로 줄어들며 사라짐(뚝 끊기지 않게)
Shader "Muk/Grass"
{
    Properties
    {
        _Root("Root", Color) = (0.17,0.29,0.11,1)
        _Tip("Tip", Color) = (0.55,0.70,0.30,1)
        _Var("Variation Color", Color) = (0.62,0.64,0.30,1)
        _Wind("Wind Strength", Float) = 0.12
        _FadeStart("Fade Start", Float) = 60
        _FadeEnd("Fade End", Float) = 85
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "GrassForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Root, _Tip, _Var;
                float _Wind, _FadeStart, _FadeEnd;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half h : TEXCOORD1; half fog : TEXCOORD2; half3 tint : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 root = TransformObjectToWorld(float3(0,0,0));
                float3 ws = TransformObjectToWorld(v.pos.xyz);
                float h = v.uv.y;
                // 바람(큰 물결 + 잔떨림)
                float t = _Time.y;
                float w = sin(t * 1.3 + root.x * 0.07 + root.z * 0.05) * 0.6 + sin(t * 3.1 + root.x * 0.4) * 0.25 + vnoise(root.xz * 0.05 + t * 0.4) * 0.5;
                ws.xz += float2(0.8, 0.5) * w * _Wind * h * h;
                // 먼 곳은 키를 줄여 사라짐
                float dist = distance(root, GetCameraPositionWS());
                float fade = 1 - saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 1));
                ws.y = root.y + (ws.y - root.y) * fade;
                o.cs = TransformWorldToHClip(ws); o.ws = ws; o.h = h;
                o.fog = ComputeFogFactor(o.cs.z);
                float n = vnoise(root.xz * 0.06) * 0.7 + vnoise(root.xz * 0.5) * 0.3;
                o.tint = lerp(half3(1,1,1), _Var.rgb / max(_Tip.rgb, 0.01), smoothstep(0.45, 0.8, n));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 base = lerp(_Root.rgb, _Tip.rgb * i.tint, smoothstep(0.0, 1.0, i.h));
                Light ml = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 N = half3(0,1,0);
                half sh = lerp(0.55, 1.0, ml.shadowAttenuation);
                half3 col = base * (ml.color * saturate(dot(N, ml.direction)) * sh + SampleSH(N));
                col += base * i.h * i.h * 0.12;   // 끝이 햇빛을 머금은 느낌
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
