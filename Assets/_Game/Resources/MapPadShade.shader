// The Tab map's handheld pad and the paws holding it (PlayerMapView.Pad.cs, meshes from tools/blender/make_map_pad.py).
// The pad lives in a little space of its own, drawn by its own camera, so it is lit here: a fixed soft key light
// from above, a dim fill, a plastic sheen, and the green glow of its own screen on whatever is near it. The mesh
// colours carry the baked shade of each crevice; where their alpha is 1 (skin) they take the player's colour.
// Written for this project; no third-party code.
Shader "CoOp/MapPadShade"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Tint ("Skin colour (vertex alpha 1)", Color) = (1, 1, 1, 1)
        _Emit ("Self light", Range(0, 4)) = 0
        _Gloss ("Sheen", Range(0, 1)) = 0.35
        _Power ("Sheen tightness", Range(4, 128)) = 36
        _GlowColor ("Screen glow", Color) = (0.25, 1, 0.45, 1)
        _GlowPos ("Screen centre (world)", Vector) = (0, 0, 0, 0)
        _GlowReach ("Glow reach (m)", Float) = 0.2
        _Bright ("Overall light", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float4 c : COLOR; };

            float4 _Color, _Tint, _GlowColor, _GlowPos;
            float _Emit, _GlowReach, _Bright, _Gloss, _Power;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.c = v.color;
                return o;
            }

            fixed4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                float3 n = normalize(i.n) * (facing > 0 ? 1 : -1);
                // the mesh colours are picked as they look on screen (gamma): to linear for lighting
                float3 albedo = pow(max(i.c.rgb, 0.0), 2.2) * lerp(float3(1, 1, 1), _Tint.rgb, i.c.a) * _Color.rgb;
                // the pad's camera sits at the origin of this space, looking down +Z
                float3 view = normalize(_WorldSpaceCameraPos - i.w);
                float3 key = normalize(float3(-0.35, 0.8, -0.5));
                float diffuse = saturate(dot(n, key));
                float wrap = saturate(dot(n, key) * 0.5 + 0.5);
                float fill = saturate(dot(n, normalize(float3(0.6, -0.2, -0.7)))) * 0.12;
                float3 col = albedo * (0.12 + 0.6 * diffuse + 0.22 * wrap + fill);
                float spec = pow(saturate(dot(n, normalize(key + view))), _Power) * _Gloss * (1 - 0.6 * i.c.a);
                col += spec * 0.5;
                float rim = pow(1.0 - saturate(dot(n, view)), 3.0) * 0.12;
                col += albedo * rim;

                // the screen's own light on what sits close to it, in front
                float d = length(_GlowPos.xyz - i.w);
                float near = saturate(1.0 - d / max(_GlowReach, 0.001));
                float faces = saturate(dot(n, normalize(_GlowPos.xyz + float3(0, 0, -0.1) - i.w)) * 0.7 + 0.3);
                col += _GlowColor.rgb * albedo * near * near * faces * 0.9;

                col = col * _Bright + albedo * _Emit;
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
