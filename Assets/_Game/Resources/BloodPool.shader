// Spilled blood (BloodPool, BloodDrips): a thin, glossy liquid. The pool mesh carries in its vertex colour how
// wet each corner is (r, the edge is where it crosses _Edge), how deep (g: darker where it is deep) and how old
// (b: it darkens and dulls as it dries). Lit by the main light and the lamps, with a sharp wet highlight.
// _Solid draws a drop (no edge, no vertex colour).
Shader "CoOp/BloodPool"
{
    Properties
    {
        _Thin ("Thin blood", Color) = (0.42, 0.015, 0.02, 1)
        _Deep ("Deep blood", Color) = (0.16, 0.0, 0.005, 1)
        _Dry ("Dried blood", Color) = (0.09, 0.015, 0.01, 1)
        _Edge ("Edge (wetness)", Range(0, 0.2)) = 0.06
        _Smoothness ("Wet smoothness", Range(0, 1)) = 0.88
        _Solid ("Solid (drops)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Thin, _Deep, _Dry;
                half _Edge, _Smoothness, _Solid;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                half4 color : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.color = _Solid > 0.5 ? half4(1, 1, 0, 1) : v.color;
                return o;
            }

            half3 Shade(float3 world, float3 n, float3 view, half3 albedo, half smooth, float4 positionCS)
            {
                float shininess = exp2(10.0 * smooth + 1.0);
                Light main = GetMainLight(TransformWorldToShadowCoord(world));
                half3 diffuse = max(SampleSH(n), 0.02);
                half3 spec = 0;
                half att = main.shadowAttenuation * main.distanceAttenuation;
                diffuse += main.color * saturate(dot(n, main.direction)) * att;
                spec += main.color * pow(saturate(dot(n, normalize(main.direction + view))), shininess) * att;
                InputData inputData = (InputData)0;
                inputData.positionWS = world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                {
                    Light l = GetAdditionalLight(lightIndex, world, half4(1, 1, 1, 1));
                    half a = l.distanceAttenuation * l.shadowAttenuation;
                    diffuse += l.color * saturate(dot(n, l.direction)) * a;
                    spec += l.color * pow(saturate(dot(n, normalize(l.direction + view))), shininess) * a;
                }
                LIGHT_LOOP_END
                // a dim reflection of the surroundings keeps the surface reading as liquid in the dark
                half3 reflection = GlossyEnvironmentReflection(reflect(-view, n), 1.0 - smooth, 1.0) * 0.35;
                half fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(n, view)), 5.0);
                return albedo * diffuse + (spec * 1.6 + reflection) * lerp(0.05, 1.0, fresnel) * smooth;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half wet = i.color.r * 8.0; // corner blood / film thickness
                clip(wet - 0.5 - _Edge);
                half depth = i.color.g;
                half dry = i.color.b;
                half3 albedo = lerp(_Thin.rgb, _Deep.rgb, saturate(depth));
                // the thin rim is a little lighter and redder, like a real spill's edge
                albedo = lerp(albedo, _Thin.rgb * 1.25, saturate(1.0 - (wet - 0.5) * 1.5) * (1.0 - _Solid));
                albedo = lerp(albedo, _Dry.rgb, dry);
                half smooth = _Smoothness * lerp(1.0, 0.55, dry);
                float3 n = normalize(i.normal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                return half4(Shade(i.world, n, view, albedo, smooth, i.positionCS), 1);
            }
            ENDHLSL
        }
    }
}
