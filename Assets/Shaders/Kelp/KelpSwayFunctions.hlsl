#ifndef SPEARFISH_KELP_SWAY_INCLUDED
#define SPEARFISH_KELP_SWAY_INCLUDED

// Global settings, set from the KelpForestSpawner (Shader.SetGlobalVector). All zero = no sway.
CBUFFER_START(KelpSwayGlobals)
    float4 _KelpSwayParams;   // x = tan(max lean angle), y = speed (cycles per second), z = wavelength along the stalk (m), w = height over which the base stays planted (m)
    float4 _KelpSwayCurrent;  // xy = current direction (unit vector on the ground plane), z = how fast the wave phase changes across the sea floor
CBUFFER_END

// Bends a vertex sideways by an amount that depends on its height above the kelp's base.
// A wave of "lean angle" travels up the stalk and the sideways offset is that angle added up along the stalk, so the
// stalk curves in a smooth S whose steepness never exceeds the max lean angle, however tall the kelp is.
// The base (object origin) stays put and upright.
float3 KelpBendObject(float3 positionOS)
{
    if (_KelpSwayParams.x <= 0.0001)
        return positionOS;

    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 originWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));

    float h = max(0.0, positionWS.y - originWS.y);
    float2 dir = _KelpSwayCurrent.xy;
    float2 perp = float2(-dir.y, dir.x);

    // Each kelp sits at a different phase, so a wave rolls across the forest instead of everything moving together.
    float phase = dot(originWS.xz, dir) * _KelpSwayCurrent.z + (originWS.x * 0.37 + originWS.z * 0.53);
    float t = _Time.y * _KelpSwayParams.y * 6.2831853;
    float k = 6.2831853 / max(0.01, _KelpSwayParams.z);
    float tanMax = _KelpSwayParams.x;

    // Keeps the bottom planted and vertical: 0 at the base, 1 above the "rooted" height.
    float root = smoothstep(0.0, max(0.01, _KelpSwayParams.w), h);

    // S-wave: sum of lean angles along the stalk = (cos(start) - cos(here)) / k.
    float s1 = (cos(phase - t) - cos(h * k - t + phase)) / k;
    // Slower, shorter side wobble so it isn't a flat sheet moving back and forth.
    float k2 = k * 1.6;
    float s2 = (cos(phase * 1.3 - t * 0.7 + 1.7) - cos(h * k2 - t * 0.7 + phase * 1.3 + 1.7)) / k2;
    // Gentle overall lean with the current (grows with height, but slowly for very tall kelp).
    float lean = (h * h / (h + 12.0)) * sin(t * 0.35 + phase * 0.5) * 0.25;

    float2 offset = (dir * (s1 * 0.8 + lean) + perp * (s2 * 0.4)) * tanMax * root;
    positionWS.xz += offset;

    return TransformWorldToObject(positionWS);
}

#endif
