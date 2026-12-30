#ifndef ELECMOLE_WORLD_VISION
#define ELECMOLE_WORLD_VISION
float _ElecTorch, _ElecVisionActive;
float _ElecFog; // the fog stage (StageMap): how much thicker the dark is
float _ElecTorchBoost, _ElecSightBoost; // shop upgrades: high-beam flashlight tiers, mole eyes (0 = none)
float4 _ElecEye, _ElecForward;
// Lit ceiling lamps (xyz = bulb, w = reach in metres, 0 when dark), nearest first; set by PowerLamp.
#define ELEC_MAX_LAMPS 16
float4 _ElecLamps[ELEC_MAX_LAMPS];
float _ElecLampCount;

// Beams of the microwave creature (TempMonster.V36): window (xyz) and reach (w), direction and the tangent of the
// cone's half angle, colour and strength.
#define ELEC_MAX_BEAMS 3
float4 _ElecBeams[ELEC_MAX_BEAMS], _ElecBeamDirs[ELEC_MAX_BEAMS], _ElecBeamTints[ELEC_MAX_BEAMS];
float _ElecBeamCount;

// How much a beam falling on this point clears the dark around it (0..1).
float ElecBeamLight(float3 world)
{
    float lit = 0.0;
    for (int i = 0; i < ELEC_MAX_BEAMS; i++)
    {
        if (i >= (int)_ElecBeamCount) break;
        float3 d = world - _ElecBeams[i].xyz;
        float along = dot(d, _ElecBeamDirs[i].xyz);
        float wide = 0.25 + max(along, 0.0) * _ElecBeamDirs[i].w;
        float off = length(d - along * _ElecBeamDirs[i].xyz) / wide;
        lit = max(lit, smoothstep(1.15, 0.6, off) * step(-0.2, along) * step(along, _ElecBeams[i].w + 1.0));
    }
    return lit;
}

// The beams in the air between the eye and what it sees at `world`: where the look passes nearest to a beam's middle,
// thinning out along the beam and towards its edge. It carries further through the dark than scenery does.
float3 ElecBeams(float3 world)
{
    float3 sum = 0.0;
    float3 look = world - _WorldSpaceCameraPos;
    float seen = length(look);
    look /= max(seen, 0.001);
    for (int i = 0; i < ELEC_MAX_BEAMS; i++)
    {
        if (i >= (int)_ElecBeamCount) break;
        float3 axis = _ElecBeamDirs[i].xyz, w = _WorldSpaceCameraPos - _ElecBeams[i].xyz;
        float b = dot(look, axis), d = dot(look, w), e = dot(axis, w);
        float s = clamp((e - b * d) / max(1.0 - b * b, 0.02), 0.0, _ElecBeams[i].w);  // along the beam
        float t = clamp(dot(_ElecBeams[i].xyz + axis * s - _WorldSpaceCameraPos, look), 0.0, seen);   // along the look
        float3 p = _WorldSpaceCameraPos + look * t;
        s = clamp(dot(p - _ElecBeams[i].xyz, axis), 0.0, _ElecBeams[i].w);
        float off = length(p - _ElecBeams[i].xyz - axis * s) / (0.2 + s * _ElecBeamDirs[i].w);
        float body = saturate(1.0 - off * off);
        float thin = exp(-s * 0.13) * smoothstep(0.0, 1.5, _ElecBeams[i].w - s + 0.4);
        float air = exp(-t * t * 0.0022) * smoothstep(0.2, 1.6, t);
        sum += _ElecBeamTints[i].rgb * (_ElecBeamTints[i].w * body * sqrt(body) * thin * air);
    }
    return sum;
}

float ElecPlayerView()
{
    float3 delta = _WorldSpaceCameraPos - _ElecEye.xyz;
    return saturate(_ElecVisionActive) * (1.0 - step(0.25, dot(delta, delta)));
}

// How much a lit lamp clears the dark around this point (0..1).
float ElecLampLight(float3 world)
{
    float lit = 0.0;
    for (int i = 0; i < ELEC_MAX_LAMPS; i++)
    {
        if (i >= (int)_ElecLampCount) break;
        float reach = _ElecLamps[i].w;
        float near = saturate(1.0 - length(world - _ElecLamps[i].xyz) / max(reach, 0.01));
        lit = max(lit, near * near * (3.0 - 2.0 * near));
    }
    return lit;
}

// Exponential optical depth, shared by opaque scenery and transparent world effects.
// No hard sight wall: beyond a short range, shapes dissolve into dusty dark. The torch only pushes it out a
// little; areas lit by ceiling lamps stay visible from much further away.
float ElecVisibility(float3 world)
{
    float3 offset = world - _ElecEye.xyz;
    float distance = length(offset);
    float cone = smoothstep(0.76, 0.94, dot(offset / max(distance, 0.001), _ElecForward.xyz));
    float torch = saturate(_ElecTorch) * cone;
    float density = lerp(0.33, 0.2 / (1.0 + _ElecTorchBoost), torch) * (1.0 + _ElecFog) / (1.0 + _ElecSightBoost);
    float mist = 1.0 + 0.085 * sin(world.x * 0.71 + world.z * 0.43 + _Time.y * 0.12)
                           * sin(world.y * 1.31 - world.z * 0.35);
    float optical = max(0.0, distance - 1.2) * density * mist * (1.0 - 0.85 * max(ElecLampLight(world), ElecBeamLight(world)));
    return lerp(1.0, exp(-optical * optical), ElecPlayerView());
}
#endif
