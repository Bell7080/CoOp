// The Tab map's screen (PlayerMapView): the map is drawn into a render texture, and this shader shows it as
// an old handheld monitor fed by a cheap camcorder. The camcorder treatment is the one from the analog look
// samples (Shaders/AnalogLookSamples.shader, pass 4: over-sharpened edges, hard contrast, green-cyan shadows,
// colour noise in the dark, edge colour split, interlace comb), followed by the screen itself: a bulging glass
// curve with rounded corners, phosphor glow, scanlines, a slow rolling band, line jitter, flicker and a dark rim.
// Written for this project; no third-party code.
Shader "CoOp/MapCamcorder"
{
    Properties
    {
        [PerRendererData] _MainTex ("Map", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Curve ("Glass curve", Range(0, 2)) = 1
        _Corner ("Corner radius", Range(0, 0.3)) = 0.09
        _Lines ("Scanlines", Range(60, 600)) = 260
        _Scan ("Scanline depth", Range(0, 1)) = 0.35
        _Glow ("Phosphor glow", Range(0, 2)) = 0.9
        _Jitter ("Line jitter", Range(0, 3)) = 1
        _CamSharpen ("Sharpen", Range(0, 4)) = 1.6
        _CamContrast ("Contrast", Range(0.5, 2)) = 1.28
        _CamTint ("Green-cyan shadows", Range(0, 3)) = 1
        _CamNoise ("Colour noise", Range(0, 0.4)) = 0.09
        _CamAberration ("Edge colour split", Range(0, 6)) = 1.5
        _CamInterlace ("Interlace", Range(0, 1)) = 0.25
        _Sheen ("Glass reflection", Range(0, 2)) = 0
        _TexScale ("Picture rows / 480", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float _Curve, _Corner, _Lines, _Scan, _Glow, _Jitter;
            float _CamSharpen, _CamContrast, _CamTint, _CamNoise, _CamAberration, _CamInterlace, _Sheen, _TexScale;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            float3 ToG(float3 c) { return pow(max(c, 0.0), 1.0 / 2.2); }
            float3 ToL(float3 c) { return pow(max(c, 0.0), 2.2); }
            float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }
            float Hash(float2 p)
            {
                p = frac(p * float2(443.897, 441.423));
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }
            float3 Src(float2 uv) { return ToG(tex2D(_MainTex, uv).rgb); }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float aspect = _MainTex_TexelSize.z / max(_MainTex_TexelSize.w, 1.0);

                // bulging glass: the picture bends out towards the corners
                float2 c = i.uv * 2.0 - 1.0;
                c *= 1.0 + float2(c.y * c.y, c.x * c.x) * 0.045 * _Curve;
                float2 uv = c * 0.5 + 0.5;

                // rounded screen corners (in screen proportions), soft edge
                float2 q = abs(c) * float2(aspect, 1.0);
                float2 box = float2(aspect, 1.0) - _Corner * 2.0;
                float2 dq = max(q - box, 0.0);
                float corner = length(dq) - _Corner * 2.0;
                float inside = 1.0 - smoothstep(-0.01, 0.0, corner);
                if (any(uv < 0.0) || any(uv > 1.0)) inside = 0.0;

                // analog line jitter: each scanline slides a little, sometimes more
                float line_ = floor(uv.y * _Lines);
                float kick = step(0.985, Hash(float2(floor(t * 9.0), 3.1)));
                uv.x += (Hash(float2(line_, floor(t * 24.0))) - 0.5) * 0.0016 * _Jitter * (1.0 + kick * 4.0);
                uv.x += sin(uv.y * 14.0 + t * 1.3) * 0.0008 * _Jitter;

                float2 p = _MainTex_TexelSize.xy;
                float3 col = Src(uv);

                // camcorder: unsharp mask halo around every edge
                float3 blur = (Src(uv + float2(p.x, 0)) + Src(uv - float2(p.x, 0)) + Src(uv + float2(0, p.y)) + Src(uv - float2(0, p.y))) * 0.25;
                col += (col - blur) * _CamSharpen;
                // edge colour split (cheap lens)
                float2 d = uv - 0.5;
                float ca = dot(d, d) * 0.012 * _CamAberration;
                col.r = lerp(col.r, Src(uv + d * ca * 4.0).r, 0.7);
                col.b = lerp(col.b, Src(uv - d * ca * 4.0).b, 0.7);
                // hard contrast, green-cyan cast in the shadows, slightly warm highlights
                float l = Luma(saturate(col));
                col = (col - 0.5) * _CamContrast + 0.5;
                col = lerp(col, lerp(float3(l, l, l), col, 0.85), saturate(_CamTint));
                col += (float3(-0.02, 0.035, 0.02) * (1.0 - l) + float3(0.03, 0.01, -0.02) * l) * _CamTint;
                // sensor noise in the dark
                float2 px = i.uv * _MainTex_TexelSize.zw;
                float3 n = float3(Hash(px + frac(t * 7.0) * 91.0), Hash(px.yx + frac(t * 5.0) * 37.0), Hash(px * 1.3 + frac(t * 3.0) * 53.0)) - 0.5;
                col += n * _CamNoise * saturate(1.0 - l * 2.2);
                // interlace comb: alternate lines nudged sideways
                float odd = fmod(floor(uv.y * _MainTex_TexelSize.w), 2.0);
                col = lerp(col, Src(uv + float2((odd - 0.5) * p.x * 2.0, 0)), saturate(_CamInterlace) * 0.5);

                // phosphor glow: a wide soft copy of the bright lines
                float3 g = 0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float a = k * 0.785398;
                    float2 o = float2(cos(a), sin(a)) * p * 5.0 * _TexScale;
                    g += Src(uv + o) + Src(uv + o * 2.2);
                }
                col += g / 16.0 * _Glow * float3(0.55, 1.0, 0.65);

                // the screen: scanlines, a slow bright band rolling down, flicker, dark rim
                float scan = 0.5 + 0.5 * cos(uv.y * _Lines * 6.28318);
                col *= 1.0 - _Scan * scan;
                float band = smoothstep(0.08, 0.0, abs(frac(uv.y - t * 0.07) - 0.5));
                col += band * 0.035;
                col *= 0.965 + 0.035 * sin(t * 57.0);
                float rim = smoothstep(1.35, 0.55, length(c * float2(0.85, 0.95)));
                col *= lerp(0.35, 1.0, rim);
                col += float3(0.004, 0.018, 0.009);   // the tube never goes fully black

                // the glass in front of it: a soft diagonal reflection and a brighter top edge (held pad only)
                float streak = smoothstep(0.22, 0.0, abs(i.uv.x * 0.7 + i.uv.y - 1.2)) + 0.5 * smoothstep(0.08, 0.0, abs(i.uv.x * 0.7 + i.uv.y - 1.5));
                col += _Sheen * (streak * 0.045 + smoothstep(0.8, 1.0, i.uv.y) * 0.04 * (1.0 - c.x * c.x)) * float3(0.9, 1.0, 0.95);

                return fixed4(ToL(saturate(col)), inside) * float4(1, 1, 1, i.color.a);
            }
            ENDCG
        }
    }
}
