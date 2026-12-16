using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The fish you are carrying on this dive.
///
/// The belt has a limited number of slots (one per fish); bigger belts are bought at the boat (Belt Tiers below,
/// BoatDock's [U] Upgrades panel). When the belt is full a catch can't be clipped on: it drops instead.
/// Drop(...) takes a fish off the belt again (the Tab list in CatchHud uses it).
///
/// Every catch is weighed and priced (Species Prices below), clipped to the stringer on your belt (FishStringer) and
/// slows you down by its weight (CarryWeight). The very big creatures (Tow ticked) don't fit on a belt: they are towed
/// behind you on a rope instead, and only one at a time. Sell everything at the boat (BoatDock).
///
/// The helpers (FishStringer, CarryWeight, CatchHud, PlayerWallet, BoatDock, BoatWaypoint) are added to the player automatically when
/// the game starts. To change their settings, add them to the player yourself (Add Component) and save the scene.
/// Listen to Added / CatchAdded / Sold to hook up more UI, sounds, saving...
/// </summary>
public class FishBag : MonoBehaviour
{
    [Serializable]
    public class SpeciesPrice
    {
        [Tooltip("Must match the Species Name on the fish's Fish component")]
        public string speciesName;
        [Tooltip("Weight (kg) of the smallest fish of this species")]
        public float minKg;
        [Tooltip("Weight (kg) of the largest fish of this species")]
        public float maxKg;
        [Tooltip("What the boat pays per kg")]
        public float pricePerKg;
        [Tooltip("Too big for the belt: towed behind you on a rope instead (one at a time)")]
        public bool tow;

        public SpeciesPrice() { }
        public SpeciesPrice(string name, float minKg, float maxKg, float pricePerKg, bool tow = false)
        { speciesName = name; this.minKg = minKg; this.maxKg = maxKg; this.pricePerKg = pricePerKg; this.tow = tow; }
    }

    [Serializable]
    public class BeltTier
    {
        public string name;
        [Tooltip("How many fish fit on this belt")]
        public int slots;
        [Tooltip("Price at the boat (the first belt is the one you start with)")]
        public int price;

        public BeltTier() { }
        public BeltTier(string name, int slots, int price) { this.name = name; this.slots = slots; this.price = price; }
    }

    /// <summary>One fish you are carrying.</summary>
    public class Catch
    {
        public Fish fish;
        public string species;
        public float kg;
        public int value;
        public bool towed;
    }

    [Tooltip("Write each catch to the Console.")]
    public bool logCatches = true;

    [Header("Carrying")]
    [Tooltip("Kilograms you can carry before the weight really slows you down. Raise it with upgrades.")]
    public float carryCapacity = 20f;
    [Tooltip("Share of a towed creature's weight that counts against you (the water holds up the rest)")]
    [Range(0f, 1f)] public float towWeightShare = 0.05f;

    [Header("Belt")]
    [Tooltip("The belts you can own, from the starting one up. Each holds Slots fish; buy the next one at the boat.")]
    public List<BeltTier> beltTiers = DefaultBelts();
    [Tooltip("Which belt you have (0 = the first in the list)")]
    public int beltLevel = 0;

    [Header("Species Prices")]
    [Tooltip("Weight range and price for each species, matched by Species Name. These are starting numbers: tune them freely.")]
    public List<SpeciesPrice> species = DefaultSpecies();
    [Tooltip("Used for any species that isn't in the list above")]
    public SpeciesPrice otherSpecies = new SpeciesPrice("(any other)", 0.5f, 3f, 5f);

    readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    readonly List<Fish> fish = new List<Fish>();
    readonly List<Catch> catches = new List<Catch>();
    Dictionary<string, Vector2> lengthRanges;   // species -> (shortest, longest) body length in the world, from the FishSpawner
    FishStringer stringer;

    public int Count => fish.Count;
    public IReadOnlyDictionary<string, int> CountsBySpecies => counts;
    public IReadOnlyList<Fish> Caught => fish;
    public IReadOnlyList<Catch> Catches => catches;
    /// <summary>Real weight of everything you carry and tow (kg).</summary>
    public float TotalKg { get; private set; }
    /// <summary>The weight that slows you down: the belt plus a share of anything towed (kg).</summary>
    public float CarriedKg { get; private set; }
    /// <summary>What the boat would pay for the whole catch.</summary>
    public int TotalValue { get; private set; }
    public Catch Towed { get; private set; }
    public bool IsTowing => Towed != null;

    public BeltTier Belt => beltTiers.Count > 0 ? beltTiers[Mathf.Clamp(beltLevel, 0, beltTiers.Count - 1)] : null;
    public BeltTier NextBelt => beltLevel + 1 < beltTiers.Count ? beltTiers[beltLevel + 1] : null;
    public int BeltSlots => Belt != null ? Mathf.Max(1, Belt.slots) : 4;
    /// <summary>Fish on the belt (a towed creature doesn't use a slot).</summary>
    public int BeltUsed => fish.Count - (IsTowing ? 1 : 0);
    public bool BeltFull => BeltUsed >= BeltSlots;

    public event Action<Fish> Added;
    public event Action<Catch> CatchAdded;
    /// <summary>(number of fish, money) after selling at the boat.</summary>
    public event Action<int, int> Sold;
    /// <summary>Short messages for the screen ("Already towing...").</summary>
    public event Action<string> Message;
    /// <summary>A fish was taken off the belt (or the tow rope was cut).</summary>
    public event Action<Catch> Dropped;
    /// <summary>A bigger belt was bought (new tier).</summary>
    public event Action<BeltTier> BeltUpgraded;

    void Awake()
    {
        stringer = Need<FishStringer>();
        Need<CarryWeight>();
        Need<CatchHud>();
        Need<PlayerWallet>();
        Need<BoatDock>();
        Need<BoatWaypoint>();
    }

    T Need<T>() where T : Component
    {
        var c = GetComponent<T>();
        return c != null ? c : gameObject.AddComponent<T>();
    }

    public void Say(string text) => Message?.Invoke(text);

    public void Add(Fish f)
    {
        if (f == null || fish.Contains(f)) return;
        string sp = string.IsNullOrEmpty(f.speciesName) ? f.name : f.speciesName;
        SpeciesPrice price = Lookup(sp);

        if (price.tow && IsTowing)
        {
            // Only one big creature on the rope at a time. This one stays where it is: dead ones sink, live ones swim off.
            if (f.IsGrabbed) f.Release();
            Say("Already towing a " + Towed.species + ". Sell it at the boat first.");
            return;
        }
        if (!price.tow && BeltFull)
        {
            // No room: the fish drops (a dead one sinks, so you can come back for it; a live one swims off).
            if (f.IsGrabbed) f.Release();
            Say("Belt full (" + BeltUsed + "/" + BeltSlots + "). Drop a fish [Tab] or sell at the boat.");
            return;
        }

        // Clipped on = dispatched. Kill first, so letting go of it doesn't wake its swimming up again.
        if (f.IsAlive) f.Kill();
        if (f.IsGrabbed) f.Release();

        var c = new Catch { fish = f, species = sp, kg = WeightOf(f, sp, price), towed = price.tow };
        c.value = Mathf.Max(1, Mathf.RoundToInt(c.kg * price.pricePerKg));
        catches.Add(c);
        fish.Add(f);
        counts[sp] = counts.TryGetValue(sp, out int n) ? n + 1 : 1;
        if (c.towed) Towed = c;
        Recount();

        if (stringer != null) stringer.Attach(f, c.towed);
        else f.gameObject.SetActive(false);

        Added?.Invoke(f);
        CatchAdded?.Invoke(c);
        if (logCatches) Debug.Log("Caught a " + sp + ", " + c.kg.ToString("0.00") + " kg, $" + c.value + " (" + fish.Count + " fish, " + TotalKg.ToString("0.0") + " kg).", this);
    }

    /// <summary>Takes a fish off the belt (or cuts the tow rope). It drops and sinks; you can grab it again by hand.</summary>
    public void Drop(Catch c)
    {
        if (c == null || !catches.Contains(c)) return;
        catches.Remove(c);
        if (c.fish != null)
        {
            fish.Remove(c.fish);
            if (stringer != null) stringer.Detach(c.fish);
            if (c.fish.IsGrabbed) c.fish.Release();
        }
        if (counts.TryGetValue(c.species, out int n)) { if (n <= 1) counts.Remove(c.species); else counts[c.species] = n - 1; }
        if (Towed == c) Towed = null;
        Recount();
        Dropped?.Invoke(c);
        Say((c.towed ? "Cut loose: " : "Dropped: ") + c.species);
    }

    /// <summary>Buys the next belt with money from the wallet. Returns false if there is none or you can't afford it.</summary>
    public bool UpgradeBelt(PlayerWallet wallet)
    {
        var next = NextBelt;
        if (next == null) { Say("You already have the best belt."); return false; }
        if (wallet == null || !wallet.Spend(next.price)) { Say("Not enough money for the " + next.name + " ($" + next.price + ")."); return false; }
        beltLevel++;
        BeltUpgraded?.Invoke(next);
        Say("New belt: " + next.name + " (" + next.slots + " slots)");
        return true;
    }

    /// <summary>Sells the whole catch: the fish are removed and their total value is returned.</summary>
    public int SellAll()
    {
        int money = TotalValue, n = catches.Count;
        if (stringer != null) stringer.Clear();
        foreach (var c in catches) if (c.fish != null) Destroy(c.fish.gameObject);
        catches.Clear();
        fish.Clear();
        counts.Clear();
        Towed = null;
        Recount();
        if (n > 0) Sold?.Invoke(n, money);
        return money;
    }

    void Recount()
    {
        float total = 0f, carried = 0f; int value = 0;
        foreach (var c in catches)
        {
            total += c.kg;
            carried += c.towed ? c.kg * towWeightShare : c.kg;
            value += c.value;
        }
        TotalKg = total; CarriedKg = carried; TotalValue = value;
    }

    public SpeciesPrice Lookup(string sp)
    {
        foreach (var s in species)
            if (s != null && string.Equals(s.speciesName, sp, StringComparison.OrdinalIgnoreCase)) return s;
        return otherSpecies;
    }

    // Bigger fish of a species weigh more. Weight grows with the cube of length, so the size within the species'
    // length range is mapped onto the weight range along a cube-root curve.
    float WeightOf(Fish f, string sp, SpeciesPrice price)
    {
        float length = f.transform.lossyScale.x;   // fish models are 1 m long at scale 1
        float t = 0.5f;
        if (TryGetLengthRange(sp, out Vector2 range) && range.y > range.x + 0.001f)
            t = Mathf.Clamp01((length - range.x) / (range.y - range.x));
        float a = Mathf.Pow(Mathf.Max(0.001f, price.minKg), 1f / 3f);
        float b = Mathf.Pow(Mathf.Max(0.001f, Mathf.Max(price.minKg, price.maxKg)), 1f / 3f);
        float r = Mathf.Lerp(a, b, t);
        return r * r * r;
    }

    bool TryGetLengthRange(string sp, out Vector2 range)
    {
        if (lengthRanges == null)
        {
            lengthRanges = new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase);
            foreach (var spawner in FindObjectsByType<FishSpawner>(FindObjectsSortMode.None))
                foreach (var e in spawner.species)
                {
                    if (e == null || e.prefab == null) continue;
                    var proto = e.prefab.GetComponentInChildren<Fish>(true);
                    if (proto == null || string.IsNullOrEmpty(proto.speciesName)) continue;
                    float m = e.useGlobalSizeMultiplier ? spawner.sizeMultiplier : 1f;
                    lengthRanges[proto.speciesName] = new Vector2(e.minimumLength * m, Mathf.Max(e.minimumLength, e.maximumLength) * m);
                }
        }
        return lengthRanges.TryGetValue(sp, out range);
    }

    static List<BeltTier> DefaultBelts() => new List<BeltTier>
    {
        new BeltTier("Basic Stringer", 4, 0),
        new BeltTier("Heavy Stringer", 6, 150),
        new BeltTier("Mesh Catch Bag", 10, 400),
        new BeltTier("Pro Catch Bag", 15, 900),
    };

    // Starting numbers. Small reef fish are light but pricey per kg; the giants are cheap per kg but heavy.
    static List<SpeciesPrice> DefaultSpecies() => new List<SpeciesPrice>
    {
        new SpeciesPrice("Largemouth Bass", 0.5f, 4.5f, 6f),
        new SpeciesPrice("Rainbow Trout",   0.4f, 3f,   8f),
        new SpeciesPrice("Angelfish",       0.3f, 1.5f, 14f),
        new SpeciesPrice("Anglerfish",      2f,   12f,  20f),
        new SpeciesPrice("Betta",           0.01f, 0.04f, 250f),
        new SpeciesPrice("Blue Tang",       0.2f, 0.6f, 25f),
        new SpeciesPrice("Clownfish",       0.05f, 0.25f, 40f),
        new SpeciesPrice("Lionfish",        0.3f, 1.2f, 22f),
        new SpeciesPrice("Mandarinfish",    0.02f, 0.06f, 150f),
        new SpeciesPrice("Moray Eel",       2f,   12f,  9f),
        new SpeciesPrice("Piranha",         0.3f, 1.5f, 12f),
        new SpeciesPrice("Seahorse",        0.01f, 0.03f, 300f),
        new SpeciesPrice("Manta Ray",       300f, 1400f, 3f, true),
        new SpeciesPrice("Ocean Sunfish",   250f, 1000f, 2f, true),
    };
}
