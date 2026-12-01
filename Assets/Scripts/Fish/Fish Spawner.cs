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

        [Section("Size (body length in meters; converted models are 1 m long at scale 1)")]
        public float minimumLength = 0.8f;
        public float maximumLength = 1.4f;
        [Tooltip("If off, the global Size Multiplier does not apply to this species.")]
        public bool useGlobalSizeMultiplier = true;

        [Section("Kelp forest fish", "!schooling", "livesInKelpForests")]
        public float forestMinHeightAboveFloor = 1.5f;
        [ShowIf("!schooling", "livesInKelpForests")] public float forestMaxHeightAboveFloor = 10f;

        [Section("Seagrass meadow fish", "!schooling", "livesInMeadows")]
        public float meadowMinHeightAboveFloor = 2f;
        [ShowIf("!schooling", "livesInMeadows")] public float meadowMaxHeightAboveFloor = 6f;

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
        [ShowIf("!schooling", "livesInKelpForests|livesInMeadows")]
        [Tooltip("Chance per timer expiry that a kelp forest or meadow fish takes a trip into open water.")]
        public float tripChance = 0.5f;   // 0 to 1
    }

    [Header("References")]
    public Terrain oceanFloor;
    public KelpForestSpawner kelpSpawner;
    public SeagrassMeadowSpawner seagrassSpawner;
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
            if (terrainReady && kelpReady && grassReady) break;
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

        foreach (var e in species)
        {
            if (e == null || e.prefab == null) continue;
            if (e.schooling) { SpawnSchools(e); continue; }
            int target = rng.Next(e.minimumCount, Mathf.Max(e.minimumCount, e.maximumCount) + 1);
            int count = 0, forestCount = 0, meadowCount = 0;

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

            // The rest, up to this species' total, by habitat share (only habitats that are ticked and exist in this world).
            float ff = Mathf.Clamp01(e.forestFraction), mf = Mathf.Clamp01(e.meadowFraction);
            float wForest = e.livesInKelpForests && forests.Count > 0 ? ff : 0f;
            float wMeadow = e.livesInMeadows && meadowsList.Count > 0 ? mf : 0f;
            float wOpen = e.livesInOpenWater ? Mathf.Max(0f, 1f - (e.livesInKelpForests ? ff : 0f) - (e.livesInMeadows ? mf : 0f)) : 0f;
            float weightSum = wForest + wMeadow + wOpen;
            int attempts = target * 20;
            while (count < target && attempts-- > 0)
            {
                if (weightSum <= 0f) break;
                float roll = (float)rng.NextDouble() * weightSum;
                Habitat h = roll < wForest ? Habitat.Forest : (roll < wForest + wMeadow ? Habitat.Meadow : Habitat.OpenWater);

                Vector2 anchor, hc = default; float hr = 0f;
                if (h == Habitat.OpenWater)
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
                if (h == Habitat.Forest) forestCount += got; else if (h == Habitat.Meadow) meadowCount += got;
            }
            Debug.Log($"FishSpawner: {count} {e.name} ({forestCount} in kelp forests, {meadowCount} over seagrass, {count - forestCount - meadowCount} in open water).");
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

    enum Habitat { Forest, Meadow, OpenWater }

    bool PlaceAt(FishEntry e, Vector2 p, Habitat h, Vector2 homeC, float homeR)
    {
        float floor = FloorAt(p.x, p.y);
        float y;
        if (h == Habitat.Forest) y = floor + Range(e.forestMinHeightAboveFloor, e.forestMaxHeightAboveFloor);
        else if (h == Habitat.Meadow) y = floor + Range(e.meadowMinHeightAboveFloor, e.meadowMaxHeightAboveFloor);
        else
        {
            y = floor + Range(e.openWaterMinHeightAboveFloor, e.openWaterMaxHeightAboveFloor);
            float depth = waterSurfaceY - y;
            if (depth < e.openWaterMinDepth || depth > e.openWaterMaxDepth) y = waterSurfaceY - Range(e.openWaterMinDepth, e.openWaterMaxDepth);
            if (y < floor + 1f) return false;
        }
        y = Mathf.Min(y, waterSurfaceY - 2f);
        if (y < floor + 0.6f) return false;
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
        sw.homeMinHeightAboveFloor = meadow ? e.meadowMinHeightAboveFloor : e.forestMinHeightAboveFloor;
        sw.homeMaxHeightAboveFloor = meadow ? e.meadowMaxHeightAboveFloor : e.forestMaxHeightAboveFloor;
        sw.roamMinHeightAboveFloor = e.openWaterMinHeightAboveFloor;
        sw.roamMaxHeightAboveFloor = e.openWaterMaxHeightAboveFloor;
        sw.maximumDepthBelowSurface = e.openWaterMaxDepth;
        sw.minimumCruiseSpeed = e.minimumCruiseSpeed;
        sw.maximumCruiseSpeed = e.maximumCruiseSpeed;
        sw.minimumFleeSpeed = e.minimumFleeSpeed;
        sw.maximumFleeSpeed = e.maximumFleeSpeed;
        sw.minimumSkittishness = e.minimumSkittishness;
        sw.maximumSkittishness = e.maximumSkittishness;
        sw.tripChance = Mathf.Clamp01(e.tripChance);
        sw.Reroll();
        if (habitat != Habitat.OpenWater) sw.SetHome(homeC, homeR); else sw.ClearHome();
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
