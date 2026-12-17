using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Experience, levels and the skill tree.
///
/// You get experience by EATING fish: open the belt with [Tab], pick a fish with [Up]/[Down] and press [F]. Bigger fish give more.
/// Every level gives one skill token, which you spend on the Skills tab at the marketplace. Each skill has ranks and
/// can need another skill first. Change the skills, the ranks and what each rank gives in the Inspector (Skills list).
/// PlayerStats, FishBag, WeaponAttacks and the Marketplace read the totals from here.
/// Added to the player automatically by the FishBag.
/// </summary>
[DefaultExecutionOrder(90)]
public class PlayerSkills : MonoBehaviour
{
    public static PlayerSkills Instance { get; private set; }

    public enum Effect { Health, Oxygen, OxygenUse, Carry, Swim, Sprint, Descend, Visibility, Damage, Reel, KillPenalty, Xp, SellValue, Accuracy, LineStrength, ShotSpeed, LineLength, Regen }

    [Serializable]
    public class Skill
    {
        public string id = "";
        public string name = "";
        public string category = "";
        [Tooltip("What one rank does, shown on the Skills tab")] public string description = "";
        public Effect effect;
        [Tooltip("What each rank adds. Health and Carry: kg / points. Everything else: 0.05 = 5%")] public float perRank = 0.05f;
        public int maxRank = 5;
        [Tooltip("Id of the skill you need first (empty = none)")] public string requires = "";
        public int requiresRank = 1;
        [Tooltip("Skill tokens each rank costs")] public int cost = 1;
    }

    [Header("Experience (from eating fish)")]
    [Tooltip("Experience per kg of fish you eat")] public float xpPerKg = 25f;
    [Tooltip("Even a tiny fish gives at least this much")] public float minXpPerFish = 5f;
    [Tooltip("Experience needed to get from level 1 to 2")] public float xpToLevel2 = 100f;
    [Tooltip("Each level needs this much more experience than the one before (a steady climb, not exponential)")] public float xpPerLevelStep = 40f;
    public int maxLevel = 100;
    [Header("Eating")]
    [Tooltip("A fish cooked in the cooler gives this many times the experience (1.6 = 60% more)")] public float cookedXpMultiplier = 1.6f;
    [Tooltip("Health you win back per kg eaten")] public float healPerKg = 6f;
    [Tooltip("Even a tiny fish heals this much")] public float minHeal = 2f;

    [Header("Skills")]
    public List<Skill> skills = DefaultSkills();

    public int Level { get; private set; } = 1;
    public float Xp { get; private set; }
    public int Tokens { get; private set; }
    public float XpToNext => Level >= maxLevel ? 1f : xpToLevel2 + xpPerLevelStep * (Level - 1);

    public event Action Changed;
    public event Action<int> LevelUp;

    readonly Dictionary<string, int> ranks = new Dictionary<string, int>();
    FishBag bag;
    PlayerStats stats;

    [Header("Testing")]
    [Tooltip("In the editor: F9 gives you 100 experience, F10 raises your level by one (which also gives a token)")] public bool debugTokenKey = true;

    void Awake()
    {
        Instance = this;
        bag = GetComponent<FishBag>();
        stats = GetComponent<PlayerStats>();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update()
    {
#if UNITY_EDITOR
        var kb = Keyboard.current;
        if (debugTokenKey && kb != null && kb.f9Key.wasPressedThisFrame) AddXp(100f);
        if (debugTokenKey && kb != null && kb.f10Key.wasPressedThisFrame) AddXp(XpToNext);   // F10 = one level up (a skill token each), editor only
#endif
    }

    // ---------- defaults ----------

    static Skill S(string id, string name, string cat, string desc, Effect e, float per, int max, string req = "", int reqRank = 1)
        => new Skill { id = id, name = name, category = cat, description = desc, effect = e, perRank = per, maxRank = max, requires = req, requiresRank = reqRank };

    public static List<Skill> DefaultSkills()
    {
        return new List<Skill>
        {
            S("vitality", "Vitality", "SURVIVAL", "+10 health", Effect.Health, 10f, 10),
            S("regen", "Regeneration", "SURVIVAL", "+0.1 health per second (slow healing, anywhere)", Effect.Regen, 0.1f, 5, "vitality", 3),
            S("lungs", "Lungs", "SURVIVAL", "+8% air", Effect.Oxygen, 0.08f, 5),
            S("breathing", "Controlled Breathing", "SURVIVAL", "-4% oxygen use", Effect.OxygenUse, 0.04f, 5, "lungs", 2),
            S("strength", "Strong Back", "SURVIVAL", "+2 kg carry capacity", Effect.Carry, 2f, 5),
            S("swimmer", "Swimmer", "SWIMMING", "+3% swim speed", Effect.Swim, 0.03f, 5),
            S("sprinter", "Sprinter", "SWIMMING", "+3% sprint speed", Effect.Sprint, 0.03f, 5, "swimmer", 2),
            S("diver", "Deep Diver", "SWIMMING", "+5% descent speed", Effect.Descend, 0.05f, 3, "swimmer", 1),
            S("eyes", "Sharp Eyes", "SWIMMING", "+4% visibility", Effect.Visibility, 0.04f, 5),
            S("damage", "Hard Hitter", "HUNTING", "+8% damage", Effect.Damage, 0.08f, 5),
            S("reel", "Reel Strength", "HUNTING", "+10% speargun reel-in speed", Effect.Reel, 0.10f, 5, "damage", 1),
            S("careful", "Careful Hunter", "HUNTING", "-15% of the value fish lose when killed", Effect.KillPenalty, 0.15f, 5, "damage", 2),
            S("aim", "Steady Aim", "HUNTING", "-30% speargun bloom (shots go straighter)", Effect.Accuracy, 0.30f, 3),
            S("stablereel", "Stable Reeling", "HUNTING", "+12% line strength (harder to snap)", Effect.LineStrength, 0.12f, 3, "reel", 1),
            S("shotspeed", "Power Shot", "HUNTING", "+8% shot speed (and so distance) for darts and line harpoons", Effect.ShotSpeed, 0.08f, 5, "damage", 1),
            S("longline", "Long Line", "HUNTING", "+10% reel distance (line length)", Effect.LineLength, 0.10f, 5, "reel", 1),
            S("digestion", "Good Digestion", "ECONOMY", "+10% experience from eating", Effect.Xp, 0.10f, 5),
            S("haggler", "Haggler", "ECONOMY", "+4% sell value", Effect.SellValue, 0.04f, 5, "digestion", 1),
        };
    }

    // ---------- ranks and totals ----------

    public int Rank(string id) => id != null && ranks.TryGetValue(id, out int r) ? r : 0;
    public Skill Find(string id) { foreach (var s in skills) if (s != null && s.id == id) return s; return null; }

    float Sum(Effect e)
    {
        float total = 0f;
        foreach (var s in skills) if (s != null && s.effect == e) total += Rank(s.id) * s.perRank;
        return total;
    }

    public float HealthBonus => Sum(Effect.Health);
    /// <summary>Health won back each second, anywhere (the Regeneration skill).</summary>
    public float RegenPerSecond => Sum(Effect.Regen);
    public float OxygenCapacityMult => 1f + Sum(Effect.Oxygen);
    public float OxygenUseMult => Mathf.Max(0.2f, 1f - Sum(Effect.OxygenUse));
    public float CarryBonus => Sum(Effect.Carry);
    public float SwimMult => 1f + Sum(Effect.Swim);
    public float SprintMult => 1f + Sum(Effect.Sprint);
    public float DescendMult => 1f + Sum(Effect.Descend);
    public float VisibilityMult => 1f + Sum(Effect.Visibility);
    public float DamageMult => 1f + Sum(Effect.Damage);
    public float ReelMult => 1f + Sum(Effect.Reel);
    /// <summary>Multiplies the value a fish loses for being killed (1 = all of it).</summary>
    public float KillPenaltyMult => Mathf.Clamp01(1f - Sum(Effect.KillPenalty));
    /// <summary>Multiplies the speargun's bloom (1 = all of it, lower = straighter shots).</summary>
    public float AccuracyMult => Mathf.Max(0.05f, 1f - Sum(Effect.Accuracy));
    /// <summary>Multiplies how much pull the speargun line takes before it snaps.</summary>
    public float LineStrengthMult => 1f + Sum(Effect.LineStrength);
    public float ShotSpeedMult => 1f + Sum(Effect.ShotSpeed);
    public float LineLengthMult => 1f + Sum(Effect.LineLength);
    public float XpMult => 1f + Sum(Effect.Xp);
    public float SellMult => 1f + Sum(Effect.SellValue);

    /// <summary>Why a skill can't be raised right now (null = it can).</summary>
    public string WhyNot(Skill s)
    {
        if (Rank(s.id) >= s.maxRank) return "Maxed";
        if (!string.IsNullOrEmpty(s.requires))
        {
            var need = Find(s.requires);
            if (need != null && Rank(s.requires) < s.requiresRank) return "Needs " + need.name + " " + s.requiresRank;
        }
        if (Tokens < s.cost) return "No skill token";
        return null;
    }

    public bool Spend(Skill s)
    {
        if (s == null || WhyNot(s) != null) return false;
        Tokens -= s.cost;
        ranks[s.id] = Rank(s.id) + 1;
        Changed?.Invoke();
        return true;
    }

    // ---------- experience ----------

    public void AddXp(float amount)
    {
        if (amount <= 0f) return;
        Xp += amount;
        while (Level < maxLevel && Xp >= XpToNext)
        {
            Xp -= XpToNext;
            Level++;
            Tokens++;
            LevelUp?.Invoke(Level);
            if (bag != null) bag.Say("Level " + Level + "!  You earned a skill token (spend it at the marketplace).");
        }
        if (Level >= maxLevel) Xp = 0f;
        Changed?.Invoke();
    }

    /// <summary>Eats a fish off your belt: experience and a little health. The fish is gone.</summary>
    public bool Eat(FishBag.Catch c)
    {
        if (bag == null || c == null) return false;
        if (c.towed) { bag.Say("That is too big to eat."); return false; }
        var gear = GetComponent<PlayerGear>();
        float gain = Mathf.Max(minXpPerFish, c.kg * xpPerKg * bag.Lookup(c.species).xpMultiplier) * XpMult * (1f + (gear != null ? gear.EatXpBonus : 0f)) * (c.cooked ? cookedXpMultiplier : 1f);
        float heal = Mathf.Max(minHeal, c.kg * healPerKg);
        string sp = c.species;
        bag.Consume(c);
        if (stats == null) stats = GetComponent<PlayerStats>();
        if (stats != null) stats.Heal(heal);
        bag.Say("Ate the " + sp + "  (+" + Mathf.RoundToInt(gain) + " xp)");
        AddXp(gain);
        return true;
    }
}
