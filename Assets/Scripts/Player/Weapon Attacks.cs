using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Attacks for whatever the WeaponHolder has equipped. Left click = light attack, right click = heavy attack.
///   Hands    : punch / two-handed grab (a grabbed fish is held; left click keeps it, right click lets it go)
///   Knife    : slice / stab
///   Spear    : poke / charged jab (hold right to pull back, release to strike: longer charge = faster, harder;
///              a jab that kills a fish keeps it on the spear tip);
///              both buttons together = charged throw (hold to wind up, release to throw; swim to the spear to take it back)
///   Speargun : poke / aim (hold right to aim down the barrel; left click while aiming shoots). Two kinds of ammo, [Q] to switch:
///              line spear (on a shooting line: [R] load, shoot, hold [R] to reel; a hooked fish fights — watch the tension)
///              harpoon darts (fast, no line, do not come back: [E] to pick them up again). [R] loads either.
///              (old note: the spear flies,
///              a hit fish stays on it, the line reels it back in)
/// Each attack is a short animation (keyframes in camera space added on top of the held pose) with a hit window.
/// By default you can only attack in the water.
/// </summary>
[DefaultExecutionOrder(-10)]   // after the WeaponHolder has posed the weapon (Update), before the body reaches for it (LateUpdate)
public class WeaponAttacks : MonoBehaviour
{
    public WeaponHolder holder;
    public DiverBody body;
    public FishBag bag;
    [Tooltip("Allow attacking while on land / on the boat.")]
    public bool attackOnLand = false;

    [Header("Bare hands")]
    [Tooltip("Where the right fist rests when it comes up to attack (camera space).")]
    public Vector3 handsRest = new Vector3(0.16f, -0.10f, 0.26f);
    public float punchDamage = 5f;

    [Header("Damage")]
    public float sliceDamage = 8f;
    public float stabDamage = 20f;
    public float pokeDamage = 7f;
    public float jabDamage = 20f;
    public float gunPokeDamage = 4f;
    public float shotDamage = 25f;

    [Header("Spear jab")]
    [Tooltip("Seconds of holding right click to reach a full charge.")]
    public float jabChargeTime = 1.0f;
    [Tooltip("Damage multiplier at no charge and at full charge.")]
    public Vector2 jabDamageScale = new Vector2(0.5f, 1.6f);
    [Tooltip("How far (meters) the spear slides forward through the hand at a full-charge jab. Raise it with skill upgrades.")]
    public float jabReach = 0.9f;
    [Tooltip("Multiplier for the jab's reach (for the skill tree: 1 = base, 1.25 = +25% range...).")]
    public float jabRangeMultiplier = 1f;
    [Tooltip("The spear's pokes and jabs also hit fish up to this far (meters) past the visible tip, without the animation reaching further.")]
    public float spearHitReach = 0.6f;

    [Header("Spear throw (left + right click together)")]
    [Tooltip("Seconds of holding both buttons to reach a full charge.")]
    public float throwChargeTime = 1.2f;
    [Tooltip("Throw speed (m/s) at no charge and at full charge.")]
    public Vector2 throwSpeed = new Vector2(9f, 26f);
    [Tooltip("Damage at no charge and at full charge.")]
    public Vector2 throwDamage = new Vector2(10f, 45f);
    [Tooltip("How close (meters) you must be to any part of a thrown spear to pick it up with E.")]
    public float pickupRange = 2.5f;
    [Tooltip("Harpoon darts can be picked up from this many times the pickup range (they hang above the sea floor)")]
    public float dartPickupRangeMult = 2f;
    [Tooltip("Also take the spear back automatically when you swim right up to it (no E needed).")]
    public bool autoPickup = false;
    [Tooltip("Show '[E] Pick up spear' on screen when you are close enough.")]
    public bool showPickupPrompt = true;
    [Tooltip("A thrown spear comes back to your hand by itself after this many seconds (in case it is lost).")]
    public float spearReturnTime = 60f;
    [Tooltip("Seconds the two buttons may be apart and still count as pressed together.")]
    public float bothButtonsWindow = 0.12f;

    [Header("Lunge (water only)")]
    [Tooltip("How far (meters) a knife stab carries you forward.")]
    public float stabLunge = 0.35f;
    [Tooltip("How far (meters) a full-charge spear jab carries you forward.")]
    public float jabLunge = 0.45f;

    [Header("Damage fall-off (thrown spear, darts, line spear)")]
    [Tooltip("Projectiles slow down in the water and hit softer: damage is scaled by how much of their launch speed is left, but never below this share.")]
    [Range(0f, 1f)] public float minFalloff = 0.35f;

    [Header("Speargun ammo")]
    [Tooltip("Harpoon darts you start with (they don't come back; pick them up again with E).")]
    public int startDarts = 10;
    [Tooltip("Seconds it takes to load the speargun.")]
    public float loadTime = 1.1f;
    [Tooltip("Length of the shooting line on the line spear (meters).")]
    public float shootingLine = 12f;
    [Tooltip("How fast you reel in (m/s) when nothing is pulling.")]
    public float reelRate = 1.8f;
    public float dartSpeed = 34f;
    public float dartDamage = 35f;

    [Header("Speargun")]
    [Tooltip("Where the grip sits while aiming (camera space): the barrel lines up just under the centre of your view.")]
    public Vector3 aimPosition = new Vector3(0.0f, -0.165f, 0.22f);
    public Vector3 aimRotation = new Vector3(-0.7f, 0f, 0f);
    [Tooltip("Camera field of view while aiming, as a share of the normal one (1 = no zoom, like real eyes; lower = zoom in).")]
    [Range(0.3f, 1f)] public float aimZoom = 1f;
    public float aimTime = 0.15f;
    [Tooltip("Mouse look sensitivity while aiming, as a share of the normal one (0 = the view is locked while aiming). Change it here in the Inspector: the number in the script is only the starting value for a new component.")]
    [Range(0f, 1f)] public float aimSensitivity = 0.3f;
    [HideInInspector] public int settingsVersion;
    [Tooltip("Speed of the line spear when it leaves the gun (m/s).")]
    public float shotSpeed = 28f;

    [Tooltip("Seconds a fish stays on the spear before it goes in the bag.")]
    public float stringerDelay = 1f;

    [Header("Sounds")]
    [Tooltip("Plays when the speargun shoots (line spear or harpoon dart).")]
    public AudioClip gunFireSound;
    [Range(0f, 1f)] public float gunFireVolume = 0.8f;
    [Tooltip("Plays on every knife and spear attack (slice, stab, poke, jab, throw).")]
    public AudioClip slashSound;
    [Range(0f, 1f)] public float slashVolume = 0.8f;
    [Tooltip("Plays the weapon sounds. One is added to the player if left empty.")]
    public AudioSource sfxSource;

    public bool IsAttacking => current != null;
    public bool GunLoaded => gunLoaded;

    // ----- stats and the shop (PlayerStats / PlayerGear) -----
    PlayerStats stats;
    PlayerStats Stats { get { if (stats == null) stats = GetComponent<PlayerStats>(); return stats; } }
    float DamageMult => Stats != null ? Stats.DamageMultiplier : 1f;
    float ShotSpeedMult => Stats != null && Stats.Skills != null ? Stats.Skills.ShotSpeedMult : 1f;
    float LineLengthMult => Stats != null && Stats.Skills != null ? Stats.Skills.LineLengthMult : 1f;
    float ReelMult => Stats != null && Stats.Skills != null ? Stats.Skills.ReelMult : 1f;

    /// <summary>Whether you have the (reusable) line spear for the speargun.</summary>
    public bool HasLineSpear => haveLineSpear || spareLineSpears > 0;
    /// <summary>Line spears you have: the one on the gun (or out on the line) and the spares.</summary>
    public int LineSpearCount => spareLineSpears + (haveLineSpear || flying != null ? 1 : 0);
    /// <summary>Sets what ammo you start with (the shop sells the rest).</summary>
    public void SetAmmo(int darts, bool lineSpear)
    {
        Darts = Mathf.Max(0, darts);
        haveLineSpear = lineSpear;
        spareLineSpears = 0; dartScrap = 0f;
        if (gunLoaded) { gunLoaded = false; RefreshGunArrow(); }
    }
    public void AddDarts(int n) { Darts += Mathf.Max(0, n); }
    /// <summary>The shop gives you line spears. One goes on the gun if it is empty, the rest are kept as spares.</summary>
    public void AddLineSpears(int n)
    {
        spareLineSpears += Mathf.Max(0, n);
        if (!haveLineSpear && flying == null && spareLineSpears > 0) { spareLineSpears--; haveLineSpear = true; }
    }
    public void GiveLineSpear() { AddLineSpears(1); }
    // The line spear in use is gone (broken, or lost): a spare takes its place.
    void LineSpearGone()
    {
        if (spareLineSpears > 0) { spareLineSpears--; haveLineSpear = true; }
        else haveLineSpear = false;
    }
    public event Action<string> AttackStarted;

    // ---------- the animations ----------
    struct Key
    {
        public float t; public Vector3 pos, rot; public float curl;
        public Key(float t, Vector3 pos, Vector3 rot, float curl = -1f) { this.t = t; this.pos = pos; this.rot = rot; this.curl = curl; }
    }
    enum Probe { Muzzle, BladeMiddle, Hand }
    class Attack
    {
        public string name; public float duration, hitFrom, hitTo, damage, radius; public Probe probe;
        public bool impale, grab, shoot, twoHands, throwSpear, load;
        public float lunge, lungeFrom, lungeTo;     // meters moved forward, between these times (water only)
        public float slide, slideStart; public float slideFrom = -1f, slideTo, slideBack;   // spear sliding through the hand
        public float pivotFrom = -1f, pivotFull, pivotHold, pivotBack;                     // hand-fitted weapon turning in the fist to point ahead
        public Key[] keys;
    }
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    Attack Make(string name, float dur, float from, float to, float dmg, float r, Probe p, params Key[] keys)
        => new Attack { name = name, duration = dur, hitFrom = from, hitTo = to, damage = dmg, radius = r, probe = p, keys = keys };

    Attack Light(string weapon)
    {
        switch (weapon)
        {
            case "Knife":   // slash to the north-west. The knife is hand-led: 'rot' here is the wrist (forearm roll, bend, tilt).
                            // Cocked low on the right with the blade turned back, then ripped up and across to the upper left
                            // while the forearm rolls over, so the blade whips from out-back to out-up (always away from you).
                var sl = Make("Slice", 0.4f, 0.3f, 0.64f, sliceDamage, 0.15f, Probe.BladeMiddle,
                    new Key(0f, V(0, 0, 0), V(0, 0, 0)), new Key(0.26f, V(0.06f, -0.06f, -0.06f), V(-30, 0, 30)),
                    new Key(0.52f, V(-0.20f, 0.14f, 0.36f), V(-110, -20, 10)), new Key(0.68f, V(-0.19f, 0.13f, 0.34f), V(-105, -18, 10)),
                    new Key(1f, V(0, 0, 0), V(0, 0, 0)));
                sl.lunge = 0.15f; sl.lungeFrom = 0.28f; sl.lungeTo = 0.5f; return sl;   // punched forward as it rips across
            case "Spear":   // poke: snap back, hard fast thrust
                return Make("Poke", 0.38f, 0.28f, 0.55f, pokeDamage, 0.12f, Probe.Muzzle,
                    new Key(0f, V(0, 0, 0), V(0, 0, 0)), new Key(0.2f, V(0.01f, 0.01f, -0.10f), V(-2, 0, 0)),
                    new Key(0.42f, V(-0.03f, 0.02f, 0.42f), V(1, -2, 0)), new Key(0.55f, V(-0.03f, 0.02f, 0.40f), V(1, -2, 0)),
                    new Key(1f, V(0, 0, 0), V(0, 0, 0)));
            case "Speargun":   // poke: slower, heavy shove straight ahead with the muzzle (with a small lunge)
                var gp = Make("Poke", 0.62f, 0.4f, 0.64f, gunPokeDamage, 0.16f, Probe.Muzzle,
                    new Key(0f, V(0, 0, 0), V(0, 0, 0)), new Key(0.3f, V(0f, 0.01f, -0.10f), V(-2, 0, 0)),
                    new Key(0.5f, V(-0.01f, 0.02f, 0.36f), V(1, 0, 0)), new Key(0.66f, V(-0.01f, 0.02f, 0.34f), V(1, 0, 0)),
                    new Key(1f, V(0, 0, 0), V(0, 0, 0)));
                gp.lunge = 0.15f; gp.lungeFrom = 0.32f; gp.lungeTo = 0.5f; return gp;
            default:   // hands: punch — cocked by the shoulder in view, driven hard to the centre with a turn of the fist
                return Make("Punch", 0.42f, 0.36f, 0.6f, punchDamage, 0.16f, Probe.Hand,
                    new Key(0f, V(0.02f, -0.03f, -0.04f), V(0, 0, 0), 1.15f), new Key(0.3f, V(0.06f, -0.02f, -0.14f), V(0, 0, 15), 1.15f),
                    new Key(0.5f, V(-0.12f, 0.02f, 0.40f), V(0, 0, -25), 1.15f), new Key(0.66f, V(-0.11f, 0.02f, 0.37f), V(0, 0, -25), 1.15f),
                    new Key(1f, V(0.02f, -0.03f, -0.04f), V(0, 0, 0), 1.15f));
        }
    }

    Attack Heavy(string weapon)
    {
        switch (weapon)
        {
            case "Knife":   // stab (hand-led, 'rot' = wrist): pulled in close to the chest, then punched straight out in front of
                            // your eyes with the wrist snapping down so the point drives in, with a lunge
                var st = Make("Stab", 0.65f, 0.4f, 0.66f, stabDamage, 0.14f, Probe.Muzzle,
                    new Key(0f, V(0, 0, 0), V(0, 0, 0)), new Key(0.34f, V(-0.05f, -0.03f, -0.14f), V(10, 0, 0)),
                    new Key(0.5f, V(-0.12f, -0.02f, 0.62f), V(0, 30, 0)), new Key(0.68f, V(-0.12f, -0.03f, 0.60f), V(0, 28, 0)),   // fist just below and right of centre, so the blade is in view
                    new Key(1f, V(0, 0, 0), V(0, 0, 0)));
                st.lunge = stabLunge * 1.4f; st.lungeFrom = 0.34f; st.lungeTo = 0.54f;
                st.pivotFrom = 0.28f; st.pivotFull = 0.46f; st.pivotHold = 0.7f; st.pivotBack = 0.95f;   // the point swings round to lead the punch
                return st;
            case "Speargun":   // shot (left click while aiming): the spear leaves at once, the gun kicks back
                var s = Make("Shot", 0.5f, 2f, 2f, 0f, 0f, Probe.Muzzle,
                    new Key(0f, V(0, 0, 0), V(0, 0, 0)), new Key(0.08f, V(0, 0, 0), V(0, 0, 0)),
                    new Key(0.2f, V(0, 0.025f, -0.07f), V(-7, 0, 0)), new Key(1f, V(0, 0, 0), V(0, 0, 0)));
                s.shoot = true; return s;
            default:   // hands: grab — both open hands reach out wide, come together and grasp, then pull it in
                var g = Make("Grab", 1.0f, 0.46f, 0.64f, 0f, 0.2f, Probe.Hand,
                    new Key(0f, V(0.06f, -0.06f, -0.02f), V(0, 0, 0), 0.1f), new Key(0.35f, V(0.08f, -0.02f, 0.30f), V(0, 0, 0), 0f),
                    new Key(0.5f, V(-0.11f, -0.02f, 0.34f), V(0, 0, 0), 0f), new Key(0.6f, V(-0.11f, -0.02f, 0.34f), V(0, 0, 0), 1f),
                    new Key(1f, V(-0.10f, -0.05f, 0.10f), V(0, 0, 0), 0.85f));
                g.grab = true; g.twoHands = true; return g;
        }
    }

    // Spear jab after a charge: from the pulled-back pose, a thrust whose speed and damage grow with the charge.
    Attack Jab(float charge)
    {
        float dur = Mathf.Lerp(0.55f, 0.32f, charge);
        // The spear slides forward through the hand at the strike (as a pole spear is thrust), so it goes far past arm's length.
        float slide = jabReach * Mathf.Max(0f, jabRangeMultiplier) * Mathf.Lerp(0.35f, 1f, charge);
        float arm = Mathf.Lerp(0.40f, 0.58f, charge);
        var j = Make("Jab", dur + 0.15f, 0.12f, 0.5f, jabDamage * Mathf.Lerp(jabDamageScale.x, jabDamageScale.y, charge), 0.14f, Probe.Muzzle,
            new Key(0f, ChargePos(charge), ChargeRot(charge)),
            new Key(0.25f, V(-0.05f, 0.03f, arm + slide), V(3, -3, 0)),
            new Key(0.5f, V(-0.05f, 0.03f, arm + slide * 0.97f), V(3, -3, 0)),
            new Key(0.8f, V(-0.02f, 0.01f, 0.1f), V(0, 0, 0)),
            new Key(1f, V(0, 0, 0), V(0, 0, 0)));
        j.impale = true;
        j.slide = slide; j.slideStart = -ChargeRetract * Ease(charge); j.slideFrom = 0.0f; j.slideTo = 0.25f; j.slideBack = 0.8f;
        j.lunge = jabLunge * charge; j.lungeFrom = 0.03f; j.lungeTo = 0.3f;
        return j;
    }
    // Throw: from the wound-up pose (spear drawn back over the shoulder) the arm whips forward; the spear leaves at 0.18.
    Attack Throw(float charge)
    {
        var t = Make("Throw", Mathf.Lerp(0.55f, 0.4f, charge), 2f, 2f, 0f, 0f, Probe.Muzzle,
            new Key(0f, ThrowPos(charge), ThrowRot(charge)),
            new Key(0.18f, V(-0.04f, 0.08f, 0.35f), V(6, 0, 0)),
            new Key(0.5f, V(-0.02f, 0.0f, 0.25f), V(0, 0, 0)),
            new Key(1f, V(0, 0, 0), V(0, 0, 0)));
        t.throwSpear = true; return t;
    }
    static Vector3 ThrowPos(float c) => new Vector3(0.05f, 0.20f, -0.32f) * Ease(c);
    static Vector3 ThrowRot(float c) => new Vector3(-14f, 3f, 0f) * Ease(c);

    // Charging: the arm cocks back and up (hand by the shoulder) and the spear slides back through the hand.
    const float ChargeRetract = 0.35f;   // meters the spear slides back through the hand at full charge
    static float Ease(float c) => 1f - (1f - c) * (1f - c);
    static Vector3 ChargePos(float c) => new Vector3(0.05f, 0.07f, -(0.13f + ChargeRetract)) * Ease(c);
    static Vector3 ChargeRot(float c) => new Vector3(-9f, 4f, 0f) * Ease(c);

    static readonly Vector3 KnifeSwimShift = new Vector3(0.10f, -0.04f, -0.015f);  // old swim hold minus the new one
    static readonly Vector3 KnifeWristShift = new Vector3(-30f, 0f, -15f);           // old swim wrist minus the new one

    // ---------- state ----------
    Attack current;
    float t01;
    readonly HashSet<Fish> hitThisAttack = new HashSet<Fish>();
    bool wasLocked;
    Transform handsTarget, handsGrip, handsTargetL, handsGripL, fishHold;
    Fish heldFish;
    float handsWeight, handsWeightL;
    bool gunLoaded = true;
    SpeargunSpear flying;
    public enum Ammo { LineSpear, Dart }
    public Ammo SelectedAmmo { get; private set; } = Ammo.LineSpear;
    public Ammo LoadedAmmo { get; private set; } = Ammo.LineSpear;
    public int Darts { get; private set; }
    bool haveLineSpear = true;     // the line spear is on the gun or with you (not out on the line or lost)
    int spareLineSpears;           // more of them in your bag
    float dartScrap;               // darts you pulled out are bent: two make one new dart
    [Tooltip("How much of a harpoon dart you get back for each one you pull out (0.5 = two make one)")]
    [Range(0f, 1f)] public float dartRecovery = 0.5f;
    [Tooltip("Chance a line spear breaks each time you reel it back in")]
    [Range(0f, 1f)] public float lineBreakChance = 0.15f;
    bool loadPending; Ammo loadingAmmo;
    readonly List<ThrownSpear> loose = new List<ThrownSpear>();   // darts and lost line spears lying around
    ThrownSpear pickTarget;
    readonly List<(Fish fish, float time)> onSpear = new List<(Fish, float)>();
    bool charging; float chargeStart;
    bool throwCharging; float throwStart; float lightPressedAt = -10f; bool lightPending;
    ThrownSpear thrown; bool thrownDone; float throwChargeAtRelease;
    public bool SpearThrown => thrown != null;
    /// <summary>0..1 how far the spear throw is charged.</summary>
    public float ThrowCharge => throwCharging ? Mathf.Clamp01((Time.time - throwStart) / Mathf.Max(0.05f, throwChargeTime)) : 0f;
    float aimBlend; Camera cam; float baseFov = -1f;
    PlayerLook look; CharacterController controller;
    float lungeDone;
    Transform slideGrip; Vector3 slideGripBase;

    public bool IsAiming => aimBlend > 0.5f;
    /// <summary>0..1 how far the spear jab is charged (0 when not charging).</summary>
    public float Charge => charging ? Mathf.Clamp01((Time.time - chargeStart) / Mathf.Max(0.05f, jabChargeTime)) : 0f;

    void Awake()
    {
        if (holder == null) holder = GetComponent<WeaponHolder>();
        if (body == null) body = GetComponentInChildren<DiverBody>(true);
        if (bag == null) bag = GetComponent<FishBag>();
        if (bag == null) bag = gameObject.AddComponent<FishBag>();
        Darts = startDarts;
        look = GetComponent<PlayerLook>(); if (look == null) look = GetComponentInParent<PlayerLook>();
        controller = GetComponent<CharacterController>();
        if (sfxSource == null) sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null) { sfxSource = gameObject.AddComponent<AudioSource>(); sfxSource.playOnAwake = false; }
    }

    void Start()
    {
        if (holder != null) holder.Equipped += (i, s) =>
        {
            FlushSpear(); Cancel(); RefreshGunArrow();
            if (thrown != null && Weapon == "Spear") { SetSpearVisible(false); body.rightHandTarget = null; }
            slideGrip = null;
            if (holder.CurrentModel != null)
                foreach (var t in holder.CurrentModel.GetComponentsInChildren<Transform>(true))
                    if (t.name == "GripR") { slideGrip = t; slideGripBase = t.localPosition; break; }
        };
    }

    string Weapon => holder != null && holder.Current >= 0 && holder.Current < holder.slots.Count ? holder.slots[holder.Current].name : "Hands";
    bool InWater => body != null && body.SwimAmount > 0.5f;

    void LateUpdate()
    {
        if (holder == null || body == null) return;
        EnsureHandsRig();

        // ----- input -----
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        var m = Mouse.current;
        bool canAct = m != null && locked && wasLocked && (InWater || attackOnLand);
        string w = Weapon;
        bool aimHeld = canAct && w == "Speargun" && m.rightButton.isPressed;
        if (canAct && current == null)
        {
            bool light = m.leftButton.wasPressedThisFrame, heavy = m.rightButton.wasPressedThisFrame;
            if (heldFish != null && (light || heavy))
            {
                if (light) { var f = heldFish; heldFish = null; bag.Add(f); }      // keep it
                else { var f = heldFish; heldFish = null; f.Release(); }          // let it go
            }
            else if (w == "Spear")
            {
                if (thrown != null) { /* the spear is out of your hand: swim to it to take it back */ }
                else if (throwCharging)
                {
                    if (!m.leftButton.isPressed || !m.rightButton.isPressed)   // let go: throw
                    { throwChargeAtRelease = ThrowCharge; throwCharging = false; Begin(Throw(throwChargeAtRelease)); }
                }
                else if ((light || heavy) && m.leftButton.isPressed && m.rightButton.isPressed)
                { throwCharging = true; throwStart = Time.time; charging = false; lightPending = false; }   // both together: wind up a throw
                else
                {
                    // Left alone = poke, but wait a moment in case right follows (then it is a throw).
                    if (light) { lightPending = true; lightPressedAt = Time.time; }
                    if (lightPending && Time.time - lightPressedAt > bothButtonsWindow) { lightPending = false; Begin(Light(w)); }
                    if (heavy && !charging) { charging = true; chargeStart = Time.time; }
                    if (charging && !m.rightButton.isPressed) { float c = Charge; charging = false; Begin(Jab(c)); }
                }
            }
            else if (w == "Speargun")
            {
                if (light && aimBlend > 0.5f) { if (gunLoaded && flying == null) Begin(Heavy(w)); }   // shoot while aiming
                else if (light) Begin(Light(w));                                      // poke
            }
            else if (light || heavy) Begin(light ? Light(w) : Heavy(w));
        }
        if (!canAct || w != "Spear") { charging = false; throwCharging = false; lightPending = false; }
        wasLocked = locked;

        // ----- speargun keys: R = load / hold to reel, Q = switch ammo -----
        var kb = Keyboard.current;
        if (flying != null) flying.Reeling = kb != null && locked && w == "Speargun" && kb.rKey.isPressed;
        if (kb != null && locked && w == "Speargun")
        {
            if (kb.qKey.wasPressedThisFrame) SwitchAmmo();
            if (kb.rKey.wasPressedThisFrame && flying == null && !gunLoaded && current == null) TryLoad();
        }

        // ----- animate -----
        Vector3 pos = Vector3.zero, rot = Vector3.zero; float curl = -1f;
        if (current != null)
        {
            t01 += Time.deltaTime / Mathf.Max(0.05f, current.duration);
            Sample(current.keys, Mathf.Clamp01(t01), out pos, out rot, out curl);
            if (t01 >= current.hitFrom && t01 <= current.hitTo) DoHits();
            if (current.shoot && !shotDone && t01 >= 0.08f) Fire();
            if (current.throwSpear && !thrownDone && t01 >= 0.18f) ThrowSpear();
            if (current.load && loadPending && t01 >= 0.7f) FinishLoad();

            // Lunge: the diver is carried forward during the strike (water only).
            if (current.lunge > 0f && InWater && controller != null && controller.enabled && holder.cameraTransform != null)
            {
                float f = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(current.lungeFrom, current.lungeTo, t01));
                float step = current.lunge * (f - lungeDone);
                lungeDone = f;
                if (step > 0f) controller.Move(holder.cameraTransform.forward * step);
            }
            if (t01 >= 1f) current = null;
        }

        // Spear sliding through the hand: the grip point moves back along the shaft so the hand stays on it.
        if (slideGrip != null)
        {
            float sl = 0f;
            if (current != null && current.slideFrom >= 0f)
            {
                if (t01 < current.slideTo) sl = Mathf.Lerp(current.slideStart, current.slide, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(current.slideFrom, current.slideTo, t01)));
                else if (t01 < 0.5f) sl = current.slide;
                else sl = current.slide * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, current.slideBack, t01)));
            }
            else if (charging) sl = -ChargeRetract * Ease(Charge);   // grip moves up the shaft = spear slides back
            slideGrip.localPosition = slideGripBase + Vector3.back * sl;
        }
        // Winding up a throw: spear drawn back over the shoulder, trembling as the charge builds.
        if (current == null && throwCharging)
        {
            float c = ThrowCharge;
            pos = ThrowPos(c);
            rot = ThrowRot(c) + new Vector3(Mathf.Sin(Time.time * 31f) * 0.6f * c, 0f, Mathf.Sin(Time.time * 37f) * 0.9f * c);
        }
        // Charging the spear: the cocked pose, with a tremble that grows with the charge.
        if (current == null && charging)
        {
            float c = Charge;
            pos = ChargePos(c);
            rot = ChargeRot(c) + new Vector3(Mathf.Sin(Time.time * 33f) * 0.5f * c, 0f, Mathf.Sin(Time.time * 40f) * 0.8f * c);
        }

        // Aiming the speargun: the gun comes to the centre line and the view zooms in.
        aimBlend = Mathf.MoveTowards(aimBlend, aimHeld && current == null || aimHeld && current != null && current.shoot ? 1f : 0f,
                                     Time.deltaTime / Mathf.Max(0.01f, aimTime));
        if (cam == null && holder.cameraTransform != null) cam = holder.cameraTransform.GetComponent<Camera>();
        if (cam != null)
        {
            if (baseFov < 0f) baseFov = cam.fieldOfView;
            float e = Mathf.SmoothStep(0f, 1f, aimBlend);
            if (e > 0f || Mathf.Abs(cam.fieldOfView - baseFov) > 0.01f) cam.fieldOfView = Mathf.Lerp(baseFov, baseFov * aimZoom, e);
        }
        if (look != null) look.sensitivityMultiplier = Mathf.Lerp(1f, aimSensitivity, Mathf.SmoothStep(0f, 1f, aimBlend));
        float cocked = charging ? Ease(Charge) : throwCharging ? Ease(ThrowCharge)
            : (current != null && (current.name == "Jab" || current.name == "Throw") ? Mathf.Clamp01(1f - t01 / 0.2f) : 0f);
        body.minReachScale = Mathf.Lerp(1f, 0.7f, cocked);

        bool hands = holder.CurrentModel == null;
        if (!hands)
        {
            var t = holder.CurrentModel.transform;
            if (aimBlend > 0f && w == "Speargun")
            {
                float e = Mathf.SmoothStep(0f, 1f, aimBlend);
                t.localPosition = Vector3.Lerp(t.localPosition, aimPosition, e);
                t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(aimRotation), e);
            }
            // The knife's slice and stab were made from its earlier swim hold (further right and lower). The resting hold is now
            // nearer the middle so you can see your hand; during an attack the hand blends back to that start so they play the same.
            if (w == "Knife" && current != null && body.SwimAmount > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(Mathf.Clamp01(t01 / 0.18f), Mathf.Clamp01((1f - t01) / 0.18f))) * body.SwimAmount;
                pos += KnifeSwimShift * k;
                rot += KnifeWristShift * k;
            }
            t.localPosition += pos;
            bool handLed = holder.Current >= 0 && holder.Current < holder.slots.Count && holder.slots[holder.Current].fitToHand;
            if (handLed) body.wristOffset = rot;                     // hand-led weapon: the keys turn the wrist, the weapon follows the hand
            else { t.localRotation = Quaternion.Euler(rot) * t.localRotation; body.wristOffset = Vector3.zero; }

            // Weapon turning inside the fist so its point leads (the knife stab).
            float pv = 0f;
            if (current != null && current.pivotFrom >= 0f)
            {
                if (t01 < current.pivotFull) pv = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(current.pivotFrom, current.pivotFull, t01));
                else if (t01 < current.pivotHold) pv = 1f;
                else pv = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(current.pivotHold, current.pivotBack, t01));
            }
            body.weaponPivot = pv;
            // The point aims a little up and to the left of straight ahead, so you see the blade going in past the fist.
            if (holder.cameraTransform != null)
                body.weaponPivotDirection = holder.cameraTransform.forward + holder.cameraTransform.up * 0.12f - holder.cameraTransform.right * 0.10f;
            if (curl >= 0f) body.gripCurl = curl;
            body.rightHandWeight = 1f;
        }
        else
        {
            // Bare hands: the hands follow targets only while attacking or holding a fish; otherwise they swim.
            bool active = current != null || heldFish != null;
            bool two = heldFish != null || (current != null && current.twoHands);
            float wantW = active ? 1f : 0f;
            if (current != null && t01 > 0.82f && heldFish == null) wantW = 0f;
            handsWeight = Mathf.MoveTowards(handsWeight, wantW, Time.deltaTime / 0.1f);
            handsWeightL = Mathf.MoveTowards(handsWeightL, two ? wantW : 0f, Time.deltaTime / 0.1f);
            if (heldFish != null && current == null) { pos = V(-0.11f, -0.04f, 0.12f); curl = 0.8f; }
            // Fist for punching; for grabbing / holding the palms face each other.
            handsGrip.localRotation = two ? Quaternion.LookRotation(Vector3.up, Vector3.right) : Quaternion.LookRotation(Vector3.left, Vector3.up);
            handsGripL.localRotation = two ? Quaternion.LookRotation(Vector3.up, Vector3.left) : Quaternion.LookRotation(Vector3.right, Vector3.up);
            handsTarget.localPosition = handsRest + pos;
            handsTarget.localRotation = Quaternion.Euler(rot);
            // Left hand: the mirror image of the right one.
            Vector3 r = handsRest + pos;
            handsTargetL.localPosition = new Vector3(-r.x, r.y, r.z);
            handsTargetL.localRotation = Quaternion.Euler(rot.x, -rot.y, -rot.z);
            float c = curl >= 0f ? curl : 1f;
            if (handsWeight > 0.001f)
            {
                body.rightHandTarget = handsGrip; body.rightHandWeight = handsWeight;
                body.gripCurl = c; body.palmGap = 0.02f;
            }
            else if (body.rightHandTarget == handsGrip) { body.rightHandTarget = null; body.rightHandWeight = 1f; }
            if (handsWeightL > 0.001f) { body.leftHandTarget = handsGripL; body.leftHandWeight = handsWeightL; }
            else if (body.leftHandTarget == handsGripL) { body.leftHandTarget = null; body.leftHandWeight = 1f; }
        }

        // Keep a held fish between the hands.
        if (fishHold != null && body.RightHand != null)
        {
            Vector3 p = body.RightHand.position + (handsGrip.position - body.RightHand.position) * 0.6f;
            if (handsWeightL > 0.5f && body.LeftHand != null) p = Vector3.Lerp(p, body.LeftHand.position + (handsGripL.position - body.LeftHand.position) * 0.6f, 0.5f);
            fishHold.position = p;
            fishHold.rotation = handsGrip.rotation;
        }

        // A thrown spear: the hand stays empty until you pick it up again.
        if (thrown != null && w == "Spear" && holder.CurrentModel != null) { SetSpearVisible(false); if (body.rightHandTarget != null && current == null) body.rightHandTarget = null; }

        // Things to pick up with E (once they have landed): your thrown spear, harpoon darts, a line spear lost to a snapped line.
        {
            loose.RemoveAll(x => x == null);
            Vector3 me = holder.cameraTransform != null ? holder.cameraTransform.position : transform.position;
            pickTarget = null; float bestD = float.MaxValue;
            if (thrown != null) Consider(thrown, me, ref bestD);
            foreach (var l in loose) Consider(l, me, ref bestD);
            canPickUp = pickTarget != null;
            bool pressE = kb != null && kb.eKey.wasPressedThisFrame;
            if (canPickUp && (pressE || (autoPickup && bestD < pickupRange * 0.5f))) PickUp(pickTarget);
            // Spears come back by themselves after a while (darts don't).
            if (thrown != null && thrown.Age > spearReturnTime) PickUp(thrown);
            for (int i = loose.Count - 1; i >= 0; i--)
                if (loose[i] != null && loose[i].kind == ThrownSpear.Kind.LineSpear && loose[i].Age > spearReturnTime) PickUp(loose[i]);
        }

        // Fish on the spear tip go in the bag after a moment.
        for (int i = onSpear.Count - 1; i >= 0; i--)
        {
            if (onSpear[i].fish == null) { onSpear.RemoveAt(i); continue; }
            if (Time.time - onSpear[i].time >= stringerDelay) { var f = onSpear[i].fish; onSpear.RemoveAt(i); f.Release(); bag.Add(f); }
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // Settings changed after this component was first added (a component keeps its saved values, so the script's
        // new defaults would never reach it): applied once, and the scene is marked changed so Ctrl+S keeps them.
        if (settingsVersion == 4)
        {
            // v5: no zoom when aiming the speargun (it should feel like your own eyes, not a scope).
            aimZoom = 1f;
            settingsVersion = 5;
            MarkChanged();
        }
        if (settingsVersion == 3)
        {
            // v4: jab 20, throw up to 45, line spear 25, darts 35.
            jabDamage = 20f; throwDamage = new Vector2(10f, 45f); shotDamage = 25f; dartDamage = 35f;
            aimZoom = 1f;
            settingsVersion = 5;
            MarkChanged();
        }
        if (settingsVersion == 2)
        {
            // v3: spear and speargun 5 damage less.
            pokeDamage = 7f; jabDamage = 25f; throwDamage = new Vector2(10f, 55f);
            shotDamage = 30f; dartDamage = 40f;
            settingsVersion = 3;
        }
        if (settingsVersion == 3)
        {
            jabDamage = 20f; throwDamage = new Vector2(10f, 45f); shotDamage = 25f; dartDamage = 35f;
            aimZoom = 1f;
            settingsVersion = 5;
            MarkChanged();
        }
        if (settingsVersion < 2)
        {
            handsRest = new Vector3(0.16f, -0.10f, 0.26f);
            aimSensitivity = 0.3f;
            pokeDamage = 7f; jabDamage = 20f; throwDamage = new Vector2(10f, 45f);
            shotDamage = 25f; dartDamage = 35f; aimZoom = 1f;
            settingsVersion = 5;
            MarkChanged();
        }
    }

    void MarkChanged()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            UnityEditor.EditorUtility.SetDirty(this);
            if (!Application.isPlaying && gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        };
    }
#endif

    void OnDisable()
    {
        if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
        if (look != null) look.sensitivityMultiplier = 1f;
    }

    // Switching weapons: fish on the spear tip go in the bag first (the old weapon is being removed).
    void FlushSpear()
    {
        foreach (var e in onSpear) if (e.fish != null) { e.fish.Release(); bag.Add(e.fish); }
        onSpear.Clear();
    }

    bool shotDone;
    void Begin(Attack a)
    {
        current = a; t01 = 0f; shotDone = false; lungeDone = 0f; thrownDone = false;
        hitThisAttack.Clear();
        if (Stats != null) Stats.SpendForAction(a.name);   // attacking, throwing and reloading cost oxygen
        AttackStarted?.Invoke(a.name);
        if ((Weapon == "Knife" || Weapon == "Spear") && sfxSource != null && slashSound != null) sfxSource.PlayOneShot(slashSound, slashVolume);
    }

    void Cancel()
    {
        current = null;
        if (heldFish != null) { heldFish.Release(); heldFish = null; }
        if (body != null && body.rightHandTarget == handsGrip) { body.rightHandTarget = null; body.rightHandWeight = 1f; }
        if (body != null && body.leftHandTarget == handsGripL) { body.leftHandTarget = null; body.leftHandWeight = 1f; }
        handsWeight = 0f; handsWeightL = 0f; charging = false; throwCharging = false; lightPending = false; loadPending = false;
    }

    static void Sample(Key[] keys, float t, out Vector3 pos, out Vector3 rot, out float curl)
    {
        pos = keys[0].pos; rot = keys[0].rot; curl = keys[0].curl;
        for (int i = 0; i < keys.Length - 1; i++)
        {
            var a = keys[i]; var b = keys[i + 1];
            if (t < a.t || t > b.t) continue;
            float u = b.t > a.t ? (t - a.t) / (b.t - a.t) : 1f;
            u = u * u * (3f - 2f * u);   // ease in and out
            pos = Vector3.Lerp(a.pos, b.pos, u);
            rot = Vector3.Lerp(a.rot, b.rot, u);
            curl = a.curl < 0f || b.curl < 0f ? (b.curl >= 0f ? b.curl : a.curl) : Mathf.Lerp(a.curl, b.curl, u);
            return;
        }
        var last = keys[keys.Length - 1];
        if (t >= last.t) { pos = last.pos; rot = last.rot; curl = last.curl; }
    }

    // ---------- hitting ----------
    Vector3 ProbePoint(Probe p, out Vector3 dir)
    {
        Transform cam = holder.cameraTransform;
        dir = cam != null ? cam.forward : transform.forward;
        if (p == Probe.Hand || holder.CurrentModel == null)
        {
            if (body.RightHand == null) return cam != null ? cam.position + dir * 0.5f : transform.position;
            Vector3 hp = body.RightHand.position;
            if (current != null && current.twoHands && body.LeftHand != null) hp = (hp + body.LeftHand.position) * 0.5f;
            return hp + dir * 0.06f;
        }
        var muzzle = holder.CurrentMuzzle;
        var model = holder.CurrentModel.transform;
        if (current != null && current.pivotFrom >= 0f && muzzle != null && cam != null)
        {
            // The weapon turns in the fist to point ahead during this attack: its point is straight ahead of the grip.
            float len = (muzzle.position - model.position).magnitude + 0.05f;
            dir = (cam.forward + cam.up * 0.12f - cam.right * 0.10f).normalized;
            return model.position + dir * len;
        }
        if (muzzle == null) return model.position;
        dir = (muzzle.position - model.position).normalized;
        return p == Probe.BladeMiddle ? Vector3.Lerp(model.position, muzzle.position, 0.6f) : muzzle.position;
    }

    void DoHits()
    {
        Vector3 point = ProbePoint(current.probe, out Vector3 dir);
        // The spear reaches past its visible tip (a capsule from the tip forward); other weapons hit around the point.
        float extra = Weapon == "Spear" && current.probe == Probe.Muzzle
            ? spearHitReach * (current.name == "Jab" ? Mathf.Max(0f, jabRangeMultiplier) : 1f) : 0f;
        var cols = extra > 0f
            ? Physics.OverlapCapsule(point, point + dir * extra, current.radius, ~0, QueryTriggerInteraction.Collide)
            : Physics.OverlapSphere(point, current.radius, ~0, QueryTriggerInteraction.Collide);
        foreach (var c in cols)
        {
            var fish = c.GetComponentInParent<Fish>();
            if (fish == null || hitThisAttack.Contains(fish) || fish.IsGrabbed) continue;
            hitThisAttack.Add(fish);

            if (current.grab)
            {
                if (heldFish == null && fishHold != null && fish.Grab(fishHold)) { heldFish = fish; fish.transform.localPosition = Vector3.zero; }
                continue;
            }
            if (fish.IsDead) continue;
            bool killed = fish.Hit(current.damage * DamageMult, point, dir);
            // Blades and spears draw blood (not fists or the speargun's blunt poke).
            if (current.name != "Punch" && Weapon != "Speargun") BloodFX.Spawn(point, dir, current.damage, fish.transform);
            if (killed && current.impale && holder.CurrentMuzzle != null)
            {
                // Slide the fish up the shaft so the tip sits through its middle, then it stays on the spear.
                Vector3 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : holder.CurrentMuzzle.forward;
                float back = Impale.Depth(fish, holder.CurrentMuzzle.position, -d);
                var col = fish.GetComponentInChildren<Collider>();
                Vector3 centre = col != null ? col.bounds.center : fish.transform.position;
                Vector3 want = holder.CurrentMuzzle.position - d * Mathf.Min(back, 0.35f);
                fish.transform.position += want - centre;
                if (fish.Grab(holder.CurrentMuzzle)) onSpear.Add((fish, Time.time));
            }
        }
    }

    // ---------- spear throw ----------
    void ThrowSpear()
    {
        thrownDone = true;
        if (holder.CurrentModel == null || Weapon != "Spear") return;
        var model = holder.CurrentModel.transform;
        FlushSpear();   // a fish already on the tip goes in the bag first
        var go = Instantiate(holder.CurrentModel, model.position, model.rotation);
        go.name = "Thrown Spear";
        go.transform.localScale = model.lossyScale;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        Transform tip = null;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "Muzzle") { tip = t; break; }
        float ch = throwChargeAtRelease;
        Vector3 dir = holder.cameraTransform != null ? (holder.cameraTransform.forward + holder.cameraTransform.up * 0.04f).normalized : model.forward;
        go.transform.rotation = Quaternion.FromToRotation(go.transform.forward, dir) * go.transform.rotation;
        thrown = go.AddComponent<ThrownSpear>();
        thrown.Launch(dir * Mathf.Lerp(throwSpeed.x, throwSpeed.y, ch), Mathf.Lerp(throwDamage.x, throwDamage.y, ch) * DamageMult, transform, tip);
        thrown.minFalloff = minFalloff;
        SetSpearVisible(false);
        if (body.rightHandTarget != null) body.rightHandTarget = null;   // empty hand: it swims again
    }

    bool canPickUp;

    void Consider(ThrownSpear t, Vector3 me, ref float bestD)
    {
        if (t == null || !t.Stopped || t.Age < 0.6f) return;
        float d = SpearDistance(t, me);
        float range = t.kind == ThrownSpear.Kind.Dart ? pickupRange * dartPickupRangeMult : pickupRange;
        if (d < range && d < bestD) { bestD = d; pickTarget = t; }
    }

    void PickUp(ThrownSpear t)
    {
        if (t == null) return;
        if (t == thrown) { PickUpSpear(); return; }
        if (t.Fish != null) { var f = t.Fish; f.Release(); bag.Add(f); }
        if (t.kind == ThrownSpear.Kind.Dart)
        {
            dartScrap += dartRecovery;
            if (dartScrap >= 0.999f) { dartScrap -= 1f; Darts++; if (bag != null) bag.Say("Got a harpoon dart back."); }
            else if (bag != null) bag.Say("The dart is bent. Two of them make a dart.");
        }
        else if (t.kind == ThrownSpear.Kind.LineSpear) { if (haveLineSpear) spareLineSpears++; else haveLineSpear = true; }
        loose.Remove(t);
        Destroy(t.gameObject);
    }

    /// <summary>A dart or a lost line spear now lying around, to be picked up with E.</summary>
    public void AddLoose(ThrownSpear t) { if (t != null && !loose.Contains(t)) loose.Add(t); }

    // Distance from a point to the nearest part of a spear (its whole length, not just one end).
    float SpearDistance(ThrownSpear sp, Vector3 p)
    {
        if (sp == null) return float.MaxValue;
        Vector3 a = sp.transform.position, b = a, dir = sp.transform.forward;
        foreach (var r in sp.GetComponentsInChildren<Renderer>())
        {
            var bb = r.bounds;   // the spear's length along its forward axis
            float half = Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z)));
            a = bb.center - dir * half; b = bb.center + dir * half; break;
        }
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return (a + ab * t - p).magnitude;
    }

    void OnGUI()
    {
        // Pick-up prompt.
        if (showPickupPrompt && canPickUp && pickTarget != null)
        {
            string what = pickTarget.kind == ThrownSpear.Kind.Dart ? "harpoon dart" : pickTarget.kind == ThrownSpear.Kind.LineSpear ? "line spear" : "spear";
            if (pickTarget.Fish != null) what += " (with fish)";
            Box("[E]  Pick up " + what, new Vector2(0.5f, 0.62f), 0.028f, TextAnchor.MiddleCenter);
        }
        if (Weapon == "Speargun") SpeargunHud();
    }

    // A label on a dark box. 'at' is the box centre (x) / top (y) as a share of the screen.
    Rect Box(string text, Vector2 at, float size, TextAnchor align, Color? col = null)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * size), alignment = align, fontStyle = FontStyle.Bold, richText = true };
        var sz = style.CalcSize(new GUIContent(text));
        float x = align == TextAnchor.MiddleRight ? Screen.width * at.x - sz.x - 28f : Screen.width * at.x - sz.x * 0.5f - 14f;
        var r = new Rect(x, Screen.height * at.y, sz.x + 28f, sz.y + 10f);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.45f); GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = col ?? Color.white; GUI.Label(r, text, style);
        GUI.color = old;
        return r;
    }

    void SpeargunHud()
    {
        string sel(Ammo a, string n) => SelectedAmmo == a ? "<color=#ffd75e>" + n + "</color>" : "<color=#9aa4ad>" + n + "</color>";
        string ammo = sel(Ammo.LineSpear, haveLineSpear || (gunLoaded && LoadedAmmo == Ammo.LineSpear) || flying != null ? "Line spear" + (spareLineSpears > 0 ? " x" + (spareLineSpears + 1) : "") : "Line spear (lost)")
                    + "   " + sel(Ammo.Dart, "Darts " + Darts) + "   [Q]";
        Box(ammo, new Vector2(0.97f, 0.82f), 0.022f, TextAnchor.MiddleRight);

        string status;
        if (flying != null)
        {
            if (flying.Current == SpeargunSpear.State.Fighting) status = "Fish on!  Hold [R] to reel   " + flying.LineOut.ToString("0.0") + " / " + flying.MaxLine.ToString("0") + " m";
            else if (flying.Current == SpeargunSpear.State.Flying) status = "...";
            else status = "Hold [R] to reel in   " + flying.LineOut.ToString("0.0") + " m";
        }
        else if (current != null && current.load) status = "Loading...";
        else if (gunLoaded) status = "Loaded: " + (LoadedAmmo == Ammo.Dart ? "harpoon dart" : "line spear") + "   (hold right click to aim)";
        else if (SelectedAmmo == Ammo.Dart && Darts <= 0) status = "No darts left   [Q] line spear";
        else if (SelectedAmmo == Ammo.LineSpear && !haveLineSpear) status = "Line spear lost: find it and press [E]";
        else status = "[R]  Load " + (SelectedAmmo == Ammo.Dart ? "harpoon dart" : "line spear");
        var r = Box(status, new Vector2(0.97f, 0.87f), 0.022f, TextAnchor.MiddleRight);

        // Tension bar while a fish is on: green = safe, red = about to snap.
        if (flying != null && flying.Current == SpeargunSpear.State.Fighting)
        {
            float w = Screen.width * 0.26f, h = Screen.height * 0.02f;
            var bar = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.76f, w, h);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f); GUI.DrawTexture(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), Texture2D.whiteTexture);
            float t = flying.Tension01;
            GUI.color = Color.Lerp(new Color(0.3f, 0.85f, 0.4f), new Color(0.95f, 0.2f, 0.15f), Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.6f));
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * t, bar.height), Texture2D.whiteTexture);
            GUI.color = old;
            string tip = t > 0.85f ? "LINE ABOUT TO SNAP - let go of [R]!" : flying.FishRunning ? "It's running - ease off" : "It's resting - reel!";
            Box("Tension   " + tip, new Vector2(0.5f, 0.705f), 0.02f, TextAnchor.MiddleCenter);
            Box("Fish energy " + Mathf.RoundToInt(flying.FishStamina * 100f) + "%", new Vector2(0.5f, 0.79f), 0.018f, TextAnchor.MiddleCenter);
        }
    }

    void PickUpSpear()
    {
        if (thrown == null) return;
        if (thrown.Fish != null) { var f = thrown.Fish; f.Release(); bag.Add(f); }
        Destroy(thrown.gameObject);
        thrown = null;
        if (Weapon == "Spear" && holder.CurrentModel != null)
        {
            SetSpearVisible(true);
            foreach (var t in holder.CurrentModel.GetComponentsInChildren<Transform>(true))
                if (t.name == "GripR") { body.rightHandTarget = t; break; }
        }
    }

    void SetSpearVisible(bool on)
    {
        if (holder.CurrentModel == null) return;
        foreach (var r in holder.CurrentModel.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
    }

    // ---------- speargun ----------
    void SwitchAmmo()
    {
        SelectedAmmo = SelectedAmmo == Ammo.LineSpear ? Ammo.Dart : Ammo.LineSpear;
        if (gunLoaded && LoadedAmmo != SelectedAmmo && current == null)
        {
            if (LoadedAmmo == Ammo.Dart) Darts++;   // take the dart off again
            gunLoaded = false;
            RefreshGunArrow();
        }
    }

    void TryLoad()
    {
        if (SelectedAmmo == Ammo.LineSpear && !haveLineSpear) return;
        if (SelectedAmmo == Ammo.Dart && Darts <= 0) return;
        loadingAmmo = SelectedAmmo; loadPending = true;
        // Load: the gun comes in to the chest and tips up while the bands are pulled back, then goes out again.
        var a = Make("Load", loadTime, 2f, 2f, 0f, 0f, Probe.Muzzle,
            new Key(0f, V(0, 0, 0), V(0, 0, 0)), new Key(0.3f, V(-0.04f, 0.04f, -0.12f), V(-35, 0, 10)),
            new Key(0.55f, V(-0.04f, 0.06f, -0.14f), V(-38, 0, 12)), new Key(0.75f, V(-0.04f, 0.04f, -0.12f), V(-35, 0, 10)),
            new Key(1f, V(0, 0, 0), V(0, 0, 0)));
        a.load = true;
        Begin(a);
    }

    void FinishLoad()
    {
        loadPending = false;
        if (loadingAmmo == Ammo.Dart) { if (Darts <= 0) return; Darts--; }
        else if (!haveLineSpear) return;
        LoadedAmmo = loadingAmmo;
        gunLoaded = true;
        RefreshGunArrow();
    }

    /// <summary>The point under the centre of the screen: the first thing the camera's centre ray meets (not you), or 40 m ahead.</summary>
    [Header("Speargun ammo")]
    [Tooltip("Harpoon darts are drawn this many times bigger")] public float dartScale = 2.5f;
    [Tooltip("On top of Dart Scale: 0.5 makes the harpoon darts half that size")] public float dartSizeMultiplier = 0.5f;
    [Tooltip("How fast a hooked fish runs while you are not reeling (1 = full speed). Lower = the line runs out slower.")]
    [Range(0.1f, 1f)] public float linePayoutSpeed = 0.6f;

    [Header("Speargun accuracy")]
    [Tooltip("The shot leaves this far (m) lower than the arrow's spot on the gun")] public float shotDrop = 0.08f;
    [Tooltip("Bloom: how far (degrees) a shot can stray from where you aim, standing still")] public float bloomDegrees = 1.5f;
    [Tooltip("More bloom while you are swimming")] public float bloomMoving = 1.5f;
    [Tooltip("Even more while sprinting")] public float bloomSprint = 1.5f;
    PlayerMovement bloomMover;

    // A random stray inside a cone around the aim. The Steady Aim skill shrinks it.
    Vector3 ApplyBloom(Vector3 dir)
    {
        float deg = bloomDegrees;
        if (bloomMover == null) bloomMover = GetComponent<PlayerMovement>();
        if (bloomMover != null && bloomMover.IsMoving) deg += bloomMoving + (bloomMover.IsSprinting ? bloomSprint : 0f);
        deg *= Stats != null && Stats.Skills != null ? Stats.Skills.AccuracyMult : 1f;
        if (deg <= 0.001f) return dir;
        Vector2 r = UnityEngine.Random.insideUnitCircle * Mathf.Tan(deg * Mathf.Deg2Rad);
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
        right.Normalize();
        Vector3 up = Vector3.Cross(dir, right);
        return (dir + right * r.x + up * r.y).normalized;
    }

    Vector3 AimPoint()
    {
        Transform c = holder.cameraTransform;
        if (c == null) return transform.position + transform.forward * 40f;
        var hits = Physics.RaycastAll(c.position, c.forward, 80f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < 0.6f) continue;   // ignore anything right in front of the lens
            return h.point;
        }
        return c.position + c.forward * 40f;
    }

    /// <summary>Where the shooting line is tied: the gun's muzzle (or your hand if you put the gun away).</summary>
    public Vector3 LineAnchor()
    {
        if (Weapon == "Speargun" && holder.CurrentMuzzle != null) return holder.CurrentMuzzle.position;
        if (body != null && body.RightHand != null) return body.RightHand.position;
        return holder.cameraTransform != null ? holder.cameraTransform.position - holder.cameraTransform.up * 0.3f : transform.position;
    }

    /// <summary>Called by the line spear when the line breaks (the spear is lost where it falls).</summary>
    public void LineSnapped(SpeargunSpear spear)
    {
        if (spear == flying) flying = null;
        LineSpearGone();
    }

    void Fire()
    {
        shotDone = true;
        if (!gunLoaded || holder.CurrentModel == null || holder.CurrentMuzzle == null) return;
        var arrows = GunArrowRenderers();
        if (arrows.Count == 0) return;

        // What flies is a copy of the spear on the gun; the one on the gun is hidden until the gun is loaded again.
        var src = arrows[0].transform;
        var go = new GameObject(LoadedAmmo == Ammo.Dart ? "Harpoon Dart" : "Speargun Spear");
        go.transform.SetPositionAndRotation(src.position, holder.CurrentModel.transform.rotation);   // forward = along the barrel
        foreach (var r in arrows)
        {
            var copy = Instantiate(r.gameObject, r.transform.position, r.transform.rotation);
            foreach (Transform ch in copy.transform) Destroy(ch.gameObject);
            copy.transform.SetParent(go.transform, true);
            copy.transform.localScale = r.transform.lossyScale * (LoadedAmmo == Ammo.Dart ? dartScale * dartSizeMultiplier : 1f);
            r.enabled = false;
        }
        // Aim: straight at whatever is under the centre of your view (the barrel's own line is off to the side a little).
        go.transform.position -= (holder.cameraTransform != null ? holder.cameraTransform.up : Vector3.up) * shotDrop;   // it came out a little high
        Vector3 dir = ApplyBloom((AimPoint() - go.transform.position).normalized);
        go.transform.rotation = Quaternion.FromToRotation(go.transform.forward, dir) * go.transform.rotation;
        if (LoadedAmmo == Ammo.Dart)
        {
            // Harpoon dart: fast, no line, does not come back.
            var dart = go.AddComponent<ThrownSpear>();
            dart.kind = ThrownSpear.Kind.Dart;
            dart.Launch(dir * dartSpeed * ShotSpeedMult, dartDamage * DamageMult, transform, null);
            dart.minFalloff = minFalloff;
            AddLoose(dart);
        }
        else
        {
            flying = go.AddComponent<SpeargunSpear>();
            flying.Launch(this, dir * shotSpeed * ShotSpeedMult, shootingLine * LineLengthMult, reelRate * ReelMult, shotDamage * DamageMult, transform);
            flying.minFalloff = minFalloff;
            flying.payoutSpeed = linePayoutSpeed;
            flying.lineStrength = Stats != null && Stats.Skills != null ? Stats.Skills.LineStrengthMult : 1f;
            haveLineSpear = false;   // it's out on the line
        }
        if (sfxSource != null && gunFireSound != null) sfxSource.PlayOneShot(gunFireSound, gunFireVolume);
        gunLoaded = false;
    }

    /// <summary>Called by the line spear once it has been reeled all the way in. The gun then has to be loaded again.</summary>
    public void SpearReturned(SpeargunSpear spear, Fish fish)
    {
        if (fish != null) { fish.Release(); bag.Add(fish); }
        if (spear == flying) flying = null;
        if (UnityEngine.Random.value < lineBreakChance) { if (bag != null) bag.Say("The line harpoon broke."); LineSpearGone(); }
        else haveLineSpear = true;
        RefreshGunArrow();
    }

    List<Renderer> GunArrowRenderers()
    {
        var list = new List<Renderer>();
        if (holder.CurrentModel == null || Weapon != "Speargun") return list;
        foreach (var r in holder.CurrentModel.GetComponentsInChildren<Renderer>(true))
            if (r.name.Contains("Arrow") || (r.transform.parent != null && r.transform.parent.name.Contains("Arrow"))) list.Add(r);
        return list;
    }

    void RefreshGunArrow()
    {
        foreach (var r in GunArrowRenderers()) r.enabled = gunLoaded;
    }

    // ---------- bare hands rig ----------
    void EnsureHandsRig()
    {
        if (handsTarget != null) return;
        Transform cam = holder.cameraTransform;
        if (cam == null) return;
        var mount = cam.Find("WeaponMount");
        handsTarget = new GameObject("Hands Attack Target").transform;
        handsTarget.SetParent(mount != null ? mount : cam, false);
        handsGrip = new GameObject("GripR").transform;
        handsGrip.SetParent(handsTarget, false);
        // A fist punching forward, palm down: the 'handle' the fingers close on runs across the fist.
        handsGrip.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
        handsTargetL = new GameObject("Hands Attack Target L").transform;
        handsTargetL.SetParent(handsTarget.parent, false);
        handsGripL = new GameObject("GripL").transform;
        handsGripL.SetParent(handsTargetL, false);
        handsGripL.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);   // mirror of the right fist
        fishHold = new GameObject("Fish Hold").transform;
        fishHold.SetParent(handsTarget.parent, false);
    }
}
