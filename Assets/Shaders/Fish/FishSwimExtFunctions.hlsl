#ifndef SPEARFISH_FISH_SWIMEXT_INCLUDED
#define SPEARFISH_FISH_SWIMEXT_INCLUDED

// Set per fish from Fish.SetSwim() like the plain swim shader:
// _SwimParams: x = wave phase (radians), y = amplitude in body lengths (0 = still), z = which end of the mesh X axis is the head (+1 / -1), w = wavelength in body lengths.
// _SwimExtra.x = style: 2 = Stiff (tuna, sharks, swordfish), 3 = Flat (flounder, the wave goes up and down).
float4 _SwimParams;
float4 _SwimExtra;

float3 FishSwimExtObject(float3 p)
{
    if (_SwimParams.y <= 0.00001)
        return p;

    float tailT = saturate(0.5 - p.x * _SwimParams.z);                       // 0 at the head, 1 at the tail tip
    float phase = _SwimParams.x - tailT * 6.2831853 / max(0.1, _SwimParams.w);

    if (_SwimExtra.x > 2.5)
    {
        // Flatfish: the whole body ripples up and down like a flying carpet, the tail end most, and the thin side fins
        // ripple a little on their own so the edges of the body lap.
        float grow = 0.12 + 0.88 * pow(tailT, 1.4);
        float edge = saturate(abs(p.z) / 0.36);
        p.y += sin(phase) * grow * _SwimParams.y;
        p.y += sin(_SwimParams.x * 1.3 - tailT * 9.0) * edge * edge * (1.0 - 0.5 * tailT) * _SwimParams.y * 0.55;
    }
    else
    {
        // Stiff-bodied fast swimmers: the front two thirds hardly bend, then the narrow tail stalk whips the crescent tail from side to side.
        float grow = 0.02 + 0.98 * pow(tailT, 3.4);
        p.z += sin(phase) * grow * _SwimParams.y;
        // The head turns a hair the other way (real fish swing the nose against the tail).
        p.z -= sin(phase) * (1.0 - tailT) * (1.0 - tailT) * _SwimParams.y * 0.08;
    }
    return p;
}

#endif
