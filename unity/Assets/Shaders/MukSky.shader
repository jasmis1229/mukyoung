// 묵영 하늘 셰이더 (v0.8c): 오픈월드용 스카이박스
// - 천정 → 지평선 그러데이션 + 지평선 아래는 안개색(바다 끝과 이어지게)
// - 해 원반 + 해 주변 빛무리
// - 툰풍 뭉게구름: 하늘 방향을 구름 판(dir.xz / dir.y)에 투영한 잡음을 문턱값으로 잘라 2단 음영(해 쪽 밝게, 아래 그림자), 천천히 흐름
// - 지평선 가까이는 구름을 옅게(원근감), 아주 멀리는 안개색으로
Shader "Muk/Sky"
{
    Properties
    {
        _Zenith("Zenith", Color) = (0.27,0.52,0.86,1)
        _Horizon("Horizon", Color) = (0.70,0.83,0.95,1)
        _Below("Below Horizon", Color) = (0.62,0.75,0.86,1)
        _SunColor("Sun", Color) = (1,0.96,0.86,1)
        _SunSize("Sun Size", Range(0.9,0.9999)) = 0.9985
        _CloudLit("Cloud Lit", Color) = (1,1,1,1)
        _CloudShade("Cloud Shade", Color) = (0.68,0.75,0.88,1)
        _CloudCover("Cloud Cover", Range(0,1)) = 0.45
        _CloudScale("Cloud Scale", Float) = 1.6
        _CloudSpeed("Cloud Speed", Float) = 0.004
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Below, _SunColor, _CloudLit, _CloudShade;
                float _SunSize, _CloudCover, _CloudScale, _CloudSpeed;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformObjectToHClip(v.pos.xyz); o.dir = v.pos.xyz; return o; }

            float hash(float2 p) { p = frac(p * float2(233.34, 851.73)); p += dot(p, p + 23.45); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }
            float fbm(float2 p)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { s += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                Light ml = GetMainLight();
                float3 L = ml.direction;
                float up = d.y;
                // 하늘 그러데이션
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(up), 0.55));
                sky = lerp(sky, _Below.rgb, saturate(-up * 6));
                // 해
                float sd = dot(d, L);
                sky += _SunColor.rgb * smoothstep(_SunSize, _SunSize + 0.0006, sd) * 2.0;
                sky += _SunColor.rgb * pow(saturate(sd), 64) * 0.25 + _SunColor.rgb * pow(saturate(sd), 6) * 0.08;
                // 구름(위쪽 반구만)
                if (up > 0.0)
                {
                    float2 uv = d.xz / (up + 0.12) * _CloudScale;
                    float2 drift = float2(_Time.y, _Time.y * 0.4) * _CloudSpeed * 10;
                    float n = fbm(uv + drift);
                    float c = smoothstep(1 - _CloudCover, 1 - _CloudCover + 0.06, n);
                    // 해 쪽으로 조금 옮긴 잡음으로 그늘(툰 2단)
                    float n2 = fbm(uv + drift - L.xz * 0.12);
                    float shade = smoothstep(n - 0.02, n + 0.04, n2);
                    half3 cloud = lerp(_CloudShade.rgb, _CloudLit.rgb, shade);
                    cloud += _SunColor.rgb * pow(saturate(sd), 8) * 0.25;   // 해 가까운 구름 가장자리 빛
                    float fade = smoothstep(0.0, 0.18, up);                 // 지평선 근처는 옅게
                    sky = lerp(sky, cloud, c * fade * 0.95);
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
