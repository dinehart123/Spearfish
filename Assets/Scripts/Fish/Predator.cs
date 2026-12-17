using UnityEngine;

/// <summary>
/// The three dangerous fish. Normally the fish just swims like any other (FishSwimmer: patrols, roams, follows its school). This
/// component watches what the player does and, when it has a reason, takes over the steering (FishSwimmer.externalControl).
///
///   Swordfish    follows schools of trout and salmon. If you hurt one of those fish near it, it comes for you and slashes with its sword.
///                It also trails you if you are towing a bluefin tuna.
///   Hammerhead   docile. Blood in the water (BloodFX.Spilled) draws it: it goes for the wounded fish, takes it, and, if you are
///                holding on to that fish or are close, attacks you too. Hurt it and it fights back.
///   Great white  rare. Hurting a manta ray, sunfish or bluefin tuna (or towing one) draws it, and it attacks you. Hurt it and it fights back.
///
/// Everything is tunable on the prefab. Damage goes to PlayerStats.Hurt, and each bite spills blood (BloodFX), which other predators smell.
/// </summary>
[RequireComponent(typeof(FishSwimmer))]
public class Predator : MonoBehaviour
{
    public enum Kind { Swordfish, Hammerhead, GreatWhite }
    public Kind kind = Kind.GreatWhite;

    [Header("Damage to the player (random between the two)")]
    public Vector2 damage = new Vector2(35f, 55f);
    [Tooltip("Seconds between strikes")] public float strikeCooldown = 3.2f;

    [Header("Hunting the player")]
    [Tooltip("Swim speed while still far from the player (m/s)")] public float farSpeed = 6.5f;
    [Tooltip("Swim speed for the final charge (m/s)")] public float chargeSpeed = 11f;
    [Tooltip("Starts the charge this close (m)")] public float chargeDistance = 15f;
    [Tooltip("How much faster than normal it turns while hunting")] public float turnBoost = 2f;
    [Tooltip("Does not notice or follow the player beyond this distance (m)")] public float maxChaseDistance = 90f;
    [Tooltip("It may dive this deep (m below the surface) while hunting")] public float huntDeepest = 90f;
    [Tooltip("How long it keeps hunting after something drew it (seconds)")] public float huntSeconds = 25f;
    [Tooltip("How long it hunts you after you hurt it (seconds)")] public float provokedSeconds = 40f;
    [Tooltip("Seconds it leaves you alone after giving up")] public float lockoutSeconds = 6f;
    [Tooltip("What drew it must be this close (m)")] public float noticeDistance = 45f;

    [Header("Hammerhead: blood")]
    [Tooltip("Chance that it follows a blood trail it smells")] [Range(0f, 1f)] public float bloodInterest = 0.65f;
    [Tooltip("How far it smells a small / a big spill (m)")] public Vector2 bloodRange = new Vector2(35f, 70f);
    [Tooltip("Speed toward blood and toward the wounded fish (m/s)")] public float approachSpeed = 5f;
    [Tooltip("Chance it turns on the diver after taking the fish, if they are near")] [Range(0f, 1f)] public float turnOnDiverChance = 0.75f;

    [Header("Great white: what draws it")]
    [Tooltip("Chance per second that a big creature towed behind you draws it when it is within Notice Distance")] public float towedBaitChance = 0.1f;

    [Tooltip("A great white that gets this close (m) to a diver underwater may go for them")] public float proximityRange = 25f;
    [Tooltip("Chance per second it attacks a diver at the edge of that range (it rises sharply the closer you are)")] public float proximityChance = 0.35f;

    static readonly string[] SwordPrey = { "Rainbow Trout", "Sockeye Salmon" };
    static readonly string[] WhitePrey = { "Manta Ray", "Ocean Sunfish", "Bluefin Tuna" };
    const string Tuna = "Bluefin Tuna";

    enum State { Patrol, Shadow, Follow, Investigate, Feed, Hunt }
    State state;

    FishSwimmer sw;
    Fish fish;
    Transform bodyT;
    Quaternion bodyBase = Quaternion.identity;
    PlayerStats stats;
    FishBag bag;
    Transform player;

    bool taken;
    float savedMaxDepth;
    float think, schoolTimer, searchTimer, stateTimer, orbit, notUnderwater;
    float angerTimer, nextStrike, retreatTimer, lockout, passTimer, followStrikeAt;
    Vector3 retreatPoint, interestPoint;
    FishSchool shadowSchool;
    bool passing;
    Fish feedTarget;
    float thrash;
    bool swinging, swingHit, appliedYaw;
    float swingT, swingDir = 1f;

    float Length => Mathf.Max(0.5f, transform.lossyScale.x);
    Vector3 Nose => transform.position + transform.forward * (0.45f * Length);

    void Awake()
    {
        sw = GetComponent<FishSwimmer>();
        fish = GetComponent<Fish>();
        bodyT = fish != null && fish.body != null ? fish.body : (transform.childCount > 0 ? transform.GetChild(0) : null);
        if (bodyT != null) bodyBase = bodyT.localRotation;
    }

    void OnEnable()
    {
        Fish.AnyHit += OnAnyHit;
        BloodFX.Spilled += OnBlood;
        think = Random.value * 0.25f;
    }

    void OnDisable()
    {
        Fish.AnyHit -= OnAnyHit;
        BloodFX.Spilled -= OnBlood;
    }

    bool Acquire()
    {
        if (player != null) return true;
        stats = PlayerStats.Instance;
        if (stats == null) return false;
        player = stats.transform;
        bag = player.GetComponent<FishBag>();
        return true;
    }

    static bool In(string s, string[] set)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (int i = 0; i < set.Length; i++) if (string.Equals(set[i], s, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    bool InBag(Fish f)
    {
        if (bag == null) return false;
        var list = bag.Caught;
        for (int i = 0; i < list.Count; i++) if (list[i] == f) return true;
        return false;
    }

    bool Carries(params string[] species)
    {
        if (bag == null) return false;
        foreach (var c in bag.Catches) if (c != null && In(c.species, species)) return true;
        return false;
    }

    // ---------------------------------------------------------------- taking and giving back the steering

    void Take()
    {
        if (taken) return;
        taken = true;
        savedMaxDepth = sw.maximumDepthBelowSurface;
        sw.maximumDepthBelowSurface = Mathf.Max(savedMaxDepth, huntDeepest);
        sw.externalControl = true;
        sw.turnMultiplier = 1f;
        sw.speedOverride = 0f;
    }

    void Leave()
    {
        if (taken)
        {
            taken = false;
            sw.maximumDepthBelowSurface = savedMaxDepth;
            sw.ReleaseControl();
        }
        state = State.Patrol;
        swinging = false; feedTarget = null; shadowSchool = null; passing = false;
    }

    /// <summary>For testing (PredatorDebug): hunt the player right now.</summary>
    public void DebugHunt(float seconds) { if (Acquire()) StartHunt(seconds, true); }
    public bool Hunting => state == State.Hunt;

    bool StartHunt(float seconds, bool force = false)
    {
        if (player == null || fish == null || fish.IsDead) return false;
        if (!force)
        {
            if (!stats.HeadUnderwater || Time.time < lockout) return false;
            if ((player.position - transform.position).magnitude > maxChaseDistance) return false;
        }
        angerTimer = Mathf.Max(angerTimer, seconds);
        if (state != State.Hunt)
        {
            Leave();
            state = State.Hunt;
            Take();
            retreatTimer = 0f; notUnderwater = 0f;
            nextStrike = Mathf.Max(nextStrike, Time.time + 0.6f);
        }
        return true;
    }

    void EndHunt()
    {
        lockout = Time.time + lockoutSeconds;
        angerTimer = 0f;
        Leave();
    }

    // ---------------------------------------------------------------- what it notices

    void OnAnyHit(Fish f, float dmg, Vector3 point)
    {
        if (!isActiveAndEnabled || f == null || fish == null || fish.IsDead) return;
        if (!Acquire()) return;
        if (f == fish) { StartHunt(provokedSeconds, true); return; }   // you hurt it: it fights back
        float d = (point - transform.position).magnitude;
        if (kind == Kind.Swordfish && In(f.speciesName, SwordPrey) && d < noticeDistance) StartHunt(huntSeconds);
        else if (kind == Kind.GreatWhite && In(f.speciesName, WhitePrey) && d < noticeDistance * 3.5f) StartHunt(huntSeconds);
    }

    void OnBlood(Vector3 p, float amount)
    {
        if (kind != Kind.Hammerhead || !isActiveAndEnabled || fish == null || fish.IsDead) return;
        if (state == State.Hunt || state == State.Feed || state == State.Investigate) return;
        float range = Mathf.Lerp(bloodRange.x, bloodRange.y, Mathf.Clamp01(amount / 40f));
        if ((p - transform.position).magnitude > range || Random.value > bloodInterest) return;
        if (!Acquire()) return;
        interestPoint = p;
        Leave();
        state = State.Investigate;
        stateTimer = 24f; searchTimer = 0f; feedTarget = null;
        Take();
    }

    // ---------------------------------------------------------------- every frame

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || fish == null) return;
        if (fish.IsDead || fish.IsGrabbed) { swinging = false; return; }
        if (!Acquire()) return;

        think -= dt;
        if (think <= 0f) { think = 0.25f; Think(); }

        switch (state)
        {
            case State.Hunt: ActHunt(dt); break;
            case State.Shadow: ActShadow(dt); break;
            case State.Follow: ActFollow(dt); break;
            case State.Investigate: ActInvestigate(dt); break;
            case State.Feed: ActFeed(dt); break;
        }
        if (thrash > 0f) thrash -= dt;
    }

    void Think()
    {
        if (state == State.Hunt)
        {
            notUnderwater = stats.HeadUnderwater ? 0f : notUnderwater + 0.25f;
            float d = (player.position - transform.position).magnitude;
            if (angerTimer <= 0f || notUnderwater > 4f || d > maxChaseDistance * 1.5f) EndHunt();
            return;
        }
        switch (kind)
        {
            case Kind.Swordfish: ThinkSword(); break;
            case Kind.Hammerhead: ThinkHammer(); break;
            default: ThinkWhite(); break;
        }
    }

    // ---------------------------------------------------------------- swordfish

    void ThinkSword()
    {
        float dp = (player.position - transform.position).magnitude;
        if (Carries(Tuna) && dp < maxChaseDistance * 1.3f)
        {
            if (state != State.Follow)
            {
                Leave(); state = State.Follow; Take();
                followStrikeAt = Time.time + Random.Range(20f, 38f);
            }
            return;
        }
        if (state == State.Follow) Leave();

        schoolTimer -= 0.25f;
        if (schoolTimer <= 0f)
        {
            schoolTimer = 2f;
            var found = FindPreySchool(80f);
            if (found != null && state != State.Shadow)
            {
                Leave(); state = State.Shadow; Take();
                shadowSchool = found; passTimer = Random.Range(14f, 30f); passing = false;
            }
            else if (found == null && state == State.Shadow) Leave();
            else if (found != null) shadowSchool = found;
        }
    }

    FishSchool FindPreySchool(float range)
    {
        FishSchool best = null; float bd = range * range;
        foreach (var s in FindObjectsByType<FishSchool>(FindObjectsSortMode.None))
        {
            if (s == null || s.members.Count == 0 || s.members[0] == null) continue;
            var f = s.members[0].GetComponent<Fish>();
            if (f == null || !In(f.speciesName, SwordPrey)) continue;
            float d = (s.Center - transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = s; }
        }
        return best;
    }

    // Circles the school at a distance, matching its speed, and now and then cuts through it.
    void ActShadow(float dt)
    {
        if (shadowSchool == null || shadowSchool.members.Count == 0) { Leave(); return; }
        Vector3 c = shadowSchool.Center;
        sw.turnMultiplier = 1.2f;
        if (passing)
        {
            sw.speedOverride = farSpeed;
            sw.Drive(c);
            if ((c - transform.position).magnitude < 3.5f + shadowSchool.BallRadius * 0.4f)
            {
                shadowSchool.Startle(transform.position);
                passing = false; passTimer = Random.Range(14f, 30f);
            }
            return;
        }
        passTimer -= dt;
        if (passTimer <= 0f && (c - transform.position).magnitude < 30f) { passing = true; return; }

        orbit += dt * 0.12f;
        float r = shadowSchool.BallRadius + 6f + Length;
        Vector3 want = c + new Vector3(Mathf.Cos(orbit), Mathf.Sin(orbit * 0.7f) * 0.12f, Mathf.Sin(orbit)) * r;
        float d = (want - transform.position).magnitude;
        sw.speedOverride = Mathf.Clamp(Mathf.Max(1.2f, shadowSchool.Speed * 1.05f) + d * 0.35f, 1.2f, farSpeed * 0.8f);
        sw.Drive(want);
    }

    // Trails the diver who carries a bluefin tuna, keeping its distance, and now and then lunges.
    void ActFollow(float dt)
    {
        if (!Carries(Tuna)) { Leave(); return; }
        Vector3 away = transform.position - player.position;
        float d = away.magnitude;
        away = d > 0.01f ? away / d : transform.forward;
        orbit += dt * 0.25f;
        Vector3 spot = player.position + (away + new Vector3(Mathf.Cos(orbit), 0f, Mathf.Sin(orbit)) * 0.35f).normalized * (10f + Length);
        sw.turnMultiplier = 1.3f;
        sw.speedOverride = d > 22f ? farSpeed : (d > 12f ? 4.5f : 3f);
        sw.Drive(spot);
        if (Time.time >= followStrikeAt)
        {
            followStrikeAt = Time.time + Random.Range(20f, 38f);
            StartHunt(9f);
        }
    }

    // ---------------------------------------------------------------- hammerhead

    void ThinkHammer()
    {
        if (state == State.Investigate || state == State.Feed)
        {
            stateTimer -= 0.25f;
            if (stateTimer <= 0f) Leave();
        }
    }

    void ActInvestigate(float dt)
    {
        sw.turnMultiplier = 1.4f;
        sw.speedOverride = approachSpeed;
        float d = (interestPoint - transform.position).magnitude;
        searchTimer -= dt;
        if (d < 18f && searchTimer <= 0f)
        {
            searchTimer = 1f;
            feedTarget = FindWounded(interestPoint, 22f);
            if (feedTarget != null) { state = State.Feed; stateTimer = 25f; return; }
        }
        if (d < 12f)
        {
            // Nothing to take (yet): circle the cloud.
            orbit += dt * 0.35f;
            sw.speedOverride = Mathf.Max(2.5f, approachSpeed * 0.6f);
            sw.Drive(interestPoint + new Vector3(Mathf.Cos(orbit), 0.1f, Mathf.Sin(orbit)) * 9f);
        }
        else sw.Drive(interestPoint);
    }

    Fish FindWounded(Vector3 center, float radius)
    {
        Fish best = null; float bd = radius * radius;
        foreach (var f in FindObjectsByType<Fish>(FindObjectsSortMode.None))
        {
            if (f == null || f == fish || f.DamageTaken <= 0f) continue;
            if (f.GetComponent<Predator>() != null) continue;
            if (InBag(f)) continue;
            if (player != null && f.transform.IsChildOf(player)) continue;
            float d = (f.transform.position - center).sqrMagnitude;
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }

    void ActFeed(float dt)
    {
        if (feedTarget == null || !feedTarget.gameObject.activeInHierarchy) { Leave(); return; }
        Vector3 fp = feedTarget.transform.position;
        sw.turnMultiplier = 1.8f;
        sw.speedOverride = approachSpeed * 1.3f;
        sw.Drive(fp);
        if ((fp - Nose).magnitude > 1.2f + 0.3f * feedTarget.transform.lossyScale.x) return;

        // Fish that are still pinned by a line to the diver (or in their hands) cannot be taken: it goes for the diver instead.
        bool pinned = feedTarget.IsGrabbed || feedTarget.GetComponentInChildren<SpeargunSpear>(true) != null;
        if (pinned) { StartHunt(huntSeconds * 0.7f, true); return; }

        foreach (var dart in feedTarget.GetComponentsInChildren<ThrownSpear>(true)) dart.Unstick();
        BloodFX.Spawn(fp, transform.forward, 18f);
        Destroy(feedTarget.gameObject);
        feedTarget = null;
        thrash = 0.6f;
        bool near = stats.HeadUnderwater && (player.position - transform.position).magnitude < 25f;
        if (near && Random.value < turnOnDiverChance) StartHunt(huntSeconds * 0.7f, true);
        else Leave();
    }

    // ---------------------------------------------------------------- great white

    void ThinkWhite()
    {
        if (!stats.HeadUnderwater) return;
        float dp = (player.position - transform.position).magnitude;
        // Swimming too close to a great white gets you noticed: the nearer you are, the sooner it turns on you.
        if (dp < proximityRange)
        {
            float closeness = 1f - dp / Mathf.Max(1f, proximityRange);
            float perSecond = proximityChance * (0.3f + 2.7f * closeness * closeness);
            if (Random.value < 1f - Mathf.Exp(-perSecond * 0.25f)) { StartHunt(huntSeconds); return; }
        }
        if (dp < noticeDistance * 1.5f && Carries(WhitePrey) && Random.value < towedBaitChance * 0.25f) StartHunt(huntSeconds * 0.6f);
    }

    // ---------------------------------------------------------------- the hunt itself

    void ActHunt(float dt)
    {
        angerTimer -= dt;
        Vector3 toP = player.position - transform.position;
        float dist = toP.magnitude;
        if (dist < 0.01f) return;
        Vector3 dir = toP / dist;
        sw.turnMultiplier = turnBoost;

        if (swinging)
        {
            sw.speedOverride = chargeSpeed * 0.6f;
            sw.Drive(player.position + dir * 2f);
            UpdateSwing(dir);
            return;
        }
        if (retreatTimer > 0f)
        {
            retreatTimer -= dt;
            sw.speedOverride = farSpeed * 0.85f;
            sw.Drive(retreatPoint);
            return;
        }

        sw.speedOverride = dist > chargeDistance ? farSpeed : chargeSpeed;
        sw.Drive(player.position + dir * 1.5f);

        float reach = kind == Kind.Swordfish ? 1.7f : 0.9f;
        if (Time.time >= nextStrike && dist - 0.45f * Length < reach && Vector3.Dot(transform.forward, dir) > 0.35f) Strike(dir);
    }

    void Strike(Vector3 dir)
    {
        nextStrike = Time.time + strikeCooldown;
        if (kind == Kind.Swordfish)
        {
            swinging = true; swingT = 0f; swingHit = false;
            swingDir = Random.value < 0.5f ? -1f : 1f;
            return;
        }
        DealDamage(dir);
        thrash = 0.5f;
        BeginRetreat(dir);
    }

    // The swordfish whips its head across: the sword's tip sweeps the water in front of it.
    void UpdateSwing(Vector3 dir)
    {
        swingT += Time.deltaTime;
        if (!swingHit && swingT > 0.16f)
        {
            swingHit = true;
            Vector3 tip = transform.position + transform.forward * (0.5f * Length);
            if ((player.position - tip).magnitude < 2.6f) DealDamage(dir);
        }
        if (swingT > 0.4f) { swinging = false; BeginRetreat(dir); }
    }

    void BeginRetreat(Vector3 dir)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        if (side.sqrMagnitude < 0.001f) side = transform.right;
        side = side.normalized * (Random.value < 0.5f ? -1f : 1f);
        retreatPoint = transform.position + (transform.forward * 0.6f + side * 0.8f + Vector3.up * Random.Range(-0.2f, 0.2f)).normalized * Random.Range(10f, 16f);
        retreatTimer = Random.Range(1.6f, 2.6f);
    }

    void DealDamage(Vector3 dir)
    {
        float dmg = Random.Range(damage.x, damage.y);
        stats.Hurt(dmg, false, fish != null ? fish.speciesName : null);
        BloodFX.Spawn(player.position + dir * 0.2f, dir, dmg);
    }

    // ---------------------------------------------------------------- animation: the sword swing and the head thrash after a bite

    void LateUpdate()
    {
        if (bodyT == null) return;
        float yaw = 0f;
        if (swinging)
        {
            float t = Mathf.Clamp01(swingT / 0.4f);
            yaw = Mathf.Lerp(-38f, 38f, t * t * (3f - 2f * t)) * swingDir;
        }
        else if (thrash > 0f) yaw = Mathf.Sin(Time.time * 38f) * 24f * Mathf.Clamp01(thrash / 0.5f);
        if (yaw != 0f || appliedYaw)
        {
            bodyT.localRotation = bodyBase * Quaternion.Euler(0f, yaw, 0f);
            appliedYaw = yaw != 0f;
        }
    }
}
