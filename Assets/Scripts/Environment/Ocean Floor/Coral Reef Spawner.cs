using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns coral reefs on a runtime-generated Terrain, in two kinds of place:
///   - Plateau reefs: sit on top of the flat plateaus made by RandomOceanFloor.
///   - Flat-ground reefs: sit on naturally flat patches of the seabed.
/// Each coral prefab chooses which kind of reef it can appear in.
/// Waits for RandomOceanFloor to finish before spawning.
/// </summary>
public class CoralReefSpawner : MonoBehaviour
{
    public enum Zone { Plateau, FlatGround, Both }
    public enum UprightMode { None, PlusX, MinusX, PlusY, MinusY, PlusZ, MinusZ }

    [System.Serializable]
    public class CoralEntry
    {
        public GameObject prefab;
        [Tooltip("Plateau = only on plateau reefs, FlatGround = only on flat-ground reefs, Both = either")]
        public Zone spawnsOn = Zone.Both;
        public float spawnWeight = 1f;
        [Tooltip("0 = keep the prefab's own size. Otherwise the coral's largest dimension is scaled to this many meters before the random scale is applied. Useful when different packs have different native sizes.")]
        public float targetSizeMeters = 0f;
        [Tooltip("If a coral lies sideways, pick which of the mesh's local axes should point up (same idea as the kelp spawner).")]
        public UprightMode upright = UprightMode.None;
        public Vector3 rotationOffset;
        [Tooltip("Multiplies the spacing around this coral. Use > 1 for big corals that need more room.")]
        public float spacingMultiplier = 1f;
    }

    struct Reef
    {
        public Zone zone;
        public Vector3 center;
        public float radius;
        public int count;
        public List<Vector3> positions;   // where each coral of this reef was placed (world space)
    }

    [Header("References")]
    public Terrain oceanFloor;
    [Tooltip("Optional. Found automatically on the Ocean Floor object. Needed for plateau reefs.")]
    public RandomOceanFloor floorGenerator;
    public List<CoralEntry> corals = new List<CoralEntry>();
    public float waterSurfaceY = 0f;

    [Header("Plateau Reefs")]
    public bool usePlateauReefs = true;
    [Tooltip("How many plateaus get a reef, rolled once per spawn. Plateaus are picked at random. Capped at the number of plateaus that exist.")]
    public int minimumPlateauReefCount = 3;
    public int maximumPlateauReefCount = 8;
    [Tooltip("Reef radius as a fraction of the plateau radius, rolled per reef")]
    [Range(0.1f, 1f)] public float minimumPlateauCoverage = 0.4f;
    [Range(0.1f, 1f)] public float maximumPlateauCoverage = 0.75f;
    [Tooltip("Coral only grows where the ground is within this many meters of the plateau's top height")]
    public float plateauHeightTolerance = 3f;

    [Header("Flat-Ground Reefs")]
    public bool useFlatReefs = true;
    [Tooltip("Number of flat-ground reefs, rolled once per spawn")]
    public int minimumFlatReefCount = 4;
    public int maximumFlatReefCount = 10;
    [Tooltip("Reef radius in meters, rolled per reef")]
    public float minimumFlatReefRadius = 8f;
    public float maximumFlatReefRadius = 20f;
    [Tooltip("Min distance between reefs, as a multiple of the two radii added together. 1 = just touching. Rolled per reef.")]
    public float minimumReefSeparation = 0.8f;
    public float maximumReefSeparation = 1.6f;
    [Tooltip("How much of the reef area must be flat ground (0.5 = half, 1 = all of it)")]
    [Range(0.4f, 1f)] public float flatAreaRequirement = 0.75f;
    [Tooltip("Keep flat-ground reefs off the plateaus (plateau reefs cover those)")]
    public bool avoidPlateausForFlatReefs = true;
    [Tooltip("Keep flat-ground reefs this far from world origin (your boat)")]
    public float clearRadiusAroundOrigin = 40f;

    [Header("Density and Spacing")]
    [Tooltip("Corals per 100 square meters of reef (a 10 x 10 m square). Each reef rolls its own density between min and max, and the coral count follows the reef's area. ~5 = sparse, ~10 = full, ~20 = packed.")]
    [Range(0f, 40f)] public float minimumDensity = 5.5f;
    [Range(0f, 40f)] public float maximumDensity = 14f;
    [Tooltip("Safety limit on the coral count of a single reef")]
    public int absoluteMaximumPerReef = 700;
    [Tooltip("Each reef rolls its own spacing (min distance between corals) between these. Low = dense")]
    public float minimumSpacing = 1f;
    public float maximumSpacing = 2.5f;
    [Tooltip("0 = perfectly round, 1 = very ragged reef edges")]
    [Range(0f, 1f)] public float edgeRoughness = 0.4f;
    [Tooltip("Higher = corals bunch toward the center of a reef. 0.5 = even spread")]
    [Range(0.3f, 1.5f)] public float centerBias = 0.6f;

    [Header("Neighbor-aware spacing and clumping")]
    [Tooltip("Corals know how big their neighbors are. The distance two corals keep = Spacing (the gap) + this fraction of their two sizes added together. 0 = ignore size, 0.5 = they just touch, lower = they overlap more.")]
    [Range(0f, 1f)] public float sizeBasedSpacing = 0.3f;
    [Tooltip("Chance that a new coral is placed right next to a coral that already exists instead of at a random spot. Higher = tight clumps with open sand between them.")]
    [Range(0f, 1f)] public float clumpChance = 0.7f;
    [Tooltip("When clumping, how far beyond the required distance the new coral may land (meters). Rolled per coral.")]
    public float minimumClumpExtra = 0f;
    public float maximumClumpExtra = 1.2f;
    [Tooltip("When clumping, chance that the new coral is the same kind as the one it grows next to (makes patches of one species).")]
    [Range(0f, 1f)] public float sameKindChance = 0.5f;

    [Header("Natural shape")]
    [Tooltip("Each reef is stretched by a random amount between these, then rotated randomly. 1 = round, 2 = twice as long as wide.")]
    public float minimumElongation = 1f;
    public float maximumElongation = 2.2f;
    [Tooltip("0 = coral spread evenly over the reef. Higher = thick clumps with bare gaps between them.")]
    [Range(0f, 1f)] public float patchiness = 0.5f;

    [Header("Keep away from other spawners")]
    [Tooltip("Flat-ground reefs won't be placed on top of kelp forests (or any other spawner that uses SpawnZones).")]
    public bool avoidOtherSpawners = true;
    [Tooltip("Extra empty space (meters) kept between a flat-ground reef and another spawner's patch")]
    public float avoidanceMargin = 5f;

    [Header("Filters")]
    public bool useDepthFilter = true;
    [Tooltip("Meters below the water surface. Keep the max low enough to exclude deep trenches.")]
    public float minimumDepth = 3f;
    public float maximumDepth = 100f;
    [Tooltip("Corals are never placed on ground steeper than this (degrees)")]
    [Range(1f, 90f)] public float maximumSlope = 12f;

    [Header("Look")]
    [Tooltip("Random multiplier on each coral's size")]
    public float minimumScale = 0.7f;
    public float maximumScale = 1.4f;
    [Tooltip("Sink the base slightly into the sand so it never floats")]
    public float verticalOffset = -0.1f;
    [Range(0f, 1f)] public float alignToSlope = 0.5f;

    [Header("Randomness")]
    public bool useRandomSeed = true;
    public int seed = 12345;

    [Header("Timing")]
    public bool spawnOnStart = true;
    public float terrainWaitTimeout = 10f;

    Transform root;
    System.Random rng;
    List<Vector3> currentReefPositions = new List<Vector3>();
    readonly List<Reef> reefs = new List<Reef>();
    readonly Dictionary<GameObject, float> sizeCache = new Dictionary<GameObject, float>();
    bool warnedMissingZone;

    IEnumerator Start()
    {
        if (!spawnOnStart) yield break;
        yield return WaitForTerrain();
        Spawn();
    }

    IEnumerator WaitForTerrain()
    {
        yield return null;
        if (floorGenerator == null && oceanFloor != null)
            floorGenerator = oceanFloor.GetComponent<RandomOceanFloor>();

        float waited = 0f;
        while (waited < terrainWaitTimeout)
        {
            bool ready = floorGenerator != null ? floorGenerator.IsGenerated : TerrainLooksGenerated();
            if (ready) yield break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        Debug.LogWarning("CoralReefSpawner: terrain generator did not report finished; spawning anyway.");
    }

    bool TerrainLooksGenerated()
    {
        if (oceanFloor == null) return false;
        Vector3 size = oceanFloor.terrainData.size;
        Vector3 o = oceanFloor.transform.position;
        float min = float.MaxValue, max = float.MinValue;
        for (int ix = 1; ix < 6; ix++)
            for (int iz = 1; iz < 6; iz++)
            {
                float h = oceanFloor.SampleHeight(new Vector3(o.x + size.x * ix / 6f, 0, o.z + size.z * iz / 6f));
                min = Mathf.Min(min, h);
                max = Mathf.Max(max, h);
            }
        return max - min > 0.5f;
    }

    // --- Read-only access to the generated reefs (used by the fish spawner) ---
    public int ReefCount => reefs.Count;

    /// <summary>Center, a safe radius and the world positions of the corals of generated reef i.</summary>
    public bool GetReef(int i, out Vector3 center, out float radius, out List<Vector3> corals)
    {
        center = Vector3.zero; radius = 0f; corals = null;
        if (i < 0 || i >= reefs.Count) return false;
        var r = reefs[i];
        center = r.center; radius = r.radius; corals = r.positions;
        return true;
    }

    [ContextMenu("Respawn")]
    public void Spawn()
    {
        if (oceanFloor == null) { Debug.LogError("CoralReefSpawner: assign Ocean Floor (Terrain)."); return; }
        if (floorGenerator == null) floorGenerator = oceanFloor.GetComponent<RandomOceanFloor>();

        Clear();
        rng = new System.Random(useRandomSeed ? System.Environment.TickCount : seed);

        var valid = corals.FindAll(c => c != null && c.prefab != null && c.spawnWeight > 0f);
        if (valid.Count == 0) { Debug.LogError("CoralReefSpawner: no valid coral prefabs assigned."); return; }

        foreach (var c in valid)
            if (c.prefab.scene.IsValid())
                Debug.LogWarning($"CoralReefSpawner: '{c.prefab.name}' is a scene object, not a prefab asset. Drag the asset from the Project window instead.", this);

        root = new GameObject("CoralReefs").transform;
        root.SetParent(transform, false);
        root.position = Vector3.zero;

        int plateauReefs = 0, flatReefs = 0, total = 0;

        if (usePlateauReefs) total += SpawnPlateauReefs(valid, ref plateauReefs);
        if (useFlatReefs) total += SpawnFlatReefs(valid, ref flatReefs);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"CoralReefSpawner: {plateauReefs} plateau reef(s), {flatReefs} flat-ground reef(s), {total} coral.");
        for (int i = 0; i < reefs.Count; i++)
        {
            var r = reefs[i];
            sb.AppendLine($"  {r.zone} reef {i}: center world (x {r.center.x:F1}, z {r.center.z:F1}), radius {r.radius:F0}m, {r.count} coral");
        }
        Debug.Log(sb.ToString());
    }

    // ---------- Plateau reefs ----------

    int SpawnPlateauReefs(List<CoralEntry> valid, ref int reefCount)
    {
        var eligible = Eligible(valid, Zone.Plateau);
        if (eligible.Count == 0) return 0;

        if (floorGenerator == null || floorGenerator.GeneratedPlateaus.Count == 0)
        {
            Debug.LogWarning("CoralReefSpawner: no plateaus found. Tick 'createPlateaus' on RandomOceanFloor, or untick 'usePlateauReefs' here.");
            return 0;
        }

        int total = 0;
        float cLo = Mathf.Min(minimumPlateauCoverage, maximumPlateauCoverage);
        float cHi = Mathf.Max(minimumPlateauCoverage, maximumPlateauCoverage);

        // Roll how many reefs we want, then go through the plateaus in random order until we have that many.
        var order = new List<RandomOceanFloor.PlateauInfo>(floorGenerator.GeneratedPlateaus);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            var tmp = order[i]; order[i] = order[j]; order[j] = tmp;
        }
        int pLo = Mathf.Max(0, Mathf.Min(minimumPlateauReefCount, maximumPlateauReefCount));
        int pHi = Mathf.Max(minimumPlateauReefCount, maximumPlateauReefCount);
        int wantReefs = Mathf.Min(rng.Next(pLo, pHi + 1), order.Count);
        int madeReefs = 0;

        foreach (var plateau in order)
        {
            if (madeReefs >= wantReefs) break;

            // Slight jitter so reefs don't always sit dead-center.
            float jitterAngle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float jitterDist = plateau.radius * 0.15f * (float)rng.NextDouble();
            float cx = plateau.center.x + Mathf.Cos(jitterAngle) * jitterDist;
            float cz = plateau.center.z + Mathf.Sin(jitterAngle) * jitterDist;

            if (!TryGetFloor(cx, cz, out Vector3 cp, out _)) continue;   // plateau too deep/steep/carved away

            float radius = plateau.radius * Rand(cLo, cHi);
            float aspect = Rand(Mathf.Min(minimumElongation, maximumElongation), Mathf.Max(minimumElongation, maximumElongation));
            int placed = SpawnReef($"PlateauReef_{reefs.Count}", Zone.Plateau, cp, radius, cp.y, eligible, aspect);
            reefs.Add(new Reef { zone = Zone.Plateau, center = cp, radius = radius, count = placed, positions = currentReefPositions });
            SpawnZones.Register(this, cp, NaturalShape.BoundingRadius(radius, aspect));
            reefCount++;
            madeReefs++;
            total += placed;
        }

        if (madeReefs < wantReefs)
            Debug.LogWarning($"CoralReefSpawner: only {madeReefs}/{wantReefs} plateau reefs could be placed (some plateaus are too deep or steep for the depth/slope filters).");
        return total;
    }

    // ---------- Flat-ground reefs ----------

    int SpawnFlatReefs(List<CoralEntry> valid, ref int reefCount)
    {
        var eligible = Eligible(valid, Zone.FlatGround);
        if (eligible.Count == 0) return 0;

        int cLo = Mathf.Max(0, Mathf.Min(minimumFlatReefCount, maximumFlatReefCount));
        int cHi = Mathf.Max(minimumFlatReefCount, maximumFlatReefCount);
        int want = rng.Next(cLo, cHi + 1);

        float rLo = Mathf.Min(minimumFlatReefRadius, maximumFlatReefRadius);
        float rHi = Mathf.Max(minimumFlatReefRadius, maximumFlatReefRadius);
        float sLo = Mathf.Min(minimumReefSeparation, maximumReefSeparation);
        float sHi = Mathf.Max(minimumReefSeparation, maximumReefSeparation);

        Vector3 size = oceanFloor.terrainData.size;
        Vector3 o = oceanFloor.transform.position;

        int total = 0, made = 0;
        int rejTerrain = 0, rejNotFlat = 0, rejPlateau = 0, rejSeparation = 0, rejOrigin = 0, rejOtherSpawner = 0;
        int relaxLevelUsed = 0;

        // If the reefs can't all be found with your settings, relax the pickiest rules a step at a time and try again.
        for (int level = 0; level <= 3 && made < want; level++)
        {
            float flatReq = Mathf.Max(0.4f, flatAreaRequirement - 0.1f * level);
            float sepScale = Mathf.Max(0.6f, 1f - 0.15f * level);
            int attempts = Mathf.Max(1, want - made) * 150;
            while (made < want && attempts-- > 0)
            {
                float radius = Rand(rLo, rHi);
                float aspect = Rand(Mathf.Min(minimumElongation, maximumElongation), Mathf.Max(minimumElongation, maximumElongation));
                if (size.x <= radius * 2f || size.z <= radius * 2f) continue;

                float x = o.x + Rand(radius, size.x - radius);
                float z = o.z + Rand(radius, size.z - radius);

                if (new Vector2(x, z).magnitude < clearRadiusAroundOrigin + radius) { rejOrigin++; continue; }

                if (avoidPlateausForFlatReefs && NearAnyPlateau(x, z, 1.15f, radius)) { rejPlateau++; continue; }
                if (avoidOtherSpawners && SpawnZones.Overlaps(x, z, NaturalShape.BoundingRadius(radius, aspect), avoidanceMargin, this)) { rejOtherSpawner++; continue; }

                float separation = Rand(sLo, sHi) * sepScale;
                bool tooClose = false;
                foreach (var r in reefs)
                {
                    float d = new Vector2(r.center.x - x, r.center.z - z).magnitude;
                    if (d < (r.radius + radius) * separation) { tooClose = true; break; }
                }
                if (tooClose) { rejSeparation++; continue; }

                if (!TryGetFloor(x, z, out Vector3 cp, out _)) { rejTerrain++; continue; }
                if (!IsAreaFlat(cp, radius, flatReq)) { rejNotFlat++; continue; }

                int placed = SpawnReef($"FlatReef_{reefs.Count}", Zone.FlatGround, cp, radius, 0f, eligible, aspect);
                reefs.Add(new Reef { zone = Zone.FlatGround, center = cp, radius = radius, count = placed, positions = currentReefPositions });
                SpawnZones.Register(this, cp, NaturalShape.BoundingRadius(radius, aspect));
                reefCount++;
                made++;
                total += placed;
                if (level > relaxLevelUsed) relaxLevelUsed = level;
            }
        }

        if (relaxLevelUsed > 0)
            Debug.Log($"CoralReefSpawner: needed to relax flat reef rules (level {relaxLevelUsed} of 3: flat-area requirement and reef separation loosened) to place the flat reefs.");
        if (made < want)
            Debug.LogWarning($"CoralReefSpawner: only found room for {made}/{want} flat-ground reefs even after relaxing rules. " +
                             $"Spots rejected: {rejTerrain} bad ground (depth/slope), {rejNotFlat} not flat enough, {rejPlateau} on/near plateaus, " +
                             $"{rejSeparation} too close to another reef, {rejOrigin} too near the origin, {rejOtherSpawner} too close to a kelp forest. " +
                             "Lower the reef radius or the count, widen Maximum Depth, or raise Maximum Slope.");
        return total;
    }

    bool IsAreaFlat(Vector3 center, float radius, float requirement)
    {
        int ok = 1, total = 1;   // the center already passed
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            total++;
            if (TryGetFloor(center.x + Mathf.Cos(a) * radius * 0.6f, center.z + Mathf.Sin(a) * radius * 0.6f, out _, out _)) ok++;
        }
        return ok / (float)total >= requirement;
    }

    bool NearAnyPlateau(float x, float z, float radiusMultiplier, float extra)
    {
        if (floorGenerator == null) return false;
        foreach (var p in floorGenerator.GeneratedPlateaus)
        {
            float d = new Vector2(p.center.x - x, p.center.z - z).magnitude;
            if (d < p.radius * radiusMultiplier + extra) return true;
        }
        return false;
    }

    // ---------- Placing the corals of one reef ----------

    int SpawnReef(string name, Zone zone, Vector3 center, float radius, float plateauTopY, List<CoralEntry> eligible, float aspect)
    {
        var parent = new GameObject(name).transform;
        parent.SetParent(root, false);
        currentReefPositions = new List<Vector3>();

        float noiseOffset = (float)rng.NextDouble() * 1000f;
        float shapeRot = (float)rng.NextDouble() * Mathf.PI * 2f;
        var placed = new List<Vector2>();
        var placedMul = new List<float>();
        float totalWeight = 0f;
        foreach (var e in eligible) totalWeight += e.spawnWeight;

        float spacing = Rand(Mathf.Min(minimumSpacing, maximumSpacing), Mathf.Max(minimumSpacing, maximumSpacing));
        float dLo = Mathf.Min(minimumDensity, maximumDensity), dHi = Mathf.Max(minimumDensity, maximumDensity);
        float area = Mathf.PI * radius * radius;
        int target = Mathf.Min(Mathf.Max(1, absoluteMaximumPerReef), Mathf.RoundToInt(Rand(dLo, dHi) * area / 100f));

        float sLo = Mathf.Min(minimumScale, maximumScale);
        float sHi = Mathf.Max(minimumScale, maximumScale);

        var placedRadius = new List<float>();
        var placedEntry = new List<CoralEntry>();
        float eLo = Mathf.Min(minimumClumpExtra, maximumClumpExtra);
        float eHi = Mathf.Max(minimumClumpExtra, maximumClumpExtra);

        int attempts = target * 30;
        while (placed.Count < target && attempts-- > 0)
        {
            Vector2 xz;
            CoralEntry entry;
            float myScale;
            float myRadius;
            float myMul;

            bool clump = placed.Count > 0 && (float)rng.NextDouble() < clumpChance;
            if (clump)
            {
                // Choose an existing coral and grow next to it, just outside the distance they must keep.
                int k = rng.Next(placed.Count);
                entry = ((float)rng.NextDouble() < sameKindChance && eligible.Contains(placedEntry[k])) ? placedEntry[k] : PickEntry(eligible, totalWeight);
                float rs = Rand(sLo, sHi);
                myScale = SizeFactor(entry) * rs;
                myRadius = EntryRadius(entry, rs);
                myMul = Mathf.Max(0.01f, entry.spacingMultiplier);
                float dist = RequiredDistance(spacing, myMul, myRadius, placedMul[k], placedRadius[k]) + Rand(eLo, eHi);
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                xz = placed[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist;

                // Stay inside the reef outline.
                if (!NaturalShape.Inside(xz - new Vector2(center.x, center.z), radius, edgeRoughness, aspect, shapeRot, noiseOffset)) continue;
            }
            else
            {
                // A random spot inside the stretched, lumpy outline, thinned out by the patchiness noise.
                xz = new Vector2(center.x, center.z) + NaturalShape.Sample(rng, radius, edgeRoughness, centerBias, aspect, shapeRot, noiseOffset);
                if (!NaturalShape.PassesPatchiness(xz, noiseOffset, patchiness, (float)rng.NextDouble())) continue;

                entry = PickEntry(eligible, totalWeight);
                float rs = Rand(sLo, sHi);
                myScale = SizeFactor(entry) * rs;
                myRadius = EntryRadius(entry, rs);
                myMul = Mathf.Max(0.01f, entry.spacingMultiplier);
            }

            // Every coral checks how close it is to all its neighbors (distance depends on both sizes).
            bool tooClose = false;
            for (int i = 0; i < placed.Count; i++)
            {
                float need = RequiredDistance(spacing, myMul, myRadius, placedMul[i], placedRadius[i]);
                if ((placed[i] - xz).sqrMagnitude < need * need) { tooClose = true; break; }
            }
            if (tooClose) continue;

            float x = xz.x, z = xz.y;
            if (!TryGetFloor(x, z, out Vector3 pos, out Vector3 normal)) continue;

            if (zone == Zone.Plateau && Mathf.Abs(pos.y - plateauTopY) > plateauHeightTolerance) continue;   // off the plateau top
            if (zone == Zone.FlatGround && avoidPlateausForFlatReefs && NearAnyPlateau(x, z, 1.15f, 0f)) continue;

            Quaternion yaw = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, Vector3.up);
            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), alignToSlope);
            Quaternion rot = tilt * yaw * Quaternion.Euler(entry.rotationOffset) * UprightFix(entry.upright);

            var go = Instantiate(entry.prefab, pos + Vector3.up * verticalOffset, rot, parent);
            go.SetActive(true);
            go.transform.localScale = entry.prefab.transform.localScale * myScale;

            currentReefPositions.Add(pos);
            placed.Add(xz);
            placedMul.Add(myMul);
            placedRadius.Add(myRadius);
            placedEntry.Add(entry);
        }
        return placed.Count;
    }

    // ---------- Terrain helpers ----------

    // Terrain height + normal at a world XZ, with depth and slope filters applied.
    bool TryGetFloor(float x, float z, out Vector3 point, out Vector3 normal)
    {
        point = default; normal = Vector3.up;

        var t = oceanFloor.transform.position;
        var size = oceanFloor.terrainData.size;
        if (x < t.x || z < t.z || x > t.x + size.x || z > t.z + size.z) return false;

        float y = oceanFloor.SampleHeight(new Vector3(x, 0, z)) + t.y;   // SampleHeight is relative to terrain Y
        float depth = waterSurfaceY - y;
        if (useDepthFilter && (depth < minimumDepth || depth > maximumDepth)) return false;

        float nx = (x - t.x) / size.x, nz = (z - t.z) / size.z;
        if (oceanFloor.terrainData.GetSteepness(nx, nz) > maximumSlope) return false;

        normal = oceanFloor.terrainData.GetInterpolatedNormal(nx, nz);
        point = new Vector3(x, y, z);
        return true;
    }

    // ---------- Coral helpers ----------

    List<CoralEntry> Eligible(List<CoralEntry> valid, Zone zone)
    {
        var list = valid.FindAll(c => c.spawnsOn == Zone.Both || c.spawnsOn == zone);
        if (list.Count == 0 && !warnedMissingZone)
            Debug.LogWarning($"CoralReefSpawner: no coral is set to spawn on {zone} reefs (set 'Spawns On' to {zone} or Both on at least one coral).");
        if (list.Count == 0) warnedMissingZone = true;
        return list;
    }

    CoralEntry PickEntry(List<CoralEntry> entries, float totalWeight)
    {
        float roll = (float)rng.NextDouble() * totalWeight;
        foreach (var e in entries)
        {
            roll -= e.spawnWeight;
            if (roll <= 0f) return e;
        }
        return entries[entries.Count - 1];
    }

    static Quaternion UprightFix(UprightMode mode)
    {
        switch (mode)
        {
            case UprightMode.PlusX:  return Quaternion.FromToRotation(Vector3.right, Vector3.up);
            case UprightMode.MinusX: return Quaternion.FromToRotation(Vector3.left, Vector3.up);
            case UprightMode.MinusY: return Quaternion.FromToRotation(Vector3.down, Vector3.up);
            case UprightMode.PlusZ:  return Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            case UprightMode.MinusZ: return Quaternion.FromToRotation(Vector3.back, Vector3.up);
            default:                 return Quaternion.identity;   // None, PlusY
        }
    }

    // Factor that makes the coral's largest dimension equal targetSizeMeters (1 if not set).
    float SizeFactor(CoralEntry entry)
    {
        if (entry.targetSizeMeters <= 0f) return 1f;

        if (!sizeCache.TryGetValue(entry.prefab, out float largest))
        {
            largest = 0f;
            Matrix4x4 toRoot = entry.prefab.transform.worldToLocalMatrix;
            Bounds? found = null;
            foreach (var rend in entry.prefab.GetComponentsInChildren<Renderer>(true))
            {
                Bounds lb = rend.localBounds;
                Matrix4x4 m = toRoot * rend.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 pt = m.MultiplyPoint3x4(c);
                    if (found == null) found = new Bounds(pt, Vector3.zero);
                    else { var f = found.Value; f.Encapsulate(pt); found = f; }
                }
            }
            if (found.HasValue)
            {
                Vector3 s = Vector3.Scale(found.Value.size, entry.prefab.transform.localScale);
                largest = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            }
            sizeCache[entry.prefab] = largest;
        }

        return largest > 0.0001f ? entry.targetSizeMeters / largest : 1f;
    }

    // Distance two corals must keep: a gap (scaled by the bigger spacing multiplier) plus part of their combined sizes.
    float RequiredDistance(float gap, float mulA, float radiusA, float mulB, float radiusB)
    {
        return gap * Mathf.Max(mulA, mulB) + sizeBasedSpacing * (radiusA + radiusB);
    }

    // Rough footprint radius of a placed coral: half its target size times the random scale roll.
    // Corals with no target size set count as 0.5 m.
    float EntryRadius(CoralEntry entry, float randomScale)
    {
        return entry.targetSizeMeters > 0f ? 0.5f * entry.targetSizeMeters * randomScale : 0.5f;
    }

    float Rand(float a, float b) => a + (b - a) * (float)rng.NextDouble();

    public void Clear()
    {
        SpawnZones.Clear(this);
        if (root != null) Destroy(root.gameObject);
        reefs.Clear();
        sizeCache.Clear();
        warnedMissingZone = false;
    }

    void OnDestroy() { SpawnZones.Clear(this); }

    void OnDrawGizmosSelected()
    {
        foreach (var r in reefs)
        {
            Gizmos.color = r.zone == Zone.Plateau ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(r.center, r.radius);
        }
    }
}