// A stain, crack or scratch on a wall or floor (MapDecor): multiplies what is already there, so it takes the
// colour and the light of the surface under it and can never glow or show its square in the dark.
Shader "CoOp/MapDecal"
{
    Properties
    {
        _BaseMap ("Decal (RGBA)", 2D) = "white" {}
        _Tint ("What the surface is multiplied by", Color) = (0.5, 0.48, 0.42, 1)
        _Own ("Share of the texture's own shading", Range(0, 1)) = 0.5
        _Opacity ("Opacity", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                half _Own;
                half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 own = lerp(half3(1, 1, 1), saturate(t.rgb * 2), _Own);
                return half4(lerp(half3(1, 1, 1), _Tint.rgb * own, t.a * _Opacity), 1);
            }
            ENDHLSL
        }
    }
}
