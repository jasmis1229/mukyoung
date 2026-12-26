// 묵영 먼 경치 셰이더 (v0.8c): 정점 색(지형 레이어 평균색을 미리 칠해 둔 것) + 주광 램버트 + 환경광 + 안개.
// 가까운 칸(Terrain Lit)과 색·밝기가 비슷하게 보이도록 같은 빛 계산 순서를 따름. 그림자는 받지 않음(먼 곳이라 그림자 거리 밖).
// v0.13: 정점 색만 있어 먼 산이 한 색 판처럼 밋밋 → 가까운 지형과 같은 실사 텍스처(풀·바위)를 평균색으로 나눠 '무늬'만 곱함.
//   평평한 곳은 풀(위에서 본 면), 비탈은 바위(세 방향 투영). 큰 무늬(1/37)와 작은 무늬(1/9)를 섞어 타일 반복이 덜 보이게
Shader "Muk/Far"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
        _DetA("Grass detail", 2D) = "grey" {}
        _DetB("Rock detail", 2D) = "grey" {}
        _AvgA("Grass avg (linear)", Color) = (0.5,0.5,0.5,1)
        _AvgB("Rock avg (linear)", Color) = (0.5,0.5,0.5,1)
        _DetStr("Detail strength", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "FarForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; half4 _AvgA; half4 _AvgB; half _DetStr;
            CBUFFER_END
            TEXTURE2D(_DetA); SAMPLER(sampler_DetA); TEXTURE2D(_DetB); SAMPLER(sampler_DetB);
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; half3 c : TEXCOORD0; float3 n : TEXCOORD1; half fog : TEXCOORD2; float3 wp : TEXCOORD3; };
            V vert(A v)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(v.pos.xyz);
                o.cs = p.positionCS; o.n = TransformObjectToWorldNormal(v.n); o.c = v.c.rgb * _Tint.rgb;
                o.wp = p.positionWS; o.fog = ComputeFogFactor(p.positionCS.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 N = normalize(i.n);
                Light ml = GetMainLight();
                float3 wp = i.wp;
                half3 ga = SAMPLE_TEXTURE2D(_DetA, sampler_DetA, wp.xz / 9.0).rgb * SAMPLE_TEXTURE2D(_DetA, sampler_DetA, wp.xz / 37.0 + 0.31).rgb / max(_AvgA.rgb * _AvgA.rgb, 1e-3);
                float3 bw = pow(abs(N), 4); bw /= (bw.x + bw.y + bw.z);
                half3 rb = (SAMPLE_TEXTURE2D(_DetB, sampler_DetB, wp.zy / 14.0).rgb * bw.x + SAMPLE_TEXTURE2D(_DetB, sampler_DetB, wp.xz / 14.0).rgb * bw.y + SAMPLE_TEXTURE2D(_DetB, sampler_DetB, wp.xy / 14.0).rgb * bw.z) / max(_AvgB.rgb, 1e-3);
                half3 det = lerp(rb, ga, smoothstep(0.62, 0.86, N.y));
                det = lerp(1, clamp(det, 0.3, 2.2), _DetStr);
                half3 col = i.c * det * (ml.color * saturate(dot(N, ml.direction)) + SampleSH(N));
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
