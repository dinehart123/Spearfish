using UnityEngine;

/// <summary>
/// Swimming AI for one fish. Kelp-forest fish cruise around inside their forest, occasionally make a trip out into open
/// water and then come back. Open-water fish just roam. Fish that are skittish dart away (or hide in their forest)
/// when the player gets close. Disable the component to freeze the fish (Fish.Grab does this).
/// All min/max pairs are rolled per fish so no two swim exactly alike.
/// </summary>
[DisallowMultipleComponent]
public class FishSwimmer : MonoBehaviour
{
    public static Terrain TerrainRef;

    public enum Mode { Cruise, Trip, Flee, Attack }

    [Header("World")]
    public Terrain terrain;
    public float waterSurfaceY = 0f;
    [Tooltip("Fish stay this far inside the terrain edge.")]
    public float worldEdgeMargin = 30f;

    [Header("Home (kelp forest)")]
    [Tooltip("Optional: spots (e.g. corals) the fish stays around instead of roaming the whole home circle.")]
    public System.Collections.Generic.List<Vector3> anchorPoints;
    public float anchorRadius = 2.5f;
    public bool hasHome;
    public Vector2 homeCenter;
    public float homeRadius = 20f;
    public float homeMinHeightAboveFloor = 1f;
    public float homeMaxHeightAboveFloor = 12f;
    [Tooltip("If on, home targets are chosen by depth below the surface instead of height above the floor.")]
    public bool homeUseSurfaceDepth = false;
    public float homeMinDepthBelowSurface = 6f;
    public float homeMaxDepthBelowSurface = 20f;

    [Header("Open water trips (home fish only)")]
    [Tooltip("Chance that each trip timer expiry sends the fish out into open water.")]
    [Range(0f, 1f)] public float tripChance = 0.5f;
    public float minimumTripDistance = 25f;
    public float maximumTripDistance = 80f;
    public int minimumTripWaypoints = 2;
    public int maximumTripWaypoints = 4;
    public float minimumTimeBetweenTrips = 25f;
    public float maximumTimeBetweenTrips = 70f;

    [Header("Open water roaming")]
    public float minimumRoamStep = 10f;
    public float maximumRoamStep = 35f;
    public float roamMinHeightAboveFloor = 3f;
    public float roamMaxHeightAboveFloor = 20f;

    [Header("Deep water only")]
    [Tooltip("If above 0 the fish only swims where the sea floor is at least this far below the surface (m), e.g. deep trenches.")]
    public float requireMinFloorDepth = 0f;

    [Header("Depth limits")]
    public float minimumDepthBelowSurface = 2f;
    public float maximumDepthBelowSurface = 45f;
    public float minimumHeightAboveFloor = 0.6f;

    [Header("Speed")]
    public float minimumCruiseSpeed = 0.5f;
    public float maximumCruiseSpeed = 1.1f;
    public float minimumFleeSpeed = 2.5f;
    public float maximumFleeSpeed = 3.5f;
    public float acceleration = 2f;
    public float minimumTurnSpeed = 60f;
    public float maximumTurnSpeed = 110f;
    public float maximumPitch = 35f;

    [Header("Fleeing")]
    public float fleeDistance = 6f;
    [Tooltip("Detection range multiplier while the player swims at normal speed (or floats).")]
    public float swimDetectionMultiplier = 0.75f;
    [Tooltip("Detection range multiplier while the player sprints. Blends between the two as the player speeds up.")]
    public float sprintDetectionMultiplier = 1.5f;
    [Range(0f, 1f)] public float minimumSkittishness = 0.2f;
    [Range(0f, 1f)] public float maximumSkittishness = 0.9f;
    public float minimumFleeTime = 1.5f;
    public float maximumFleeTime = 3f;

    [Header("Aggression (e.g. moray eel)")]
    [Tooltip("Charges the player instead of fleeing when they get close.")]
    public bool aggressive = false;
    [Tooltip("Becomes aggressive and charges when the player gets this close (m).")]
    public float aggroDistance = 7f;
    public float attackSpeed = 4.5f;
    [Tooltip("Bites when the mouth is this close (m, before body-size scaling).")]
    public float biteRange = 0.8f;
    public float biteDamage = 10f;
    [Tooltip("Seconds after a bite before it will charge again.")]
    public float biteCooldown = 2.5f;
    [Tooltip("Gives up the chase after this many seconds, or when the player gets this far from its home (m).")]
    public float attackTimeout = 8f;
    public float giveUpDistance = 25f;
    [Tooltip("Optional: chase this instead of the player (e.g. a fish the player is holding) - for stealing later.")]
    public Transform attackTargetOverride;

    [Header("Driven by a Predator")]
    [Tooltip("How close (m) the fish may get to the sea floor. Flatfish lie almost on it.")]
    public float floorClearance = 0.3f;
    /// <summary>On while a Predator component steers this fish (the fish's own moods, schooling and fleeing are paused).</summary>
    [HideInInspector] public bool externalControl;
    /// <summary>Above 0 while driven: the speed to swim at (m/s).</summary>
    [HideInInspector] public float speedOverride;
    /// <summary>While driven: how much faster than normal the fish turns.</summary>
    [HideInInspector] public float turnMultiplier = 1f;
    /// <summary>Raised when the fish bites: (this fish, what it bit, damage). Hook the player's health / fish stealing here.</summary>
    public event System.Action<FishSwimmer, Transform, float> Bit;

    [Header("Body wiggle")]
    public float tailSwingAngle = 18f;
    public float wiggleFrequency = 1.2f;
    public float wigglePerSpeed = 1.8f;
    [Tooltip("Tail beats per second never go above this, however fast the fish swims.")]
    public float maximumWiggleFrequency = 4f;
    [Tooltip("Multiplies the tail beat speed while sprinting/fleeing. Lower = slower tail while bolting (1 = no change).")]
    [Range(0.1f, 1.5f)] public float sprintAnimationSpeed = 0.7f;

    [Tooltip("Tail sweep in body lengths when cruising slowly / fleeing (used with the Fish Swim shader).")]
    public float swimAmplitudeSlow = 0.05f;
    public float swimAmplitudeFast = 0.11f;

    [Header("Performance")]
    public float farDistance = 120f;
    public float farUpdateInterval = 0.25f;

    public Mode CurrentMode { get; private set; }
    public float Speed { get; private set; }

    Fish fish;
    Vector3 deepSafePoint;
    public FishSchool school;
    [HideInInspector] public Vector3 ballOffset;
    [HideInInspector] public Vector3 ballAxis = Vector3.up;
    [HideInInspector] public float ballOmega;
    float personalSpeed = 1f;
    float ballFactor = 1f;
    [HideInInspector] public bool darting;
    float dartTimeLeft;
    [HideInInspector] public float ballAngle;
    [HideInInspector] public float ballOmegaEff;
    float phaseOffset;
    Transform body;
    Quaternion bodyBaseRot = Quaternion.identity;
    Vector3 forward = Vector3.forward;
    Vector3 target;
    float cruiseSpeed, fleeSpeed, turnSpeed, skittishness;
    float tripTimer, fleeTimer, wigglePhase, playerCheckTimer, farAccum;
    int tripWaypointsLeft;
    bool initialised;

    static Transform player;
    static PlayerMovement playerMove;
    static Vector3 lastPlayerPos; static float lastSpeedTime; static int speedFrame = -1; static float playerSpeed;

    /// <summary>How loud the player is right now: 0 = floating/slow, 1 = normal swim, 2 = full sprint (smoothed, measured once per frame).</summary>
    static float PlayerNoise(Transform pl)
    {
        if (speedFrame != Time.frameCount)
        {
            float dt = Time.time - lastSpeedTime;   // time since the last measurement (fish only check a few times a second)
            if (speedFrame < 0 || dt > 1f) { playerSpeed = 0f; }
            else if (dt > 0.0001f) playerSpeed = Mathf.Lerp(playerSpeed, (pl.position - lastPlayerPos).magnitude / dt, 0.5f);
            if (speedFrame < 0 || dt > 0.0001f) { lastPlayerPos = pl.position; lastSpeedTime = Time.time; }
            speedFrame = Time.frameCount;
        }
        if (playerMove == null) playerMove = pl.GetComponent<PlayerMovement>();
        float swim = playerMove != null ? playerMove.swimSpeed : 4f, sprint = playerMove != null ? playerMove.sprintSpeed : 7f;
        return playerSpeed <= swim ? Mathf.Clamp01(playerSpeed / swim) : 1f + Mathf.Clamp01((playerSpeed - swim) / Mathf.Max(0.1f, sprint - swim));
    }

    float DetectionMultiplier(Transform pl) => DetectionMultiplierFor(pl, swimDetectionMultiplier, sprintDetectionMultiplier);

    /// <summary>Detection range multiplier for the player's current speed (also used by schools).</summary>
    public static float DetectionMultiplierFor(Transform pl, float swimMult, float sprintMult)
    {
        float n = PlayerNoise(pl);
        return n <= 1f ? Mathf.Lerp(swimMult * 0.7f, swimMult, n) : Mathf.Lerp(swimMult, sprintMult, n - 1f);
    }
    float attackTimer, biteCooldownLeft;
    Transform AttackTarget => attackTargetOverride != null ? attackTargetOverride : player;

    void Awake()
    {
        fish = GetComponent<Fish>();
        body = fish != null && fish.body != null ? fish.body : (transform.childCount > 0 ? transform.GetChild(0) : null);
        if (body != null) bodyBaseRot = body.localRotation;
        Randomise();
    }

    /// <summary>Re-roll this fish's personal speeds after the spawner changes the min/max ranges.</summary>
    public void Reroll() => Randomise();

    void Randomise()
    {
        cruiseSpeed = Random.Range(minimumCruiseSpeed, maximumCruiseSpeed);
        fleeSpeed = Random.Range(minimumFleeSpeed, maximumFleeSpeed);
        turnSpeed = Random.Range(minimumTurnSpeed, maximumTurnSpeed);
        skittishness = Random.Range(minimumSkittishness, maximumSkittishness);
        wigglePhase = Random.value * 6.28f;
        phaseOffset = Random.Range(0f, 0.6f);
        tripTimer = Random.Range(minimumTimeBetweenTrips, maximumTimeBetweenTrips);
    }

    void OnEnable()
    {
        if (terrain == null) terrain = TerrainRef != null ? TerrainRef : FindAnyObjectByType<Terrain>();
        if (TerrainRef == null) TerrainRef = terrain;
        forward = transform.forward;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        deepSafePoint = transform.position;
        Speed = Mathf.Max(Speed, cruiseSpeed * 0.5f);
        CurrentMode = Mode.Cruise;
        PickCruiseTarget();
        initialised = true;
        if (school != null) school.Add(this);
    }

    void OnDisable()
    {
        if (school != null) school.Remove(this);
    }

    public void JoinSchool(FishSchool s)
    {
        school = s;
        ballOffset = Random.insideUnitSphere;
        ballAxis = Random.onUnitSphere;
        personalSpeed = Random.Range(0.8f, 1.2f);
        ballFactor = Random.Range(0.85f, 1.15f);
        ballAngle = Random.Range(0f, 6.28f);
        ballOmega = Random.Range(0.25f, 0.55f) * (Random.value < 0.5f ? -1f : 1f);
        if (isActiveAndEnabled) s.Add(this);
    }

    public Vector3 Forward => forward;

    public void StartDart(float seconds) { darting = true; dartTimeLeft = seconds; }

    /// <summary>Tail beats per second at a given speed.</summary>
    public float WiggleRate(float speed, bool fleeing)
    {
        float f = Mathf.Min(wiggleFrequency + speed * wigglePerSpeed, maximumWiggleFrequency);
        return fleeing ? f * sprintAnimationSpeed : f;
    }

    public void SetHome(Vector2 center, float radius)
    {
        hasHome = true; homeCenter = center; homeRadius = radius;
        if (initialised) PickCruiseTarget();
    }

    public void ClearHome() { hasHome = false; }

    // ----- used by Predator -----
    /// <summary>Steer toward a point (clamped to the water and above the floor). Use with externalControl.</summary>
    public void Drive(Vector3 point) { target = ClampTarget(point); }
    public Vector3 DriveTarget => target;
    public Vector3 ClampPoint(Vector3 p) => ClampTarget(p);
    public float FloorY(float x, float z) => FloorAt(x, z);
    public bool ArrivedAtTarget => Reached();
    /// <summary>Hands the fish back to its own swimming.</summary>
    public void ReleaseControl()
    {
        if (!externalControl) return;
        externalControl = false; speedOverride = 0f; turnMultiplier = 1f;
        CurrentMode = Mode.Cruise;
        PickCruiseTarget();
    }

    /// <summary>Make the fish dart away from a point (a hit, a splash, the player).</summary>
    public void Startle(Vector3 from)
    {
        if (externalControl) return;
        if (school != null) { school.Startle(from); return; }
        Vector3 pos = transform.position;
        Vector3 dir = pos - from; dir.y *= 0.3f;
        if (dir.sqrMagnitude < 0.01f) dir = -forward;
        dir.Normalize();

        Vector3 dest = pos + dir * Random.Range(12f, 20f);
        if (hasHome)
        {
            // Hide in the forest if it is on the far side of the fish from the threat... otherwise just bolt.
            Vector3 home = new Vector3(homeCenter.x, pos.y, homeCenter.y);
            if (anchorPoints != null && anchorPoints.Count > 0)
            {
                // Dive into the closest coral that is not toward the threat.
                float bd = float.MaxValue; Vector3 bc = home;
                foreach (var a in anchorPoints)
                {
                    Vector3 to = a - pos; if (Vector3.Dot(to.normalized, dir) > 0.3f && to.magnitude > 2f) continue;
                    float d = to.sqrMagnitude; if (d < bd) { bd = d; bc = a; }
                }
                home = bc;
                Vector2 o = Random.insideUnitCircle * anchorRadius * 0.5f;
                Vector3 hd = new Vector3(bc.x + o.x, 0f, bc.z + o.y);
                hd.y = FloorAt(hd.x, hd.z) + Random.Range(homeMinHeightAboveFloor, homeMaxHeightAboveFloor);
                target = ClampTarget(hd);
                CurrentMode = Mode.Flee;
                fleeTimer = Random.Range(minimumFleeTime, maximumFleeTime);
                return;
            }
            if (Vector3.Dot((home - pos).normalized, dir) > -0.2f) dest = home + Random.insideUnitSphere * homeRadius * 0.3f;
        }
        target = ClampTarget(dest);
        CurrentMode = Mode.Flee;
        fleeTimer = Random.Range(minimumFleeTime, maximumFleeTime);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Transform pl = GetPlayer();
        bool far = pl != null && (pl.position - transform.position).sqrMagnitude > farDistance * farDistance;
        if (far)
        {
            farAccum += dt;
            if (farAccum < farUpdateInterval) return;
            dt = farAccum; farAccum = 0f;
        }

        if (externalControl) { Steer(dt); Wiggle(dt); return; }
        if (school != null) CurrentMode = school.Fleeing ? Mode.Flee : Mode.Cruise;
        else
        {
            if (!far) CheckPlayer(pl, dt);
            UpdateMode(dt);
        }
        Steer(dt);
        Wiggle(dt);
    }

    static Transform GetPlayer()
    {
        if (player == null)
        {
            var pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) player = pm.transform;
        }
        return player;
    }

    void CheckPlayer(Transform pl, float dt)
    {
        biteCooldownLeft -= dt;
        if (aggressive)
        {
            var tgt = attackTargetOverride != null ? attackTargetOverride : pl;
            if (tgt == null || CurrentMode == Mode.Flee) return;
            if (CurrentMode == Mode.Attack) return;
            playerCheckTimer -= dt;
            if (playerCheckTimer > 0f) return;
            playerCheckTimer = 0.15f;
            float range = aggroDistance * DetectionMultiplier(pl != null ? pl : tgt);
            if (biteCooldownLeft <= 0f && (tgt.position - transform.position).sqrMagnitude < range * range)
            {
                CurrentMode = Mode.Attack;
                attackTimer = attackTimeout;
            }
            return;
        }
        if (pl == null || CurrentMode == Mode.Flee) return;
        playerCheckTimer -= dt;
        if (playerCheckTimer > 0f) return;
        playerCheckTimer = 0.2f;

        float scaledRange = fleeDistance * Mathf.Max(0.5f, transform.lossyScale.x * 1.5f) * DetectionMultiplier(pl);
        if ((pl.position - transform.position).sqrMagnitude < scaledRange * scaledRange && Random.value < skittishness)
            Startle(pl.position);
    }

    void UpdateAttack(float dt)
    {
        var tgt = AttackTarget;
        attackTimer -= dt;
        float scale = Mathf.Max(0.6f, transform.lossyScale.x);
        bool lost = tgt == null || attackTimer <= 0f
            || (tgt.position - transform.position).sqrMagnitude > giveUpDistance * giveUpDistance
            || (hasHome && (new Vector2(tgt.position.x, tgt.position.z) - homeCenter).magnitude > homeRadius + giveUpDistance * 0.5f);
        if (lost) { CurrentMode = Mode.Cruise; biteCooldownLeft = biteCooldown; PickCruiseTarget(); return; }

        target = ClampTarget(tgt.position);
        float reach = biteRange + 0.35f * scale;   // the mouth is about a third of a body length ahead of the centre
        if ((tgt.position - transform.position).sqrMagnitude < reach * reach)
        {
            Bit?.Invoke(this, tgt, biteDamage);
            biteCooldownLeft = biteCooldown;
            // Snap and back off for a moment.
            Vector3 away = (transform.position - tgt.position); away.y *= 0.3f; away = away.normalized;
            target = ClampTarget(transform.position + away * Random.Range(4f, 7f));
            CurrentMode = Mode.Flee;
            fleeTimer = 0.9f;
        }
    }

    void UpdateMode(float dt)
    {
        if (CurrentMode == Mode.Attack) { UpdateAttack(dt); return; }
        if (CurrentMode == Mode.Flee)
        {
            fleeTimer -= dt;
            if (fleeTimer <= 0f || Reached())
            {
                CurrentMode = Mode.Cruise;
                PickCruiseTarget();
            }
            return;
        }

        if (hasHome && CurrentMode == Mode.Cruise) tripTimer -= dt;

        if (Reached())
        {
            if (CurrentMode == Mode.Trip)
            {
                tripWaypointsLeft--;
                if (tripWaypointsLeft <= 0)
                {
                    CurrentMode = Mode.Cruise;
                    tripTimer = Random.Range(minimumTimeBetweenTrips, maximumTimeBetweenTrips);
                    PickCruiseTarget();
                }
                else PickRoamTarget(transform.position);
            }
            else if (hasHome && tripTimer <= 0f)
            {
                if (Random.value < tripChance) StartTrip();
                else { tripTimer = Random.Range(minimumTimeBetweenTrips, maximumTimeBetweenTrips); PickCruiseTarget(); }
            }
            else PickCruiseTarget();
        }
    }

    bool Reached() => (target - transform.position).sqrMagnitude < 1.5f * 1.5f * Mathf.Max(1f, transform.lossyScale.x);

    void StartTrip()
    {
        CurrentMode = Mode.Trip;
        tripWaypointsLeft = Random.Range(minimumTripWaypoints, maximumTripWaypoints + 1);
        Vector2 dir = Random.insideUnitCircle.normalized;
        Vector2 p = homeCenter + dir * (homeRadius + Random.Range(minimumTripDistance, maximumTripDistance));
        target = OpenWaterPoint(p);
    }

    void PickCruiseTarget()
    {
        if (hasHome)
        {
            Vector2 p = homeCenter + Random.insideUnitCircle * homeRadius * 0.9f;
            if (anchorPoints != null && anchorPoints.Count > 0)
            {
                Vector3 a = anchorPoints[Random.Range(0, anchorPoints.Count)];
                p = new Vector2(a.x, a.z) + Random.insideUnitCircle * anchorRadius;
            }
            float floor = FloorAt(p.x, p.y);
            float y = homeUseSurfaceDepth
                ? waterSurfaceY - Random.Range(homeMinDepthBelowSurface, homeMaxDepthBelowSurface)
                : floor + Random.Range(homeMinHeightAboveFloor, homeMaxHeightAboveFloor);
            target = ClampTarget(new Vector3(p.x, y, p.y));
        }
        else PickRoamTarget(transform.position);
    }

    bool DeepEnough(float x, float z) => waterSurfaceY - FloorAt(x, z) >= requireMinFloorDepth;

    void PickRoamTarget(Vector3 from)
    {
        int tries = requireMinFloorDepth > 0f ? 16 : 1;
        for (int k = 0; k < tries; k++)
        {
            float step = Random.Range(minimumRoamStep, maximumRoamStep) * Mathf.Lerp(1f, 0.3f, k / (float)tries);
            Vector2 p = new Vector2(from.x, from.z) + Random.insideUnitCircle.normalized * step;
            if (requireMinFloorDepth > 0f && !DeepEnough(p.x, p.y)) continue;
            target = requireMinFloorDepth > 0f ? DeepPoint(p, from.y) : OpenWaterPoint(p);
            return;
        }
        // Nowhere deep enough nearby: hang around the last deep spot.
        Vector2 q = new Vector2(deepSafePoint.x, deepSafePoint.z) + Random.insideUnitCircle * 4f;
        target = requireMinFloorDepth > 0f ? DeepPoint(q, transform.position.y) : OpenWaterPoint(q);
    }

    // Deep fish drift mostly sideways: the new target is only a little higher or lower than where the fish is now.
    Vector3 DeepPoint(Vector2 p, float currentY)
    {
        p = ClampXZ(p);
        float floor = FloorAt(p.x, p.y);
        float y = Mathf.Clamp(currentY + Random.Range(-2.5f, 2.5f), floor + roamMinHeightAboveFloor, floor + roamMaxHeightAboveFloor);
        return ClampTarget(new Vector3(p.x, y, p.y));
    }

    Vector3 OpenWaterPoint(Vector2 p)
    {
        p = ClampXZ(p);
        float floor = FloorAt(p.x, p.y);
        return ClampTarget(new Vector3(p.x, floor + Random.Range(roamMinHeightAboveFloor, roamMaxHeightAboveFloor), p.y));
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

    void Steer(float dt)
    {
        Vector3 pos = transform.position;
        Vector3 to = target - pos;
        Vector3 desired = to.sqrMagnitude > 0.0001f ? to.normalized : forward;
        float schoolSpeedFactor = 1f;
        if (school != null && !externalControl) desired = SchoolDesired(pos, dt, out schoolSpeedFactor);

        // Look ahead for the terrain and swim up over it.
        float look = Mathf.Max(2f, Speed * 1.8f);
        Vector3 ahead = pos + forward * look;
        if (requireMinFloorDepth > 0f)
        {
            // Stay in the deep: turn back toward the last deep spot if the water ahead is too shallow.
            if (!DeepEnough(ahead.x, ahead.z))
            {
                Vector3 back = deepSafePoint - pos;
                if (back.sqrMagnitude > 0.01f) desired = (desired * 0.2f + back.normalized).normalized;
            }
            else if (DeepEnough(pos.x, pos.z)) deepSafePoint = pos;
        }

        float need = FloorAt(ahead.x, ahead.z) + minimumHeightAboveFloor + Mathf.Min(0.4f, floorClearance + 0.1f);
        if (ahead.y < need) desired.y += (need - ahead.y) / look * 2f;

        // Limit pitch of the desired direction.
        Vector3 flat = new Vector3(desired.x, 0f, desired.z);
        float maxSin = Mathf.Sin(maximumPitch * Mathf.Deg2Rad);
        desired.y = Mathf.Clamp(desired.y / Mathf.Max(0.0001f, desired.magnitude), -maxSin, maxSin);
        if (flat.sqrMagnitude < 0.0001f) flat = new Vector3(forward.x, 0f, forward.z);
        desired = (flat.normalized * Mathf.Sqrt(1f - desired.y * desired.y) + Vector3.up * desired.y).normalized;

        float turn = turnSpeed * (CurrentMode == Mode.Flee ? 2f : CurrentMode == Mode.Attack ? 2.5f : 1f) * (externalControl ? turnMultiplier : 1f);
        forward = Vector3.RotateTowards(forward, desired, turn * Mathf.Deg2Rad * dt, 0f).normalized;

        float goal = CurrentMode == Mode.Flee ? fleeSpeed : CurrentMode == Mode.Attack ? attackSpeed : cruiseSpeed;
        if (school != null && !externalControl) goal = school.Speed * schoolSpeedFactor;
        if (externalControl && speedOverride > 0f) goal = speedOverride;
        goal *= Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(Vector3.Dot(forward, desired)));
        Speed = Mathf.MoveTowards(Speed, goal, acceleration * dt);

        pos += forward * Speed * dt;

        float floor = FloorAt(pos.x, pos.z) + floorClearance;
        float top = waterSurfaceY - 0.6f;
        pos.y = Mathf.Clamp(pos.y, floor, Mathf.Max(floor, top));

        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, Vector3.up));
    }

    // Flocking: head for the school's target, line up with neighbours, stay close but not too close.
    Vector3 SchoolDesired(Vector3 pos, float dt, out float speedFactor)
    {
        var s = school;
        if (s.ballFormation)
        {
            // Loose: each fish orbits on its own. Tight: every fish flows the same way around the school's middle, so
            // neighbours stay lined up and the whole mass looks like one shape.
            float shared = s.swirlSpeed * ballFactor;
            ballOmegaEff = Mathf.Lerp(ballOmega, shared, s.Tight);
            ballAngle += ballOmegaEff * s.OrbitRate * dt;

            Vector3 slot = s.SlotPosition(this, s.leadTime);
            Vector3 toSlot = slot - pos;
            float distToSlot = toSlot.magnitude;

            Vector3 sepB = Vector3.zero, aliB = Vector3.zero;
            int nB = 0;
            float sepDistB = s.separationDistance * Mathf.Max(0.3f, transform.lossyScale.x);
            var lst = s.members;
            for (int i = 0; i < lst.Count; i++)
            {
                var m = lst[i];
                if (m == null || m == this) continue;
                Vector3 d = pos - m.transform.position;
                float dist = d.magnitude;
                if (dist < 0.0001f) continue;
                if (dist < sepDistB) sepB += d / dist * (1f - dist / sepDistB);
                else if (dist < sepDistB * 5f) { aliB += m.Forward; nB++; }
            }
            if (nB > 0) aliB = (aliB / nB).normalized;

            Vector3 dirB = (distToSlot > 0.01f ? toSlot / distToSlot : forward) + sepB * 1.5f + aliB * (0.8f * s.Tight);

            float minS = s.Speed * 0.5f;
            float maxS = s.Fleeing ? s.fleeSpeed * 1.3f : s.cruiseSpeed * 2.2f;
            if (darting)
            {
                dartTimeLeft -= dt;
                if (dartTimeLeft <= 0f || distToSlot < s.BallRadius * 0.5f) darting = false;
                maxS *= s.dartSpeedMultiplier;
            }
            float wantS = Mathf.Clamp(distToSlot / Mathf.Max(0.2f, s.leadTime), minS, maxS);
            if (darting) wantS = Mathf.Max(wantS, s.Speed * s.dartSpeedMultiplier);
            speedFactor = wantS / Mathf.Max(0.05f, s.Speed) * Mathf.Lerp(personalSpeed, 1f, s.Tight);
            return dirB.sqrMagnitude > 0.0001f ? dirB.normalized : forward;
        }

        Vector3 goalDir = s.Target - pos;
        goalDir = goalDir.sqrMagnitude > 0.0001f ? goalDir.normalized : forward;

        Vector3 sep = Vector3.zero, ali = Vector3.zero;
        int n = 0;
        float sepDist = s.separationDistance * Mathf.Max(0.3f, transform.lossyScale.x);
        var list = s.members;
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            if (m == null || m == this) continue;
            Vector3 d = pos - m.transform.position;
            float dist = d.magnitude;
            if (dist < 0.0001f) continue;
            if (dist < sepDist) sep += d / dist * (1f - dist / sepDist);
            if (dist < s.neighborRadius) { ali += m.Forward; n++; }
        }
        if (n > 0) ali = (ali / n).normalized;

        Vector3 toCenter = s.Center - pos;
        float dc = toCenter.magnitude;
        Vector3 coh = dc > s.cohesionRadius ? toCenter / dc * Mathf.Clamp01((dc - s.cohesionRadius) / s.cohesionRadius) : Vector3.zero;

        float gw = s.Fleeing ? s.fleeGoalWeight : s.goalWeight;
        Vector3 desired = goalDir * gw + ali * s.alignmentWeight + coh * s.cohesionWeight + sep * s.separationWeight;
        if (desired.sqrMagnitude < 0.0001f) desired = forward;

        // Stragglers speed up, fish out in front slow down, so the school stays together.
        float ahead = Vector3.Dot(toCenter, forward) / Mathf.Max(0.1f, s.cohesionRadius);
        speedFactor = Mathf.Clamp(1f + 0.35f * ahead, 0.7f, 1.5f);
        return desired.normalized;
    }

    void Wiggle(float dt)
    {
        if (school != null)
        {
            // Each fish beats its own tail while loose; as the school tightens, the beats lock onto the school's shared clock.
            wigglePhase += dt * WiggleRate(Speed, CurrentMode == Mode.Flee) * 6.2832f;
            float t = school.Tight;
            if (t > 0.001f)
            {
                float target = school.Phase + phaseOffset * (1f - t * 0.7f);
                float delta = Mathf.DeltaAngle(wigglePhase * Mathf.Rad2Deg, target * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                wigglePhase += delta * Mathf.Clamp01(dt * 3f * t);
            }
        }
        else
        {
            float freq = WiggleRate(Speed, CurrentMode == Mode.Flee);
            wigglePhase += dt * freq * 6.2832f;
        }
        if (fish != null && fish.ShaderSwim)
        {
            // Body bends on the GPU: faster swimming = bigger, quicker tail strokes.
            float f = Mathf.Clamp01(Speed / Mathf.Max(0.1f, maximumFleeSpeed * 0.7f));
            fish.SetSwim(wigglePhase, Mathf.Lerp(swimAmplitudeSlow, swimAmplitudeFast, f));
            return;
        }
        if (body == null) return;
        float amount = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(Speed / Mathf.Max(0.1f, maximumFleeSpeed * 0.6f)));
        body.localRotation = bodyBaseRot * Quaternion.Euler(0f, Mathf.Sin(wigglePhase) * tailSwingAngle * amount, 0f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, target);
        Gizmos.DrawWireSphere(target, 0.5f);
    }
}
