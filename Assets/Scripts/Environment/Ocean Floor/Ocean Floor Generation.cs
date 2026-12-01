using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Terrain))]
[RequireComponent(typeof(TerrainCollider))]
public class RandomOceanFloor : MonoBehaviour
{
    [Header("Terrain Size")]
    public float worldSize = 500f;
    public float minHeight = 0f;
    public float maxHeight = 30f;

    [Header("Random Seed")]
    public bool randomizeEveryStart = true;
    public int seed = 12345;

    [Header("Terrain Shape")]
    public float broadNoiseScale = 0.006f;
    public float ridgeNoiseScale = 0.018f;
    public float detailNoiseScale = 0.05f;

    [Range(0f, 1f)]
    public float broadNoiseStrength = 0.3f;

    [Range(0f, 1f)]
    public float ridgeStrength = 0.35f;

    [Range(0f, 1f)]
    public float detailStrength = 0.08f;

    [Header("Cliffs")]
    [Range(0f, 1f)]
    public float cliffThreshold = 0.62f;

    [Range(0f, 1f)]
    public float cliffStrength = 0.25f;

    [Header("Random Hills and Trenches")]
    public int featureCount = 12;
    public float smallestFeatureRadius = 10f;
    public float largestFeatureRadius = 45f;

    [Range(0f, 1f)]
    public float featureStrength = 0.25f;

    [Header("Deep Trenches / Caverns")]
    [Tooltip("Carves deep trenches with steep walls. Replaces the old terrain holes.")]
    public bool createOpenings = false;
    public int openingCount = 3;

    [Tooltip("Trench size in world meters (radius). Wider than the old openings.")]
    public float smallestTrenchRadius = 25f;
    public float largestTrenchRadius = 70f;

    [Tooltip("How much longer than wide a trench can be. 1 = round pit, 3 = long channel.")]
    public float minimumElongation = 1f;
    public float maximumElongation = 3f;

    [Tooltip("Extra depth in meters below the normal ocean floor. The terrain is made taller and lowered so the normal floor stays where it was.")]
    public float trenchDepth = 120f;

    [Tooltip("Small = near-vertical cliff walls, large = gentler slopes. Keep walls at least ~2 heightmap cells wide.")]
    [Range(0.05f, 0.8f)]
    public float trenchWallWidth = 0.25f;

    [Tooltip("How ragged the trench outline is")]
    [Range(0f, 0.6f)]
    public float trenchEdgeRoughness = 0.25f;

    [Tooltip("Keeps trenches away from world origin (your boat/spawn), in meters")]
    public float trenchClearRadius = 80f;

    [Header("Flat Plateaus")]
    [Tooltip("Adds flat shelves you control directly. Count, size and height are rolled per plateau between the min/max values.")]
    public bool createPlateaus = false;
    public int minimumPlateauCount = 3;
    public int maximumPlateauCount = 8;

    [Tooltip("Plateau radius in meters, rolled per plateau")]
    public float smallestPlateauRadius = 15f;
    public float largestPlateauRadius = 45f;

    [Tooltip("Plateau height in meters above the base of the ocean floor (the floor is maxHeight - minHeight tall), rolled per plateau")]
    public float minimumPlateauHeight = 6f;
    public float maximumPlateauHeight = 22f;

    [Tooltip("Small = steep sides, large = gentle slopes")]
    [Range(0.05f, 0.8f)]
    public float plateauEdgeWidth = 0.35f;

    [Tooltip("How ragged the plateau outline is")]
    [Range(0f, 0.6f)]
    public float plateauEdgeRoughness = 0.25f;

    [Tooltip("1 = perfectly flat top, lower keeps some of the underlying bumps")]
    [Range(0f, 1f)]
    public float plateauFlatness = 1f;

    [Tooltip("Keeps plateaus away from world origin (your boat/spawn), in meters. 0 = no restriction")]
    public float plateauClearRadius = 0f;

    [Tooltip("ON = the original look, where tall noise gets cut off flat at the height limit (this is where your current flat areas come from). OFF = those accidental flats are smoothed out, so the only flat areas are the plateaus above.")]
    public bool allowNaturalFlats = true;

    // ---- Read-only info for other scripts (for example the coral reef spawner) ----
    public struct PlateauInfo
    {
        public Vector3 center;   // world position; y = top of the plateau
        public float radius;     // meters
    }

    public bool IsGenerated { get; private set; }
    public List<PlateauInfo> GeneratedPlateaus { get; } = new List<PlateauInfo>();

    private struct Feature
    {
        public Vector2 position;
        public float radius;
        public float strength;
    }

    private struct Plateau
    {
        public Vector2 center;
        public float radius;
        public float height;   // normalized 0..1 of the normal height range
        public float heightMeters;
    }

    private struct Trench
    {
        public Vector2 center;
        public float radius;
        public float length;
        public float cos;
        public float sin;
    }

    private void Start()
    {
        GenerateTerrain();
    }

    private void GenerateTerrain()
    {
        Terrain terrain = GetComponent<Terrain>();
        TerrainCollider terrainCollider = GetComponent<TerrainCollider>();

        // Create runtime-only TerrainData.
        TerrainData runtimeData = Instantiate(terrain.terrainData);

        terrain.terrainData = runtimeData;
        terrainCollider.terrainData = runtimeData;

        bool useTrenches = createOpenings && openingCount > 0 && trenchDepth > 0f;
        float normalRange = maxHeight - minHeight;
        float extraDepth = useTrenches ? trenchDepth : 0f;
        float totalRange = normalRange + extraDepth;

        runtimeData.size = new Vector3(
            worldSize,
            totalRange,
            worldSize
        );

        // Lower the terrain by the extra depth so the normal floor stays at the same world height.
        // (Start only runs once per play session, so this doesn't accumulate.)
        if (extraDepth > 0f)
        {
            Vector3 p = transform.position;
            transform.position = new Vector3(p.x, p.y - extraDepth, p.z);
        }

        int actualSeed = randomizeEveryStart
            ? UnityEngine.Random.Range(0, 1000000)
            : seed;

        System.Random random = new System.Random(actualSeed);

        float offsetX = random.Next(-100000, 100000);
        float offsetZ = random.Next(-100000, 100000);

        List<Feature> features = CreateFeatures(random);
        List<Trench> trenches = useTrenches ? CreateTrenches(random) : new List<Trench>();
        // Plateaus are rolled after everything else, so changing them never changes your hills or trenches for a given seed.
        List<Plateau> plateaus = createPlateaus ? CreatePlateaus(random, normalRange) : new List<Plateau>();

        int resolution = runtimeData.heightmapResolution;
        float[,] heights = new float[resolution, resolution];

        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float worldX =
                    x / (float)(resolution - 1) * worldSize;

                float worldZ =
                    z / (float)(resolution - 1) * worldSize;

                float broadNoise = FractalNoise(
                    worldX + offsetX,
                    worldZ + offsetZ,
                    broadNoiseScale,
                    4
                );

                float ridgeNoise = RidgedNoise(
                    worldX + offsetX,
                    worldZ + offsetZ,
                    ridgeNoiseScale,
                    3
                );

                float detailNoise = FractalNoise(
                    worldX + offsetX,
                    worldZ + offsetZ,
                    detailNoiseScale,
                    3
                );

                float height =
                    0.08f +
                    broadNoise * broadNoiseStrength +
                    ridgeNoise * ridgeStrength +
                    detailNoise * detailStrength;

                float cliffMask = SmoothStep(
                    cliffThreshold - 0.08f,
                    cliffThreshold + 0.08f,
                    broadNoise
                );

                height += cliffMask * cliffStrength;

                foreach (Feature feature in features)
                {
                    float distance = Vector2.Distance(
                        new Vector2(worldX, worldZ),
                        feature.position
                    );

                    if (distance < feature.radius)
                    {
                        float falloff = 1f - distance / feature.radius;
                        falloff *= falloff;

                        height += feature.strength * falloff;
                    }
                }

                height = allowNaturalFlats ? Mathf.Clamp01(height) : SoftCeiling(height);

                if (plateaus.Count > 0)
                {
                    float wobbleNoise = Mathf.PerlinNoise(
                        (worldX + offsetX) * 0.04f + 733f,
                        (worldZ + offsetZ) * 0.04f + 211f
                    );
                    float wobble = 1f + (wobbleNoise - 0.5f) * 2f * plateauEdgeRoughness;

                    for (int i = 0; i < plateaus.Count; i++)
                    {
                        Plateau pl = plateaus[i];
                        float dist = Vector2.Distance(new Vector2(worldX, worldZ), pl.center) / pl.radius * wobble;
                        if (dist >= 1f) continue;

                        float m = (1f - SmoothStep(1f - plateauEdgeWidth, 1f, dist)) * plateauFlatness;
                        height = Mathf.Lerp(height, pl.height, m);
                    }
                }

                // Convert to the taller terrain range (normal floor sits above the trench bottom).
                float finalHeight = (extraDepth + height * normalRange) / totalRange;

                if (trenches.Count > 0)
                {
                    float edgeNoise = Mathf.PerlinNoise(
                        (worldX + offsetX) * 0.03f,
                        (worldZ + offsetZ) * 0.03f
                    );

                    float mask = TrenchMask(new Vector2(worldX, worldZ), trenches, edgeNoise);

                    if (mask > 0f)
                    {
                        // Uneven trench bottom, a few meters of variation.
                        float bottom = 0.005f + detailNoise * (4f / totalRange);
                        finalHeight = Mathf.Lerp(finalHeight, bottom, mask);
                    }
                }

                heights[z, x] = Mathf.Clamp01(finalHeight);
            }
        }

        runtimeData.SetHeights(0, 0, heights);

        LogTrenches(trenches, extraDepth, actualSeed);
        LogPlateaus(plateaus, extraDepth);

        // Make sure the collider uses the generated terrain.
        terrainCollider.terrainData = runtimeData;
        Physics.SyncTransforms();

        // Publish plateau positions (world space) and signal that generation is finished.
        GeneratedPlateaus.Clear();
        float plateauBaseY = transform.position.y + extraDepth;
        foreach (Plateau p in plateaus)
        {
            GeneratedPlateaus.Add(new PlateauInfo
            {
                center = new Vector3(
                    transform.position.x + p.center.x,
                    plateauBaseY + p.heightMeters,
                    transform.position.z + p.center.y),
                radius = p.radius
            });
        }
        IsGenerated = true;
    }

    private List<Feature> CreateFeatures(System.Random random)
    {
        List<Feature> features = new List<Feature>();

        for (int i = 0; i < featureCount; i++)
        {
            Feature feature = new Feature();

            feature.position = new Vector2(
                (float)random.NextDouble() * worldSize,
                (float)random.NextDouble() * worldSize
            );

            feature.radius = Mathf.Lerp(
                smallestFeatureRadius,
                largestFeatureRadius,
                (float)random.NextDouble()
            );

            bool isHill = random.NextDouble() > 0.35f;

            feature.strength = isHill
                ? Mathf.Lerp(
                    0.05f,
                    featureStrength,
                    (float)random.NextDouble()
                )
                : -Mathf.Lerp(
                    0.05f,
                    featureStrength,
                    (float)random.NextDouble()
                );

            features.Add(feature);
        }

        return features;
    }

    private List<Trench> CreateTrenches(System.Random random)
    {
        List<Trench> trenches = new List<Trench>();
        Vector2 terrainOrigin = new Vector2(transform.position.x, transform.position.z);

        float rMin = Mathf.Min(smallestTrenchRadius, largestTrenchRadius);
        float rMax = Mathf.Max(smallestTrenchRadius, largestTrenchRadius);
        float eMin = Mathf.Min(minimumElongation, maximumElongation);
        float eMax = Mathf.Max(minimumElongation, maximumElongation);

        for (int i = 0; i < openingCount; i++)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float radius = Mathf.Lerp(rMin, rMax, (float)random.NextDouble());
                float length = radius * Mathf.Lerp(eMin, eMax, (float)random.NextDouble());
                float angle = (float)random.NextDouble() * Mathf.PI;

                Vector2 center = new Vector2(
                    (float)random.NextDouble() * worldSize,
                    (float)random.NextDouble() * worldSize
                );

                // Keep clear of world origin (boat / spawn).
                if ((center + terrainOrigin).magnitude < trenchClearRadius + length) continue;

                trenches.Add(new Trench
                {
                    center = center,
                    radius = radius,
                    length = length,
                    cos = Mathf.Cos(angle),
                    sin = Mathf.Sin(angle)
                });
                break;
            }
        }

        return trenches;
    }

    private List<Plateau> CreatePlateaus(System.Random random, float normalRange)
    {
        List<Plateau> plateaus = new List<Plateau>();
        Vector2 terrainOrigin = new Vector2(transform.position.x, transform.position.z);

        int cLo = Mathf.Max(0, Mathf.Min(minimumPlateauCount, maximumPlateauCount));
        int cHi = Mathf.Max(minimumPlateauCount, maximumPlateauCount);
        int count = random.Next(cLo, cHi + 1);

        float rMin = Mathf.Min(smallestPlateauRadius, largestPlateauRadius);
        float rMax = Mathf.Max(smallestPlateauRadius, largestPlateauRadius);
        float hMin = Mathf.Min(minimumPlateauHeight, maximumPlateauHeight);
        float hMax = Mathf.Max(minimumPlateauHeight, maximumPlateauHeight);

        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float radius = Mathf.Lerp(rMin, rMax, (float)random.NextDouble());
                float meters = Mathf.Lerp(hMin, hMax, (float)random.NextDouble());

                Vector2 center = new Vector2(
                    (float)random.NextDouble() * worldSize,
                    (float)random.NextDouble() * worldSize
                );

                if (plateauClearRadius > 0f && (center + terrainOrigin).magnitude < plateauClearRadius + radius) continue;

                plateaus.Add(new Plateau
                {
                    center = center,
                    radius = radius,
                    heightMeters = meters,
                    height = Mathf.Clamp01(meters / normalRange)
                });
                break;
            }
        }

        return plateaus;
    }

    // Smoothly rounds off very tall terrain instead of cutting it flat at the height limit.
    private float SoftCeiling(float h)
    {
        const float knee = 0.8f;
        if (h <= knee) return Mathf.Max(h, 0f);
        float range = 1f - knee;
        return knee + range * (1f - Mathf.Exp(-(h - knee) / range));
    }

    private void LogPlateaus(List<Plateau> plateaus, float extraDepth)
    {
        if (!createPlateaus)
        {
            Debug.Log("RandomOceanFloor: plateaus are off (createPlateaus = false).");
            return;
        }

        Vector3 origin = transform.position;
        float baseY = origin.y + extraDepth;   // world Y of the base of the normal ocean floor

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"RandomOceanFloor: {plateaus.Count} plateau(s).");

        for (int i = 0; i < plateaus.Count; i++)
        {
            Plateau p = plateaus[i];
            sb.AppendLine(
                $"  Plateau {i}: center world (x {origin.x + p.center.x:F1}, z {origin.z + p.center.y:F1}), " +
                $"top y {baseY + p.heightMeters:F1}, " +
                $"diameter {p.radius * 2f:F0}m, height above base {p.heightMeters:F1}m");
        }

        Debug.Log(sb.ToString());
    }

    // Prints each trench's position to the Console (world coordinates) so you can fly to it and look.
    private void LogTrenches(List<Trench> trenches, float extraDepth, int usedSeed)
    {
        if (trenches.Count == 0)
        {
            Debug.Log($"RandomOceanFloor: no trenches generated (createOpenings = {createOpenings}). Seed {usedSeed}.");
            return;
        }

        Vector3 origin = transform.position;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"RandomOceanFloor: {trenches.Count} trench(es). Seed {usedSeed}.");

        for (int i = 0; i < trenches.Count; i++)
        {
            Trench t = trenches[i];
            float angleDeg = Mathf.Atan2(t.sin, t.cos) * Mathf.Rad2Deg;
            float wx = origin.x + t.center.x;
            float wz = origin.z + t.center.y;

            // Bottom of the trench in world Y, sampled from the finished terrain.
            Terrain terrain = GetComponent<Terrain>();
            float bottomY = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + origin.y;

            sb.AppendLine(
                $"  Trench {i}: center world (x {wx:F1}, z {wz:F1}), " +
                $"bottom y {bottomY:F1}, " +
                $"width {t.radius * 2f:F0}m, length {t.length * 2f:F0}m, " +
                $"rotation {angleDeg:F0} deg, depth below floor {extraDepth:F0}m");
        }

        Debug.Log(sb.ToString());
    }

    // 0 = outside every trench, 1 = trench floor, with a steep wall in between.
    private float TrenchMask(Vector2 p, List<Trench> trenches, float edgeNoise)
    {
        float best = 0f;
        float wobble = 1f + (edgeNoise - 0.5f) * 2f * trenchEdgeRoughness;

        for (int i = 0; i < trenches.Count; i++)
        {
            Trench t = trenches[i];
            Vector2 d = p - t.center;

            float lx = (d.x * t.cos + d.y * t.sin) / t.length;
            float lz = (-d.x * t.sin + d.y * t.cos) / t.radius;
            float dist = Mathf.Sqrt(lx * lx + lz * lz) * wobble;

            if (dist > 1f) continue;

            float m = 1f - SmoothStep(1f - trenchWallWidth, 1f, dist);
            if (m > best) best = m;
        }

        return best;
    }

    private float FractalNoise(
        float x,
        float z,
        float scale,
        int octaves
    )
    {
        float value = 0f;
        float amplitude = 1f;
        float frequency = scale;
        float maximum = 0f;

        for (int i = 0; i < octaves; i++)
        {
            value += Mathf.PerlinNoise(
                x * frequency,
                z * frequency
            ) * amplitude;

            maximum += amplitude;
            amplitude *= 0.5f;
            frequency *= 2f;
        }

        return value / maximum;
    }

    private float RidgedNoise(
        float x,
        float z,
        float scale,
        int octaves
    )
    {
        float noise = FractalNoise(x, z, scale, octaves);
        return 1f - Mathf.Abs(noise * 2f - 1f);
    }

    private float SmoothStep(
        float edge0,
        float edge1,
        float value
    )
    {
        float t = Mathf.Clamp01(
            (value - edge0) / (edge1 - edge0)
        );

        return t * t * (3f - 2f * t);
    }
}