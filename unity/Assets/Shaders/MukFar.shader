// 묵영 먼 경치 셰이더 (v0.8c): 정점 색(지형 레이어 평균색을 미리 칠해 둔 것) + 주광 램버트 + 환경광 + 안개.
// 가까운 칸(Terrain Lit)과 색·밝기가 비슷하게 보이도록 같은 빛 계산 순서를 따름. 그림자는 받지 않음(먼 곳이라 그림자 거리 밖).
Shader "Muk/Far"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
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
                half4 _Tint;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; half3 c : TEXCOORD0; float3 n : TEXCOORD1; half fog : TEXCOORD2; };
            V vert(A v)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(v.pos.xyz);
                o.cs = p.positionCS; o.n = TransformObjectToWorldNormal(v.n); o.c = v.c.rgb * _Tint.rgb;
                o.fog = ComputeFogFactor(p.positionCS.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 N = normalize(i.n);
                Light ml = GetMainLight();
                half3 col = i.c * (ml.color * saturate(dot(N, ml.direction)) + SampleSH(N));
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
