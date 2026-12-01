using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Spawns seagrass meadows (large, dense, even patches of low plants) on the runtime-generated Terrain.
/// Meadows keep away from kelp forests, coral reefs and plateaus (through SpawnZones).
///
/// A meadow has thousands of plants, so they are NOT game objects. They are drawn with GPU instancing, in chunks that are
/// skipped when far away or out of view. The plants are therefore not selectable in the Hierarchy.
/// </summary>
public class SeagrassMeadowSpawner : MonoBehaviour
{
    [System.Serializable]
    public class PlantEntry
    {
        public GameObject prefab;
        public float spawnWeight = 1f;
        [Tooltip("Multiplies this plant's height (on top of the min/max height below)")]
        public float sizeMultiplier = 1f;
    }

    // One drawable piece of a plant: all the parts of the prefab that share a material, merged into one mesh whose origin is the plant's base.
    class Part { public Mesh mesh; public Material material; }
    class Baked { public List<Part> parts = new List<Part>(); public float height; }

    class Chunk
    {
        public Bounds bounds;
        public List<Matrix4x4>[] lists;
        public Matrix4x4[][] matrices;
    }

    [Header("References")]
    public Terrain oceanFloor;
    [Tooltip("Optional. Found automatically on the Ocean Floor object. Used to keep meadows off plateaus.")]
    public RandomOceanFloor floorGenerator;
    public List<PlantEntry> plants = new List<PlantEntry>();
    public float waterSurfaceY = 0f;

    [Header("Meadows")]
    [Tooltip("Number of meadows, rolled once per spawn")]
    public int minimumMeadowCount = 6;
    public int maximumMeadowCount = 12;
    [Tooltip("Each meadow rolls its own radius (meters) between these")]
    public float minimumMeadowRadius = 20f;
    public float maximumMeadowRadius = 45f;
    [Tooltip("Min distance between two meadows, as a multiple of their radii added together (1 = just touching). Rolled per meadow.")]
    public float minimumMeadowSeparation = 0.8f;
    public float maximumMeadowSeparation = 1.4f;
    [Tooltip("How much of a meadow's area must be valid ground (right depth and slope) for it to be placed")]
    [Range(0.2f, 1f)] public float minimumValidGround = 0.5f;
    [Tooltip("Keep meadows this far from world origin (your boat)")]
    public float clearRadiusAroundOrigin = 40f;

    [Header("Density")]
    [Tooltip("Plants per 100 square meters (a 10 x 10 m square). 100 = one per square meter. Each meadow rolls its own density between min and max.")]
    public float minimumDensity = 120f;
    public float maximumDensity = 260f;
    [Tooltip("Safety limit on the total number of plants in the whole world. If the meadows would need more, every meadow is thinned evenly.")]
    public int plantLimit = 90000;

    [Header("Natural shape")]
    [Tooltip("Each meadow is stretched by a random amount between these, then rotated randomly. 1 = round.")]
    public float minimumElongation = 1f;
    public float maximumElongation = 2.5f;
    [Tooltip("0 = round, 1 = very ragged outline")]
    [Range(0f, 1f)] public float edgeRoughness = 0.5f;
    [Tooltip("0 = even carpet. Higher = thick clumps with bare gaps. Meadows look best low.")]
    [Range(0f, 1f)] public float patchiness = 0.3f;
    [Tooltip("0.5 = spread evenly. Higher = plants bunch toward the center of the meadow.")]
    [Range(0.3f, 1.5f)] public float centerBias = 0.55f;

    [Header("Plants")]
    [Tooltip("Each plant's height in meters is rolled between these")]
    public float minimumHeight = 0.9f;
    public float maximumHeight = 1.8f;
    [Tooltip("Random extra thickness per plant (1 = no change)")]
    public float minimumWidthVariation = 0.8f;
    public float maximumWidthVariation = 1.3f;
    [Tooltip("Random lean of each plant in degrees")]
    public float randomTilt = 8f;
    [Tooltip("How much each plant tilts to follow the ground. 0 = always straight up, 1 = perfectly perpendicular to the slope.")]
    [Range(0f, 1f)] public float slopeAlignment = 0.85f;
    [Tooltip("Sink the base slightly into the sand so it never floats")]
    public float verticalOffset = -0.05f;

    [Header("Filters")]
    public bool useDepthFilter = true;
    public float minimumDepth = 3f;
    public float maximumDepth = 45f;
    [Tooltip("Ground steeper than this (degrees) gets no seagrass. Plants tilt to follow the slope, so this can be high.")]
    [Range(1f, 90f)] public float maximumGroundSlope = 55f;

    [Header("Keep away from other spawners")]
    [Tooltip("Meadows won't be placed on kelp forests, coral reefs or plateaus.")]
    public bool avoidOtherSpawners = true;
    [Tooltip("Extra empty space (meters) kept between a meadow and another spawner's patch")]
    public float avoidanceMargin = 4f;

    [Header("Drawing (performance)")]
    [Tooltip("Plants farther than this from the camera are not drawn. Underwater fog hides things well before this.")]
    public float drawDistance = 90f;
    [Tooltip("Plants are grouped into square chunks of this size (meters) so whole chunks can be skipped")]
    public float chunkSize = 24f;
    [Tooltip("Far away, only this fraction of the plants in a chunk are drawn (they fade out gradually). 1 = no thinning.")]
    [Range(0.05f, 1f)] public float farThinning = 0.3f;

    [Header("Sway")]
    public bool addSway = true;
    [Tooltip("Max lean in degrees. Seagrass is short, so it needs a bigger angle than kelp to visibly move.")]
    public float swayAngle = 22f;
    [Tooltip("How fast the waves move. 1 = one wave cycle every 2 seconds")]
    public float swaySpeed = 0.5f;
    [Tooltip("Distance (meters) for one full S-curve. Seagrass is short, so keep this small.")]
    public float swayWavelength = 4f;
    [Tooltip("The bottom this many meters of the plant stays still")]
    public float swayRootedHeight = 0.3f;
    [Tooltip("Smaller = bigger, slower waves rolling across a meadow")]
    public float swayWaveScale = 0.08f;
    [Tooltip("Direction of the current in degrees (0 = +X, 90 = +Z)")]
    public float currentAngle = 0f;

    [Header("Randomness")]
    public bool useRandomSeed = true;
    public int seed = 12345;

    [Header("Timing")]
    public bool spawnOnStart = true;
    public float terrainWaitTimeout = 10f;

    System.Random rng;
    readonly Dictionary<GameObject, Baked> baked = new Dictionary<GameObject, Baked>();
    readonly List<Material> createdMaterials = new List<Material>();
    readonly List<Mesh> createdMeshes = new List<Mesh>();
    readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
    readonly List<Vector4> meadows = new List<Vector4>();   // x, z, radius, bounding radius (for gizmos and separation)
    List<PlantEntry> activeEntries;
    Shader swayShader;
    Plane[] planes = new Plane[6];

    IEnumerator Start()
    {
        if (!spawnOnStart) yield break;
        yield return null;
        if (floorGenerator == null && oceanFloor != null) floorGenerator = oceanFloor.GetComponent<RandomOceanFloor>();

        float waited = 0f;
        while (waited < terrainWaitTimeout)
        {
            bool ready = floorGenerator != null ? floorGenerator.IsGenerated : TerrainLooksGenerated();
            if (ready) break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        Spawn();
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

    // --- Read-only access to the generated meadows (used by the fish spawner) ---
    public int MeadowCount => meadows.Count;

    /// <summary>Center (x, z) and a safe radius of generated meadow i.</summary>
    public bool GetMeadow(int i, out Vector2 center, out float radius)
    {
        center = Vector2.zero; radius = 0f;
        if (i < 0 || i >= meadows.Count) return false;
        var m = meadows[i];
        center = new Vector2(m.x, m.y);
        radius = Mathf.Sqrt(m.z * Mathf.Max(m.z, m.w)) * 0.85f;
        return true;
    }

    [ContextMenu("Respawn")]
    public void Spawn()
    {
        if (oceanFloor == null) { Debug.LogError("SeagrassMeadowSpawner: assign Ocean Floor (Terrain)."); return; }
        if (floorGenerator == null) floorGenerator = oceanFloor.GetComponent<RandomOceanFloor>();

        Clear();
        rng = new System.Random(useRandomSeed ? System.Environment.TickCount : seed);

        activeEntries = plants.FindAll(p => p != null && p.prefab != null && p.spawnWeight > 0f);
        if (activeEntries.Count == 0) { Debug.LogError("SeagrassMeadowSpawner: no valid plant prefabs assigned."); return; }

        SetUpSway();
        foreach (var e in activeEntries)
            if (!Bake(e.prefab)) { Debug.LogError($"SeagrassMeadowSpawner: '{e.prefab.name}' has no meshes to draw."); activeEntries = null; Clear(); return; }

        PickMeadows();

        int total = 0;
        float totalWeight = 0f;
        foreach (var e in activeEntries) totalWeight += e.spawnWeight;

        // Roll every meadow's plant count first. If they add up to more than the cap, scale them all down evenly,
        // so the cap never leaves the last meadows empty.
        float dLo = Mathf.Min(minimumDensity, maximumDensity), dHi = Mathf.Max(minimumDensity, maximumDensity);
        var targets = new int[meadows.Count];
        long wanted = 0;
        for (int i = 0; i < meadows.Count; i++)
        {
            float r = meadows[i].z;
            targets[i] = Mathf.RoundToInt(Rand(dLo, dHi) * Mathf.PI * r * r / 100f);
            wanted += targets[i];
        }
        float scale = wanted > plantLimit ? plantLimit / (float)wanted : 1f;
        if (scale < 1f)
            Debug.LogWarning($"SeagrassMeadowSpawner: the meadows would need {wanted:N0} plants, but Plant Limit is {plantLimit:N0}. " +
                             $"Every meadow was thinned to {scale * 100f:F0}% of its density. For bigger meadows, lower Minimum/Maximum Density (plants per 100 m2) or raise Plant Limit.");
        for (int i = 0; i < meadows.Count; i++)
            total += FillMeadow(meadows[i], i, totalWeight, Mathf.RoundToInt(targets[i] * scale));

        foreach (var c in chunks.Values)
        {
            c.matrices = new Matrix4x4[c.lists.Length][];
            for (int e = 0; e < c.lists.Length; e++)
                c.matrices[e] = c.lists[e].Count > 0 ? c.lists[e].ToArray() : null;
            c.lists = null;
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"SeagrassMeadowSpawner: {meadows.Count} meadow(s), {total} plants in {chunks.Count} chunks.");
        for (int i = 0; i < meadows.Count; i++)
            sb.AppendLine($"  meadow {i}: center world (x {meadows[i].x:F1}, z {meadows[i].y:F1}), radius {meadows[i].z:F0}m");
        Debug.Log(sb.ToString());
    }

    // ---------- Meadow placement ----------

    void PickMeadows()
    {
        Vector3 size = oceanFloor.terrainData.size;
        Vector3 o = oceanFloor.transform.position;

        float rMin = Mathf.Max(1f, Mathf.Min(minimumMeadowRadius, maximumMeadowRadius));
        float rMax = Mathf.Max(rMin, Mathf.Max(minimumMeadowRadius, maximumMeadowRadius));
        float eLo = Mathf.Max(1f, Mathf.Min(minimumElongation, maximumElongation));
        float eHi = Mathf.Max(eLo, Mathf.Max(minimumElongation, maximumElongation));
        float sLo = Mathf.Min(minimumMeadowSeparation, maximumMeadowSeparation);
        float sHi = Mathf.Max(minimumMeadowSeparation, maximumMeadowSeparation);
        int cLo = Mathf.Max(0, Mathf.Min(minimumMeadowCount, maximumMeadowCount));
        int cHi = Mathf.Max(minimumMeadowCount, maximumMeadowCount);
        int want = rng.Next(cLo, cHi + 1);

        int rejGround = 0, rejOther = 0, rejSeparation = 0, rejOrigin = 0;
        int attempts = Mathf.Max(1, want) * 150;
        while (meadows.Count < want && attempts-- > 0)
        {
            float radius = Rand(rMin, rMax);
            float aspect = Rand(eLo, eHi);
            float bound = NaturalShape.BoundingRadius(radius, aspect);
            if (size.x <= bound * 2f || size.z <= bound * 2f) continue;

            float x = o.x + Rand(bound, size.x - bound);
            float z = o.z + Rand(bound, size.z - bound);

            if (new Vector2(x, z).magnitude < clearRadiusAroundOrigin + bound) { rejOrigin++; continue; }

            if (avoidOtherSpawners && (SpawnZones.Overlaps(x, z, bound, avoidanceMargin, this) || OverlapsPlateau(x, z, bound)))
            { rejOther++; continue; }

            float separation = Rand(sLo, sHi);
            bool tooClose = false;
            foreach (var m in meadows)
                if (new Vector2(m.x - x, m.y - z).magnitude < (m.z + radius) * separation) { tooClose = true; break; }
            if (tooClose) { rejSeparation++; continue; }

            if (!ValidGround(x, z, radius)) { rejGround++; continue; }

            meadows.Add(new Vector4(x, z, radius, bound));
            meadowAspects.Add(aspect);
            meadowRotations.Add(Rand(0f, Mathf.PI * 2f));
            SpawnZones.Register(this, new Vector2(x, z), bound);
        }

        if (meadows.Count < want)
            Debug.LogWarning($"SeagrassMeadowSpawner: only found room for {meadows.Count}/{want} meadows. Rejected spots: {rejGround} not enough valid ground (depth/slope), " +
                             $"{rejOther} too close to kelp/reefs/plateaus, {rejSeparation} too close to another meadow, {rejOrigin} too near the origin. " +
                             "Lower the radius or count, widen the depth range, or raise Maximum Ground Slope.");
    }

    readonly List<float> meadowAspects = new List<float>();
    readonly List<float> meadowRotations = new List<float>();

    bool ValidGround(float x, float z, float radius)
    {
        int ok = 0, total = 9;
        if (TryGetFloor(x, z, out _, out _)) ok++;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            if (TryGetFloor(x + Mathf.Cos(a) * radius * 0.6f, z + Mathf.Sin(a) * radius * 0.6f, out _, out _)) ok++;
        }
        return ok / (float)total >= minimumValidGround;
    }

    bool OverlapsPlateau(float x, float z, float bound)
    {
        if (floorGenerator == null || !floorGenerator.IsGenerated) return false;
        foreach (var p in floorGenerator.GeneratedPlateaus)
        {
            float need = p.radius + bound + avoidanceMargin;
            if (new Vector2(p.center.x - x, p.center.z - z).sqrMagnitude < need * need) return true;
        }
        return false;
    }

    // ---------- Planting ----------

    int FillMeadow(Vector4 meadow, int index, float totalWeight, int target)
    {
        Vector2 center = new Vector2(meadow.x, meadow.y);
        float radius = meadow.z;
        float aspect = meadowAspects[index];
        float rot = meadowRotations[index];
        float noiseOffset = (float)rng.NextDouble() * 1000f;

        float hLo = Mathf.Min(minimumHeight, maximumHeight), hHi = Mathf.Max(minimumHeight, maximumHeight);
        float wLo = Mathf.Min(minimumWidthVariation, maximumWidthVariation), wHi = Mathf.Max(minimumWidthVariation, maximumWidthVariation);

        int placed = 0;
        int attempts = target * 3;
        while (placed < target && attempts-- > 0)
        {
            Vector2 p = center + NaturalShape.Sample(rng, radius, edgeRoughness, centerBias, aspect, rot, noiseOffset);
            if (!NaturalShape.PassesPatchiness(p, noiseOffset, patchiness, (float)rng.NextDouble())) continue;
            if (!TryGetFloor(p.x, p.y, out Vector3 pos, out Vector3 normal)) continue;

            int entryIndex = PickEntry(totalWeight);
            var entry = activeEntries[entryIndex];
            var b = baked[entry.prefab];

            float height = Rand(hLo, hHi) * Mathf.Max(0.01f, entry.sizeMultiplier);
            float s = b.height > 0.0001f ? height / b.height : 1f;
            float w = s * Rand(wLo, wHi);

            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), slopeAlignment);
            Quaternion yaw = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, Vector3.up);
            Quaternion lean = Quaternion.Euler(Rand(-randomTilt, randomTilt), 0f, Rand(-randomTilt, randomTilt));
            var m = Matrix4x4.TRS(pos + Vector3.up * verticalOffset, tilt * yaw * lean, new Vector3(w, s, w));

            AddInstance(entryIndex, pos, m);
            placed++;
        }
        return placed;
    }

    void AddInstance(int entryIndex, Vector3 pos, Matrix4x4 m)
    {
        var key = new Vector2Int(Mathf.FloorToInt(pos.x / chunkSize), Mathf.FloorToInt(pos.z / chunkSize));
        if (!chunks.TryGetValue(key, out var chunk))
        {
            chunk = new Chunk { lists = new List<Matrix4x4>[activeEntries.Count] };
            for (int i = 0; i < chunk.lists.Length; i++) chunk.lists[i] = new List<Matrix4x4>();
            chunk.bounds = new Bounds(pos, Vector3.zero);
            chunks[key] = chunk;
        }
        chunk.bounds.Encapsulate(pos + Vector3.up * (maximumHeight * 2.5f));
        chunk.bounds.Encapsulate(pos - Vector3.up * 0.5f);
        chunk.bounds.Encapsulate(pos + new Vector3(2f, 0f, 2f));
        chunk.bounds.Encapsulate(pos - new Vector3(2f, 0f, 2f));
        chunk.lists[entryIndex].Add(m);
    }

    int PickEntry(float totalWeight)
    {
        float roll = (float)rng.NextDouble() * totalWeight;
        for (int i = 0; i < activeEntries.Count; i++)
        {
            roll -= activeEntries[i].spawnWeight;
            if (roll <= 0f) return i;
        }
        return activeEntries.Count - 1;
    }

    // ---------- Drawing ----------

    void Update()
    {
        if (chunks.Count == 0 || activeEntries == null) return;
        var cam = Camera.main;
        if (cam == null) return;

        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 camPos = cam.transform.position;
        float maxSq = drawDistance * drawDistance;

        foreach (var chunk in chunks.Values)
        {
            float sq = chunk.bounds.SqrDistance(camPos);
            if (sq > maxSq) continue;
            if (!GeometryUtility.TestPlanesAABB(planes, chunk.bounds)) continue;

            float far = Mathf.InverseLerp(drawDistance * 0.5f, drawDistance, Mathf.Sqrt(sq));
            float fraction = Mathf.Lerp(1f, farThinning, far);

            for (int e = 0; e < chunk.matrices.Length; e++)
            {
                var arr = chunk.matrices[e];
                if (arr == null) continue;
                int count = Mathf.Min(arr.Length, Mathf.CeilToInt(arr.Length * fraction));
                if (count <= 0) continue;

                foreach (var part in baked[activeEntries[e].prefab].parts)
                {
                    var rp = new RenderParams(part.material)
                    {
                        worldBounds = chunk.bounds,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = true,
                        layer = gameObject.layer
                    };
                    for (int start = 0; start < count; start += 1023)
                        Graphics.RenderMeshInstanced(rp, part.mesh, 0, arr, Mathf.Min(1023, count - start), start);
                }
            }
        }
    }

    // ---------- Baking the prefab into drawable meshes ----------

    // Merges the prefab's meshes (grouped by material) into meshes whose origin is the plant's base, so they can be instanced.
    bool Bake(GameObject prefab)
    {
        if (baked.ContainsKey(prefab)) return baked[prefab].parts.Count > 0;

        var result = new Baked();
        baked[prefab] = result;

        Matrix4x4 rootInv = prefab.transform.worldToLocalMatrix;
        var groups = new Dictionary<Material, List<CombineInstance>>();
        foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || mr == null) continue;
            var mats = mr.sharedMaterials;
            for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
            {
                var mat = mats[Mathf.Min(sub, mats.Length - 1)];
                if (mat == null) continue;
                if (!groups.TryGetValue(mat, out var list)) groups[mat] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = sub, transform = rootInv * mf.transform.localToWorldMatrix });
            }
        }

        Bounds all = new Bounds();
        bool any = false;
        foreach (var kv in groups)
        {
            var mesh = new Mesh { name = prefab.name + " (baked)" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(kv.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            createdMeshes.Add(mesh);

            var mat = new Material(kv.Key) { name = kv.Key.name + " (instanced)" };
            if (addSway && swayShader != null) mat.shader = swayShader;   // same property names as URP Lit
            mat.enableInstancing = true;
            createdMaterials.Add(mat);

            result.parts.Add(new Part { mesh = mesh, material = mat });
            if (!any) { all = mesh.bounds; any = true; } else all.Encapsulate(mesh.bounds);
        }
        result.height = all.size.y > 0.0001f ? all.size.y : Mathf.Max(all.size.x, all.size.z);
        return result.parts.Count > 0;
    }

    void SetUpSway()
    {
        swayShader = null;
        if (!addSway) { Shader.SetGlobalVector("_GrassSwayParams", Vector4.zero); return; }

        swayShader = Shader.Find("Spearfish/Seagrass Sway");
        if (swayShader == null || !swayShader.isSupported)
        {
            swayShader = null;
            Shader.SetGlobalVector("_GrassSwayParams", Vector4.zero);
            Debug.LogWarning("SeagrassMeadowSpawner: shader 'Spearfish/Seagrass Sway' not found or not supported, so the seagrass will not sway.");
            return;
        }

        float rad = currentAngle * Mathf.Deg2Rad;
        Shader.SetGlobalVector("_GrassSwayParams", new Vector4(Mathf.Tan(Mathf.Max(0.01f, swayAngle) * Mathf.Deg2Rad), Mathf.Max(0f, swaySpeed) * 0.5f, Mathf.Max(0.2f, swayWavelength), Mathf.Max(0.05f, swayRootedHeight)));
        Shader.SetGlobalVector("_GrassSwayCurrent", new Vector4(Mathf.Cos(rad), Mathf.Sin(rad), swayWaveScale, 0f));
    }

    // ---------- Terrain ----------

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
        if (oceanFloor.terrainData.GetSteepness(nx, nz) > maximumGroundSlope) return false;

        normal = oceanFloor.terrainData.GetInterpolatedNormal(nx, nz);
        point = new Vector3(x, y, z);
        return true;
    }

    float Rand(float a, float b) => a + (b - a) * (float)rng.NextDouble();

    public void Clear()
    {
        SpawnZones.Clear(this);
        chunks.Clear();
        meadows.Clear();
        meadowAspects.Clear();
        meadowRotations.Clear();
        baked.Clear();
        foreach (var m in createdMaterials) if (m != null) Destroy(m);
        foreach (var m in createdMeshes) if (m != null) Destroy(m);
        createdMaterials.Clear();
        createdMeshes.Clear();
    }

    void OnDestroy() { SpawnZones.Clear(this); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 1f, 0.3f);
        foreach (var m in meadows)
        {
            float y = oceanFloor != null ? oceanFloor.SampleHeight(new Vector3(m.x, 0, m.y)) + oceanFloor.transform.position.y : 0f;
            Gizmos.DrawWireSphere(new Vector3(m.x, y, m.y), m.w);
        }
    }
}
