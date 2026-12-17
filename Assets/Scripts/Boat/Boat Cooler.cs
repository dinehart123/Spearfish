using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The cooler on the Scout, Speed and Fishing boats: the place to keep fish. The Speed Boat's model already has a blue cooler;
/// the Scout and Fishing boats get one built from simple boxes. Stand next to it and press [E] to open the Cooler tab of the marketplace.
/// What it can hold (in kg) is the boat's Storage Kg, so the Fishing Boat holds the most.
///
/// Fish lose value as time passes (Belt Loss Per Minute). Fish in the cooler lose it much slower (Cooler Loss Share), and the cooling
/// upgrades in the marketplace slow that down more. Time stops while the marketplace is open.
/// Added to the player automatically by the FishBag. Positions are shares of the boat's size, like the marketplace spots.
/// </summary>
public class BoatCooler : MonoBehaviour
{
    [Serializable]
    public class Spot
    {
        [Tooltip("Name of the boat's prefab")] public string prefabName;
        [Tooltip("On = a cooler is built here. Off = the boat's model already has one.")] public bool buildModel = true;
        [Tooltip("From the boat's origin as a share of its length (positive = toward the back)")] [Range(-0.5f, 0.5f)] public float along = 0.225f;
        [Tooltip("Share of its width")] [Range(-0.5f, 0.5f)] public float side = -0.23f;
        [Tooltip("Length, height, width in meters (only for a built cooler)")] public Vector3 size = new Vector3(1.3f, 0.8f, 0.7f);
    }

    public List<Spot> spots = new List<Spot>
    {
        new Spot { prefabName = "Speed_Boat", buildModel = false, along = 0.225f, side = -0.23f },
        new Spot { prefabName = "Scout_Boat", buildModel = true, along = 0.225f, side = -0.23f, size = new Vector3(1.3f, 0.8f, 0.7f) },
        new Spot { prefabName = "Fisher_Boat", buildModel = true, along = 0.29f, side = -0.23f, size = new Vector3(1.7f, 1.0f, 0.9f) },
    };
    [Tooltip("How close (m) you must stand to the cooler")] public float useRadius = 1.0f;

    [Header("Spoiling")]
    [Tooltip("Share of its value a fish carried on your belt loses each minute (0.06 = 6%)")] public float beltLossPerMinute = 0.06f;
    [Tooltip("In the cooler fish lose this share of that (before the cooling upgrades)")] [Range(0f, 1f)] public float coolerLossShare = 0.35f;
    [Tooltip("A fish never goes below this share of its value")] [Range(0f, 1f)] public float minFreshness = 0.25f;

    public event Action Changed;

    readonly List<FishBag.Catch> stored = new List<FishBag.Catch>();
    public IReadOnlyList<FishBag.Catch> Stored => stored;
    readonly List<FishBag.Catch> bigStored = new List<FishBag.Catch>();
    /// <summary>The big fish hauled aboard with [T] (manta rays, sunfish, sharks, swordfish, big tuna).</summary>
    public IReadOnlyList<FishBag.Catch> BigStored => bigStored;
    public int BigSlots => boat != null && boat.Current != null ? boat.Current.bigFishSlots : 0;

    FishBag bag;
    PlayerGear gear;
    BoatManager boat;
    GameObject visual;
    bool near;

    void Awake() { bag = GetComponent<FishBag>(); gear = GetComponent<PlayerGear>(); }

    void Start()
    {
        boat = FindAnyObjectByType<BoatManager>();
        if (boat != null) { boat.TierChanged += OnTier; Rebuild(); }
    }

    void OnDestroy()
    {
        if (boat != null) boat.TierChanged -= OnTier;
        if (visual != null) Destroy(visual);
    }

    void OnTier(int index, BoatManager.BoatTier tier) { Rebuild(); Changed?.Invoke(); }

    // ---------- what the boat has ----------

    Spot CurrentSpot
    {
        get
        {
            if (boat == null || boat.Current == null || boat.Current.prefab == null) return null;
            foreach (var s in spots) if (s != null && s.prefabName == boat.Current.prefab.name) return s;
            return null;
        }
    }

    public bool HasCooler => CurrentSpot != null;
    public float CapacityKg => HasCooler ? boat.Current.storageKg : 0f;
    public float StoredKg { get { float k = 0f; foreach (var c in stored) k += c.kg; return k; } }
    public int TotalValue { get { int v = 0; foreach (var c in stored) v += c.Worth; foreach (var c in bigStored) v += c.Worth; return v; } }
    public int Count => stored.Count + bigStored.Count;

    public float CoolingFactor => Mathf.Clamp(1f - (gear != null ? gear.CoolerSavings : 0f), 0.02f, 1f);
    public float BeltRate => beltLossPerMinute;
    public float CoolerRate => beltLossPerMinute * coolerLossShare * CoolingFactor;

    Vector3 SpotLocal(Spot s)
    {
        Vector3 size = boat.Current != null ? boat.Current.measuredSize : Vector3.one;
        return new Vector3(s.along * size.x, 0f, s.side * size.z);
    }

    // ---------- storing and taking out ----------

    public bool Store(FishBag.Catch c)
    {
        if (c == null || bag == null || !HasCooler) return false;
        if (StoredKg + c.kg > CapacityKg + 0.001f) { Say("The cooler is full (" + StoredKg.ToString("0") + " / " + CapacityKg.ToString("0") + " kg)."); return false; }
        bag.Stash(c);
        stored.Add(c);
        Changed?.Invoke();
        Say("Put the " + c.species + " in the cooler.");
        return true;
    }

    /// <summary>Hauls a towed big fish aboard into the boat's big-fish storage.</summary>
    public bool StoreBig(FishBag.Catch c)
    {
        if (c == null || bag == null) return false;
        if (BigSlots <= 0) { Say("This boat has no room for big fish. Sell the " + c.species + " at the wheel, or get a Speed, Scout or Fishing boat."); return false; }
        if (bigStored.Count >= BigSlots) { Say("The big fish storage is full (" + bigStored.Count + " / " + BigSlots + "). Sell something first."); return false; }
        bag.Stash(c);
        bigStored.Add(c);
        Changed?.Invoke();
        Say("Hauled the " + c.species + " aboard.");
        return true;
    }

    public bool Take(FishBag.Catch c)
    {
        if (c == null || bag == null || !stored.Contains(c)) return false;
        if (c.towed) { Say("The " + c.species + " is too big to carry. Sell it from the cooler."); return false; }
        if (bag.BeltFull) { Say("Your belt is full."); return false; }
        if (!bag.Unstash(c)) return false;
        stored.Remove(c);
        Changed?.Invoke();
        Say("Took the " + c.species + " out of the cooler.");
        return true;
    }

    /// <summary>Sells one fish out of the cooler. Returns what it was worth (before skill bonuses).</summary>
    public int SellOne(FishBag.Catch c)
    {
        if (c == null || !(stored.Remove(c) || bigStored.Remove(c))) return 0;
        int worth = c.Worth;
        if (c.fish != null) Destroy(c.fish.gameObject);
        Changed?.Invoke();
        return worth;
    }

    /// <summary>Sells everything in the cooler. Returns the money (before skill bonuses).</summary>
    public int SellAll()
    {
        int money = TotalValue;
        foreach (var c in stored) if (c.fish != null) Destroy(c.fish.gameObject);
        stored.Clear();
        foreach (var c in bigStored) if (c.fish != null) Destroy(c.fish.gameObject);
        bigStored.Clear();
        Changed?.Invoke();
        return money;
    }

    void Say(string text) { if (bag != null) bag.Say(text); }

    // ---------- every frame ----------

    void Update()
    {
        // Spoiling (the game clock stops while the marketplace is open).
        float minutes = Time.deltaTime / 60f;
        if (minutes > 0f && bag != null)
        {
            foreach (var c in bag.Catches) c.freshness = Mathf.Max(minFreshness, c.freshness - beltLossPerMinute * minutes);
            float rate = CoolerRate * minutes;
            foreach (var c in stored) c.freshness = Mathf.Max(minFreshness, c.freshness - rate);
            foreach (var c in bigStored) c.freshness = Mathf.Max(minFreshness, c.freshness - rate);
        }

        near = IsNear();
        var kb = Keyboard.current;
        if (near && kb != null && kb.eKey.wasPressedThisFrame && Marketplace.ClosedFrame != Time.frameCount)
            Marketplace.Open(gameObject, 3);
    }

    bool IsNear()
    {
        if (Marketplace.IsOpen || GameMenu.IsOpen || boat == null) return false;
        var s = CurrentSpot;
        if (s == null) return false;
        if (transform.position.y < boat.transform.position.y - 1f) return false;
        Vector3 w = boat.transform.TransformPoint(SpotLocal(s));
        Vector3 d = transform.position - w; d.y = 0f;
        return d.magnitude <= useRadius;
    }

    void OnGUI()
    {
        if (!near || Event.current.type != EventType.Repaint) return;
        CatchHud.Box("[E] Cooler", new Vector2(0.5f, 0.62f), 0.024f, TextAnchor.MiddleCenter, Color.white);
    }

    // ---------- the cooler on the boat ----------

    void Rebuild()
    {
        if (visual != null) { Destroy(visual); visual = null; }
        var s = CurrentSpot;
        if (s == null || !s.buildModel || boat == null) return;

        Vector3 local = SpotLocal(s);
        // Find the deck under the spot: the highest surface of the boat there.
        float deckY = boat.Model != null ? boat.Model.localPosition.y + 0.55f : 0.55f;
        Physics.SyncTransforms();
        Vector3 top = boat.transform.TransformPoint(new Vector3(local.x, 6f, local.z));
        var hits = Physics.RaycastAll(top, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(boat.transform)) { deckY = boat.transform.InverseTransformPoint(h.point).y; break; }
        }

        var go = new GameObject("Boat Cooler");
        go.transform.SetParent(boat.transform, false);
        Vector3 ls = boat.transform.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, ls.x), 1f / Mathf.Max(0.01f, ls.y), 1f / Mathf.Max(0.01f, ls.z));
        go.transform.localPosition = new Vector3(local.x, deckY + s.size.y * 0.5f / Mathf.Max(0.01f, ls.y), local.z);

        var blue = Mat(new Color(0.10f, 0.25f, 0.78f));
        var white = Mat(new Color(0.92f, 0.94f, 0.97f));
        var dark = Mat(new Color(0.12f, 0.12f, 0.14f));
        Part(go.transform, "Body", Vector3.zero, s.size, blue, true);
        Part(go.transform, "Lid", new Vector3(0f, s.size.y * 0.43f, 0f), new Vector3(s.size.x * 1.03f, s.size.y * 0.2f, s.size.z * 1.03f), white, false);
        Part(go.transform, "Handle A", new Vector3(s.size.x * 0.52f, s.size.y * 0.2f, 0f), new Vector3(0.06f, 0.08f, s.size.z * 0.35f), dark, false);
        Part(go.transform, "Handle B", new Vector3(-s.size.x * 0.52f, s.size.y * 0.2f, 0f), new Vector3(0.06f, 0.08f, s.size.z * 0.35f), dark, false);
        visual = go;
    }

    static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool keepCollider)
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name = name;
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = size;
        p.GetComponent<Renderer>().sharedMaterial = m;
        if (!keepCollider) Destroy(p.GetComponent<Collider>());
    }

    static Material Mat(Color c)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
        return m;
    }
}
