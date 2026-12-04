Shader "CoOp/ChargeOutline"
{
    // The plain line around what you look at (ItemFeedback): the mesh pushed out along its normals, drawn only
    // where ChargeOutlineMask did not mark the object itself. So only the outer edge shows, no lines inside.
    Properties { _Color ("Colour", Color) = (1, 0.96, 0.86, 0.85) _Width ("Width in metres", Float) = 0.006 _MinPx ("At least this many pixels", Float) = 1.5 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+11" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 1 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/WorldVision.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; };
            float4 _Color; float _Width, _MinPx;
            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(i.positionOS.xyz);
                // how many metres one pixel covers at this depth
                float pixel=2.0*abs(TransformWorldToHClip(world).w)/(abs(UNITY_MATRIX_P[1][1])*_ScreenParams.y);
                world+=TransformObjectToWorldNormal(i.normalOS)*max(_Width,_MinPx*pixel);
                o.world=world; o.positionCS=TransformWorldToHClip(world); return o;
            }
            half4 Frag(Varyings i):SV_Target { return half4(_Color.rgb,_Color.a*ElecVisibility(i.world)); }
            ENDHLSL
        }
    }
}
