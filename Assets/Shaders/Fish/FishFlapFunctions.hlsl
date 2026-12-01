#ifndef SPEARFISH_FISH_FLAP_INCLUDED
#define SPEARFISH_FISH_FLAP_INCLUDED

// Same property as the swim shader so Fish.SetSwim drives it: x = flap phase (radians), y = flap amplitude (wingtip
// travel as a fraction of the wingspan), z = unused here, w = how much the tips lag behind the body (0.6 = a smooth ripple).
float4 _SwimParams;
float4 _SwimExtra;   // x = style: 0 = classic flat flap, 1 = tips droop and curl inward; y = extra reach of the downstroke (0.4 = 40% further down)

// Manta ray wings: the mesh is 1 unit wide along Z (wingtips at +-0.5), ~1 unit long along X, thin along Y.
// Both wings sweep up and down together, the middle of the body barely moves and the tips move the most, with the tips
// trailing the roots slightly so the wing ripples instead of hinging stiffly. A slight lag front-to-back adds to this.
float3 FishFlapObject(float3 p)
{
    if (_SwimParams.y <= 0.00001)
        return p;

    float span = saturate(abs(p.z) / 0.5);                         // 0 at the body center, 1 at the wingtip
    float grow = pow(span, 1.7);
    float lag = span * _SwimParams.w * 1.6 + p.x * 0.5;
    float a = _SwimParams.x - lag;
    float stroke = sin(a) + 0.25 * sin(2.0 * a + 0.6);            // slightly stronger downstroke than upstroke
    if (stroke < 0.0) stroke *= 1.0 + _SwimExtra.y;                // wings reach further down than up
    p.y += stroke * grow * _SwimParams.y;
    // The wingtip curls a little as it moves, so the wing arcs instead of staying flat.
    p.y += cos(a - 0.9) * span * span * _SwimParams.y * 0.25;

    if (_SwimExtra.x > 0.5)
    {
        // Curled style: the outer part of each wing hangs down and curls toward the body, more at the top of the stroke.
        float tip = span * span * span;
        float k = 0.5 + 0.5 * sin(a - 1.2);
        p.y -= (0.07 + 0.05 * k) * tip;
        p.z -= sign(p.z) * (0.06 + 0.04 * k) * tip;
    }
    return p;
}

#endif
