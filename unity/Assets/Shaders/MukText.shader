// 3D 간판 글자: 글꼴 아틀라스의 알파 × 정점 색. 네온처럼 보이게 색을 조금 밝게(블룸에 걸리게).
Shader "Muk/Text"
{
    Properties
    {
        _MainTex("Font Texture", 2D) = "white" {}
        _Boost("Brightness", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; half _Boost; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            V vert(A a) { V o; o.p = TransformObjectToHClip(a.p.xyz); o.uv = TRANSFORM_TEX(a.uv, _MainTex); o.c = a.c; return o; }
            half4 frag(V i) : SV_Target { half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a; return half4(i.c.rgb * _Boost, i.c.a * a); }
            ENDHLSL
        }
    }
}
