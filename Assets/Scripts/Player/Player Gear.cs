using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Everything you can buy at the marketplace, and what you own.
///
/// Gear goes in slots, one piece per slot (you can switch between pieces you own at the marketplace):
///   Face (goggles, mask), Light (head lamp), Suit (3mm / 6mm wetsuit), Fins (board / dive / hybrid), Weights, Scuba tanks.
/// Weapons (knife, spear, speargun) are unlocked when bought, and the speargun's two kinds of ammo are bought separately.
/// Belts and the boat beacon are bought from the FishBag and BoatWaypoint tiers (the marketplace lists them too).
///
/// Each item lists its effects (visibility, oxygen, speeds, weight ...). They are added up here and PlayerStats turns them into
/// what the game uses. Change prices, weights and effects in the Items list in the Inspector.
/// [G] drops your diving weights in the water (DroppedWeights): swim down to them and press [E] to put them back on.
/// Added to the player automatically by the FishBag; add it yourself to change the settings.
/// </summary>
[DefaultExecutionOrder(100)]
public class PlayerGear : MonoBehaviour
{
    public enum Slot { Face, Light, Suit, Fins, Weights, Tank, Weapon, Ammo, Cooling, Kitchen }

    [Serializable]
    public class Item
    {
        public string id = "";
        public string name = "";
        public Slot slot;
        [TextArea(1, 3)] public string description = "";
        public int price;
        [Tooltip("kg this adds to the weight you carry while you have it (weapons: once bought, gear: while worn)")]
        public float weightKg;
        [Header("Effects (added to the other gear you wear)")]
        [Tooltip("0.15 = you see 15% farther underwater")] public float visibility;
        [Tooltip("Share of what the night takes away from your underwater visibility that this wins back (0.5 = half)")] public float nightLight;
        [Tooltip("0.1 = you use 10% less oxygen for everything")] public float oxygenSavings;
        [Tooltip("1.5 = 150% more oxygen")] public float oxygenCapacity;
        [Tooltip("0.25 = swimming, sprinting and attacks use 25% less oxygen (on top of the above)")] public float exertionSavings;
        [Tooltip("0.2 = 20% faster regular swimming (negative = slower)")] public float swimSpeed;
        [Tooltip("0.25 = 25% faster sprint swimming (negative = slower)")] public float sprintSpeed;
        [Tooltip("0.5 = 50% faster going down")] public float descendSpeed;
        [Tooltip("Extra kg you can carry before it slows you")] public float carryCapacity;
        [Tooltip("0.4 = fish in the boat's cooler lose value 40% slower")] public float coolerSavings;
        [Tooltip("0.05 = 5% more experience from eating fish (every kitchen item you own counts)")] public float eatXp;
        [Header("Needs")]
        [Tooltip("Id of the item you must own first (empty = none)")] public string requires = "";
        [Header("Weapons and ammo")]
        [Tooltip("Weapons: the name of the WeaponHolder slot it unlocks (Knife, Spear, Speargun)")] public string weapon = "";
        [Tooltip("Ammo: harpoon darts (bullet shot) you get per purchase.")] public int bolts;
        [Tooltip("Ammo: line harpoons (fishing shot) you get per purchase. They can break.")] public int lineSpears;
    }

    [Header("Testing")]
    [Tooltip("Start with the knife, spear, speargun and its ammo instead of buying them")]
    public bool startWithAllWeapons = false;

    [Header("Ammo weight (kg each, you carry what you have)")]
    public float dartKg = 0.15f;
    public float lineSpearKg = 0.3f;

    [Header("Items for sale")]
    public List<Item> items = DefaultItems();

    [Header("Belts (slots and prices come from the FishBag's Belt Tiers)")]
    [Tooltip("Extra kg you can carry with each belt, starting belt first")]
    public float[] beltCapacity = { 0f, 4f, 8f, 12f };
    [Tooltip("Weight of each belt in kg, starting belt first")]
    public float[] beltKg = { 0.3f, 0.5f, 0.8f, 1.2f };

    // ---- what the gear adds up to (read by PlayerStats) ----
    public float Visibility { get; private set; } = 1f;
    public float NightLight { get; private set; }
    public float OxygenUse { get; private set; } = 1f;
    public float OxygenCapacityMult { get; private set; } = 1f;
    public float ExertionUse { get; private set; } = 1f;
    public float SwimMult { get; private set; } = 1f;
    public float SprintMult { get; private set; } = 1f;
    public float DescendMult { get; private set; } = 1f;
    public float GearKg { get; private set; }
    public float CarryBonus { get; private set; }
    /// <summary>Share of the value loss in the boat's cooler that the cooling upgrades take away.</summary>
    public float CoolerSavings { get; private set; }
    /// <summary>Extra experience from eating, from the kitchen items you own (0.1 = 10%).</summary>
    public float EatXpBonus { get; private set; }

    public event Action Changed;

    readonly HashSet<string> owned = new HashSet<string>();
    readonly Dictionary<Slot, string> equipped = new Dictionary<Slot, string>();
    FishBag bag;
    WeaponHolder holder;
    WeaponAttacks attacks;
    PlayerMovement movement;

    void Awake()
    {
        bag = GetComponent<FishBag>();
        holder = GetComponent<WeaponHolder>();
        attacks = GetComponent<WeaponAttacks>();
        movement = GetComponent<PlayerMovement>();
    }

    void Start()
    {
        if (holder == null) holder = GetComponent<WeaponHolder>();
        if (attacks == null) attacks = GetComponent<WeaponAttacks>();

        if (startWithAllWeapons)
        {
            foreach (var it in items)
                if (it.slot == Slot.Weapon || (it.slot == Slot.Ammo && it.bolts == 0 && it.lineSpears == 0)) owned.Add(it.id);
        }
        else
        {
            // Only the bare hands to begin with: the rest is bought at the marketplace.
            if (holder != null)
            {
                foreach (var it in items)
                {
                    if (it.slot != Slot.Weapon) continue;
                    int i = holder.slots.FindIndex(s => s.name == it.weapon);
                    if (i > 0) holder.slots[i].unlocked = false;
                }
                if (holder.Current > 0 && holder.Current < holder.slots.Count && !holder.slots[holder.Current].unlocked) holder.Equip(0);
            }
            if (attacks != null) attacks.SetAmmo(0, false);
        }
        Recalculate();
    }

    void Update()
    {
        Recalculate();   // cheap, and keeps up with belts bought through the FishBag
        var kb = Keyboard.current;
        if (kb != null && kb.gKey.wasPressedThisFrame && !GameMenu.IsOpen && !Marketplace.IsOpen
            && movement != null && movement.IsSwimming && Cursor.lockState == CursorLockMode.Locked)
            DropWeights();
    }

    // ---------- queries ----------

    public Item Find(string id)
    {
        foreach (var it in items) if (it.id == id) return it;
        return null;
    }

    public bool Owns(string id) => !string.IsNullOrEmpty(id) && owned.Contains(id);

    public static bool IsGearSlot(Slot s) => s != Slot.Weapon && s != Slot.Ammo && s != Slot.Cooling && s != Slot.Kitchen;

    public bool IsEquipped(Item it) => it != null && equipped.TryGetValue(it.slot, out var id) && id == it.id;

    public bool WeightsEquipped => equipped.TryGetValue(Slot.Weights, out var id) && !string.IsNullOrEmpty(id);

    /// <summary>Null if you can buy it, otherwise what is missing.</summary>
    public string WhyNot(Item it)
    {
        if (!string.IsNullOrEmpty(it.requires) && !Owns(it.requires))
        {
            var r = Find(it.requires);
            return "You need the " + (r != null ? r.name : it.requires) + " first.";
        }
        return null;
    }

    // ---------- buying ----------

    /// <summary>Buys an item with the wallet's money. Returns what to tell the player.</summary>
    public string Buy(Item it, PlayerWallet wallet)
    {
        if (it == null) return "";
        bool reusable = it.slot != Slot.Ammo || (it.bolts == 0 && it.lineSpears == 0);
        if (reusable && Owns(it.id)) return "You already own the " + it.name + ".";
        string why = WhyNot(it);
        if (why != null) return why;
        if (wallet == null || !wallet.Spend(it.price)) return "Not enough money for the " + it.name + " ($" + it.price + ").";

        switch (it.slot)
        {
            case Slot.Weapon:
                owned.Add(it.id);
                if (holder != null) holder.Unlock(holder.slots.FindIndex(s => s.name == it.weapon));
                break;
            case Slot.Ammo:
                if (it.bolts > 0) { if (attacks != null) attacks.AddDarts(it.bolts); }
                else if (it.lineSpears > 0) { if (attacks != null) attacks.AddLineSpears(it.lineSpears); }
                else { owned.Add(it.id); if (attacks != null) attacks.GiveLineSpear(); }
                break;
            default:
                owned.Add(it.id);
                equipped[it.slot] = it.id;
                break;
        }
        Recalculate();
        Changed?.Invoke();
        return "Bought: " + it.name;
    }

    /// <summary>Wear a piece of gear you own (it takes the place of what you wear in that slot).</summary>
    public void Equip(Item it)
    {
        if (it == null || !IsGearSlot(it.slot) || !Owns(it.id)) return;
        equipped[it.slot] = it.id;
        Recalculate();
        Changed?.Invoke();
    }

    /// <summary>Drowning: everything you bought is gone (gear, weapons, ammo). Back to bare hands.</summary>
    public void LoseEverything()
    {
        owned.Clear();
        equipped.Clear();
        foreach (var w in FindObjectsByType<DroppedWeights>(FindObjectsSortMode.None)) Destroy(w.gameObject);
        if (holder != null)
        {
            foreach (var it in items)
            {
                if (it.slot != Slot.Weapon) continue;
                int i = holder.slots.FindIndex(s => s.name == it.weapon);
                if (i > 0) holder.slots[i].unlocked = false;
            }
            if (holder.Current > 0) holder.Equip(0);
        }
        if (attacks != null) attacks.SetAmmo(0, false);
        Recalculate();
        Changed?.Invoke();
    }

    // ---------- the diving weights ----------

    /// <summary>Takes the weights off and lets them sink. You have to swim down to them to wear them again.</summary>
    public bool DropWeights()
    {
        if (!equipped.TryGetValue(Slot.Weights, out var id) || string.IsNullOrEmpty(id)) return false;
        var item = Find(id);
        equipped.Remove(Slot.Weights);
        owned.Remove(id);
        Recalculate();

        Transform cam = movement != null && movement.playerCamera != null ? movement.playerCamera : transform;
        Vector3 at = cam.position + cam.forward * 0.5f - Vector3.up * 0.5f;
        DroppedWeights.Spawn(at, this, id);
        if (bag != null) bag.Say("Dropped your " + (item != null ? item.name.ToLower() : "weights") + ". Swim down to them and press [E] to put them back on.");
        Changed?.Invoke();
        return true;
    }

    public void Restore(string id)
    {
        var item = Find(id);
        if (item == null) return;
        owned.Add(id);
        equipped[item.slot] = id;
        Recalculate();
        if (bag != null) bag.Say("Weights back on.");
        Changed?.Invoke();
    }

    // ---------- adding it all up ----------

    void Recalculate()
    {
        float vis = 0f, night = 0f, oxy = 0f, cap = 0f, exert = 0f, swim = 0f, sprint = 0f, desc = 0f, kg = 0f, carry = 0f, cool = 0f;
        foreach (var kv in equipped)
        {
            var it = Find(kv.Value);
            if (it == null) continue;
            vis += it.visibility; night += it.nightLight; oxy += it.oxygenSavings; cap += it.oxygenCapacity;
            exert += it.exertionSavings; swim += it.swimSpeed; sprint += it.sprintSpeed; desc += it.descendSpeed;
            kg += it.weightKg; carry += it.carryCapacity; cool += it.coolerSavings;
        }
        foreach (var it in items)
            if (it.slot == Slot.Weapon && owned.Contains(it.id)) kg += it.weightKg;   // what you own, you carry

        float eat = 0f;
        foreach (var it in items)
            if (it.slot == Slot.Kitchen && owned.Contains(it.id)) eat += it.eatXp;
        EatXpBonus = eat;

        if (attacks != null) kg += attacks.Darts * dartKg + attacks.LineSpearCount * lineSpearKg;

        if (bag == null) bag = GetComponent<FishBag>();
        if (bag != null && bag.beltTiers.Count > 0)
        {
            int level = Mathf.Clamp(bag.beltLevel, 0, bag.beltTiers.Count - 1);
            if (beltCapacity != null && level < beltCapacity.Length) carry += beltCapacity[level];
            if (beltKg != null && level < beltKg.Length) kg += beltKg[level];
        }

        Visibility = Mathf.Max(0.2f, 1f + vis);
        NightLight = Mathf.Clamp01(night);
        OxygenUse = Mathf.Max(0.2f, 1f - oxy);
        OxygenCapacityMult = Mathf.Max(0.2f, 1f + cap);
        ExertionUse = Mathf.Max(0.2f, 1f - exert);
        SwimMult = Mathf.Max(0.3f, 1f + swim);
        SprintMult = Mathf.Max(0.3f, 1f + sprint);
        DescendMult = Mathf.Max(0.3f, 1f + desc);
        GearKg = kg;
        CarryBonus = carry;
        CoolerSavings = Mathf.Clamp(cool, 0f, 0.95f);
    }

    // ---------- the shop's starting list ----------

    static List<Item> DefaultItems() => new List<Item>
    {
        new Item { id = "goggles", name = "Dive Goggles", slot = Slot.Face, price = 120, weightKg = 0.1f, visibility = 0.15f,
                   description = "See 15% farther underwater." },
        new Item { id = "mask", name = "Dive Mask", slot = Slot.Face, price = 300, weightKg = 0.25f, visibility = 0.30f,
                   description = "A proper mask: see 30% farther underwater." },
        new Item { id = "headlamp", name = "Head Lamp", slot = Slot.Light, price = 350, weightKg = 0.4f, nightLight = 0.5f,
                   description = "Wins back half of the visibility that night takes away." },
        new Item { id = "wetsuit3", name = "3mm Wetsuit", slot = Slot.Suit, price = 400, weightKg = 1.2f, oxygenSavings = 0.10f,
                   description = "Uses 10% less oxygen." },
        new Item { id = "wetsuit6", name = "6mm Wetsuit", slot = Slot.Suit, price = 900, weightKg = 2.2f, oxygenSavings = 0.20f,
                   description = "Uses 20% less oxygen." },
        new Item { id = "boardfins", name = "Board Fins", slot = Slot.Fins, price = 350, weightKg = 0.8f, sprintSpeed = 0.25f,
                   description = "Sprint 25% faster." },
        new Item { id = "divefins", name = "Dive Fins", slot = Slot.Fins, price = 350, weightKg = 0.9f, swimSpeed = 0.20f,
                   description = "Swim 20% faster at a regular pace." },
        new Item { id = "hybridfins", name = "Hybrid Fins", slot = Slot.Fins, price = 550, weightKg = 0.85f, swimSpeed = 0.12f, sprintSpeed = 0.15f,
                   description = "Swim 12% and sprint 15% faster: both, but a little less than the specialists." },
        new Item { id = "weights", name = "Diving Weights", slot = Slot.Weights, price = 200, weightKg = 4f, descendSpeed = 0.5f,
                   description = "Go down 50% faster. Heavy: press [G] in the water to drop them." },
        new Item { id = "tank1", name = "Scuba Tank", slot = Slot.Tank, price = 2500, weightKg = 7f, oxygenCapacity = 1.5f, exertionSavings = 0.25f,
                   swimSpeed = -0.08f, sprintSpeed = -0.12f,
                   description = "2.5x the air and swimming tires you 25% less, but it is heavy and slows you down." },
        new Item { id = "tank2", name = "Twin Scuba Tanks", slot = Slot.Tank, price = 6000, weightKg = 12f, oxygenCapacity = 3f, exertionSavings = 0.40f,
                   swimSpeed = -0.15f, sprintSpeed = -0.22f, requires = "tank1",
                   description = "4x the air and swimming tires you 40% less, but much heavier and slower." },
        new Item { id = "cooler1", name = "Ice Packs", slot = Slot.Cooling, price = 400, coolerSavings = 0.40f,
                   description = "Fish in the boat's cooler lose value 40% slower." },
        new Item { id = "cooler2", name = "Insulated Liner", slot = Slot.Cooling, price = 1200, coolerSavings = 0.70f, requires = "cooler1",
                   description = "Fish in the boat's cooler lose value 70% slower." },
        new Item { id = "cooler3", name = "Refrigeration Unit", slot = Slot.Cooling, price = 3500, coolerSavings = 0.90f, requires = "cooler2",
                   description = "Fish in the boat's cooler hardly lose any value." },
        new Item { id = "sauce", name = "Sauce Kit", slot = Slot.Kitchen, price = 150, eatXp = 0.05f,
                   description = "Fish taste better: +5% experience from eating. Kitchen items add up." },
        new Item { id = "ricecooker", name = "Rice Cooker", slot = Slot.Kitchen, price = 400, eatXp = 0.08f,
                   description = "A proper meal: +8% experience from eating." },
        new Item { id = "grill", name = "Portable Grill", slot = Slot.Kitchen, price = 900, eatXp = 0.12f,
                   description = "Grilled on deck: +12% experience from eating." },
        new Item { id = "knife", name = "Dive Knife", slot = Slot.Weapon, price = 80, weightKg = 0.4f, weapon = "Knife",
                   description = "Slice (left click) and stab (right click)." },
        new Item { id = "spear", name = "Hunting Spear", slot = Slot.Weapon, price = 250, weightKg = 1.5f, weapon = "Spear",
                   description = "Poke, charged jab, and throw." },
        new Item { id = "speargun", name = "Speargun", slot = Slot.Weapon, price = 900, weightKg = 3f, weapon = "Speargun",
                   description = "Needs ammo: buy line harpoons and/or harpoon darts below." },
        new Item { id = "linespear", name = "Line Harpoons x2 (fishing shot)", slot = Slot.Ammo, price = 240, lineSpears = 2, requires = "speargun",
                   description = "Shoot it, then reel the fish in on the line. It comes back, but it can break, and a snapped line loses it." },
        new Item { id = "bolts", name = "Harpoon Darts x5 (bullet shot)", slot = Slot.Ammo, price = 300, bolts = 5, requires = "speargun",
                   description = "Fast, no line. They stay in the fish: pull two out to make one dart again." },
    };
}
