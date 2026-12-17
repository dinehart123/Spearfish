using System;
using System.Text;
using UnityEngine;

/// <summary>
/// The diver's stats, and the one place the rest of the game reads them from.
///
///   Health   - drops when you are out of air (drowning); comes back slowly with your head out of the water.
///   Oxygen   - drains while your head is under water: a slow trickle just for being there, more for swimming and most for
///              sprinting. Attacks, throwing and reloading cost a bit too. It refills at the surface. Everything is multiplied by
///              how heavy you are (CarryWeight), your wetsuit and, for exertion, your scuba tanks.
///   Damage, swim / sprint / descent speed, visibility, carry capacity - base values (the skill tree changes these) combined
///              with what your gear (PlayerGear) adds.
///
/// Nothing is shown on screen except a dark red tunnel vision when you are nearly out of air. Press [Tab] to see your air and weight,
/// or look at the live numbers in this component while playing.
/// Added to the player automatically by the FishBag; add it yourself to change the settings.
/// </summary>
[DefaultExecutionOrder(60)]
public class PlayerStats : MonoBehaviour
{
    public static PlayerStats Instance { get; private set; }

    [Header("Health")]
    public float maxHealth = 100f;
    [Tooltip("Health you win back per second with your head out of the water")]
    public float surfaceRegen = 2f;
    [Tooltip("Health you lose per second while you are out of air")]
    public float drowningDamage = 10f;

    [Header("Base stats (the skill tree changes these)")]
    [Tooltip("1 = normal, 1.1 = 10% more damage with every weapon")]
    public float damageMultiplier = 1f;
    public float swimSpeedMultiplier = 1f;
    public float sprintSpeedMultiplier = 1f;
    public float descendSpeedMultiplier = 1f;
    public float visibilityMultiplier = 1f;
    [Tooltip("Oxygen when full. 100 lasts about 3 minutes of floating around.")]
    public float oxygenCapacity = 100f;
    [Tooltip("1 = normal, 0.9 = you use 10% less oxygen")]
    public float oxygenUseMultiplier = 1f;
    [Tooltip("Extra kg you can carry")]
    public float carryCapacityBonus = 0f;

    [Header("Oxygen use (units per second, head under water)")]
    [Tooltip("Just being down there")]
    public float restingUse = 0.55f;
    [Tooltip("Hurt divers breathe harder: your air drains this many times faster at zero health. Below 80% health it grows steadily from 1x.")]
    public float lowHealthOxygenUse = 2.5f;
    [Tooltip("Added while swimming at a regular pace")]
    public float swimmingUse = 0.5f;
    [Tooltip("Added while sprint swimming (the most of anything)")]
    public float sprintingUse = 2.4f;
    [Tooltip("Oxygen you get back per second with your head out of the water")]
    public float surfaceRefill = 30f;

    [Header("Oxygen cost of actions (units, each time)")]
    public float sliceCost = 1.2f;
    public float stabCost = 2.5f;
    public float pokeCost = 1f;
    public float jabCost = 3f;
    public float throwCost = 3.5f;
    public float shotCost = 1f;
    public float reloadCost = 2f;
    public float punchCost = 1f;
    public float grabCost = 1.2f;

    [Header("Oxygen bar")]
    [Tooltip("A thin blue bar on the left edge of the screen that follows your oxygen")]
    public bool showOxygenBar = true;
    [Tooltip("Width in pixels")] public float barWidth = 8f;

    [Header("Low air warning")]
    [Tooltip("The edges of the screen darken below this share of your air")]
    [Range(0.05f, 0.5f)] public float warnBelow = 0.25f;

    // ---- live values ----
    public float Health { get; private set; }
    public float Oxygen { get; private set; }

    public event Action Died;

    [Header("Taking damage")]
    [Tooltip("How long (seconds) the screen stays grey and red after a bad hit")] public float hurtFadeSeconds = 2.5f;
    float hurtPulse;
    string lastHurtBy;

    PlayerGear gear;
    PlayerSkills skills;
    FishBag bag;
    PlayerMovement movement;
    CarryWeight carry;
    Texture2D vignette;

    public PlayerSkills Skills { get { if (skills == null) skills = GetComponent<PlayerSkills>(); return skills; } }
    float SK(System.Func<PlayerSkills, float> f, float none) => Skills != null ? f(Skills) : none;

    void Awake()
    {
        Instance = this;
        gear = GetComponent<PlayerGear>();
        bag = GetComponent<FishBag>();
        movement = GetComponent<PlayerMovement>();
        carry = GetComponent<CarryWeight>();
        Health = MaxHealth;
        Oxygen = oxygenCapacity;
    }

    void Start()
    {
        if (gear == null) gear = GetComponent<PlayerGear>();
        if (carry == null) carry = GetComponent<CarryWeight>();
        Oxygen = OxygenMax;
    }

    void OnDestroy() { if (Instance == this) Instance = null; if (vignette != null) Destroy(vignette); }

    // ---------- derived stats ----------

    public float MaxHealth => maxHealth + (Skills != null ? Skills.HealthBonus : 0f);
    public float OxygenMax => Mathf.Max(1f, oxygenCapacity * (gear != null ? gear.OxygenCapacityMult : 1f) * SK(s => s.OxygenCapacityMult, 1f));
    public float OxygenFraction => Oxygen / OxygenMax;
    public float HealthFraction => Health / Mathf.Max(1f, MaxHealth);

    public bool HeadUnderwater
    {
        get
        {
            if (movement == null || movement.playerCamera == null) return false;
            return movement.playerCamera.position.y < movement.waterSurfaceY;
        }
    }

    public float DamageMultiplier => damageMultiplier * SK(s => s.DamageMult, 1f);
    public float VisibilityMultiplier => visibilityMultiplier * (gear != null ? gear.Visibility : 1f) * SK(s => s.VisibilityMult, 1f);
    public float NightLampRestore => gear != null ? gear.NightLight : 0f;
    public float SwimSpeedMultiplier => swimSpeedMultiplier * (gear != null ? gear.SwimMult : 1f) * SK(s => s.SwimMult, 1f);
    public float SprintSpeedMultiplier => sprintSpeedMultiplier * (gear != null ? gear.SprintMult : 1f) * SK(s => s.SprintMult, 1f);
    public float DescendSpeedMultiplier => descendSpeedMultiplier * (gear != null ? gear.DescendMult : 1f) * SK(s => s.DescendMult, 1f);

    public float GearKg => gear != null ? gear.GearKg : 0f;
    /// <summary>Fish plus gear.</summary>
    public float TotalKg => (bag != null ? bag.CarriedKg : 0f) + GearKg;
    public float CarryCapacity => Mathf.Max(1f, (bag != null ? bag.carryCapacity : 20f) + carryCapacityBonus + (gear != null ? gear.CarryBonus : 0f) + SK(s => s.CarryBonus, 0f));

    /// <summary>Everything that uses oxygen is multiplied by this: your base stat, wetsuit and how heavy you are.</summary>
    public float OxygenUseFactor => Mathf.Max(0.05f, oxygenUseMultiplier * (gear != null ? gear.OxygenUse : 1f) * (carry != null ? carry.OxygenUse : 1f) * SK(s => s.OxygenUseMult, 1f));
    /// <summary>Swimming, sprinting and attacks use this (the same plus what scuba tanks save).</summary>
    public float ExertionFactor => OxygenUseFactor * (gear != null ? gear.ExertionUse : 1f);

    // ---------- every frame ----------

    void Update()
    {
        if (movement == null) return;

        // What the stats do to the way you move (PlayerMovement applies these).
        movement.statSwimMultiplier = SwimSpeedMultiplier;
        movement.statSprintMultiplier = SprintSpeedMultiplier;
        movement.statDescendMultiplier = DescendSpeedMultiplier;

        float dt = Time.deltaTime;
        if (hurtPulse > 0f) hurtPulse = Mathf.Max(0f, hurtPulse - dt / Mathf.Max(0.2f, hurtFadeSeconds));
        float max = OxygenMax;
        bool under = HeadUnderwater;

        if (under)
        {
            float rate = restingUse * OxygenUseFactor;
            if (movement.enabled && movement.IsSwimming && movement.IsMoving)
                rate += (movement.IsSprinting ? sprintingUse : swimmingUse) * ExertionFactor;
            rate *= Mathf.Lerp(Mathf.Max(1f, lowHealthOxygenUse), 1f, Mathf.Clamp01(HealthFraction * 1.25f));
            Oxygen -= rate * dt;
        }
        else
        {
            Oxygen = Mathf.MoveTowards(Oxygen, max, surfaceRefill * dt);
        }
        Oxygen = Mathf.Clamp(Oxygen, 0f, max);

        if (under && Oxygen <= 0.001f) Hurt(drowningDamage * dt, true);
        else if (!under && Health < MaxHealth) Health = Mathf.Min(MaxHealth, Health + surfaceRegen * dt);
        if (Skills != null && Health > 0f && Health < MaxHealth) Health = Mathf.Min(MaxHealth, Health + Skills.RegenPerSecond * dt);
    }

    // ---------- things that cost oxygen or health ----------

    /// <summary>Called by WeaponAttacks at the start of every attack, throw and reload.</summary>
    public void SpendForAction(string action)
    {
        float cost;
        switch (action)
        {
            case "Slice": cost = sliceCost; break;
            case "Stab": cost = stabCost; break;
            case "Poke": cost = pokeCost; break;
            case "Jab": cost = jabCost; break;
            case "Throw": cost = throwCost; break;
            case "Shot": cost = shotCost; break;
            case "Load": cost = reloadCost; break;
            case "Punch": cost = punchCost; break;
            case "Grab": cost = grabCost; break;
            default: cost = 1f; break;
        }
        SpendOxygen(cost);
    }

    /// <summary>Takes oxygen for an effort (only counts with your head under water).</summary>
    public void SpendOxygen(float units)
    {
        if (!HeadUnderwater) return;
        Oxygen = Mathf.Max(0f, Oxygen - units * ExertionFactor);
    }

    /// <summary>A night's rest: full health and air.</summary>
    public void Rest()
    {
        Health = MaxHealth;
        Oxygen = OxygenMax;
    }

    public void Heal(float amount)
    {
        if (amount > 0f) Health = Mathf.Min(MaxHealth, Health + amount);
    }

    /// <summary>source: what hurt you (a fish's name), shown when you come to on the boat.</summary>
    public void Hurt(float amount, bool drowning = false, string source = null)
    {
        if (amount <= 0f) return;
        if (!drowning)
        {
            // The screen goes grey and red, more for a bigger hit.
            hurtPulse = Mathf.Clamp01(Mathf.Max(hurtPulse, 0.3f + Mathf.Clamp01(amount / Mathf.Max(1f, MaxHealth * 0.35f)) * 0.7f));
            if (!string.IsNullOrEmpty(source)) lastHurtBy = source;
        }
        Health -= amount;
        if (Health <= 0f) Die(drowning);
    }

    static string WithArticle(string name)
    {
        if (string.IsNullOrEmpty(name)) return "something";
        return ("AEIOUaeiou".IndexOf(name[0]) >= 0 ? "an " : "a ") + name;
    }

    // Running out of health means blacking out and waking on the boat. Drowning also loses your fish, gear, weapons and belt upgrades. Listen to Died to do more.
    void Die(bool drowned)
    {
        Died?.Invoke();
        // However you die, everything you carried is lost.
        if (bag != null) bag.LoseEverything();
        if (gear == null) gear = GetComponent<PlayerGear>();
        if (gear != null) gear.LoseEverything();
        var boat = FindAnyObjectByType<BoatManager>();
        if (boat != null) boat.PlacePlayerOnDeck(0.4f);   // a little higher, so you don't get stuck in the deck
        Health = MaxHealth;
        Oxygen = OxygenMax;
        hurtPulse = 0f;
        string by = lastHurtBy; lastHurtBy = null;
        if (bag != null) bag.Say(drowned ? "You blacked out from drowning. Everything you carried is lost. You came to on the boat."
            : (by != null ? "You were injured by " + WithArticle(by) + ". Everything you carried is lost. You came to on the boat." : "You were badly injured. Everything you carried is lost. You came to on the boat."));
    }

    // ---------- the low-air warning ----------

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (GameMenu.IsOpen || Marketplace.IsOpen) return;

        if (hurtPulse > 0.001f)
        {
            // Hit: the colour drains out of the screen (a grey wash) and the edges go red.
            if (vignette == null) vignette = MakeVignette();
            var oldH = GUI.color;
            GUI.color = new Color(0.42f, 0.42f, 0.42f, hurtPulse * 0.5f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.55f, 0f, 0f, Mathf.Clamp01(hurtPulse * 1.1f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill);
            GUI.color = oldH;
        }

        if (showOxygenBar)
        {
            float h = Screen.height;   // the whole height of the screen, against the left edge
            var back = new Rect(0f, 0f, barWidth, h);
            var old0 = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.35f); GUI.DrawTexture(back, Texture2D.whiteTexture);
            float fill = h * Mathf.Clamp01(OxygenFraction);
            GUI.color = new Color(0.25f, 0.6f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(back.x, back.yMax - fill, back.width, fill), Texture2D.whiteTexture);
            GUI.color = old0;
        }

        if (!HeadUnderwater) return;
        float f = OxygenFraction;
        if (f >= warnBelow) return;

        float k = 1f - f / Mathf.Max(0.01f, warnBelow);                  // 0 at the warning level, 1 when empty
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (3f + 6f * k));
        if (vignette == null) vignette = MakeVignette();
        var old = GUI.color;
        GUI.color = new Color(0.10f, 0f, 0f, Mathf.Clamp01(k * 0.95f * pulse));
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill);
        GUI.color = old;
    }

    static Texture2D MakeVignette()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.25f, d));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }

    // ---------- a readout for the marketplace ----------

    public string Summary()
    {
        var sb = new StringBuilder();
        sb.AppendLine("<b>YOUR DIVER</b>");
        sb.AppendLine();
        float restMinutes = OxygenMax / Mathf.Max(0.01f, restingUse * OxygenUseFactor) / 60f;
        Line(sb, "Health", Mathf.RoundToInt(MaxHealth).ToString());
        Line(sb, "Air", Mathf.RoundToInt(OxygenMax) + "  (" + restMinutes.ToString("0.0") + " min at rest)");
        Line(sb, "Oxygen use", Pct(OxygenUseFactor));
        Line(sb, "Effort air use", Pct(ExertionFactor));
        Line(sb, "Swim speed", Pct(SwimSpeedMultiplier));
        Line(sb, "Sprint speed", Pct(SprintSpeedMultiplier));
        Line(sb, "Descent speed", Pct(DescendSpeedMultiplier));
        Line(sb, "Visibility", Pct(VisibilityMultiplier));
        Line(sb, "Night light", NightLampRestore > 0f ? "wins back " + Mathf.RoundToInt(NightLampRestore * 100f) + "%" : "none");
        Line(sb, "Damage", Pct(DamageMultiplier));
        Line(sb, "Weight", TotalKg.ToString("0.0") + " / " + CarryCapacity.ToString("0") + " kg");
        Line(sb, "  of which gear", GearKg.ToString("0.0") + " kg");
        return sb.ToString();
    }

    static void Line(StringBuilder sb, string label, string value) => sb.AppendLine(label + ":  <color=#ffd75e>" + value + "</color>");
    static string Pct(float multiplier) => (multiplier >= 1f ? "+" : "") + Mathf.RoundToInt((multiplier - 1f) * 100f) + "%";
}
