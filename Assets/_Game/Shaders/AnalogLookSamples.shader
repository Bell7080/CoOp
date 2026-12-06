// Analog screen-look SAMPLES for comparison only (not applied by default). Written for this project from
// common techniques; no third-party code, so no licence strings attached. Each pass is one look, applied
// as an extra full-screen blit on top of the existing CoOp/PS1Screen pass (see AnalogLookSampler.cs):
//   0 VHS tape      - line wobble, tracking band, chroma smear (colour bleeding), head-switch noise
//   1 CRT monitor   - barrel curve, scanlines, RGB aperture mask, soft glow, flicker
//   2 16mm film     - gate weave, coarse grain, warm faded grade, dust and scratches, exposure flicker
//   3 Pixel palette - coarser pixel blocks, few colours per channel, blocky ordered dither
//   4 Camcorder     - over-sharpened, hard contrast, green-cyan shadows, colour noise in the dark
// _Strength blends each look with the untouched frame (0..1). _SrcSize = (w, h, 1/w, 1/h) of the source.
Shader "CoOp/AnalogLookSamples"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float _Strength;
        float4 _SrcSize;
        // detail controls (AnalogLookSampler's debug panel); defaults give the look as first shown
        float _VhsWobble, _VhsTracking, _VhsBleed, _VhsNoise, _VhsTint;
        float _CrtCurve, _CrtScan, _CrtMask, _CrtGlow, _CrtFlicker, _CrtLines;
        float _FilmWeave, _FilmFade, _FilmGrain, _FilmDust, _FilmVignette, _FilmFlicker;
        float _PixRows, _PixLevels, _PixDither, _PixSat;
        float _CamSharpen, _CamContrast, _CamTint, _CamNoise, _CamAberration, _CamInterlace;

        float3 Src(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }
        float3 SrcPoint(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).rgb; }

        // work in an approximately gamma-encoded space so curves and steps read like a display would
        float3 ToG(float3 c) { return pow(max(c, 0.0), 1.0 / 2.2); }
        float3 ToL(float3 c) { return pow(max(c, 0.0), 2.2); }
        float Luma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

        float Hash(float2 p)
        {
            p = frac(p * float2(443.897, 441.423));
            p += dot(p, p.yx + 19.19);
            return frac((p.x + p.y) * p.x);
        }
        float Hash1(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
        float Noise1(float x) { float i = floor(x); float f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(Hash1(i), Hash1(i + 1.0), f); }

        float3 RgbToYiq(float3 c) { return float3(dot(c, float3(0.299, 0.587, 0.114)), dot(c, float3(0.596, -0.274, -0.322)), dot(c, float3(0.211, -0.523, 0.312))); }
        float3 YiqToRgb(float3 y) { return float3(dot(y, float3(1.0, 0.956, 0.621)), dot(y, float3(1.0, -0.272, -0.647)), dot(y, float3(1.0, -1.106, 1.703))); }

        ENDHLSL

        // 0: VHS tape
        Pass
        {
            Name "VHS"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float s = saturate(_Strength);
                float t = _Time.y;
                float lines = _SrcSize.y;
                float line_ = floor(uv.y * lines);
                // slow horizontal wobble plus per-line jitter
                float wobble = ((Noise1(uv.y * 6.0 + t * 0.7) - 0.5) * 0.004 + (Hash(float2(line_, floor(t * 30.0))) - 0.5) * 0.0012) * _VhsWobble;
                // tracking band slowly drifting up the screen
                float bandY = 1.0 - frac(t * 0.045);
                float band = smoothstep(0.035, 0.0, abs(uv.y - bandY)) * _VhsTracking;
                wobble += band * (Hash(float2(line_, floor(t * 24.0))) - 0.5) * 0.03;
                // head-switching noise at the bottom of the frame
                float head = smoothstep(0.035, 0.0, uv.y) * saturate(_VhsTracking);
                wobble += head * (0.02 + (Hash(float2(line_, floor(t * 30.0))) - 0.5) * 0.02);
                float2 suv = float2(uv.x + wobble * s, uv.y);

                // colour bleeding: full-resolution luma, chroma smeared to the right over ~2% of the width
                float y = RgbToYiq(ToG(Src(suv))).x;
                float2 iq = 0;
                float px = _SrcSize.z;
                [unroll] for (int k = 0; k < 8; k++)
                    iq += RgbToYiq(ToG(Src(suv - float2(px * (k * 2.0 + 3.0) * _VhsBleed, 0)))).yz;
                iq /= 8.0;
                // soft luma (tape resolution) with a touch of sharpening ringing
                float yl = RgbToYiq(ToG(Src(suv - float2(px * 2.0, 0)))).x;
                float yr = RgbToYiq(ToG(Src(suv + float2(px * 2.0, 0)))).x;
                y = lerp(y, (yl + yr) * 0.5, 0.45) + (y - (yl + yr) * 0.5) * 0.6;
                float3 c = YiqToRgb(float3(y, iq.x * 0.82, iq.y * 0.82));
                // tape grade: lifted blue-ish blacks, softened highlights
                c = lerp(c, c * 0.93 + float3(0.022, 0.02, 0.032), _VhsTint);
                // speckle noise: sparse white streaks, more in the tracking band
                float n = Hash(float2(floor(uv.x * 160.0), line_) + floor(t * 30.0));
                float streak = step(0.9975 - band * 0.05, n);
                c += streak * 0.35 * _VhsNoise;
                c += (Hash(input.positionCS.xy + frac(t) * 61.0) - 0.5) * 0.05 * _VhsNoise;
                c = lerp(c, c * 0.6 + 0.1 * Hash(float2(line_, t)), head);
                return half4(lerp(Src(uv), ToL(c), saturate(s)), 1);
            }
            ENDHLSL
        }

        // 1: CRT monitor
        Pass
        {
            Name "CRT"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float s = saturate(_Strength);
                float t = _Time.y;
                float2 d = uv - 0.5;
                float r2 = dot(d, d);
                float2 cuv = 0.5 + d * (1.0 + r2 * 0.22 * _CrtCurve * s) * (1.0 - 0.045 * _CrtCurve * s);
                // rounded tube edge
                float2 edge = abs(cuv - 0.5) * 2.0;
                float2 e2 = max(edge - (1.0 - 0.06), 0.0) / 0.06;
                float mask = saturate(1.0 - length(e2)) * step(edge.x, 1.0) * step(edge.y, 1.0);
                float3 c = ToG(Src(cuv));
                // soft phosphor glow
                float2 g = _SrcSize.zw * 2.0;
                float3 glow = ToG(Src(cuv + float2(g.x, 0))) + ToG(Src(cuv - float2(g.x, 0))) + ToG(Src(cuv + float2(0, g.y))) + ToG(Src(cuv - float2(0, g.y)));
                c += max(glow * 0.25 - 0.45, 0.0) * 0.6 * _CrtGlow;
                // scanlines: ~240 visible lines, bright lines bloom wider
                float lum = Luma(c);
                float scan = 0.5 + 0.5 * cos(cuv.y * _CrtLines * 6.2831853);
                float scanAmount = saturate((0.85 - lum * 0.35) * _CrtScan);
                c *= lerp(1.0, lerp(0.55, 1.0, scan), scanAmount);
                // RGB aperture grille over screen pixels
                float col = fmod(floor(input.positionCS.x), 3.0);
                float3 grille = col < 0.5 ? float3(1.0, 0.72, 0.72) : (col < 1.5 ? float3(0.72, 1.0, 0.72) : float3(0.72, 0.72, 1.0));
                float maskAmount = saturate(0.75 * _CrtMask);
                c *= lerp(1.0, grille, maskAmount);
                c *= 1.0 + 0.42 * saturate((scanAmount / 0.7 + maskAmount / 0.75) * 0.5); // win back what scanlines and mask take
                // flicker and a slow rolling bar
                c *= 1.0 + _CrtFlicker * (-0.015 + 0.015 * sin(t * 120.0) + 0.03 * smoothstep(0.1, 0.0, abs(frac(cuv.y - t * 0.08) - 0.5)));
                c *= 1.0 - r2 * 0.9;
                c *= mask;
                return half4(lerp(Src(uv), ToL(c), s), 1);
            }
            ENDHLSL
        }

        // 2: 16mm film
        Pass
        {
            Name "Film"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float s = saturate(_Strength);
                float frame = floor(_Time.y * 18.0); // 18 fps film cadence for the artefacts
                // gate weave: the whole frame drifts a little from frame to frame
                float2 weave = (float2(Noise1(frame * 0.37), Noise1(frame * 0.29 + 7.0)) - 0.5) * float2(0.0025, 0.004);
                float2 suv = uv + weave * s * _FilmWeave;
                float3 c = ToG(Src(suv));
                // faded warm print: desaturated, cream highlights, brown-black shadows
                float l = Luma(c);
                float3 graded = lerp(float3(l, l, l), c, 0.62) * float3(1.06, 0.98, 0.84) + float3(0.035, 0.022, 0.0);
                c = lerp(c, graded, _FilmFade);
                c = lerp(c, smoothstep(-0.05, 1.02, c), 0.4) + 0.012; // a little S-curve, milky blacks
                // exposure flicker
                c *= 1.0 + _FilmFlicker * (-0.05 + 0.08 * Hash1(frame));
                // coarse grain: 2x2-pixel clumps, strongest in the mid-tones
                float2 gp = floor(input.positionCS.xy / 2.0);
                float grain = Hash(gp + frame * 17.31) + Hash(gp * 1.7 + frame * 5.17) - 1.0;
                c += grain * 0.11 * _FilmGrain * (0.35 + l * (1.0 - l) * 2.6);
                // dust specks (dark and light) and a wandering vertical scratch
                float dust = Hash(floor(uv * float2(320.0, 180.0)) + frame * 3.1);
                c = lerp(c, float3(0.04, 0.03, 0.02), step(1.0 - 0.0008 * _FilmDust, dust) * step(0.001, _FilmDust));
                c = lerp(c, float3(0.9, 0.88, 0.8), step(1.0 - 0.0004 * _FilmDust, Hash(floor(uv * float2(200.0, 120.0)) + frame * 7.7)) * step(0.001, _FilmDust));
                float sx = Hash1(floor(frame / 9.0));
                float scratch = step(abs(uv.x - sx - sin(uv.y * 9.0 + frame) * 0.002), 0.0007) * step(0.55, Hash1(frame + 3.0));
                c += scratch * 0.25 * saturate(_FilmDust);
                // heavy, slightly irregular vignette
                float2 d = uv - 0.5;
                c *= saturate(1.0 - dot(d * float2(1.1, 1.3), d * float2(1.1, 1.3)) * 0.95 * _FilmVignette);
                return half4(lerp(Src(uv), ToL(c), s), 1);
            }
            ENDHLSL
        }

        // 3: Pixel palette (coarser pixels, few colours, blocky ordered dither)
        Pass
        {
            Name "PixelPalette"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            static const float Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float s = saturate(_Strength);
                // aim for ~200 rows of big pixels regardless of the render scale
                float block = max(1.0, floor(_SrcSize.y / max(_PixRows, 16.0) + 0.5));
                float2 pix = floor(uv * _SrcSize.xy / block);
                float2 buv = (pix + 0.5) * block * _SrcSize.zw;
                float3 c = ToG(SrcPoint(buv));
                // a little more saturation so the few steps stay colourful
                float l = Luma(c);
                c = lerp(float3(l, l, l), c, _PixSat);
                uint2 cell = uint2(pix) % 4;
                float th = (Bayer[cell.y * 4 + cell.x] + 0.5) / 16.0 - 0.5;
                float levels = max(2.0, floor(_PixLevels));
                // dither fades out in the dark so black stays black instead of a dot grid
                float amount = _PixDither * smoothstep(0.08, 0.3, l);
                c = floor(saturate(c) * (levels - 1.0) + 0.5 + th * amount) / (levels - 1.0);
                return half4(lerp(Src(uv), ToL(c), s), 1);
            }
            ENDHLSL
        }

        // 4: Camcorder (found-footage style: over-sharpened, hard contrast, green-cyan shadows)
        Pass
        {
            Name "Camcorder"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float s = saturate(_Strength);
                float t = _Time.y;
                float2 p = _SrcSize.zw;
                float3 c = ToG(Src(uv));
                // unsharp mask: the cheap-camera halo around every edge
                float3 blur = (ToG(Src(uv + float2(p.x, 0))) + ToG(Src(uv - float2(p.x, 0))) + ToG(Src(uv + float2(0, p.y))) + ToG(Src(uv - float2(0, p.y)))) * 0.25;
                c += (c - blur) * _CamSharpen;
                // edge chromatic split (cheap lens)
                float2 d = uv - 0.5;
                float ca = dot(d, d) * 0.012 * _CamAberration;
                c.r = lerp(c.r, ToG(Src(uv + d * ca * 4.0)).r, 0.7);
                c.b = lerp(c.b, ToG(Src(uv - d * ca * 4.0)).b, 0.7);
                // hard contrast and a green-cyan cast in the shadows, slightly warm highlights
                float l = Luma(saturate(c));
                c = (c - 0.5) * _CamContrast + 0.5;
                c = lerp(c, lerp(float3(l, l, l), c, 0.85), saturate(_CamTint));
                c += (float3(-0.02, 0.035, 0.02) * (1.0 - l) + float3(0.03, 0.01, -0.02) * l) * _CamTint;
                // colour sensor noise in the dark parts
                float3 n = float3(Hash(input.positionCS.xy + frac(t * 7.0) * 91.0), Hash(input.positionCS.yx + frac(t * 5.0) * 37.0), Hash(input.positionCS.xy * 1.3 + frac(t * 3.0) * 53.0)) - 0.5;
                c += n * _CamNoise * saturate(1.0 - l * 2.2);
                // occasional interlace comb: alternate lines nudged sideways
                float odd = fmod(floor(input.positionCS.y), 2.0);
                c = lerp(c, ToG(Src(uv + float2((odd - 0.5) * p.x * 2.0, 0))), saturate(_CamInterlace));
                return half4(lerp(Src(uv), ToL(c), s), 1);
            }
            ENDHLSL
        }
    }
}
