// 묵영 툰 셰이더 (URP 17 / Unity 6.6)
// - 주광: 3단 셀(밝은 면 / 그림자 / 깊은 그림자) + 실시간 그림자를 '그림자 단'으로
// - 보조광(가로등·침식 빛): 2단 계단
// - 림 라이트, 발광, 피격 번쩍임(_FlashColor)
// - 외곽선: 반전 헐(앞면 제거), 화면 픽셀 단위 두께 → 멀어지면 가늘어짐
Shader "Muk/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _ShadeColor("Shade (1단 그림자 배율)", Color) = (0.66,0.62,0.76,1)
        _ShadeColor2("Deep Shade (2단)", Color) = (0.42,0.38,0.55,1)
        _Step1("Step 1", Range(-1,1)) = 0.08
        _Step2("Step 2", Range(-1,1)) = -0.45
        _Soft("Band Softness", Range(0.001,0.3)) = 0.025
        _RimColor("Rim Color (a = 세기)", Color) = (0.55,0.75,1,0.25)
        _RimPower("Rim Power", Range(0.5,10)) = 4
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _FlashColor("Hit Flash", Color) = (0,0,0,0)
        _OutlineColor("Outline Color", Color) = (0.10,0.07,0.07,1)
        _OutlinePx("Outline Width (px @1080p)", Range(0,6)) = 2.2
        _Cull("Cull", Float) = 2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _ShadeColor;
        half4 _ShadeColor2;
        half _Step1;
        half _Step2;
        half _Soft;
        half4 _RimColor;
        half _RimPower;
        half4 _EmissionColor;
        half4 _FlashColor;
        half4 _OutlineColor;
        half _OutlinePx;
        half _Cull;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half   fog        : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 Ramp(half ndl, half shadow)
            {
                half b1 = smoothstep(_Step1 - _Soft, _Step1 + _Soft, ndl) * shadow;
                half b2 = smoothstep(_Step2 - _Soft, _Step2 + _Soft, ndl);
                half3 shade = lerp(_ShadeColor2.rgb, _ShadeColor.rgb, b2);
                return lerp(shade, half3(1,1,1), b1);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 N = normalize(i.normalWS) * (front ? 1 : -1);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);

                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light ml = GetMainLight(sc);
                half shadow = ml.shadowAttenuation;
                half ndl = dot(N, ml.direction);
                half3 col = tex.rgb * ml.color * Ramp(ndl, shadow);

                // 환경광은 셀 느낌이 깨지지 않게 위쪽 방향 하나로만
                col += tex.rgb * SampleSH(float3(0,1,0)) * 0.9;

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = N;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_ADDITIONAL_LIGHTS)
                // 보조광(가로등·네온)은 합계를 제한: 제한이 없으면 등 가까이에서 텍스처의 9배까지 밝아져
                // 캐릭터가 하얀 실루엣이 됨(11-29 보스전 촬영에서 발견)
                half3 addl = 0;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    half a = saturate(l.distanceAttenuation) * l.shadowAttenuation;
                    half s = smoothstep(-0.05, 0.05, dot(N, l.direction));
                    addl += l.color * a * lerp(0.35, 1.0, s);
                LIGHT_LOOP_END
                addl = addl / (1.0 + max(addl.r, max(addl.g, addl.b)) * 0.8);   // 부드럽게 포화
                col += tex.rgb * addl;
                #endif

                half rim = pow(saturate(1.0 - saturate(dot(N, V))), _RimPower);
                col += _RimColor.rgb * rim * _RimColor.a * saturate(ndl * 0.5 + 0.7);
                col += _EmissionColor.rgb * tex.rgb + _EmissionColor.rgb * 0.15;
                col = lerp(col, _FlashColor.rgb, _FlashColor.a);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half fog : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 cs = TransformObjectToHClip(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                float2 nCS = mul((float3x3)GetWorldToHClipMatrix(), nWS).xy;
                float len = max(length(nCS), 1e-5);
                // 화면 높이 1080 기준 픽셀 두께. 가까울 때 너무 굵지 않게 w로 곱하고, 멀면 줄임
                float px = _OutlinePx * (_ScreenParams.y / 1080.0) * saturate(8.0 / max(cs.w, 0.01));
                float2 off = (nCS / len) * px * 2.0 / _ScreenParams.xy;
                cs.xy += off * cs.w;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (_OutlinePx <= 0.001) discard;
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 pWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 L = normalize(_LightPosition - pWS);
                #else
                float3 L = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(pWS, nWS, L));
                o.positionCS = ApplyShadowClamping(cs);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
