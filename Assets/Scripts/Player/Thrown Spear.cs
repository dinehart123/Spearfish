using UnityEngine;

/// <summary>
/// A spear thrown by hand. It flies, slows down in the water and drops a little, and stops in the first thing it hits.
/// A fish it kills stays on it. Once stopped it sinks slowly to the bottom and waits there; swim up to it to take it back
/// (WeaponAttacks does the picking up).
/// </summary>
public class ThrownSpear : MonoBehaviour
{
    /// <summary>What it is, for picking it up: a thrown hand spear, a harpoon dart, or a line spear lost when the line snapped.</summary>
    public enum Kind { Spear, Dart, LineSpear }
    public Kind kind = Kind.Spear;
    public Fish Fish { get; private set; }
    public bool Stopped { get; private set; }
    public float Age => Time.time - born;

    Vector3 velocity;
    float damage, born, launchSpeed;
    /// <summary>Damage fall-off: hits do (speed left / launch speed) of the damage, never less than this share.</summary>
    public float minFalloff = 0.35f;
    Transform player, tip;
    const float Drag = 0.6f, Sink = 2f, Radius = 0.04f, SettleSpeed = 0.5f;

    /// <summary>Already stopped (e.g. a line spear whose line snapped): it just sinks and waits to be picked up.</summary>
    public void Drop(Kind k, Transform player)
    {
        kind = k; this.player = player; tip = transform; born = Time.time; Stopped = true;
    }

    public void Launch(Vector3 velocity, float damage, Transform player, Transform tip)
    {
        this.velocity = velocity; this.damage = damage; this.player = player; launchSpeed = velocity.magnitude;
        this.tip = tip != null ? tip : transform;
        born = Time.time;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!Stopped)
        {
            velocity *= Mathf.Exp(-Drag * dt);
            velocity += Vector3.down * Sink * dt;
            Vector3 step = velocity * dt;
            float len = step.magnitude;
            if (len > 1e-5f && Cast(tip.position, step / len, len, out RaycastHit hit))
            {
                transform.position += step / len * hit.distance;
                var f = hit.collider.GetComponentInParent<Fish>();
                if (f != null && !f.IsGrabbed && f.IsAlive)
                {
                    float fall = launchSpeed > 0.01f ? Mathf.Clamp(velocity.magnitude / launchSpeed, minFalloff, 1f) : 1f;   // slower = softer hit
                    bool killed = f.Hit(damage * fall, hit.point, step / len);
                    BloodFX.Spawn(hit.point, step / len, damage * fall, f.transform);
                    if (killed)
                    {
                        // Drive the spear on through the fish, so the tip comes out past its middle, then it stays on.
                        transform.position += step / len * Impale.Depth(f, tip.position, step / len);
                        if (f.Grab(transform)) Fish = f;
                    }
                }
                Stopped = true;
                return;
            }
            transform.position += step;
            if (velocity.sqrMagnitude > 0.04f)
                transform.rotation = Quaternion.FromToRotation(transform.forward, velocity.normalized) * transform.rotation;
            if (velocity.magnitude < 1f) Stopped = true;
            return;
        }

        // Stopped: settle slowly to the bottom (unless it is resting on something already).
        Vector3 down = Vector3.down * SettleSpeed * dt;
        if (!Cast(transform.position, Vector3.down, down.magnitude + 0.05f, out _)) transform.position += down;
    }

    bool Cast(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
    {
        best = default; bool found = false; best.distance = float.MaxValue;
        foreach (var h in Physics.SphereCastAll(from, Radius, dir, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (player != null && h.collider.transform.IsChildOf(player)) continue;
            if (h.distance < best.distance) { best = h; found = true; }
        }
        return found;
    }
}

/// <summary>How far a spear tip should continue into a fish so it ends up through the fish's middle.</summary>
public static class Impale
{
    public static float Depth(Fish f, Vector3 tip, Vector3 dir)
    {
        Vector3 c = f.transform.position; float r = 0.1f;
        var col = f.GetComponentInChildren<Collider>();
        if (col != null) { c = col.bounds.center; r = Mathf.Min(col.bounds.extents.x, Mathf.Min(col.bounds.extents.y, col.bounds.extents.z)); }
        // Well past the centre: the fish's thickness plus 8 cm (at least 20 cm in total, at most 80 cm).
        return Mathf.Clamp(Vector3.Dot(c - tip, dir) + Mathf.Max(0.05f, r) * 2f + 0.08f, 0.2f, 0.8f);
    }
}
