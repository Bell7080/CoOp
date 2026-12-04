Shader "CoOp/CharacterOutline"
{
    // Thin black outline for characters (CharacterOutline component). Inverted hull: the mesh's back faces,
    // pushed out along their normals in screen space by a fixed number of pixels, so the line stays
    // _WidthPx pixels wide at any distance (pixels of the scaled PS1 render target). Opaque and depth-writing
    // so the PS1 screen pass fogs it with the body.
    Properties
    {
        _OutlineColor ("Colour", Color) = (0, 0, 0, 1)
        _WidthPx ("Width in pixels", Float) = 1
        _DepthPush ("Push back from the camera (m)", Float) = 0.03
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; };
        CBUFFER_START(UnityPerMaterial)
            float4 _OutlineColor;
            float _WidthPx;
            float _DepthPush;
        CBUFFER_END

        Varyings Vert(Attributes i)
        {
            Varyings o;
            // pushed a few cm away from the camera: small bumps and creases on the body no longer poke the hull
            // through as stray dots and dashes; real silhouettes (body edge, trunk over the belly) still show
            float3 view = TransformWorldToView(TransformObjectToWorld(i.positionOS.xyz));
            view += normalize(view) * _DepthPush;
            float4 clip = TransformWViewToHClip(view);
            float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
            float2 dir = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
            float len = length(dir);
            dir = len > 1e-5 ? dir / len : float2(0, 0);
            // one pixel = 2 / size in clip units (before the divide by w)
            clip.xy += dir * (_WidthPx * 2.0 / _ScreenParams.xy) * clip.w;
            o.positionCS = clip;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Outline"
            Cull Front ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return half4(_OutlineColor.rgb, 1); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Front ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
