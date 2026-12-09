// A clock spider's web (SpiderWebs): drawn procedurally on a quad, no texture. Radial threads from a hub and a
// spiral of straight chords between them, sagging a little, some of them broken, each web different (_Seed).
// The silk is pale and faint in the dark and glints where a lamp or a flashlight catches it.
// _Grow (0..1) spins it out from the hub, _Tear (0..1) breaks it up and fades it.
Shader "CoOp/SpiderWeb"
{
    Properties
    {
        _Color ("Silk", Color) = (0.78, 0.78, 0.74, 1)
        _Seed ("Seed", Float) = 0
        _Grow ("Grown", Range(0, 1)) = 1
        _Tear ("Torn", Range(0, 1)) = 0
        _Width ("Thread width (uv)", Float) = 0.0065
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Seed, _Grow, _Tear, _Width;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv * 2.0 - 1.0;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21) + _Seed * 0.6180339);
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // distance (uv) from p to the radial thread at angle t, only on its own side of the hub
            float RadialDistance(float2 p, float t)
            {
                float2 d = float2(cos(t), sin(t));
                float along = dot(p, d);
                return along < 0.0 ? 10.0 : abs(p.x * d.y - p.y * d.x);
            }

            half Line(float d, float width, float aa)
            {
                return saturate((width - d) / aa + 0.5);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float r = length(p);
                float reach = 0.97 * _Grow;
                if (r > reach + 0.02) discard;
                float aa = max(fwidth(r) * 1.25, 0.0008);
                float width = _Width;
                float tau = 6.2831853;

                // radials: 7..11 of them, unevenly spaced, each its own length
                float count = 7.0 + floor(Hash(float2(1.7, 9.2)) * 5.0);
                float a = atan2(p.y, p.x);
                if (a < 0.0) a += tau;
                float s = a / tau * count;
                float k = floor(s);
                float k1 = k + 1.0;
                float t0 = (k + (Hash(float2(k, 3.1)) - 0.5) * 0.35) * tau / count;
                float t1 = (k1 + (Hash(float2(fmod(k1, count), 3.1)) - 0.5) * 0.35) * tau / count;
                float len0 = lerp(0.72, 0.97, Hash(float2(k, 7.7))) * _Grow;
                float len1 = lerp(0.72, 0.97, Hash(float2(fmod(k1, count), 7.7))) * _Grow;
                float silk = 0.0;
                if (r < len0) silk = max(silk, Line(RadialDistance(p, t0), width, aa));
                if (r < len1) silk = max(silk, Line(RadialDistance(p, t1), width, aa));
                // the next ones round can be nearer for a crooked sector
                float tPrev = (k - 1.0 + (Hash(float2(fmod(k - 1.0 + count, count), 3.1)) - 0.5) * 0.35) * tau / count;
                if (r < lerp(0.72, 0.97, Hash(float2(fmod(k - 1.0 + count, count), 7.7))) * _Grow)
                    silk = max(silk, Line(RadialDistance(p, tPrev), width, aa));

                // the spiral: straight chords between this sector's two radials, sagging toward the hub
                float span = t1 - t0;
                float u = saturate((a - t0) / max(span, 0.001));
                if (a < t0) u = 0.0;
                float mid = t0 + span * 0.5;
                float chord = r * cos(a - mid) / max(cos(span * 0.5), 0.2);
                float spacing = lerp(0.07, 0.095, Hash(float2(5.3, 1.1)));
                float sag = sin(u * 3.14159) * spacing * 0.22;
                float spiral = u * spacing; // one ring winds into the next
                float ring = (chord + sag - 0.12 - spiral) / spacing;
                float index = floor(ring + 0.5);
                float ringDistance = abs(ring - index) * spacing;
                float limit = min(len0, len1) - 0.03;
                float broken = Hash(float2(k * 17.0 + index, 2.9));
                bool kept = broken > (0.13 + 0.55 * _Tear) && chord > 0.1 && r < limit && index >= 0.0;
                if (kept) silk = max(silk, Line(ringDistance, width * 0.85, aa) * 0.9);
                // the hub: a dense little tangle
                if (r < 0.1) silk = max(silk, Line(abs(frac(r * 55.0 + u) - 0.5) * 0.018, width * 0.7, aa) * 0.6);

                // tearing: whole stretches go, the rest fades
                silk *= saturate(1.0 - _Tear * 1.2) * step(0.35 * _Tear, Hash(float2(k, floor(r * 6.0))));
                silk *= saturate((reach - r) / 0.05 + 0.3);
                if (silk < 0.01) discard;

                // light: dim ambient, the lamps and flashlights catching the threads
                float3 n = normalize(i.normal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half3 light = max(SampleSH(n), 0.03) * 0.9;
                Light main = GetMainLight();
                light += main.color * main.distanceAttenuation * 0.25;
                half3 glint = 0;
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lights = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lights)
                {
                    Light l = GetAdditionalLight(lightIndex, i.world, half4(1, 1, 1, 1));
                    half att = l.distanceAttenuation * l.shadowAttenuation;
                    light += l.color * att * 0.7;
                    // thin threads scatter toward the viewer when the light is behind or beside them
                    glint += l.color * att * pow(saturate(dot(-l.direction, -view) * 0.5 + 0.5), 6.0) * 1.4;
                }
                LIGHT_LOOP_END
                half3 color = _Color.rgb * light + glint * _Color.rgb;
                half alpha = silk * _Color.a * saturate(0.35 + dot(light + glint, half3(0.33, 0.33, 0.33)) * 1.6);
                return half4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
