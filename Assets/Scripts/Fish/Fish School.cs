using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared brain of one school of fish. It picks where the school swims, decides when the whole school bolts, keeps one
/// shared tail-beat clock (so the fish swim in sync) and lists its members. Each member's FishSwimmer does the actual
/// steering (stay close, don't collide, face the same way as its neighbours, head for the school's target).
/// A threat to any fish (the player getting close, a spear hit) makes the whole school flee together.
/// </summary>
public class FishSchool : MonoBehaviour
{
    [Header("World")]
    public Terrain terrain;
    public float waterSurfaceY = 0f;
    public float worldEdgeMargin = 40f;

    [Header("Where it swims")]
    public float minimumHeightAboveFloor = 1.5f;
    public float maximumHeightAboveFloor = 20f;
    public float minimumDepthBelowSurface = 3f;
    public float maximumDepthBelowSurface = 40f;
    public float minimumStep = 15f;
    public float maximumStep = 50f;

    [Header("Speed")]
    public float cruiseSpeed = 1.3f;
    public float fleeSpeed = 4f;
    public float acceleration = 2.5f;

    [Header("Fleeing")]
    [Tooltip("The whole school panics and bolts when the player gets this close to any fish in it.")]
    public float fleeDistance = 1.5f;
    public float minimumFleeTime = 2.5f;
    public float maximumFleeTime = 4.5f;

    [Header("Loose and tight")]
    [Tooltip("The fish swim loosely and on their own until the player comes within this distance; then they school up into a tight ball and swim in sync (m).")]
    public float gatherDistance = 30f;
    [Tooltip("Detection range multiplier while the player swims at normal speed / sprints (blends in between).")]
    public float swimDetectionMultiplier = 0.85f;
    public float sprintDetectionMultiplier = 1.35f;
    [Tooltip("How much wider the loose school is spread compared with the tight ball.")]
    public float looseSpreadMultiplier = 5f;
    [Tooltip("Seconds to pull together or spread out again.")]
    public float transitionTime = 2.5f;
    [Tooltip("Seconds after the player leaves before the school relaxes again.")]
    public float relaxDelay = 6f;

    [Header("Chased: front-runner darting")]
    [Tooltip("While the player chases the school, the fish closest to them dart up to the front of the school, and the next closest do the same, over and over.")]
    public bool dartToFront = true;
    [Tooltip("Share of the school darting forward at any moment.")]
    [Range(0.02f, 0.5f)] public float dartFraction = 0.15f;
    [Tooltip("How much faster than the school a darting fish swims.")]
    public float dartSpeedMultiplier = 1.8f;
    public float dartInterval = 0.35f;
    [Tooltip("A fish gives up its dart after this many seconds.")]
    public float dartMaxTime = 2.5f;

    [Header("Bait ball")]
    [Tooltip("On: the fish swirl inside a ball that wraps around the player. Off: plain flocking (can look like a wall).")]
    public bool ballFormation = true;
    [Tooltip("Spacing between fish in the tight ball, in body lengths. Smaller = denser, harder to single one out.")]
    public float ballSizeMultiplier = 0.9f;
    [Tooltip("The tight school is stretched this much along its travel direction (1 = round ball).")]
    public float ballStretch = 1.9f;
    [Tooltip("Thickness of the tight school across its travel direction (1 = full ball).")]
    public float ballThickness = 0.75f;
    [Tooltip("How much the tight school bends and flexes into a curve while it travels (0 = straight).")]
    public float ballBend = 0.7f;
    [Tooltip("How fast the whole school flows around its middle (radians/second). All fish flow the same way, so they stay lined up with their neighbours.")]
    public float swirlSpeed = 0.7f;
    [Tooltip("The ball flows around the player, leaving this empty bubble around them (m).")]
    public float avoidRadius = 2.5f;
    [Tooltip("The whole ball drifts away from the player when they are closer than this (m). 0 = never retreats.")]
    public float retreatDistance = 12f;
    public float retreatSpeedMultiplier = 1.4f;
    [Tooltip("How far ahead (seconds) each fish aims along its own swirling path.")]
    public float leadTime = 0.9f;

    [Header("Flocking (used when Ball Formation is off)")]
    [Tooltip("Fish farther than this from the school's center are pulled back in.")]
    public float cohesionRadius = 3.5f;
    [Tooltip("Fish closer than this to each other (scaled by body size) push apart.")]
    public float separationDistance = 0.55f;
    public float neighborRadius = 6f;
    public float goalWeight = 1f;
    public float fleeGoalWeight = 2.5f;
    public float alignmentWeight = 1.2f;
    public float cohesionWeight = 1.5f;
    public float separationWeight = 2.5f;

    public readonly List<FishSwimmer> members = new List<FishSwimmer>();
    public Vector3 Center { get; private set; }
    public Vector3 Target { get; private set; }
    public Vector3 Anchor { get; private set; }
    public float BallRadius { get; private set; } = 3f;
    public float Clock { get; private set; }
    public float OrbitClock { get; private set; }
    public float OrbitRate => Mathf.Lerp(0.4f, 1f, Tight);
    public Vector3 Heading { get; private set; } = Vector3.forward;
    public Vector3 FlowAxis { get; private set; } = Vector3.up;
    /// <summary>0 = loose, fish swim on their own; 1 = tight ball swimming in sync.</summary>
    public float Tight { get; private set; }
    public Vector3 PlayerPosition { get; private set; }
    public bool HasPlayer { get; private set; }
    public float Speed { get; private set; }
    public float Phase { get; private set; }
    public bool Fleeing { get; private set; }

    float fleeTimer, targetTimer, checkTimer, retreatTimer, relaxTimer, dartClock;
    bool hasTarget, hasAnchor;
    static Transform player;

    public void Add(FishSwimmer m) { if (m != null && !members.Contains(m)) members.Add(m); }
    public void Remove(FishSwimmer m) { members.Remove(m); }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        members.RemoveAll(m => m == null);
        if (members.Count == 0) return;

        Vector3 sum = Vector3.zero;
        float scaleSum = 0f;
        foreach (var m in members) { sum += m.transform.position; scaleSum += m.transform.lossyScale.x; }
        Center = sum / members.Count;
        float tightRadius = Mathf.Max(0.8f, ballSizeMultiplier * (scaleSum / members.Count) * Mathf.Pow(members.Count * 0.24f, 1f / 3f));
        if (!hasAnchor) { Anchor = Center; hasAnchor = true; Speed = cruiseSpeed; }
        if (!hasTarget) PickTarget();
        Clock += dt;

        // Where is the player?
        if (player == null) { var pm = FindAnyObjectByType<PlayerMovement>(); if (pm != null) player = pm.transform; }
        HasPlayer = player != null;
        if (HasPlayer) PlayerPosition = player.position;

        // Loose until the player gets close, then school up (and stay schooled a few seconds after they leave).
        bool near = Fleeing;
        if (!near && HasPlayer)
        {
            // Any fish that sees the player is enough to make the whole school tighten.
            float gd = gatherDistance * FishSwimmer.DetectionMultiplierFor(player, swimDetectionMultiplier, sprintDetectionMultiplier);
            float g2 = gd * gd;
            foreach (var m in members)
                if ((m.transform.position - PlayerPosition).sqrMagnitude < g2) { near = true; break; }
        }
        if (near) relaxTimer = relaxDelay; else relaxTimer -= dt;
        float tightGoal = relaxTimer > 0f ? 1f : 0f;
        Tight = Mathf.MoveTowards(Tight, tightGoal, dt / Mathf.Max(0.1f, transitionTime));
        BallRadius = Mathf.Lerp(tightRadius * looseSpreadMultiplier, tightRadius, Tight);
        OrbitClock += dt * Mathf.Lerp(0.4f, 1f, Tight);

        Vector3 toTarget = Target - Anchor; toTarget.y *= 0.4f;
        if (toTarget.sqrMagnitude > 0.01f) Heading = Vector3.Slerp(Heading, toTarget.normalized, Mathf.Clamp01(dt * 0.8f)).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, Heading);
        side = side.sqrMagnitude > 0.001f ? side.normalized : Vector3.right;
        float phi = OrbitClock * 0.12f;
        FlowAxis = (Vector3.up * Mathf.Cos(phi) + side * Mathf.Sin(phi)).normalized;

        // Threat check (a few times per second).
        checkTimer -= dt;
        if (checkTimer <= 0f)
        {
            checkTimer = 0.2f;
            if (HasPlayer && !Fleeing)
            {
                float fd = fleeDistance * FishSwimmer.DetectionMultiplierFor(player, swimDetectionMultiplier, sprintDetectionMultiplier);
                float d2 = fd * fd;
                foreach (var m in members)
                    if ((m.transform.position - player.position).sqrMagnitude < d2) { Startle(player.position); break; }
            }
        }

        bool retreating = false;
        if (Fleeing)
        {
            fleeTimer -= dt;
            if (fleeTimer <= 0f || (Anchor - Target).sqrMagnitude < 4f) { Fleeing = false; PickTarget(); }
        }
        else
        {
            // Slowly drift away from a nearby player (the ball still flows around them if they catch up).
            if (retreatDistance > 0f && HasPlayer && (Anchor - PlayerPosition).sqrMagnitude < retreatDistance * retreatDistance)
            {
                retreating = true;
                retreatTimer -= dt;
                if (retreatTimer <= 0f)
                {
                    retreatTimer = 2.5f;
                    Vector3 away = Anchor - PlayerPosition; away.y *= 0.3f;
                    Target = ClampTarget(Anchor + away.normalized * Random.Range(minimumStep, maximumStep));
                    targetTimer = Random.Range(8f, 15f);
                }
            }
            targetTimer -= dt;
            float reach = (ballFormation ? BallRadius : cohesionRadius) + 3f;
            if ((Anchor - Target).sqrMagnitude < reach * reach || targetTimer <= 0f) PickTarget();
        }

        // Being chased: the fish nearest the player dart to the front, one after another, so the school keeps flowing away.
        if (dartToFront && (Fleeing || retreating) && Tight > 0.5f && HasPlayer && members.Count > 3)
        {
            dartClock -= dt;
            if (dartClock <= 0f)
            {
                dartClock = dartInterval;
                int active = 0;
                foreach (var m in members) if (m.darting) active++;
                int want2 = Mathf.Max(1, Mathf.RoundToInt(members.Count * dartFraction));
                float rearLimit = 0.1f * BallRadius * ballStretch;
                for (int k = active; k < want2; k++)
                {
                    FishSwimmer best = null; float bestD = float.MaxValue;
                    foreach (var m in members)
                    {
                        if (m.darting) continue;
                        if (Vector3.Dot(m.transform.position - Anchor, Heading) > rearLimit) continue;   // only fish in the back half
                        float dd = (m.transform.position - PlayerPosition).sqrMagnitude;
                        if (dd < bestD) { bestD = dd; best = m; }
                    }
                    if (best == null) break;
                    best.StartDart(dartMaxTime);
                }
            }
        }

        float want = Fleeing ? fleeSpeed : (retreating ? cruiseSpeed * retreatSpeedMultiplier : cruiseSpeed);
        Speed = Mathf.MoveTowards(Speed, want, acceleration * dt);

        // The ball's center travels to the target at the school's speed; slow down if the fish are lagging behind.
        if (ballFormation)
        {
            float lag = (Center - Anchor).magnitude / Mathf.Max(0.5f, BallRadius);
            float pace = Mathf.Clamp(1.3f - lag * 0.5f, 0.15f, 1f);
            Vector3 toT = Target - Anchor;
            float step = Speed * pace * dt;
            Anchor = toT.magnitude <= step ? Target : Anchor + toT.normalized * step;
            Anchor = ClampTarget(Anchor);
        }

        // One shared tail-beat clock keeps the whole school swimming in sync.
        Phase += dt * members[0].WiggleRate(Speed, Fleeing) * 6.2832f;
    }

    /// <summary>The whole school bolts away from a point.</summary>
    public void Startle(Vector3 from)
    {
        if (members.Count == 0) return;
        Vector3 dir = Center - from; dir.y *= 0.3f;
        if (dir.sqrMagnitude < 0.01f) dir = Random.onUnitSphere;
        dir.Normalize();
        Target = ClampTarget((ballFormation ? Anchor : Center) + dir * Random.Range(25f, 45f));
        Fleeing = true;
        fleeTimer = Random.Range(minimumFleeTime, maximumFleeTime);
        hasTarget = true;
    }

    /// <summary>
    /// Where a fish's slot in the school is 'lead' seconds from now. Tight: all fish flow the same way around the school's
    /// middle, in a thick band stretched along the travel direction that bends and flexes, and it is pushed out of a bubble
    /// around the player so it wraps around them. Loose: each fish orbits on its own.
    /// </summary>
    public Vector3 SlotPosition(FishSwimmer m, float lead)
    {
        Vector3 axis = Vector3.Slerp(m.ballAxis, FlowAxis, Tight);
        axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : FlowAxis;
        float ang = m.ballAngle + m.ballOmegaEff * OrbitRate * lead;
        Vector3 o = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, axis) * m.ballOffset;

        // Stretch along the travel direction, thin across it, then bend into a curve that slowly flexes side to side.
        Vector3 h = Heading;
        float along = Vector3.Dot(o, h);
        Vector3 rest = o - h * along;
        o = h * (along * Mathf.Lerp(1f, ballStretch, Tight)) + rest * Mathf.Lerp(1f, ballThickness, Tight);
        Vector3 side = Vector3.Cross(Vector3.up, h);
        side = side.sqrMagnitude > 0.001f ? side.normalized : Vector3.right;
        o += side * (along * along * Mathf.Sin(OrbitClock * 0.25f) * ballBend * Tight * 1.5f);

        Vector3 q = Anchor + o * BallRadius;
        if (m.darting) q = FrontPoint(m);
        if (HasPlayer && avoidRadius > 0f)
        {
            Vector3 d = q - PlayerPosition;
            float dist = d.magnitude;
            if (dist < avoidRadius)
                q = PlayerPosition + (dist > 0.01f ? d / dist : Vector3.up) * avoidRadius;
        }
        return q;
    }

    /// <summary>A point at the front of the school for a darting fish to aim for.</summary>
    public Vector3 FrontPoint(FishSwimmer m)
    {
        Vector3 off = m.ballOffset - Heading * Vector3.Dot(m.ballOffset, Heading);
        return Anchor + Heading * (BallRadius * ballStretch * 1.05f) + off * (BallRadius * ballThickness * 0.6f);
    }

    void PickTarget()
    {
        Vector2 p = new Vector2(Center.x, Center.z) + Random.insideUnitCircle.normalized * Random.Range(minimumStep, maximumStep);
        p = ClampXZ(p);
        float floor = FloorAt(p.x, p.y);
        Target = ClampTarget(new Vector3(p.x, floor + Random.Range(minimumHeightAboveFloor, maximumHeightAboveFloor), p.y));
        targetTimer = Random.Range(25f, 50f);
        hasTarget = true;
    }

    Vector2 ClampXZ(Vector2 p)
    {
        if (terrain == null) return p;
        Vector3 o = terrain.transform.position, s = terrain.terrainData.size;
        p.x = Mathf.Clamp(p.x, o.x + worldEdgeMargin, o.x + s.x - worldEdgeMargin);
        p.y = Mathf.Clamp(p.y, o.z + worldEdgeMargin, o.z + s.z - worldEdgeMargin);
        return p;
    }

    Vector3 ClampTarget(Vector3 t)
    {
        Vector2 xz = ClampXZ(new Vector2(t.x, t.z));
        t.x = xz.x; t.z = xz.y;
        float floor = FloorAt(t.x, t.z);
        float minY = floor + minimumHeightAboveFloor;
        float maxY = waterSurfaceY - minimumDepthBelowSurface;
        t.y = Mathf.Clamp(t.y, Mathf.Max(minY, waterSurfaceY - maximumDepthBelowSurface), maxY);
        t.y = Mathf.Max(t.y, minY);
        return t;
    }

    float FloorAt(float x, float z)
    {
        if (terrain == null) return waterSurfaceY - maximumDepthBelowSurface;
        return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(ballFormation ? Anchor : Center, ballFormation ? BallRadius : cohesionRadius);
        Gizmos.DrawLine(Center, Target);
    }
}
