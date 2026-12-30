// The open sky over a rooftop room of a drawn map (Draft.Sky, 2026-12-30): put on that room's lid and on its walls
// above the parapet. It is drawn by the direction you look in, not by where the wall is, so the box reads as open air:
// stars, a dim haze over the city, and dark neighbouring blocks with a few lit windows.
// Written for this project; no third-party code.
Shader "CoOp/NightSky"
{
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.w = mul(unity_ObjectToWorld, vertex).xyz;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // One row of blocks: x is the way round (0..1), h how high you look (tangent). Colour, and 1 where a block stands.
            float4 Blocks(float x, float h, float count, float low, float high, float3 dark)
            {
                float at = x * count, id = floor(at), top = lerp(low, high, Hash(float2(id, count)));
                if (h > top) return 0;
                float2 cell = float2(frac(at) * 7.0, (top - h) * 26.0), n = floor(cell), f = frac(cell);
                float pane = step(0.28, f.x) * step(f.x, 0.72) * step(0.3, f.y) * step(f.y, 0.75) * step(0.9, n.x) * step(n.x, 5.1) * step(0.9, n.y);
                float lit = step(0.93, Hash(n + id * 17.0 + count));
                return float4(dark + pane * lit * float3(0.42, 0.27, 0.11), 1);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.w - _WorldSpaceCameraPos);
                float round01 = atan2(d.x, d.z) / 6.2831853 + 0.5;
                float h = d.y / max(length(d.xz), 1e-3);
                float3 sky = lerp(float3(0.040, 0.034, 0.042), float3(0.006, 0.010, 0.026), saturate(d.y * 1.4));
                // stars, on the plane overhead
                float2 p = d.xz / max(d.y, 0.15) * 38.0, n = floor(p);
                float s = Hash(n), r = length(frac(p) - 0.5 - (float2(Hash(n + 7.1), Hash(n + 3.7)) - 0.5) * 0.6);
                sky += step(0.965, s) * smoothstep(0.16, 0.03, r) * lerp(0.15, 0.6, Hash(n + 11.0)) * saturate(d.y * 3.0) * float3(0.85, 0.92, 1);
                float4 far = Blocks(round01, h, 46.0, 0.35, 0.75, float3(0.020, 0.020, 0.028));
                sky = lerp(sky, far.rgb, far.a);
                float4 near = Blocks(round01 + 0.013, h, 19.0, 0.1, 0.6, float3(0.010, 0.010, 0.015));
                sky = lerp(sky, near.rgb, near.a);
                return float4(sky, 1);
            }
            ENDCG
        }
    }
}
