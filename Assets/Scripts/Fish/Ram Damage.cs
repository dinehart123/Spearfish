using UnityEngine;

/// <summary>
/// A fast fish that hurts the diver it swims into (the bluefin tuna). The faster it goes the harder it hits.
/// Put it next to a FishSwimmer. Damage goes to PlayerStats.Hurt and a little blood spills.
/// </summary>
[RequireComponent(typeof(FishSwimmer))]
public class RamDamage : MonoBehaviour
{
    [Tooltip("Slower than this (m/s) and the fish does no harm")] public float minSpeed = 5f;
    [Tooltip("At this speed (m/s) it does the most damage")] public float maxSpeed = 14f;
    [Tooltip("Damage at the slowest and at the fastest speed")] public Vector2 damage = new Vector2(18f, 45f);
    [Tooltip("Seconds between hits")] public float cooldown = 2.5f;
    [Tooltip("How close (m) its body must pass to the diver, on top of the diver's own size")] public float reach = 0.6f;

    FishSwimmer sw;
    Fish fish;
    PlayerStats stats;
    float next;

    void Awake() { sw = GetComponent<FishSwimmer>(); fish = GetComponent<Fish>(); }

    void Update()
    {
        if (fish != null && (fish.IsDead || fish.IsGrabbed)) return;
        if (sw.Speed < minSpeed || Time.time < next) return;
        if (stats == null) { stats = PlayerStats.Instance; if (stats == null) return; }

        // Closest point of the fish's body line to the diver.
        float len = Mathf.Max(0.5f, transform.lossyScale.x);
        Vector3 a = transform.position - transform.forward * (0.4f * len), b = transform.position + transform.forward * (0.4f * len);
        Vector3 ab = b - a;
        Vector3 p = stats.transform.position;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        Vector3 closest = a + ab * t;
        float limit = reach + 0.08f * len;
        if ((p - closest).sqrMagnitude > limit * limit) return;

        float dmg = Mathf.Lerp(damage.x, damage.y, Mathf.InverseLerp(minSpeed, Mathf.Max(minSpeed + 0.1f, maxSpeed), sw.Speed));
        next = Time.time + cooldown;
        stats.Hurt(dmg, false, fish != null ? fish.speciesName : null);
        BloodFX.Spawn(p, transform.forward, dmg * 0.6f);
    }
}
