#ifndef SPEARFISH_FISH_SCULL_INCLUDED
#define SPEARFISH_FISH_SCULL_INCLUDED

// Driven by Fish.SetSwim like the other fish shaders: x = phase (radians), y = fin sweep (fraction of body length),
// z = unused, w = how much the rear of the fish trails behind the fins.
float4 _SwimParams;

// Ocean sunfish: the mesh is ~1 unit tall (Y) and ~1 unit long (Z, head at +Z), thin sideways (X).
// A sunfish has almost no tail; it swims by sweeping its tall dorsal and anal fins from side to side together.
// The fin tips move the most, the fin roots barely move, and the rudder (clavus) at the back ripples a little behind them.
float3 FishScullObject(float3 p)
{
    if (_SwimParams.y <= 0.00001)
        return p;

    float rear = saturate((0.2 - p.z) / 0.6);                        // 0 toward the head, 1 at the back of the fish
    float finHeight = saturate((abs(p.y) - 0.18) / 0.32);            // 0 on the body, 1 at the fin tips (top and bottom)
    float fin = pow(finHeight, 1.5) * (0.35 + 0.65 * rear);

    float a = _SwimParams.x - finHeight * 0.9 - rear * _SwimParams.w;
    p.x += sin(a) * fin * _SwimParams.y;                             // both fins sweep the same way together

    // The rear of the body and the rudder follow the fins with a delay.
    float tail = rear * rear;
    p.x += sin(a - 0.9) * tail * _SwimParams.y * 0.3;
    return p;
}

#endif
