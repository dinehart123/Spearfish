using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns fish. Every species is one entry in the list and carries its own settings (how many, where it lives,
/// how big, how deep, how fast, how skittish), so adding a new fish = add an entry and drop in its prefab.
/// Waits for the KelpForestSpawner to finish so it knows where the forests are.
/// </summary>
public class FishSpawner : MonoBehaviour
{
    [Serializable]
    public class FishEntry
    {
        public string name = "Fish";
        public GameObject prefab;
        [HideInInspector] public bool togglesMigrated;

        [Section("Where it lives", "!schooling")]
        [Tooltip("Spawns in kelp forests (turns on the kelp forest settings below).")]
        public bool livesInKelpForests = true;
        [ShowIf("!schooling")]
        [Tooltip("Spawns over seagrass meadows (turns on the seagrass settings below).")]
        public bool livesInMeadows = true;
        [ShowIf("!schooling")]
        [Tooltip("Spawns roaming open water.")]
        public bool livesInOpenWater = true;
        [ShowIf("!schooling")]
        [Tooltip("Spawns on the coral reefs (turns on the coral reef settings below).")]
        public bool livesOnCoralReefs = false;
        [ShowIf("!schooling")]
        [Tooltip("Spawns only in the deep trenches/caverns, and never leaves them.")]
        public bool livesInDeepTrenches = false;

        [Tooltip("Spawn as schools instead: the counts, groups and habitats below are replaced by the school settings, and schools roam open water.")]
        public bool schooling = false;

        [Section("School", "schooling")]
        public int minimumSchoolCount = 3;
        [ShowIf("schooling")] public int maximumSchoolCount = 6;
        [ShowIf("schooling")] public int minimumSchoolSize = 12;
        [ShowIf("schooling")] public int maximumSchoolSize = 25;
        [ShowIf("schooling")]
        [Tooltip("How far the fish start spread out when a school spawns (m).")]
        public float schoolSpread = 6f;
        [ShowIf("schooling")]
        [Tooltip("The whole school panics and bolts when the player gets this close to any fish in it (m).")]
        public float schoolFleeDistance = 1.5f;
        [ShowIf("schooling")]
        [Tooltip("Fish swim loosely and on their own until the player is this close; then they school up tightly and swim in sync (m).")]
        public float schoolGatherDistance = 30f;
        [ShowIf("schooling")]
        [Tooltip("How much wider the loose school is than the tight ball.")]
        public float schoolLooseSpread = 5f;
        [ShowIf("schooling")]
        [Tooltip("The school flows around the player, leaving this empty bubble around them (m).")]
        public float schoolAvoidRadius = 2.5f;
        [ShowIf("schooling")]
        [Tooltip("The school drifts away from the player when they are closer than this (m). 0 = never.")]
        public float schoolRetreatDistance = 12f;
        [ShowIf("schooling")]
        [Tooltip("Fish farther than this from the school's center are pulled back in (m).")]
        public float schoolCohesionRadius = 3.5f;

        [Section("How many", "!schooling")]
        public int minimumCount = 40;
        [ShowIf("!schooling")] public int maximumCount = 70;
        [ShowIf("!schooling", "livesInKelpForests")]
        [Tooltip("Share of this species that lives in kelp forests. Forest + meadow shares should add up to 1 or less; the rest roam open water.")]
        public float forestFraction = 0.8f;   // 0 to 1
        [ShowIf("!schooling", "livesInMeadows")]
        [Tooltip("Share that lives over seagrass meadows.")]
        public float meadowFraction = 0f;   // 0 to 1
        [ShowIf("!schooling")] public int minimumGroupSize = 1;
        [ShowIf("!schooling")] public int maximumGroupSize = 4;
        [ShowIf("!schooling")] public float groupSpread = 3f;
        [ShowIf("!schooling", "livesInKelpForests")]
        [Tooltip("Every kelp forest gets at least this many of this species (random between min and max per forest). Counts toward the total above.")]
        public int minimumPerForest = 3;
        [ShowIf("!schooling", "livesInKelpForests")] public int maximumPerForest = 8;
        [ShowIf("!schooling", "livesInMeadows")]
        [Tooltip("Every seagrass meadow gets at least this many (random between min and max per meadow). 0 = none guaranteed.")]
        public int minimumPerMeadow = 0;
        [ShowIf("!schooling", "livesInMeadows")] public int maximumPerMeadow = 0;

        [Section("Coral reef fish", "!schooling", "livesOnCoralReefs")]
        [Tooltip("Share of the random (non-guaranteed) fish that live on reefs. The guaranteed per-reef fish below always spawn.")]
        public float reefFraction = 1f;   // 0 to 1
        [ShowIf("!schooling", "livesOnCoralReefs")]
        [Tooltip("Fish per reef. With 'Scale With Reef Size' on, the smallest reef gets the minimum and the biggest reef the maximum. Counts toward the total above (set the total to 0 to use only the per-reef counts).")]
        public int minimumPerReef = 3;
        [ShowIf("!schooling", "livesOnCoralReefs")] public int maximumPerReef = 8;
        [ShowIf("!schooling", "livesOnCoralReefs")]
        [Tooltip("On: bigger reefs get more fish (smallest reef = minimum, biggest = maximum). Off: random between minimum and maximum on every reef.")]
        public bool scalePerReefWithSize = true;
        [ShowIf("!schooling", "livesOnCoralReefs")]
        [Tooltip("Each fish keeps a territory this big (m) around a coral and darts back into it when scared. 0 = roams the whole reef.")]
        public float reefTerritoryMinRadius = 0f;
        [ShowIf("!schooling", "livesOnCoralReefs")] public float reefTerritoryMaxRadius = 0f;
        [ShowIf("!schooling", "livesOnCoralReefs")] public float reefMinHeightAboveFloor = 0.4f;
        [ShowIf("!schooling", "livesOnCoralReefs")] public float reefMaxHeightAboveFloor = 3f;

        [Section("Deep trench fish", "!schooling", "livesInDeepTrenches")]
        [Tooltip("Share of this species that lives in the deep trenches (the rest follows the other ticked habitats).")]
        public float deepFraction = 1f;   // 0 to 1
        [ShowIf("!schooling", "livesInDeepTrenches")]
        [Tooltip("A spot counts as a deep trench where the sea floor is at least this far below the surface (m). Normal sea floor is about 20-75 m, trenches are deeper.")]
        public float deepMinFloorDepth = 100f;
        [ShowIf("!schooling", "livesInDeepTrenches")]
        [Tooltip("Every deep trench gets at least this many of this species (random between min and max per trench). Counts toward the total above.")]
        public int minimumPerTrench = 1;
        [ShowIf("!schooling", "livesInDeepTrenches")] public int maximumPerTrench = 3;
        [ShowIf("!schooling", "livesInDeepTrenches")]
        [Tooltip("The fish stay within this many meters of the deepest part of their trench, so they live down at the bottom, not up the walls.")]
        public float deepStayWithinBottom = 30f;
        [ShowIf("!schooling", "livesInDeepTrenches")]
        [Tooltip("Max climb/dive angle (degrees). Low = mostly horizontal swimming.")]
        public float deepMaxPitch = 8f;
        [ShowIf("!schooling", "livesInDeepTrenches")] public float deepMinHeightAboveFloor = 2f;
        [ShowIf("!schooling", "livesInDeepTrenches")] public float deepMaxHeightAboveFloor = 12f;

        [Section("Size (body length in meters; converted models are 1 m long at scale 1)")]
        public float minimumLength = 0.8f;
        public float maximumLength = 1.4f;
        [Tooltip("If off, the global Size Multiplier does not apply to this species.")]
        public bool useGlobalSizeMultiplier = true;

        [Section("Kelp forest fish", "!schooling", "livesInKelpForests")]
        public float forestMinHeightAboveFloor = 1.5f;
        [ShowIf("!schooling", "livesInKelpForests")] public float forestMaxHeightAboveFloor = 10f;

        [Section("Seagrass meadow fish", "!schooling", "livesInMeadows")]
        [Tooltip("Minimum height above the TOP of the seagrass (m). The grass height is read from the Seagrass Meadow Spawner, so the fish always spawn and swim at least this far above the blades, whatever the grass size.")]
        public float meadowMinHeightAboveGrass = 1f;
        [ShowIf("!schooling", "livesInMeadows")]
        [Tooltip("On: fish swim at a depth below the water surface, so a meadow that overlaps a deep trench does not pull them down into it. Off: height above the sea floor (follows the floor, including down into trenches).")]
        public bool meadowUseSurfaceDepth = true;
        [ShowIf("!schooling", "livesInMeadows", "meadowUseSurfaceDepth")]
        [Tooltip("Minimum depth below the water surface (m). Raised automatically if needed to stay above the grass.")]
        public float meadowMinDepthBelowSurface = 6f;
        [ShowIf("!schooling", "livesInMeadows", "meadowUseSurfaceDepth")]
        public float meadowMaxDepthBelowSurface = 20f;
        [ShowIf("!schooling", "livesInMeadows", "!meadowUseSurfaceDepth")]
        [Tooltip("Height above the sea floor (m). Raised automatically if needed to stay above the grass.")]
        public float meadowMinHeightAboveFloor = 2f;
        [ShowIf("!schooling", "livesInMeadows", "!meadowUseSurfaceDepth")] public float meadowMaxHeightAboveFloor = 6f;
        [ShowIf("!schooling", "livesInMeadows")]
        [Tooltip("On: the fish live down inside the seagrass (height above the floor only, the grass height is ignored). Off: they stay above the blades.")]
        public bool meadowInsideGrass = false;

        [Section("Open water fish", "livesInOpenWater|schooling")]
        public float openWaterMinHeightAboveFloor = 3f;
        [ShowIf("livesInOpenWater|schooling")] public float openWaterMaxHeightAboveFloor = 20f;
        [ShowIf("livesInOpenWater|schooling")] public float openWaterMinDepth = 5f;
        [ShowIf("livesInOpenWater|schooling")] public float openWaterMaxDepth = 40f;

        [Section("Behavior")]
        public float minimumCruiseSpeed = 0.5f;
        public float maximumCruiseSpeed = 1.1f;
        [Tooltip("Sprint speed when it bolts from you or a hit (m/s).")]
        public float minimumFleeSpeed = 2.5f;
        public float maximumFleeSpeed = 3.5f;
        [Range(0f, 1f)] public float minimumSkittishness = 0.2f;
        [Range(0f, 1f)] public float maximumSkittishness = 0.9f;
        [ShowIf("!schooling", "livesInKelpForests|livesInMeadows|livesOnCoralReefs")]
        [Tooltip("Chance per timer expiry that a kelp forest, meadow or reef fish takes a trip into open water.")]
        public float tripChance = 0.5f;   // 0 to 1

        [Tooltip("Detection range multipliers while the player swims normally / sprints. Filled in from the fish prefab; change them here to override it for this species.")]
        public float swimDetectionMultiplier = 0.75f;
        public float sprintDetectionMultiplier = 1.5f;
        [HideInInspector] public bool detectionMigrated;

        [Tooltip("Attacks the player when they get close (like the moray eel) instead of fleeing.")]
        public bool aggressive = false;
        [ShowIf("aggressive")] public float aggroDistance = 7f;
        [ShowIf("aggressive")] public float attackSpeed = 4.5f;
        [ShowIf("aggressive")] public float biteDamage = 10f;
        [ShowIf("aggressive")] public float biteCooldown = 2.5f;
    }

    [Header("References")]
    public Terrain oceanFloor;
    public KelpForestSpawner kelpSpawner;
    public SeagrassMeadowSpawner seagrassSpawner;
    public CoralReefSpawner coralSpawner;
    public float waterSurfaceY = 0f;

    [Header("Species")]
    public List<FishEntry> species = new List<FishEntry>();

    [Header("Size (adjust while playing to resize every fish)")]
    [Tooltip("Multiplies every fish's size, on top of each species' own length range.")]
    public float sizeMultiplier = 1.5f;

    [Header("World")]
    public float edgeMargin = 40f;

    [Header("Randomness")]
    public bool useRandomSeed = true;
    public int seed = 4242;

    [Header("Timing")]
    public bool spawnOnStart = true;
    public float waitForKelpTimeout = 15f;

    // Kept so scenes saved with the old single-list layout still load; migrated automatically.
    [HideInInspector] public List<FishEntry> fishPrefabs = new List<FishEntry>();

    Transform container;
    System.Random rng;
    readonly List<(Transform t, float baseScale, bool global)> spawned = new List<(Transform, float, bool)>();
    float lastMultiplier = -1f;

    void Awake() => Migrate();

    void OnValidate() => Migrate();

    // Moves entries saved by the old single-list layout into the Species list (works in edit mode too).
    void Migrate()
    {
        if (species.Count == 0 && fishPrefabs.Count > 0)
        {
            species.AddRange(fishPrefabs);
            fishPrefabs.Clear();
        }

        // Entries saved before the Lives In checkboxes existed: tick the habitats they were already using.
        foreach (var e in species)
        {
            if (e == null || e.togglesMigrated) continue;
            float ff = Mathf.Clamp01(e.forestFraction), mf = Mathf.Clamp01(e.meadowFraction);
            e.livesInKelpForests = ff > 0f || e.maximumPerForest > 0;
            e.livesInMeadows = mf > 0f || e.maximumPerMeadow > 0;
            e.livesInOpenWater = 1f - ff - mf > 0.001f;
            e.togglesMigrated = true;
        }

        // Show the prefab's real detection multipliers in the entry (older entries had 0 = 'use the prefab').
        foreach (var e in species)
        {
            if (e == null || e.detectionMigrated || e.prefab == null) continue;
            var ps = e.prefab.GetComponent<FishSwimmer>();
            if (ps != null)
            {
                e.swimDetectionMultiplier = ps.swimDetectionMultiplier;
                e.sprintDetectionMultiplier = ps.sprintDetectionMultiplier;
            }
            e.detectionMigrated = true;
        }
    }

    void Start()
    {
        if (spawnOnStart) StartCoroutine(SpawnWhenReady());
    }

    void Update()
    {
        // Live resize: change Size Multiplier in the Inspector during Play.
        if (!Mathf.Approximately(sizeMultiplier, lastMultiplier))
        {
            lastMultiplier = sizeMultiplier;
            foreach (var (t, b, g) in spawned) if (t != null) t.localScale = Vector3.one * b * (g ? sizeMultiplier : 1f);
        }
    }

    IEnumerator SpawnWhenReady()
    {
        float t = 0f;
        while (t < waitForKelpTimeout)
        {
            bool terrainReady = oceanFloor != null && oceanFloor.terrainData != null;
            bool kelpReady = kelpSpawner == null || !kelpSpawner.isActiveAndEnabled || kelpSpawner.ForestCount > 0;
            bool grassReady = seagrassSpawner == null || !seagrassSpawner.isActiveAndEnabled || seagrassSpawner.MeadowCount > 0;
            bool reefReady = coralSpawner == null || !coralSpawner.isActiveAndEnabled || coralSpawner.ReefCount > 0;
            if (terrainReady && kelpReady && grassReady && reefReady) break;
            t += Time.deltaTime;
            yield return null;
        }
        yield return null;
        Spawn();
    }

    float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    float FloorAt(float x, float z) => oceanFloor.SampleHeight(new Vector3(x, 0f, z)) + oceanFloor.transform.position.y;

    Vector2 RandomDisc()
    {
        float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0f, 1f));
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    [ContextMenu("Respawn")]
    public void Spawn()
    {
        Clear();
        if (oceanFloor == null || oceanFloor.terrainData == null) { Debug.LogWarning("FishSpawner: no ocean floor terrain."); return; }
        rng = new System.Random(useRandomSeed ? Environment.TickCount : seed);
        FishSwimmer.TerrainRef = oceanFloor;
        deepAreaCache.Clear();

        container = new GameObject("Spawned Fish").transform;
        container.SetParent(transform, false);

        var forests = new List<(Vector2 c, float r)>();
        var meadowsList = new List<(Vector2 c, float r)>();
        if (kelpSpawner != null)
            for (int i = 0; i < kelpSpawner.ForestCount; i++)
                if (kelpSpawner.GetForest(i, out var c, out var r)) forests.Add((new Vector2(c.x, c.z), r));
        if (seagrassSpawner != null)
            for (int i = 0; i < seagrassSpawner.MeadowCount; i++)
                if (seagrassSpawner.GetMeadow(i, out var c, out var r)) meadowsList.Add((c, r));

        var reefInfos = new List<ReefInfo>();
        currentReefs = reefInfos;
        if (coralSpawner != null)
            for (int i = 0; i < coralSpawner.ReefCount; i++)
                if (coralSpawner.GetReef(i, out var rc, out var rr, out var corals) && corals != null && corals.Count > 0)
                    reefInfos.Add(new ReefInfo { center = new Vector2(rc.x, rc.z), radius = rr, corals = corals });
        float reefRMin = float.MaxValue, reefRMax = 0f;
        foreach (var ri in reefInfos) { reefRMin = Mathf.Min(reefRMin, ri.radius); reefRMax = Mathf.Max(reefRMax, ri.radius); }

        foreach (var e in species)
        {
            if (e == null || e.prefab == null) continue;
            if (e.schooling) { SpawnSchools(e); continue; }
            int target = rng.Next(e.minimumCount, Mathf.Max(e.minimumCount, e.maximumCount) + 1);
            int count = 0, forestCount = 0, meadowCount = 0, deepCount = 0, reefCount = 0;

            // Guaranteed fish in every forest and every meadow, placed in groups (never smaller than Minimum Group Size).
            foreach (var (c, r) in e.livesInKelpForests ? forests : new List<(Vector2 c, float r)>())
            {
                int n = rng.Next(e.minimumPerForest, Mathf.Max(e.minimumPerForest, e.maximumPerForest) + 1);
                for (int placed = 0, tries = n * 10 + 10; placed < n && tries-- > 0;)
                {
                    int got = PlaceGroup(e, c + RandomDisc() * r * 0.85f, RollGroup(e, n - placed), Habitat.Forest, c, r);
                    placed += got; count += got; forestCount += got;
                }
            }
            foreach (var (c, r) in e.livesInMeadows ? meadowsList : new List<(Vector2 c, float r)>())
            {
                int n = rng.Next(e.minimumPerMeadow, Mathf.Max(e.minimumPerMeadow, e.maximumPerMeadow) + 1);
                for (int placed = 0, tries = n * 10 + 10; placed < n && tries-- > 0;)
                {
                    int got = PlaceGroup(e, c + RandomDisc() * r * 0.85f, RollGroup(e, n - placed), Habitat.Meadow, c, r);
                    placed += got; count += got; meadowCount += got;
                }
            }

            // Guaranteed fish on every coral reef (more on bigger reefs when scaling is on).
            if (e.livesOnCoralReefs)
            {
                foreach (var reef in reefInfos)
                {
                    int n;
                    if (e.scalePerReefWithSize && reefRMax > reefRMin + 0.01f)
                    {
                        float t = Mathf.Clamp01(Mathf.InverseLerp(reefRMin, reefRMax, reef.radius) + Range(-0.15f, 0.15f));
                        n = Mathf.RoundToInt(Mathf.Lerp(e.minimumPerReef, Mathf.Max(e.minimumPerReef, e.maximumPerReef), t));
                    }
                    else n = rng.Next(e.minimumPerReef, Mathf.Max(e.minimumPerReef, e.maximumPerReef) + 1);

                    for (int placed = 0, tries = n * 10 + 10; placed < n && tries-- > 0;)
                    {
                        PickReefTerritory(e, reef, out Vector2 tc, out float tr);
                        int got = PlaceGroup(e, tc + RandomDisc() * tr * 0.6f, RollGroup(e, n - placed), Habitat.Reef, tc, tr);
                        placed += got; count += got; reefCount += got;
                    }
                }
            }

            // Guaranteed fish in every deep trench (found by scanning the sea floor for connected deep areas).
            if (e.livesInDeepTrenches)
            {
                foreach (var area in GetDeepAreas(e.deepMinFloorDepth))
                {
                    var cells = area.cells;
                    curDeepBottom = area.maxDepth;
                    int n = rng.Next(e.minimumPerTrench, Mathf.Max(e.minimumPerTrench, e.maximumPerTrench) + 1);
                    for (int placed = 0, tries = n * 15 + 15; placed < n && tries-- > 0;)
                    {
                        Vector2 cell = cells[rng.Next(cells.Count)];
                        Vector2 p = cell + new Vector2(Range(-2.5f, 2.5f), Range(-2.5f, 2.5f));
                        int got = PlaceGroup(e, p, RollGroup(e, n - placed), Habitat.Deep, default, 0f);
                        placed += got; count += got; deepCount += got;
                    }
                }
            }

            // The rest, up to this species' total, by habitat share (only habitats that are ticked and exist in this world).
            float ff = Mathf.Clamp01(e.forestFraction), mf = Mathf.Clamp01(e.meadowFraction);
            float wForest = e.livesInKelpForests && forests.Count > 0 ? ff : 0f;
            float wMeadow = e.livesInMeadows && meadowsList.Count > 0 ? mf : 0f;
            float df = Mathf.Clamp01(e.deepFraction);
            float wDeep = e.livesInDeepTrenches ? df : 0f;
            float rf = Mathf.Clamp01(e.reefFraction);
            float wReef = e.livesOnCoralReefs && reefInfos.Count > 0 ? rf : 0f;
            float wOpen = e.livesInOpenWater ? Mathf.Max(0f, 1f - (e.livesInKelpForests ? ff : 0f) - (e.livesInMeadows ? mf : 0f) - wDeep - (e.livesOnCoralReefs ? rf : 0f)) : 0f;
            float weightSum = wForest + wMeadow + wDeep + wReef + wOpen;
            int attempts = target * 20;
            while (count < target && attempts-- > 0)
            {
                if (weightSum <= 0f) break;
                float roll = (float)rng.NextDouble() * weightSum;
                Habitat h = roll < wForest ? Habitat.Forest : roll < wForest + wMeadow ? Habitat.Meadow : roll < wForest + wMeadow + wDeep ? Habitat.Deep : roll < wForest + wMeadow + wDeep + wReef ? Habitat.Reef : Habitat.OpenWater;

                Vector2 anchor, hc = default; float hr = 0f;
                if (h == Habitat.Reef)
                {
                    var reef = reefInfos[rng.Next(reefInfos.Count)];
                    PickReefTerritory(e, reef, out hc, out hr);
                    anchor = hc + RandomDisc() * hr * 0.6f;
                }
                else if (h == Habitat.Deep)
                {
                    if (!FindDeepPoint(e, out anchor)) continue;
                }
                else if (h == Habitat.OpenWater)
                {
                    Vector3 o = oceanFloor.transform.position, s = oceanFloor.terrainData.size;
                    anchor = new Vector2(Range(o.x + edgeMargin, o.x + s.x - edgeMargin), Range(o.z + edgeMargin, o.z + s.z - edgeMargin));
                }
                else
                {
                    var list = h == Habitat.Forest ? forests : meadowsList;
                    float areaSum = 0f;
                    foreach (var p in list) areaSum += p.r * p.r;
                    float pick = Range(0f, areaSum);
                    int fi = 0;
                    for (; fi < list.Count - 1; fi++) { pick -= list[fi].r * list[fi].r; if (pick <= 0f) break; }
                    hc = list[fi].c; hr = list[fi].r;
                    anchor = hc + RandomDisc() * hr * 0.8f;
                }

                int got = PlaceGroup(e, anchor, RollGroup(e, target - count), h, hc, hr);
                count += got;
                if (h == Habitat.Forest) forestCount += got; else if (h == Habitat.Meadow) meadowCount += got; else if (h == Habitat.Deep) deepCount += got; else if (h == Habitat.Reef) reefCount += got;
            }
            Debug.Log($"FishSpawner: {count} {e.name} ({forestCount} in kelp forests, {meadowCount} over seagrass, {deepCount} in deep trenches, {reefCount} on coral reefs, {count - forestCount - meadowCount - deepCount - reefCount} in open water).");
        }
        lastMultiplier = sizeMultiplier;
    }

    void SpawnSchools(FishEntry e)
    {
        int schools = rng.Next(e.minimumSchoolCount, Mathf.Max(e.minimumSchoolCount, e.maximumSchoolCount) + 1);
        int total = 0, made = 0;
        Vector3 o = oceanFloor.transform.position, ts = oceanFloor.terrainData.size;

        for (int attempts = schools * 30; made < schools && attempts-- > 0;)
        {
            Vector2 a = new Vector2(Range(o.x + edgeMargin, o.x + ts.x - edgeMargin), Range(o.z + edgeMargin, o.z + ts.z - edgeMargin));
            float floor = FloorAt(a.x, a.y);
            float y = floor + Range(e.openWaterMinHeightAboveFloor, e.openWaterMaxHeightAboveFloor);
            float depth = waterSurfaceY - y;
            if (depth < e.openWaterMinDepth || depth > e.openWaterMaxDepth) y = waterSurfaceY - Range(e.openWaterMinDepth, e.openWaterMaxDepth);
            if (y < floor + 2f) continue;

            var sgo = new GameObject(e.name + " School");
            sgo.transform.SetParent(container, false);
            var school = sgo.AddComponent<FishSchool>();
            school.terrain = oceanFloor;
            school.waterSurfaceY = waterSurfaceY;
            school.minimumHeightAboveFloor = e.openWaterMinHeightAboveFloor;
            school.maximumHeightAboveFloor = e.openWaterMaxHeightAboveFloor;
            school.minimumDepthBelowSurface = Mathf.Max(2f, e.openWaterMinDepth);
            school.maximumDepthBelowSurface = e.openWaterMaxDepth;
            school.cruiseSpeed = Range(e.minimumCruiseSpeed, Mathf.Max(e.minimumCruiseSpeed, e.maximumCruiseSpeed));
            school.fleeSpeed = Range(e.minimumFleeSpeed, Mathf.Max(e.minimumFleeSpeed, e.maximumFleeSpeed));
            school.fleeDistance = e.schoolFleeDistance;
            school.cohesionRadius = e.schoolCohesionRadius;
            school.avoidRadius = e.schoolAvoidRadius;
            school.gatherDistance = e.schoolGatherDistance;
            if (e.swimDetectionMultiplier > 0f) school.swimDetectionMultiplier = e.swimDetectionMultiplier;
            if (e.sprintDetectionMultiplier > 0f) school.sprintDetectionMultiplier = e.sprintDetectionMultiplier;
            school.looseSpreadMultiplier = e.schoolLooseSpread;
            school.retreatDistance = e.schoolRetreatDistance;

            int size = rng.Next(e.minimumSchoolSize, Mathf.Max(e.minimumSchoolSize, e.maximumSchoolSize) + 1);
            float yaw = Range(0f, 360f);
            int placed = 0;
            for (int k = 0, tries = size * 6; placed < size && tries-- > 0; k++)
            {
                Vector3 off = UnityEngine.Random.insideUnitSphere * e.schoolSpread; 
                Vector3 pos = new Vector3(a.x, y, a.y) + off;
                float f = FloorAt(pos.x, pos.z);
                pos.y = Mathf.Clamp(pos.y, f + 0.8f, waterSurfaceY - 2f);
                if (pos.y < f + 0.8f) continue;
                SpawnOne(e, pos, Habitat.OpenWater, default, 0f, school, yaw + Range(-15f, 15f));
                placed++;
            }
            if (placed == 0) { Destroy(sgo); continue; }
            total += placed; made++;
        }
        Debug.Log($"FishSpawner: {made} schools of {e.name}, {total} fish in total.");
    }

    // Random group size in [min, max], trimmed to what is still needed but never below the minimum group size.
    int RollGroup(FishEntry e, int remaining)
    {
        int minG = Mathf.Max(1, e.minimumGroupSize);
        int size = rng.Next(minG, Mathf.Max(minG, e.maximumGroupSize) + 1);
        return Mathf.Max(minG, Mathf.Min(size, remaining));
    }

    // Places a whole group around an anchor; returns how many fish were actually placed.
    int PlaceGroup(FishEntry e, Vector2 anchor, int size, Habitat h, Vector2 hc, float hr)
    {
        int placed = 0;
        for (int g = 0, tries = size * 6; placed < size && tries-- > 0; g++)
        {
            Vector2 p = anchor + (placed == 0 ? Vector2.zero : RandomDisc() * e.groupSpread);
            if (PlaceAt(e, p, h, hc, hr)) placed++;
        }
        return placed;
    }

    float GrassClearance(FishEntry e)
    {
        float grassTop = 0f;
        if (seagrassSpawner != null)
        {
            float size = 0f;
            foreach (var p in seagrassSpawner.plants) if (p != null && p.prefab != null) size = Mathf.Max(size, p.sizeMultiplier);
            if (size <= 0f) size = 1f;
            grassTop = seagrassSpawner.maximumHeight * size;
        }
        return grassTop + e.meadowMinHeightAboveGrass;
    }

    // Height range above the floor for fish over meadows: never lower than (grass top + the species' clearance).
    void MeadowHeights(FishEntry e, out float min, out float max)
    {
        if (e.meadowInsideGrass)
        {
            min = Mathf.Max(0.05f, e.meadowMinHeightAboveFloor);
            max = Mathf.Max(e.meadowMaxHeightAboveFloor, min + 0.2f);
            return;
        }
        float grassTop = 0f;
        if (seagrassSpawner != null)
        {
            float size = 0f;
            foreach (var p in seagrassSpawner.plants) if (p != null && p.prefab != null) size = Mathf.Max(size, p.sizeMultiplier);
            if (size <= 0f) size = 1f;
            grassTop = seagrassSpawner.maximumHeight * size;
        }
        min = Mathf.Max(e.meadowMinHeightAboveFloor, grassTop + e.meadowMinHeightAboveGrass);
        max = Mathf.Max(e.meadowMaxHeightAboveFloor, min + 0.5f);
    }

    List<ReefInfo> currentReefs = new List<ReefInfo>();
    class ReefInfo { public Vector2 center; public float radius; public List<Vector3> corals; }

    // A fish's territory: a spot around one of the reef's corals (or the whole reef if the territory radius is 0).
    void PickReefTerritory(FishEntry e, ReefInfo reef, out Vector2 center, out float radius)
    {
        float lo = Mathf.Min(e.reefTerritoryMinRadius, e.reefTerritoryMaxRadius), hi = Mathf.Max(e.reefTerritoryMinRadius, e.reefTerritoryMaxRadius);
        if (hi <= 0.01f) { center = reef.center; radius = Mathf.Max(3f, reef.radius); return; }
        Vector3 c = reef.corals[rng.Next(reef.corals.Count)];
        center = new Vector2(c.x, c.z);
        radius = Mathf.Max(1f, Range(lo, hi));
    }

    class DeepArea { public List<Vector2> cells = new List<Vector2>(); public float maxDepth; }
    readonly Dictionary<float, List<DeepArea>> deepAreaCache = new Dictionary<float, List<DeepArea>>();
    float curDeepBottom;   // floor depth of the trench currently being placed into

    float DeepRequirement(FishEntry e) => Mathf.Max(e.deepMinFloorDepth, curDeepBottom - e.deepStayWithinBottom);

    /// <summary>Scans the sea floor and returns each separate deep area (trench): its points and how deep its bottom is.</summary>
    List<DeepArea> GetDeepAreas(float minFloorDepth)
    {
        if (deepAreaCache.TryGetValue(minFloorDepth, out var cached)) return cached;

        const float step = 5f;
        Vector3 o = oceanFloor.transform.position, ts = oceanFloor.terrainData.size;
        int nx = Mathf.Max(1, (int)(ts.x / step)), nz = Mathf.Max(1, (int)(ts.z / step));
        var depth = new float[nx, nz];
        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
                depth[ix, iz] = waterSurfaceY - FloorAt(o.x + (ix + 0.5f) * step, o.z + (iz + 0.5f) * step);

        var areas = new List<DeepArea>();
        var seen = new bool[nx, nz];
        var stack = new Stack<Vector2Int>();
        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                if (depth[ix, iz] < minFloorDepth || seen[ix, iz]) continue;
                var area = new DeepArea();
                seen[ix, iz] = true; stack.Push(new Vector2Int(ix, iz));
                while (stack.Count > 0)
                {
                    var c = stack.Pop();
                    area.cells.Add(new Vector2(o.x + (c.x + 0.5f) * step, o.z + (c.y + 0.5f) * step));
                    area.maxDepth = Mathf.Max(area.maxDepth, depth[c.x, c.y]);
                    for (int d = 0; d < 4; d++)
                    {
                        int jx = c.x + (d == 0 ? 1 : d == 1 ? -1 : 0), jz = c.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        if (jx < 0 || jz < 0 || jx >= nx || jz >= nz || depth[jx, jz] < minFloorDepth || seen[jx, jz]) continue;
                        seen[jx, jz] = true; stack.Push(new Vector2Int(jx, jz));
                    }
                }
                if (area.cells.Count >= 4) areas.Add(area);   // ignore tiny specks
            }
        deepAreaCache[minFloorDepth] = areas;
        return areas;
    }

    // A random point inside a random trench (bigger trenches are picked more often); remembers that trench's depth.
    bool FindDeepPoint(FishEntry e, out Vector2 p)
    {
        var areas = GetDeepAreas(e.deepMinFloorDepth);
        p = default;
        if (areas.Count == 0) return false;
        int total = 0;
        foreach (var ar in areas) total += ar.cells.Count;
        int pick = rng.Next(total);
        foreach (var ar in areas)
        {
            if (pick < ar.cells.Count)
            {
                curDeepBottom = ar.maxDepth;
                p = ar.cells[pick] + new Vector2(Range(-2.5f, 2.5f), Range(-2.5f, 2.5f));
                return true;
            }
            pick -= ar.cells.Count;
        }
        return false;
    }

    enum Habitat { Forest, Meadow, OpenWater, Deep, Reef }

    bool PlaceAt(FishEntry e, Vector2 p, Habitat h, Vector2 homeC, float homeR)
    {
        float floor = FloorAt(p.x, p.y);
        float y;
        if (h == Habitat.Forest) y = floor + Range(e.forestMinHeightAboveFloor, e.forestMaxHeightAboveFloor);
        else if (h == Habitat.Meadow)
        {
            if (e.meadowUseSurfaceDepth && !e.meadowInsideGrass)
            {
                // A fixed depth below the surface; only lifted if the floor (grass) would be in the way.
                y = waterSurfaceY - Range(e.meadowMinDepthBelowSurface, Mathf.Max(e.meadowMinDepthBelowSurface, e.meadowMaxDepthBelowSurface));
                y = Mathf.Max(y, floor + GrassClearance(e));
            }
            else { MeadowHeights(e, out float mh0, out float mh1); y = floor + Range(mh0, mh1); }
        }
        else if (h == Habitat.Reef)
        {
            y = floor + Range(e.reefMinHeightAboveFloor, Mathf.Max(e.reefMinHeightAboveFloor, e.reefMaxHeightAboveFloor));
        }
        else if (h == Habitat.Deep)
        {
            if (waterSurfaceY - floor < DeepRequirement(e)) return false;   // not down in the trench bottom here
            y = floor + Range(e.deepMinHeightAboveFloor, Mathf.Max(e.deepMinHeightAboveFloor, e.deepMaxHeightAboveFloor));
        }
        else
        {
            y = floor + Range(e.openWaterMinHeightAboveFloor, e.openWaterMaxHeightAboveFloor);
            float depth = waterSurfaceY - y;
            if (depth < e.openWaterMinDepth || depth > e.openWaterMaxDepth) y = waterSurfaceY - Range(e.openWaterMinDepth, e.openWaterMaxDepth);
            if (y < floor + Mathf.Min(1f, e.openWaterMinHeightAboveFloor)) return false;
        }
        y = Mathf.Min(y, waterSurfaceY - 2f);
        float clear = h == Habitat.Reef ? 0.25f
            : h == Habitat.OpenWater ? Mathf.Min(0.6f, e.openWaterMinHeightAboveFloor)
            : (h == Habitat.Meadow && e.meadowInsideGrass) ? Mathf.Min(0.6f, e.meadowMinHeightAboveFloor) : 0.6f;
        if (y < floor + clear) return false;
        SpawnOne(e, new Vector3(p.x, y, p.y), h, homeC, homeR);
        return true;
    }

    FishSwimmer SpawnOne(FishEntry e, Vector3 pos, Habitat habitat, Vector2 homeC, float homeR, FishSchool school = null, float yaw = float.NaN)
    {
        var rot = Quaternion.Euler(0f, float.IsNaN(yaw) ? Range(0f, 360f) : yaw, 0f);
        var go = Instantiate(e.prefab, pos, rot, container);
        float baseScale = Range(e.minimumLength, Mathf.Max(e.minimumLength, e.maximumLength));
        go.transform.localScale = Vector3.one * baseScale * (e.useGlobalSizeMultiplier ? sizeMultiplier : 1f);
        spawned.Add((go.transform, baseScale, e.useGlobalSizeMultiplier));

        if (go.GetComponent<Fish>() == null) go.AddComponent<Fish>();
        var sw = go.GetComponent<FishSwimmer>();
        if (sw == null) sw = go.AddComponent<FishSwimmer>();

        sw.terrain = oceanFloor;
        sw.waterSurfaceY = waterSurfaceY;
        bool meadow = habitat == Habitat.Meadow;
        float mMin = 0f, mMax = 0f;
        if (meadow) MeadowHeights(e, out mMin, out mMax);
        sw.homeUseSurfaceDepth = meadow && e.meadowUseSurfaceDepth && !e.meadowInsideGrass;
        sw.homeMinDepthBelowSurface = e.meadowMinDepthBelowSurface;
        sw.homeMaxDepthBelowSurface = Mathf.Max(e.meadowMinDepthBelowSurface, e.meadowMaxDepthBelowSurface);
        if (meadow && e.meadowUseSurfaceDepth && !e.meadowInsideGrass) mMin = GrassClearance(e);
        sw.homeMinHeightAboveFloor = meadow ? mMin : e.forestMinHeightAboveFloor;
        sw.homeMaxHeightAboveFloor = meadow ? mMax : e.forestMaxHeightAboveFloor;
        sw.anchorPoints = null;
        if (habitat == Habitat.Reef)
        {
            sw.homeMinHeightAboveFloor = e.reefMinHeightAboveFloor;
            sw.homeMaxHeightAboveFloor = Mathf.Max(e.reefMinHeightAboveFloor, e.reefMaxHeightAboveFloor);
            sw.minimumHeightAboveFloor = Mathf.Min(sw.minimumHeightAboveFloor, e.reefMinHeightAboveFloor);
            sw.maximumDepthBelowSurface = 1000f;   // otherwise the open-water depth limit lifts fish off deep plateaus
            // Fish that roam the whole reef swim from coral to coral and hide in the nearest one when scared.
            if (e.reefTerritoryMaxRadius <= 0.01f && e.reefTerritoryMinRadius <= 0.01f)
            {
                float best = float.MaxValue;
                foreach (var ri in currentReefs)
                {
                    float d = (ri.center - homeC).sqrMagnitude;
                    if (d < best) { best = d; sw.anchorPoints = ri.corals; }
                }
                sw.anchorRadius = 2.5f;
            }
        }
        if (meadow) sw.minimumHeightAboveFloor = Mathf.Max(sw.minimumHeightAboveFloor, mMin);
        sw.roamMinHeightAboveFloor = e.openWaterMinHeightAboveFloor;
        sw.roamMaxHeightAboveFloor = e.openWaterMaxHeightAboveFloor;
        if (habitat != Habitat.Reef) sw.maximumDepthBelowSurface = e.openWaterMaxDepth;
        sw.requireMinFloorDepth = 0f;
        if (habitat == Habitat.Deep)
        {
            sw.maximumDepthBelowSurface = 1000f;
            sw.roamMinHeightAboveFloor = e.deepMinHeightAboveFloor;
            sw.roamMaxHeightAboveFloor = Mathf.Max(e.deepMinHeightAboveFloor, e.deepMaxHeightAboveFloor);
            sw.requireMinFloorDepth = DeepRequirement(e);
            sw.maximumPitch = e.deepMaxPitch;
            sw.minimumRoamStep = 12f; sw.maximumRoamStep = 45f;
        }
        sw.minimumCruiseSpeed = e.minimumCruiseSpeed;
        sw.maximumCruiseSpeed = e.maximumCruiseSpeed;
        sw.minimumFleeSpeed = e.minimumFleeSpeed;
        sw.maximumFleeSpeed = e.maximumFleeSpeed;
        sw.minimumSkittishness = e.minimumSkittishness;
        sw.maximumSkittishness = e.maximumSkittishness;
        sw.tripChance = Mathf.Clamp01(e.tripChance);
        if (e.swimDetectionMultiplier > 0f) sw.swimDetectionMultiplier = e.swimDetectionMultiplier;
        if (e.sprintDetectionMultiplier > 0f) sw.sprintDetectionMultiplier = e.sprintDetectionMultiplier;
        sw.aggressive = e.aggressive;
        sw.aggroDistance = e.aggroDistance;
        sw.attackSpeed = e.attackSpeed;
        sw.biteDamage = e.biteDamage;
        sw.biteCooldown = e.biteCooldown;
        sw.Reroll();
        if (habitat == Habitat.Forest || habitat == Habitat.Meadow || habitat == Habitat.Reef) sw.SetHome(homeC, homeR); else sw.ClearHome();
        if (school != null) sw.JoinSchool(school);
        return sw;
    }

    public void Clear()
    {
        spawned.Clear();
        if (container != null)
        {
            if (Application.isPlaying) Destroy(container.gameObject); else DestroyImmediate(container.gameObject);
            container = null;
        }
    }
}
