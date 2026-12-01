#ifndef SPEARFISH_FISH_SWIM_INCLUDED
#define SPEARFISH_FISH_SWIM_INCLUDED

// Set per fish from Fish.SetSwim() through a MaterialPropertyBlock.
// x = wave phase (radians, advanced on the CPU so speed changes never jump), y = side-to-side amplitude in body lengths
// (0 = no swimming), z = which end of the mesh X axis is the head (+1 or -1), w = wavelength in body lengths.
float4 _SwimParams;

// Swimming like a real fish: a wave runs from head to tail along the body and grows toward the tail, so the head
// stays nearly still, the middle curves and the tail fin sweeps the widest. The mesh is 1 unit long along X, centered.
float3 FishSwimObject(float3 p)
{
    if (_SwimParams.y <= 0.00001)
        return p;

    float tailT = saturate(0.5 - p.x * _SwimParams.z);          // 0 at the head, 1 at the tail tip
    float grow = 0.1 + 0.9 * pow(tailT, 1.8);                    // little motion at the head, most at the tail
    float wave = sin(_SwimParams.x - tailT * 6.2831853 / max(0.1, _SwimParams.w));
    p.z += wave * grow * _SwimParams.y;                          // sideways (mesh Z) displacement
    return p;
}

#endif
