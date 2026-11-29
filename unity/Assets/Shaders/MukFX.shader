// 이펙트용 무광(조명 없음) 셰이더: 바닥 경고, 고리, 입자, 빛 덩어리.
// _Add = 1 이면 더하기 섞기(빛), 0 이면 일반 반투명.
Shader "Muk/FX"
{
    Properties
    {
        _BaseMap("Texture", 2D) = "white" {}
        [HDR] _BaseColor("Color", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Src("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst("Dst", Float) = 10
        _ZTest("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "FX"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _BaseColor; half _Src; half _Dst; half _ZTest;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; half fog : TEXCOORD1; };
            V vert(A a) { V o; UNITY_SETUP_INSTANCE_ID(a); o.p = TransformObjectToHClip(a.p.xyz); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); o.c = a.c; o.fog = ComputeFogFactor(o.p.z); return o; }
            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor * i.c;
                // 더하기 섞기일 때는 안개로 어둡게만(밝은 빛이 안개 색으로 바뀌지 않게)
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                c.rgb = (_Dst == 1) ? c.rgb * ComputeFogIntensity(i.fog) : MixFog(c.rgb, i.fog);
                #endif
                return c;
            }
            ENDHLSL
        }
    }
}
