using UnityEngine;

/// <summary>
/// The line spear shot from the speargun, tied to the gun by a shooting line.
///  - It flies, slows down in the water and drops a little. The line pays out behind it up to its full length.
///  - It stops in the first thing it hits, or hangs at the end of the line.
///  - A fish the shot kills stays on it: hold the reel key to wind it back in.
///  - A fish that survives is hooked and fights: it swims away in runs, pulls line out and gets tired. Reeling while it
///    pulls hard raises the tension; too much tension for too long snaps the line (the fish gets away and the spear is
///    lost where it falls; you can pick it up again). Reel while it rests, ease off while it runs.
/// WeaponAttacks sets Reeling each frame and gets told when the spear is back (SpearReturned) or the line snaps (LineSnapped).
/// </summary>
public class SpeargunSpear : MonoBehaviour
{
    public enum State { Flying, Stopped, Fighting }
    public State Current { get; private set; } = State.Flying;
    public Fish Fish { get; private set; }
    /// <summary>Set by the player each frame: true while the reel key is held.</summary>
    public bool Reeling { get; set; }
    /// <summary>Skills make the line stronger (1 = normal).</summary>
    public float lineStrength = 1f;
    /// <summary>A hooked fish runs this fast (1 = full speed) while you are not reeling, so the line pays out slower.</summary>
    public float payoutSpeed = 0.6f;
    /// <summary>0..1 (1 = about to snap).</summary>
    public float Tension01 { get; private set; }
    public float LineOut => line;
    public float MaxLine => maxLine;
    public float FishStamina => stamina;
    public bool FishRunning => running;

    WeaponAttacks owner;
    Transform player;
    Vector3 velocity;
    float maxLine, line, reelSpeed, damage, launchSpeed;
    /// <summary>Damage fall-off: hits do (speed left / launch speed) of the damage, never less than this share.</summary>
    public float minFalloff = 0.35f;
    LineRenderer lr;

    // Fight
    float stamina = 1f, strength = 1f, phaseEnd, overload;
    bool running;
    Vector3 wander;

    const float Drag = 0.9f, Sink = 1.5f, Radius = 0.03f;
    const float FishSpeed = 2.4f;        // m/s a fresh fish swims at full run
    const float ReelForce = 0.9f;        // tension added by reeling against a pulling fish
    const float BreakForce = 3.2f;       // tension at which the line breaks (after SnapTime)
    const float SnapTime = 0.6f;

    public void Launch(WeaponAttacks owner, Vector3 velocity, float maxLine, float reelSpeed, float damage, Transform player)
    {
        this.owner = owner; this.velocity = velocity; this.maxLine = maxLine; this.reelSpeed = reelSpeed;
        this.damage = damage; this.player = player; launchSpeed = velocity.magnitude;
        line = 0f;
        lr = gameObject.AddComponent<LineRenderer>();
        lr.positionCount = 12;
        lr.widthMultiplier = 0.006f;
        lr.numCapVertices = 2;
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        lr.material = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
        lr.material.color = new Color(0.08f, 0.09f, 0.1f);
        if (lr.material.HasProperty("_BaseColor")) lr.material.SetColor("_BaseColor", new Color(0.08f, 0.09f, 0.1f));
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Vector3 Anchor => owner != null ? owner.LineAnchor() : (player != null ? player.position : transform.position);

    void Update()
    {
        float dt = Time.deltaTime;
        Vector3 a = Anchor;
        switch (Current)
        {
            case State.Flying: Fly(dt, a); break;
            case State.Stopped: Wind(dt, a); break;
            case State.Fighting: Fight(dt, a); break;
        }
        DrawLine(a);
    }

    void Fly(float dt, Vector3 a)
    {
        velocity *= Mathf.Exp(-Drag * dt);
        velocity += Vector3.down * Sink * dt;
        Vector3 step = velocity * dt;
        float len = step.magnitude;
        if (len > 1e-5f && Cast(transform.position, step / len, len, out RaycastHit hit))
        {
            transform.position += step / len * hit.distance;
            var f = hit.collider.GetComponentInParent<Fish>();
            if (f != null && !f.IsGrabbed && f.IsAlive)
            {
                float fall = launchSpeed > 0.01f ? Mathf.Clamp(velocity.magnitude / launchSpeed, minFalloff, 1f) : 1f;   // slower = softer hit
                bool killed = f.Hit(damage * fall, hit.point, step / len);
                BloodFX.Spawn(hit.point, step / len, damage * fall, f.transform);
                transform.position += step / len * Impale.Depth(f, transform.position, step / len);   // on through the fish
                if (f.Grab(transform))
                {
                    Fish = f;
                    if (!killed) StartFight(f);
                }
            }
            line = Mathf.Max(line, (transform.position - a).magnitude);
            if (Current == State.Flying) Current = State.Stopped;
            return;
        }
        transform.position += step;
        if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.FromToRotation(transform.forward, velocity.normalized) * transform.rotation;
        float d = (transform.position - a).magnitude;
        line = Mathf.Max(line, d);
        if (d >= maxLine) { transform.position = a + (transform.position - a).normalized * maxLine; line = maxLine; Current = State.Stopped; }
        else if (velocity.magnitude < 1.2f) Current = State.Stopped;
    }

    // Nothing alive on the end: hold the reel key and it comes straight back.
    void Wind(float dt, Vector3 a)
    {
        Tension01 = Reeling ? 0.15f : 0f;
        if (!Reeling) return;
        line -= reelSpeed * 1.4f * dt;
        Vector3 d = transform.position - a;
        if (d.magnitude > line) transform.position = a + d.normalized * Mathf.Max(0f, line);
        if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d.normalized);
        if (line <= 0.7f) Return();
    }

    void StartFight(Fish f)
    {
        Current = State.Fighting;
        stamina = 1f;
        strength = Mathf.Clamp(f.maxHealth / 20f, 0.6f, 4f);    // bigger fish pull harder
        running = true; phaseEnd = Time.time + Random.Range(1.2f, 2.5f);
        wander = Random.onUnitSphere; wander.y *= 0.3f;
    }

    void Fight(float dt, Vector3 a)
    {
        if (Fish == null) { Current = State.Stopped; return; }

        // Runs and rests.
        if (Time.time > phaseEnd)
        {
            running = !running;
            phaseEnd = Time.time + (running ? Random.Range(1.5f, 3.5f) * Mathf.Lerp(0.5f, 1f, stamina) : Random.Range(1.0f, 2.5f));
            if (running) { wander = Random.onUnitSphere; wander.y *= 0.3f; }
        }
        float pull = (running ? 1f : 0.2f) * Mathf.Lerp(0.15f, 1f, stamina);

        // The fish swims away from you, wandering.
        Vector3 away = transform.position - a;
        Vector3 dir = (away.normalized * 0.8f + wander * 0.6f).normalized;
        Vector3 p = transform.position + dir * FishSpeed * (Reeling ? 1f : Mathf.Clamp(payoutSpeed, 0.1f, 1f)) * pull * Mathf.Lerp(0.7f, 1.2f, strength / 4f) * dt;

        // Keep it off the sea floor.
        var t = FishSwimmer.TerrainRef;
        if (t != null) { float floor = t.SampleHeight(p) + t.transform.position.y + 0.3f; if (p.y < floor) p.y = floor; }

        float d = (p - a).magnitude;
        bool taut = d >= line - 0.05f;
        float force = 0f;
        if (Reeling)
        {
            line = Mathf.Max(0f, line - reelSpeed * Mathf.Lerp(0.35f, 1f, 1f - pull) * dt);   // a pulling fish is hard to reel
            force = (taut ? strength * pull : 0f) + ReelForce * (taut ? 1f : 0.3f);
        }
        else if (taut)
        {
            // Not reeling: the line runs out with the fish (the reel's drag), until it is all out.
            if (line < maxLine) { line = Mathf.Min(maxLine, d); force = strength * pull * 0.45f; }
            else force = strength * pull * 1.15f;   // no line left: the fish pulls against the gun
        }
        if (d > line) p = a + (p - a).normalized * line;
        transform.position = p;
        transform.rotation = Quaternion.LookRotation((p - a).sqrMagnitude > 1e-6f ? (p - a).normalized : transform.forward);

        Tension01 = Mathf.MoveTowards(Tension01, Mathf.Clamp01(force / (BreakForce * Mathf.Max(0.1f, lineStrength))), dt * 3f);
        if (Tension01 >= 0.999f) overload += dt; else overload = Mathf.Max(0f, overload - dt);
        if (overload > SnapTime) { Snap(); return; }

        // Tiring.
        stamina = Mathf.Clamp(stamina - (running ? 0.07f : -0.02f) * dt * (taut ? 1.6f : 1f) - (Reeling && taut ? 0.03f * dt : 0f), 0.05f, 1f);

        if (line <= 0.7f) Return();
    }

    void Return()
    {
        owner?.SpearReturned(this, Fish);
        Destroy(gameObject);
    }

    void Snap()
    {
        var f = Fish; Fish = null;
        if (f != null) f.Release();          // it gets away (hurt)
        if (lr != null) { if (lr.material != null) Destroy(lr.material); Destroy(lr); }
        lr = null;
        owner?.LineSnapped(this);
        // The spear is lost where it is: it sinks and can be picked up again.
        var loose = gameObject.AddComponent<ThrownSpear>();
        loose.Drop(ThrownSpear.Kind.LineSpear, player);
        owner?.AddLoose(loose);
        Destroy(this);
    }

    void DrawLine(Vector3 a)
    {
        if (lr == null) return;
        Vector3 b = transform.position;
        float d = (b - a).magnitude;
        float sag = Mathf.Clamp(line - d, 0f, 2f) * 0.5f;
        for (int i = 0; i < lr.positionCount; i++)
        {
            float u = i / (lr.positionCount - 1f);
            lr.SetPosition(i, Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u)));
        }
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

    void OnDestroy()
    {
        if (lr != null && lr.material != null) Destroy(lr.material);
    }
}
