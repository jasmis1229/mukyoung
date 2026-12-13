// 묵영 바다·강 셰이더 (v0.8c)
// - 수심(장면 깊이 - 물 깊이)으로 얕은 청록 → 깊은 남색, 얕은 곳은 반투명(모래가 비침)
// - 물결 노멀 2겹(서로 다른 방향·크기로 흐름) → 하늘 반사(프레넬) + 해 반짝임(툰풍으로 끊어지게)
// - 해안선 거품 + 밀려오는 물결 띠
// 필요: 카메라 깊이 텍스처(오픈월드 카메라에서 requiresDepthTexture = true)
Shader "Muk/Sea"
{
    Properties
    {
        _Shallow("Shallow", Color) = (0.38,0.82,0.80,1)
        _Deep("Deep", Color) = (0.1,0.38,0.58,1)
        _Horizon("Sky Reflection", Color) = (0.72,0.84,0.95,1)
        _DepthScale("Depth Scale", Float) = 0.22
        _WaveTex("Wave Normal", 2D) = "bump" {}
        _WaveScale("Wave Tiling (m)", Float) = 34
        _WaveSpeed("Wave Speed", Float) = 0.035
        _WaveStrength("Wave Strength", Range(0,1)) = 0.55
        _FoamColor("Foam", Color) = (0.97,0.98,1,1)
        _FoamWidth("Foam Width (m depth)", Float) = 0.55
        _BandWidth("Shore Bands Range (m depth)", Float) = 2.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            Name "SeaForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_WaveTex); SAMPLER(sampler_WaveTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Horizon, _FoamColor;
                float _DepthScale, _WaveScale, _WaveSpeed, _WaveStrength, _FoamWidth, _BandWidth;
                float4 _WaveTex_ST;
            CBUFFER_END

            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float4 sp : TEXCOORD1; half fog : TEXCOORD2; };

            V vert(A v)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(v.pos.xyz);
                o.cs = p.positionCS; o.ws = p.positionWS; o.sp = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z); return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1,0)), f.x), lerp(hash21(i + float2(0,1)), hash21(i + float2(1,1)), f.x), f.y);
            }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 uv1 = i.ws.xz / _WaveScale + float2(t, t * 0.6) * _WaveSpeed;
                float2 uv2 = i.ws.xz / (_WaveScale * 3.3) + float2(-t * 0.7, t) * _WaveSpeed * 0.6;
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveTex, sampler_WaveTex, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveTex, sampler_WaveTex, uv2));
                float camDist = distance(i.ws, GetCameraPositionWS());
                half2 dxy = (n1.xy + n2.xy) * _WaveStrength * lerp(1.0, 0.25, saturate(camDist / 500.0));   // 멀리선 물결을 줄여 반복 무늬가 안 보이게
                float3 N = normalize(float3(dxy.x, 1, dxy.y));

                // 수심
                float2 suv = i.sp.xy / i.sp.w;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float waterZ = i.sp.w;
                float depth = max(0, sceneZ - waterZ);
                // 시선 거리 대신 대략적인 수직 수심(얕은 각도에서 너무 깊게 보이지 않게)
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws);
                float vdepth = depth * saturate(abs(V.y) + 0.15);
                float df = 1 - exp(-vdepth * _DepthScale);
                half3 col = lerp(_Shallow.rgb, _Deep.rgb, df);

                Light ml = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half lit = lerp(0.6, 1.0, ml.shadowAttenuation);
                col *= lit * (0.75 + 0.25 * saturate(dot(N, ml.direction)));

                // 하늘 반사
                half fres = pow(1 - saturate(dot(N, V)), 4);
                col = lerp(col, _Horizon.rgb, fres * 0.75);
                // 해 반짝임(끊어지는 하이라이트)
                float3 R = reflect(-V, N);
                half spec = pow(saturate(dot(R, ml.direction)), 180);
                col += ml.color * smoothstep(0.35, 0.45, spec) * 0.9 * ml.shadowAttenuation;

                // 해안 거품 + 밀려오는 물결 띠
                float nz = vnoise(i.ws.xz * 0.35 + t * 0.15) * 0.6 + vnoise(i.ws.xz * 1.3 - t * 0.2) * 0.4;
                float foam = 1 - smoothstep(_FoamWidth * (0.6 + nz * 0.8) - 0.08, _FoamWidth * (0.6 + nz * 0.8), vdepth);
                float band = frac(vdepth / _BandWidth * 2.2 - t * 0.18 + nz * 0.25);
                float bands = smoothstep(0.86, 0.9, band) * (1 - smoothstep(0.96, 1.0, band)) * (1 - smoothstep(_BandWidth * 0.4, _BandWidth, vdepth));
                float f = saturate(foam + bands * 0.8);
                col = lerp(col, _FoamColor.rgb, f);

                half alpha = saturate(0.35 + vdepth * 0.9) ;
                alpha = max(alpha, f);
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
