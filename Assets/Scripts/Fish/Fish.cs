using System;
using UnityEngine;

/// <summary>
/// Gameplay side of a fish: health, being hit by a spear, being grabbed and released. It does not move the fish
/// (FishSwimmer does that). Everything a spear or a grabbing hand needs is here, so spearfishing can be added later
/// without touching the AI:
///
///   var fish = hit.collider.GetComponentInParent&lt;Fish&gt;();
///   fish.Hit(damage, hit.point, spearDirection);   // hurts and startles it, kills it at 0 health
///   fish.Grab(handOrSpearTransform);               // parents it to the holder, swimming AI switches off
///   fish.Release();                                // lets go; a living fish swims off, a dead one sinks
/// </summary>
[DisallowMultipleComponent]
public class Fish : MonoBehaviour
{
    public string speciesName = "Largemouth Bass";

    [Header("Health")]
    public float maxHealth = 20f;
    [Tooltip("If true, a fish that is grabbed while alive is not killed. Turn off to kill on grab.")]
    public bool survivesGrab = true;

    [Header("Struggling while held")]
    public float struggleAngle = 35f;
    public float struggleSpeed = 18f;

    [Header("Dead fish")]
    public float deadSinkSpeed = 0.35f;
    public float deadRollDegrees = 180f;

    [Header("Swim shader")]
    [Tooltip("Which end of the mesh's X axis is the head (+1 or -1). The Flip menu changes this.")]
    public float swimHeadSign = 1f;
    [Tooltip("Length of one body wave, in body lengths. Smaller = more S-curves along the body.")]
    public float swimWaveLength = 0.9f;
    public enum SwimStyle { Classic, Curled }
    [Tooltip("Manta wings only. Classic = the flat flap. Curled = wingtips droop and curl inward as they flap.")]
    public SwimStyle swimStyle = SwimStyle.Classic;
    [Tooltip("Manta wings only. How much further the wings travel down than up. 0 = even, 0.5 = 50% further down.")]
    [Range(0f, 1.5f)] public float downstrokeBoost = 0.15f;

    [Tooltip("The visual child that wiggles. Found automatically (first child) if left empty.")]
    public Transform body;

    public float Health { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsAlive => !IsDead;
    public bool IsGrabbed => Holder != null;
    public Transform Holder { get; private set; }
    public FishSwimmer Swimmer { get; private set; }

    // Hooks for later systems (inventory, sound, blood, score...)
    public event Action<Fish, float> Damaged;
    public event Action<Fish> Killed;
    public event Action<Fish> Grabbed;
    public event Action<Fish> Released;

    Renderer[] renderers;
    MaterialPropertyBlock block;
    static readonly int ExtraId = Shader.PropertyToID("_SwimExtra");
    static readonly int SwimId = Shader.PropertyToID("_SwimParams");

    /// <summary>True if the fish's material uses the Fish Swim shader (body bends on the GPU).</summary>
    public bool ShaderSwim { get; private set; }

    /// <summary>Feeds the swim shader. phase in radians, amplitude in body lengths (0 = straight).</summary>
    public void SetSwim(float phase, float amplitude)
    {
        if (!ShaderSwim) return;
        block.SetVector(SwimId, new Vector4(phase, amplitude, swimHeadSign, swimWaveLength));
        block.SetVector(ExtraId, new Vector4((float)swimStyle, downstrokeBoost, 0f, 0f));
        for (int i = 0; i < renderers.Length; i++) renderers[i].SetPropertyBlock(block);
    }

    Transform originalParent;
    Quaternion bodyBaseRot = Quaternion.identity;
    float struggleTime;
    float roll;

    void Awake()
    {
        Health = maxHealth;
        Swimmer = GetComponent<FishSwimmer>();
        if (body == null && transform.childCount > 0) body = transform.GetChild(0);
        if (body != null) bodyBaseRot = body.localRotation;
        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        // Uses one of our fish swim shaders (Fish Swim / Fish Flap / Fish Scull)? Checked by the shader's name: the swim values are
        // set per fish from code and are no longer listed in the shaders' properties, so HasProperty can't be used.
        var sm = renderers.Length > 0 ? renderers[0].sharedMaterial : null;
        ShaderSwim = sm != null && sm.shader != null && sm.shader.name.StartsWith("Spearfish/Fish");
    }

    /// <summary>Damage the fish. Returns true if this hit killed it.</summary>
    public bool Hit(float damage, Vector3 point, Vector3 direction)
    {
        if (IsDead) return false;
        Health -= damage;
        Damaged?.Invoke(this, damage);
        if (Swimmer != null && !IsGrabbed) Swimmer.Startle(point);
        if (Health <= 0f) { Kill(); return true; }
        return false;
    }

    public void Kill()
    {
        if (IsDead) return;
        IsDead = true;
        Health = 0f;
        if (Swimmer != null) Swimmer.enabled = false;
        Killed?.Invoke(this);
    }

    /// <summary>Attach the fish to a holder (hand, spear tip...). Returns false if it is already held.</summary>
    public bool Grab(Transform holder, bool parentToHolder = true)
    {
        if (holder == null || IsGrabbed) return false;
        Holder = holder;
        originalParent = transform.parent;
        if (parentToHolder) transform.SetParent(holder, true);
        if (Swimmer != null) Swimmer.enabled = false;
        if (!survivesGrab) Kill();
        Grabbed?.Invoke(this);
        return true;
    }

    public void Release()
    {
        if (!IsGrabbed) return;
        Holder = null;
        transform.SetParent(originalParent, true);
        if (body != null) body.localRotation = bodyBaseRot;
        if (IsAlive && Swimmer != null)
        {
            Swimmer.enabled = true;
            Swimmer.Startle(transform.position - transform.forward * 2f);
        }
        Released?.Invoke(this);
    }

    void Update()
    {
        if (body == null) return;

        if (IsGrabbed)
        {
            if (IsAlive && ShaderSwim)
            {
                struggleTime += Time.deltaTime * struggleSpeed;
                SetSwim(struggleTime, 0.14f);
            }
            else if (IsAlive)
            {
                struggleTime += Time.deltaTime * struggleSpeed;
                body.localRotation = bodyBaseRot * Quaternion.Euler(0f, Mathf.Sin(struggleTime) * struggleAngle, 0f);
            }
            return;
        }

        if (IsDead)
        {
            // Drift down belly-up until it reaches the floor.
            SetSwim(0f, 0f);
            roll = Mathf.MoveTowards(roll, deadRollDegrees, 240f * Time.deltaTime);
            body.localRotation = bodyBaseRot * Quaternion.Euler(0f, 0f, roll);
            var t = FishSwimmer.TerrainRef;
            Vector3 p = transform.position;
            float floor = t != null ? t.SampleHeight(p) + t.transform.position.y + 0.1f : float.NegativeInfinity;
            if (p.y > floor)
            {
                p.y = Mathf.Max(floor, p.y - deadSinkSpeed * Time.deltaTime);
                transform.position = p;
            }
        }
    }
}
