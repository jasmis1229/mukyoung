// v0.7e 필살기 광선용 무광 셰이더 (참고: Harry Alisavakis 'Anime Laser Beam' 분석 — 흐르는 노이즈 + 정점 흔들림 + 가장자리 빛)
// 원통(uv.y = 길이 방향 0~1, uv.x = 둘레)에 씀. _Add=1 더하기(빛), 0 = 반투명(먹 소용돌이).
Shader "Muk/Beam"
{
    Properties
    {
        _NoiseTex("Noise", 2D) = "gray" {}
        [HDR] _Color("Edge Color", Color) = (0.3,1.6,1.4,1)
        [HDR] _Core("Core Color", Color) = (1.6,2.2,2.2,1)
        _Tile("Noise Tiling (x 둘레, y 길이)", Vector) = (2, 6, 0, 0)
        _Scroll("Scroll (x, y)", Vector) = (0.6, -4, 0, 0)
        _Disp("Vertex Displace", Float) = 0.08
        _Fres("Fresnel Power", Float) = 2.0
        _NoiseAmt("Noise Amount", Float) = 0.8
        _Cut("Dissolve Cut", Range(0,1)) = 0
        _Alpha("Alpha", Range(0,1)) = 1
        _Len("Length (m)", Float) = 20
        [Enum(UnityEngine.Rendering.BlendMode)] _Src("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST; half4 _Color; half4 _Core; float4 _Tile; float4 _Scroll;
                float _Disp; float _Fres; float _NoiseAmt; float _Cut; float _Alpha; float _Len; half _Src; half _Dst;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 nW : TEXCOORD1; float3 pW : TEXCOORD2; };
            float2 NUV(float2 uv) { return float2(uv.x * _Tile.x, uv.y * _Tile.y * _Len * 0.1) + _Time.y * _Scroll.xy; }
            V vert(A a)
            {
                V o;
                float n = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, NUV(a.uv) * 0.5, 0).r;
                float3 p = a.p.xyz + a.n * (n - 0.5) * _Disp;
                o.pW = TransformObjectToWorld(p); o.p = TransformWorldToHClip(o.pW);
                o.nW = TransformObjectToWorldNormal(a.n); o.uv = a.uv; return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 vd = normalize(GetWorldSpaceViewDir(i.pW));
                float3 n = normalize(i.nW) * (front ? 1 : -1);
                float f = pow(1 - saturate(abs(dot(n, vd))), _Fres);             // 가장자리 1, 가운데 0
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, NUV(i.uv)).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, NUV(i.uv * float2(1.7, 0.6)) * 1.3 + 0.37).r;
                float nz = saturate(n1 * n2 * 2.2);
                clip(nz + 0.25 - _Cut * 1.25);
                // 시작·끝 부드럽게
                float ends = saturate(i.uv.y * _Len / 0.4) * saturate((1 - i.uv.y) * _Len / 1.2);
                half3 col = _Core.rgb * (1 - f) * (0.75 + 0.5 * nz) + _Color.rgb * (f * 1.4 + nz * _NoiseAmt);
                half a = saturate((0.35 + nz * _NoiseAmt + f) * _Alpha * ends);
                if (_Dst == 1) return half4(col * a, 1);                          // 더하기
                return half4(_Color.rgb, saturate(a * (0.25 + nz)));               // 반투명(먹)
            }
            ENDHLSL
        }
    }
}
