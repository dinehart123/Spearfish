using UnityEngine;

/// <summary>
/// Your catch and your gear weigh you down. The weight you carry (FishBag fish + PlayerGear gear) is compared with your carry capacity
/// (PlayerStats: the FishBag's Carry Capacity plus belts and upgrades):
///   - you swim slower,
///   - swimming up gets harder,
///   - you slowly sink when you aren't swimming up.
/// The penalties grow smoothly up to your capacity, and much faster beyond it.
/// OxygenUse is ready for the oxygen system: multiply air use by it.
/// Added to the player automatically by the FishBag; add it yourself to change these settings.
/// </summary>
public class CarryWeight : MonoBehaviour
{
    [Header("At full capacity")]
    [Tooltip("How much slower you swim with a full load (0.35 = 35% slower)")]
    [Range(0f, 0.9f)] public float slowdown = 0.35f;
    [Tooltip("How much slower you swim upward with a full load")]
    [Range(0f, 0.9f)] public float ascentSlowdown = 0.6f;
    [Tooltip("How fast you sink with a full load when you aren't swimming up (m/s)")]
    public float sinkSpeed = 0.6f;

    [Header("At double capacity (over the limit)")]
    [Range(0f, 0.95f)] public float overloadSlowdown = 0.7f;
    [Range(0f, 0.95f)] public float overloadAscentSlowdown = 0.9f;
    public float overloadSinkSpeed = 1.8f;

    [Header("Oxygen (for later)")]
    [Tooltip("Extra air used with a full load (0.5 = 50% more)")]
    public float extraOxygenAtCapacity = 0.5f;

    /// <summary>Carried weight as a share of capacity (1 = full, above 1 = over the limit).</summary>
    public float Load { get; private set; }
    /// <summary>Multiply oxygen use by this.</summary>
    public float OxygenUse => 1f + extraOxygenAtCapacity * Load;

    FishBag bag;
    PlayerMovement movement;
    PlayerStats stats;

    void Awake()
    {
        bag = GetComponent<FishBag>();
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (bag == null || movement == null) return;
        // Fish and gear together, against what you can carry (belts and the skill tree raise it).
        if (stats == null) stats = GetComponent<PlayerStats>();
        float carried = stats != null ? stats.TotalKg : bag.CarriedKg;
        float capacity = stats != null ? stats.CarryCapacity : bag.carryCapacity;
        Load = capacity > 0.01f ? carried / capacity : 0f;

        float upTo = Mathf.Clamp01(Load);          // 0..1 while under capacity
        float over = Mathf.Clamp01(Load - 1f);     // 0..1 from full to double capacity

        float speed = Mathf.Lerp(slowdown * Mathf.Pow(upTo, 1.2f), overloadSlowdown, over);
        float ascent = Mathf.Lerp(ascentSlowdown * upTo, overloadAscentSlowdown, over);
        float sink = Mathf.Lerp(sinkSpeed * Mathf.Pow(upTo, 1.5f), overloadSinkSpeed, over);

        movement.loadSpeedMultiplier = 1f - speed;
        movement.loadAscentMultiplier = 1f - ascent;
        movement.loadSinkSpeed = sink;
    }

    void OnDisable()
    {
        if (movement == null) return;
        movement.loadSpeedMultiplier = 1f;
        movement.loadAscentMultiplier = 1f;
        movement.loadSinkSpeed = 0f;
    }
}
