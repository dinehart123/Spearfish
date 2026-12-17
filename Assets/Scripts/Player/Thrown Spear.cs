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
    float hover = -1f;   // darts stop this far above the ground (1 to 2 m) instead of sinking into it
    bool stuck;   // a dart that stayed in a fish that survived: it rides along on the fish
    const float Drag = 0.6f, Sink = 2f, Radius = 0.04f, SettleSpeed = 0.5f;

    /// <summary>Already stopped (e.g. a line spear whose line snapped): it just sinks and waits to be picked up.</summary>
    public void Drop(Kind k, Transform player)
    {
        kind = k; this.player = player; tip = transform; born = Time.time; Stopped = true;
    }

    public void Launch(Vector3 velocity, float damage, Transform player, Transform tip)
    {
        this.velocity = velocity; this.damage = damage; this.player = player; launchSpeed = velocity.magnitude;
        this.tip = tip != null ? tip : (kind == Kind.Dart ? MakeTip() : transform);
        born = Time.time;
    }

    // A dart has no tip object of its own: put one at the front of its model, so it hits (and sticks) with the point, not the middle.
    Transform MakeTip()
    {
        float front = 0f;
        Vector3 fwd = transform.forward;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var b = r.bounds;
            float half = Mathf.Abs(fwd.x) * b.extents.x + Mathf.Abs(fwd.y) * b.extents.y + Mathf.Abs(fwd.z) * b.extents.z;
            front = Mathf.Max(front, Vector3.Dot(b.center - transform.position, fwd) + half);
        }
        var t = new GameObject("Tip").transform;
        t.SetParent(transform, false);
        t.position = transform.position + fwd * Mathf.Clamp(front, 0f, 1.5f);
        return t;
    }

    /// <summary>Pulls a stuck dart out of its fish (the fish was caught): it just lies there until you pick it up.</summary>
    public void Unstick()
    {
        if (!stuck) return;
        stuck = false;
        transform.SetParent(null, true);
        born = Time.time;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (stuck) { if (transform.parent == null) stuck = false; else return; }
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
                        transform.position += step / len * Impale.Depth(f, tip.position, step / len, kind == Kind.Dart);
                        if (f.Grab(transform)) Fish = f;
                    }
                    else if (kind == Kind.Dart)
                    {
                        // The fish lives: the dart stays in it, part way in, and goes where the fish goes.
                        transform.position += step / len * Impale.Depth(f, tip.position, step / len, true);
                        transform.SetParent(f.transform, true);
                        stuck = true;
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
        if (kind == Kind.Dart && hover < 0f) hover = Random.Range(1f, 2f);
        float rest = kind == Kind.Dart ? hover : 0f;
        if (!Cast(transform.position, Vector3.down, down.magnitude + 0.05f + rest, out _)) transform.position += down;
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
    // visual: measure the fish by what you see (its meshes) and not by its collider, which can be bigger (sunfish), and go a bit deeper.
    public static float Depth(Fish f, Vector3 tip, Vector3 dir, bool visual = false)
    {
        float length = f.transform.lossyScale.x;
        if (length > 2f)
        {
            // Big fish (sharks, swordfish): the short caps below are only a hand deep, so on a 5 m shark the point would stay on the skin.
            // Go in by a share of the body length, but never much past the middle.
            Vector3 cc = f.transform.position; float rr = 0.1f;
            var bc = f.GetComponentInChildren<Collider>();
            if (bc != null) { cc = bc.bounds.center; rr = Mathf.Min(bc.bounds.extents.x, Mathf.Min(bc.bounds.extents.y, bc.bounds.extents.z)); }
            float toMid = Vector3.Dot(cc - tip, dir);
            return Mathf.Clamp(Mathf.Min(0.6f + 0.2f * length, toMid + rr), 0.4f, 4f);
        }
        Vector3 c = f.transform.position; float r = 0.1f;
        var col = f.GetComponentInChildren<Collider>();
        if (col != null) { c = col.bounds.center; r = Mathf.Min(col.bounds.extents.x, Mathf.Min(col.bounds.extents.y, col.bounds.extents.z)); }
        if (visual)
        {
            bool any = false; Bounds vb = default;
            foreach (var rend in f.GetComponentsInChildren<Renderer>())
            {
                if (rend is ParticleSystemRenderer || rend is TrailRenderer || rend is LineRenderer) continue;
                if (!any) { vb = rend.bounds; any = true; } else vb.Encapsulate(rend.bounds);
            }
            if (any) { c = vb.center; r = Mathf.Min(vb.extents.x, Mathf.Min(vb.extents.y, vb.extents.z)); }
            return Mathf.Clamp(Vector3.Dot(c - tip, dir) + Mathf.Max(0.05f, r) * 2f + 0.14f, 0.25f, 0.9f);
        }
        // Well past the centre: the fish's thickness plus 8 cm (at least 20 cm in total, at most 80 cm).
        return Mathf.Clamp(Vector3.Dot(c - tip, dir) + Mathf.Max(0.05f, r) * 2f + 0.08f, 0.2f, 0.8f);
    }
}
