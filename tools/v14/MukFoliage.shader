// 묵영 잎·풀 셰이더 (v0.14): 알파 자르기 + 양면(뒷면 노멀을 뒤집지 않음) + 바람 흔들림.
//   바람 무게 = 정점 색 R(tools_opt/v14/build_veg_v14.py가 굽기: 줄기·풀 뿌리 0, 잎·풀 끝 1). 정적 배칭으로 물체 좌표가 사라져도 정점 색은 남음
//   빛: 주광(그림자 받음) + 환경광(SH) + SSAO + 잎 뒤로 비치는 빛 조금 + 안개. 보조광은 계산 안 함(낮·해 질 녘 맵)
Shader "Muk/Foliage"
{
    Properties
    {
        _BaseMap("Base", 2D) = "white" {}
        _BaseColor("Color", Color) = (1,1,1,1)
        _BumpMap("Normal", 2D) = "bump" {}
        _Cutoff("Cutoff", Range(0,1)) = 0.5
        _WindAmp("Wind amplitude (m)", Float) = 0.12
        _WindFreq("Wind frequency", Float) = 1.6
        _Trans("Translucency", Range(0,1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Cutoff; half _WindAmp; half _WindFreq; half _Trans;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        // 세계 좌표 기준 바람: 큰 흔들림(두 사인) × 느린 돌풍 + 잎 떨림
        float3 Wind(float3 wp, half w)
        {
            float t = _Time.y * _WindFreq;
            float ph = dot(wp.xz, float2(0.13, 0.09));
            float gust = 0.55 + 0.45 * sin(_Time.y * 0.41 + wp.x * 0.011 + wp.z * 0.007);
            float s = sin(t + ph) * 0.7 + sin(t * 2.3 + ph * 1.7) * 0.3;
            float3 o = float3(0.8, 0, 0.6) * s * gust;
            o.y = -abs(s) * 0.12 * gust;
            o += float3(sin(t * 5.1 + wp.y * 3.0 + ph * 5.0), sin(t * 4.3 + wp.x * 2.0) * 0.5, cos(t * 5.7 + wp.z * 3.0)) * 0.22;
            return o * (_WindAmp * w);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 wp = TransformObjectToWorld(v.pos.xyz);
                wp += Wind(wp, v.c.r);
                o.wp = wp; o.cs = TransformWorldToHClip(wp);
                VertexNormalInputs ni = GetVertexNormalInputs(v.n, v.t);
                o.n = ni.normalWS; o.t = float4(ni.tangentWS, v.t.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(b.a - _Cutoff);
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 N0 = normalize(i.n); float3 T = normalize(i.t.xyz - N0 * dot(i.t.xyz, N0)); float3 B = cross(N0, T) * i.t.w;
                float3 N = normalize(T * nt.x + B * nt.y + N0 * nt.z);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.wp));
                half sh = L.shadowAttenuation * L.distanceAttenuation;
                half ndl = dot(N, L.direction);
                half aoD = 1, aoI = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs));
                    aoD = ao.directAmbientOcclusion; aoI = ao.indirectAmbientOcclusion;
                #endif
                half3 col = b.rgb * (L.color * sh * aoD * (saturate(ndl) + _Trans * saturate(-ndl) * 0.6) + SampleSH(N) * aoI);
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.pos.xyz); wp += Wind(wp, v.c.r);
                float3 nw = TransformObjectToWorldNormal(v.n);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 ld = normalize(_LightPosition - wp);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(wp, nw, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.cs = cs; o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff); return 0; }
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
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float3 wp = TransformObjectToWorld(v.pos.xyz); wp += Wind(wp, v.c.r); o.cs = TransformWorldToHClip(wp); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float3 wp = TransformObjectToWorld(v.pos.xyz); wp += Wind(wp, v.c.r); o.cs = TransformWorldToHClip(wp); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.n = TransformObjectToWorldNormal(v.n); return o; }
            half4 frag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                float3 n = normalize(i.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n); return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
                #else
                    return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
}
