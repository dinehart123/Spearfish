using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using HardArtcore.ShoreLine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// The player's boat. One "Boat" object stays in the scene (it floats and rocks on the waves through BoatWaveMotion);
/// this script swaps the boat model on it as the player buys upgrades. Every model is scaled so its long side is the
/// tier's Length in meters (the diver is about 1.85 m tall), so tiers can be sized right in the Inspector.
/// Stats on each tier (fish storage, equipment slots, range, price) are read by the shop / inventory later.
/// </summary>
[DefaultExecutionOrder(-50)]
public class BoatManager : MonoBehaviour
{
    [Serializable]
    public class BoatTier
    {
        public string name = "Boat";
        [Tooltip("The boat model (a prefab from your Boats folder).")]
        public GameObject prefab;

        [Header("Size")]
        [Tooltip("The model is scaled so its long side is this many meters. Change this to resize the boat.")]
        public float length = 5f;
        [Tooltip("Extra scale on top, for tuning (1 = none).")]
        public float extraScale = 1f;
        [Tooltip("Turns the model around the vertical axis (degrees). Use 180 if the bow points the wrong way.")]
        public float yaw = 0f;
        [Tooltip("Moves the model up or down (m) to set how deep it sits in the water.")]
        public float heightOffset = 0f;

        [Header("Player spawn on this boat")]
        [Tooltip("Off = the manager looks for an open spot on its own. On = the player is put exactly at the spot below.")]
        public bool manualSpawn = false;
        [Tooltip("Where along the boat, as a fraction of its length. 0 = middle, the sign picks which end. If the player lands on the wrong end, flip the sign.")]
        [Range(-0.5f, 0.5f)] public float spawnAlong = 0.3f;
        [Tooltip("Where across the boat, as a fraction of its width. 0 = the middle line.")]
        [Range(-0.5f, 0.5f)] public float spawnSide = 0f;
        [Tooltip("Extra height above the deck (m).")]
        public float spawnHeightOffset = 0f;
        [HideInInspector] public bool spawnMigrated;
        [Tooltip("Extra turn (degrees) of the player when placed on this boat, after facing the front. Negative = left, positive = right.")]
        public float spawnTurn = 0f;
        [HideInInspector] public int spawnVersion;
        [HideInInspector] public int statsVersion;

        [Header("Shop")]
        public int price = 0;

        [Header("Stats")]
        [Tooltip("Old: a fish count. Not used any more, see Storage Kg.")]
        public int fishCapacity = 10;
        [Tooltip("How much weight (kg) of fish and gear the boat can store.")]
        public float storageKg = 50f;
        [Tooltip("How many big fish (manta rays, sunfish, sharks, swordfish, big tuna) the boat can haul aboard with [T].")]
        public int bigFishSlots = 0;
        [Tooltip("How many pieces of equipment can be stored on board.")]
        public int equipmentSlots = 2;
        [Tooltip("How far from the boat's spot the player can go (m). Not used yet.")]
        public float travelRange = 150f;
        [Tooltip("How fast the boat itself moves (m/s). 0 = anchored. Not used yet.")]
        public float boatSpeed = 0f;

        [Header("Measured (read only, filled in when the tier is applied)")]
        public Vector3 measuredSize;
        [HideInInspector] public float naturalLength;
    }

    [Header("Quick size")]
    [Tooltip("Makes every boat bigger or smaller at once (1 = the sizes set on each tier). Changes show live, even outside Play mode.")]
    [Range(0.25f, 3f)] public float sizeMultiplier = 1f;

    [Header("Boats, worst to best")]
    public List<BoatTier> tiers = new List<BoatTier>();
    [Tooltip("Which boat is shown (0 = first in the list). Change it in the Inspector to see another boat right away.")]
    public int startTier = 0;
    [Tooltip("Remembers the bought tier between play sessions.")]
    public bool saveProgress = false;

    [Serializable]
    public class MaterialSwap
    {
        [Tooltip("A material on the boat models (the original, which pink-renders in URP).")]
        public Material from;
        [Tooltip("The URP version to show instead. Spearfish/Boat/Set Up Boat makes these for you.")]
        public Material to;
    }

    [Header("Materials")]
    [Tooltip("The boat models came with built-in-pipeline materials that show pink in URP. Each 'from' material is replaced by its 'to' material when a boat is shown.")]
    public List<MaterialSwap> materialSwaps = new List<MaterialSwap>();

    [Header("Rocking")]
    [Tooltip("Found on this object automatically. The wave rocking uses points this fraction of the boat's length/width from the middle.")]
    public BoatWaveMotion rocking;
    [Range(0.1f, 0.5f)] public float rockingReach = 0.35f;

    [Header("Player on deck")]
    [Tooltip("At the start of Play (and when the boat is upgraded while you are on it) the player is put on the deck, on the open spot nearest the middle of the boat, so they never start inside a cabin roof.")]
    public bool placePlayerOnDeck = true;
    [Tooltip("Free space (m) needed above the player's head when looking for a spot on deck.")]
    public float headroom = 0.3f;
    [Tooltip("Free space (m) needed around the player when looking for a spot on deck.")]
    public float sideRoom = 0.25f;

    [Header("Testing")]
    [Tooltip("Prints how long the boat took to get ready when Play starts.")]
    public bool logTiming = false;
    [Tooltip("Page Up / Page Down in Play mode switch to the next / previous boat so you can look at them. Turn off for the real game.")]
    public bool debugKeys = true;

    [SerializeField, HideInInspector] int shownTier = -1;
    public int CurrentIndex { get; private set; } = -1;
    public BoatTier Current => CurrentIndex >= 0 && CurrentIndex < tiers.Count ? tiers[CurrentIndex] : null;
    /// <summary>The best boat you have bought so far (you can switch back to any boat up to this one).</summary>
    public int HighestOwned { get; private set; }
    /// <summary>The next boat to buy.</summary>
    public BoatTier Next => HighestOwned + 1 < tiers.Count ? tiers[HighestOwned + 1] : null;
    public bool IsMaxed => HighestOwned >= tiers.Count - 1;
    public Transform Model { get; private set; }

    /// <summary>Raised after the boat model changes: (new tier index, tier).</summary>
    public event Action<int, BoatTier> TierChanged;

    const string ModelName = "Boat Model";
    const string SaveKey = "Spearfish.BoatTier";

    // Boats whose cabin roof blocked the automatic spawn get a hand-set spot at the back deck (once; editable after).
    void MigrateSpawns()
    {
        // Version 1 of the stats: storage in kg (the Fishing Boat holds the most), the Scout / Fishing boat speeds and every boat's range.
        foreach (var t in tiers)
        {
            if (t == null || t.statsVersion >= 1 || t.prefab == null) continue;
            switch (t.prefab.name)
            {
                case "Wood_BoatV1": t.storageKg = 20f; t.travelRange = 150f; break;
                case "Wood_BoatV2": t.storageKg = 40f; t.travelRange = 250f; break;
                case "Scout_Boat": t.storageKg = 150f; t.travelRange = 500f; t.boatSpeed = 6f; break;
                case "Speed_Boat": t.storageKg = 200f; t.travelRange = 700f; break;
                case "Fisher_Boat": t.storageKg = 400f; t.travelRange = 1200f; t.boatSpeed = 5f; break;
                default: continue;
            }
            t.statsVersion = 1;
        }
        // Version 2: room for big fish (towed in with [T]).
        foreach (var t in tiers)
        {
            if (t == null || t.prefab == null || t.statsVersion >= 2) continue;
            switch (t.prefab.name)
            {
                case "Speed_Boat": t.bigFishSlots = 1; break;
                case "Scout_Boat": t.bigFishSlots = 2; break;
                case "Fisher_Boat": t.bigFishSlots = 5; break;
                default: t.bigFishSlots = 0; break;
            }
            t.statsVersion = 2;
        }
        foreach (var t in tiers)
        {
            if (t == null || t.spawnVersion >= 3) continue;
            // Version 2: the back deck of the fishing boat is on the positive side.
            if (t.spawnVersion < 2 && t.prefab != null && t.prefab.name == "Fisher_Boat") { t.manualSpawn = true; t.spawnAlong = 0.3f; t.spawnSide = 0f; }
            // Version 3: the scout boat spawns on its back deck too.
            if (t.prefab != null && t.prefab.name == "Scout_Boat") { t.manualSpawn = true; t.spawnAlong = 0.3f; t.spawnSide = 0f; }
            t.spawnVersion = 3; t.spawnMigrated = true;
        }
    }

    void Awake()
    {
        MigrateSpawns();
        if (rocking == null) rocking = GetComponent<BoatWaveMotion>();
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int t = Mathf.Clamp(startTier, 0, Mathf.Max(0, tiers.Count - 1));
        if (saveProgress) t = Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, t), 0, Mathf.Max(0, tiers.Count - 1));

        // The boat model is saved in the scene at its final size, so normally there is nothing to build here:
        // keep it and only make sure the size is right (no destroying and re-creating models and colliders at startup).
        var existing = transform.Find(ModelName);
        bool reuse = existing != null && tiers.Count > 0 && shownTier == t && tiers[t] != null && tiers[t].naturalLength > 0f;
        if (reuse) { Model = existing; CurrentIndex = t; HighestOwned = Mathf.Max(HighestOwned, t); ApplyScale(tiers[t]); }
        else SetTier(t);
        if (logTiming) Debug.Log("BoatManager: boat ready in " + timer.Elapsed.TotalMilliseconds.ToString("F1") + " ms (" + (reuse ? "reused the saved model" : "built the model") + ").", this);
    }

    IEnumerator Start()
    {
        if (!placePlayerOnDeck) yield break;
        yield return null;
        PlacePlayerOnDeck();
        yield return new WaitForSeconds(0.7f);   // the boat settles on the waves first; place again
        PlacePlayerOnDeck();
    }

    void Update()
    {
        if (!debugKeys || Keyboard.current == null) return;
        if (Keyboard.current.pageUpKey.wasPressedThisFrame) SetTier(Mathf.Min(tiers.Count - 1, CurrentIndex + 1));
        if (Keyboard.current.pageDownKey.wasPressedThisFrame) SetTier(Mathf.Max(0, CurrentIndex - 1));
    }

    /// <summary>Buy the next boat. Returns false if already the best. The shop checks the price (Next.price) first.</summary>
    public bool Upgrade()
    {
        if (IsMaxed) return false;
        SetTier(HighestOwned + 1);
        return true;
    }

    /// <summary>Switches to a boat you already own (any tier up to the best you bought).</summary>
    public bool Equip(int index)
    {
        if (index < 0 || index > HighestOwned || index >= tiers.Count || index == CurrentIndex) return false;
        SetTier(index);
        return true;
    }

    public void SetTier(int index)
    {
        if (tiers.Count == 0) return;
        index = Mathf.Clamp(index, 0, tiers.Count - 1);
        var tier = tiers[index];
        if (tier == null || tier.prefab == null) { Debug.LogWarning("BoatManager: tier " + index + " has no prefab.", this); return; }

        // Remove the old model.
        var old = transform.Find(ModelName);
        if (old != null)
        {
            if (Application.isPlaying)
            {
                // Destroy() only happens at the end of the frame: rename + switch off now so the new boat isn't confused with it.
                old.name = ModelName + " (removed)";
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            else DestroyImmediate(old.gameObject);
        }

        GameObject model;
#if UNITY_EDITOR
        model = !Application.isPlaying ? (GameObject)PrefabUtility.InstantiatePrefab(tier.prefab, transform) : Instantiate(tier.prefab, transform);
#else
        model = Instantiate(tier.prefab, transform);
#endif
        model.name = ModelName;
        Model = model.transform;
        Model.localPosition = Vector3.zero;
        Model.localRotation = Quaternion.Euler(0f, tier.yaw, 0f);
        Model.localScale = Vector3.one;

        ApplyMaterialSwaps(Model);

        // Measure the model at its natural size (in this object's space), then scale the long side to the tier's length.
        Vector3 size = MeasureLocal(Model);
        bool longAlongZ = size.z > size.x;
        if (longAlongZ) { Model.localRotation = Quaternion.Euler(0f, tier.yaw + 90f, 0f); size = MeasureLocal(Model); }
        tier.naturalLength = Mathf.Max(0.01f, size.x);
        ApplyScale(tier);

        // Rocking samples points near the bow/stern/sides: keep them in proportion to the boat.
        if (rocking != null)
        {
            rocking.forwardDistance = tier.measuredSize.x * rockingReach;
            rocking.sideDistance = tier.measuredSize.z * rockingReach;
        }

        CurrentIndex = index;
        HighestOwned = Mathf.Max(HighestOwned, index);
        shownTier = index;
        if (Application.isPlaying && placePlayerOnDeck && PlayerIsOnBoat()) PlacePlayerOnDeck();
        if (saveProgress && Application.isPlaying) PlayerPrefs.SetInt(SaveKey, index);
        TierChanged?.Invoke(index, tier);
    }

    // Scales the model already on the boat to the tier's length (no rebuild, so it is safe to call from the Inspector).
    void ApplyScale(BoatTier tier)
    {
        var model = transform.Find(ModelName);
        if (model == null || tier == null || tier.naturalLength <= 0f) return;
        Model = model;
        float s = tier.length / tier.naturalLength * Mathf.Max(0.01f, tier.extraScale) * Mathf.Max(0.01f, sizeMultiplier);
        model.localScale = Vector3.one * s;
        model.localPosition = new Vector3(0f, tier.heightOffset, 0f);
        tier.measuredSize = MeasureLocal(model);
        if (rocking != null)
        {
            rocking.forwardDistance = tier.measuredSize.x * rockingReach;
            rocking.sideDistance = tier.measuredSize.z * rockingReach;
        }
    }

#if UNITY_EDITOR
    // Inspector edits (Length, Size Multiplier, Start Tier, ...) show up on the boat immediately.
    void OnValidate()
    {
        if (tiers == null || tiers.Count == 0) return;
        MigrateSpawns();
        int want = Mathf.Clamp(startTier, 0, tiers.Count - 1);
        var tier = tiers[want];
        if (tier == null || tier.prefab == null) return;
        if (shownTier == want && transform.Find(ModelName) != null && tier.naturalLength > 0f)
        {
            ApplyScale(tier);               // just a resize: instant, no rebuild
            CurrentIndex = want;
            return;
        }
        EditorApplication.delayCall += () =>   // a different boat (or none yet): build it once
        {
            if (this == null || !gameObject.scene.IsValid()) return;
            if (shownTier != want || transform.Find(ModelName) == null || tier.naturalLength <= 0f) SetTier(want);
        };
    }
#endif

    void ApplyMaterialSwaps(Transform model)
    {
        if (materialSwaps == null || materialSwaps.Count == 0) return;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                foreach (var sw in materialSwaps)
                    if (sw != null && sw.from != null && sw.to != null && mats[i] == sw.from) { mats[i] = sw.to; changed = true; break; }
            if (changed) r.sharedMaterials = mats;
        }
    }

    // Size (x = along the boat's forward axis, y = height, z = width) of all renderers under 'model', in this object's space.
    Vector3 MeasureLocal(Transform model)
    {
        bool any = false; Bounds b = new Bounds();
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return any ? b.size : Vector3.one;
    }

    /// <summary>True while the player is aboard (or right beside) the boat.</summary>
    public bool PlayerAboard => PlayerIsOnBoat();

    bool PlayerIsOnBoat()
    {
        var pm = FindAnyObjectByType<PlayerMovement>();
        if (pm == null) return false;
        Vector3 d = pm.transform.position - transform.position; d.y = 0f;
        float reach = (Current != null ? Current.measuredSize.x : 6f) * 0.7f + 2f;
        return d.magnitude < reach && pm.transform.position.y > transform.position.y - 3f;
    }

    /// <summary>Moves the player onto the deck at a spot with room to stand (open deck nearest the boat's middle).</summary>
    public bool PlacePlayerOnDeck(float lift = 0f)
    {
        var pm = FindAnyObjectByType<PlayerMovement>();
        if (pm == null || Model == null) return false;
        var cc = pm.GetComponent<CharacterController>();
        float height = cc != null ? cc.height * pm.transform.lossyScale.y : 1.8f;
        float radius = cc != null ? cc.radius * pm.transform.lossyScale.x : 0.3f;
        float feetToPivot = cc != null ? -(cc.center.y - cc.height * 0.5f) * pm.transform.lossyScale.y : 0.9f;

        Vector3 feet;
        bool ok = Current != null && Current.manualSpawn ? TryGetManualPoint(Current, out feet) : TryGetDeckPoint(height, radius, out feet);
        if (!ok) { Debug.LogWarning("BoatManager: no free spot on deck for the player.", this); return false; }
        if (cc != null) cc.enabled = false;
        pm.transform.position = feet + Vector3.up * (feetToPivot + 0.05f + lift);
        if (cc != null) cc.enabled = true;
        // Face the bow (the back deck is on the +X side, so the front is -X), plus the tier's own turn.
        if (Current != null && Current.manualSpawn)
        {
            Vector3 front = -transform.right; front.y = 0f;
            if (front.sqrMagnitude > 0.001f)
                pm.transform.rotation = Quaternion.LookRotation(front.normalized, Vector3.up) * Quaternion.Euler(0f, Current.spawnTurn, 0f);
        }
        return true;
    }

    /// <summary>The exact spot set on the tier (Player spawn on this boat): deck height found by looking straight down there.</summary>
    public bool TryGetManualPoint(BoatTier tier, out Vector3 feet)
    {
        feet = transform.position;
        if (Model == null || tier == null) return false;
        var mine = new HashSet<Collider>(Model.GetComponentsInChildren<Collider>());
        Physics.SyncTransforms();
        Vector3 size = tier.measuredSize != Vector3.zero ? tier.measuredSize : MeasureLocal(Model);
        Vector3 local = new Vector3(tier.spawnAlong * size.x, 0f, tier.spawnSide * size.z);
        Vector3 world = transform.TransformPoint(local);
        float best = float.MinValue; Vector3 bp = default; bool hit = false;
        foreach (var h in Physics.RaycastAll(world + Vector3.up * (size.y + 10f), Vector3.down, size.y + 30f, ~0, QueryTriggerInteraction.Ignore))
            if (mine.Contains(h.collider) && h.point.y > best) { best = h.point.y; bp = h.point; hit = true; }
        feet = hit ? bp + Vector3.up * tier.spawnHeightOffset : new Vector3(world.x, transform.position.y + tier.spawnHeightOffset, world.z);
        return true;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        var t = Current ?? (tiers.Count > 0 ? tiers[Mathf.Clamp(startTier, 0, tiers.Count - 1)] : null);
        if (t == null || !t.manualSpawn || transform.Find(ModelName) == null) return;
        if (Model == null) Model = transform.Find(ModelName);
        if (TryGetManualPoint(t, out Vector3 p))
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(p + Vector3.up * 0.9f, 0.3f);
            Gizmos.DrawLine(p, p + Vector3.up * 1.8f);
        }
    }
#endif

    /// <summary>Looks along the boat (nearest the middle first) for a floor spot where a person of this size fits without touching the boat.</summary>
    public bool TryGetDeckPoint(float height, float radius, out Vector3 feet)
    {
        feet = default;
        if (Model == null) return false;
        var mine = new HashSet<Collider>(Model.GetComponentsInChildren<Collider>());
        if (mine.Count == 0) return false;
        Physics.SyncTransforms();

        Vector3 size = Current != null && Current.measuredSize != Vector3.zero ? Current.measuredSize : MeasureLocal(Model);
        float halfLen = size.x * 0.5f, halfWid = size.z * 0.5f;
        float[] sideSteps = { 0f, 0.15f, -0.15f, 0.3f, -0.3f };
        for (float f = 0f; f <= 0.46f; f += 0.02f)
            for (int sign = 1; sign >= -1; sign -= 2)
            {
                if (f == 0f && sign == -1) continue;
                foreach (float sw in sideSteps)
                {
                    Vector3 local = new Vector3(f * sign * size.x, 0f, sw * size.z);
                    Vector3 top = transform.TransformPoint(local) + Vector3.up * (size.y + 10f);
                    // The floor is the lowest upward-facing surface along this line.
                    float floorY = float.MaxValue; Vector3 floorPoint = default;
                    foreach (var h in Physics.RaycastAll(top, Vector3.down, size.y + 30f, ~0, QueryTriggerInteraction.Ignore))
                        if (mine.Contains(h.collider) && h.point.y < floorY) { floorY = h.point.y; floorPoint = h.point; }
                    if (floorY == float.MaxValue) continue;

                    float r = radius + sideRoom;
                    Vector3 bottom = floorPoint + Vector3.up * (r + 0.02f);
                    Vector3 topC = floorPoint + Vector3.up * Mathf.Max(r + 0.05f, height + headroom - r);
                    bool blocked = false;
                    foreach (var c in Physics.OverlapCapsule(bottom, topC, r, ~0, QueryTriggerInteraction.Ignore))
                        if (mine.Contains(c)) { blocked = true; break; }
                    if (blocked) continue;
                    feet = floorPoint;
                    return true;
                }
            }
        return false;
    }

    [ContextMenu("Next Boat (preview)")] void PreviewNext() => SetTier(Mathf.Min(tiers.Count - 1, Mathf.Max(0, CurrentIndex) + 1));
    [ContextMenu("Previous Boat (preview)")] void PreviewPrev() => SetTier(Mathf.Max(0, CurrentIndex - 1));
}
