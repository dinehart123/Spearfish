using UnityEngine;

/// <summary>
/// Shared helpers that make kelp forests and coral reefs look natural instead of round:
/// stretched, rotated outlines with lumpy edges, and patchy density (dense cores, bare spots).
/// </summary>
public static class NaturalShape
{
    // How far the outline reaches at an angle, as a fraction of the radius (1 = full radius).
    // Two layers of noise: big lobes plus smaller bumps.
    static float Edge(float angle, float roughness, float noiseOffset)
    {
        float cx = Mathf.Cos(angle), sy = Mathf.Sin(angle);
        float n1 = Mathf.PerlinNoise(noiseOffset + cx * 1.5f, noiseOffset + sy * 1.5f);
        float n2 = Mathf.PerlinNoise(noiseOffset + 100f + cx * 4f, noiseOffset + 100f + sy * 4f);
        float n = Mathf.Clamp01((n1 * 0.65f + n2 * 0.35f - 0.2f) / 0.6f);
        return Mathf.Lerp(1f - roughness, 1f, n);
    }

    /// <summary>A random point inside the shape, as an offset from the patch center. Area matches a circle of 'radius'.</summary>
    public static Vector2 Sample(System.Random rng, float radius, float roughness, float centerBias, float elongation, float rotation, float noiseOffset)
    {
        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
        float r = radius * Edge(angle, roughness, noiseOffset) * Mathf.Pow((float)rng.NextDouble(), centerBias);
        float sa = Mathf.Sqrt(Mathf.Max(1f, elongation));
        var p = new Vector2(Mathf.Cos(angle) * r * sa, Mathf.Sin(angle) * r / sa);
        return Rotate(p, rotation);
    }

    /// <summary>True if an offset from the patch center is inside the shape.</summary>
    public static bool Inside(Vector2 offset, float radius, float roughness, float elongation, float rotation, float noiseOffset)
    {
        float sa = Mathf.Sqrt(Mathf.Max(1f, elongation));
        var p = Rotate(offset, -rotation);
        var unit = new Vector2(p.x / sa, p.y * sa);
        return unit.magnitude <= radius * Edge(Mathf.Atan2(unit.y, unit.x), roughness, noiseOffset);
    }

    /// <summary>Radius of a circle that fully contains the stretched shape. Use for keeping other spawners away.</summary>
    public static float BoundingRadius(float radius, float elongation) => radius * Mathf.Sqrt(Mathf.Max(1f, elongation));

    /// <summary>
    /// Patchy density: a slow noise over the ground decides where things grow thick or thin. patchiness 0 = even,
    /// 1 = strong clumps and bare gaps. 'roll' is a random 0..1 number.
    /// </summary>
    public static bool PassesPatchiness(Vector2 world, float noiseOffset, float patchiness, float roll)
    {
        if (patchiness <= 0f) return true;
        float n = Mathf.PerlinNoise(noiseOffset + world.x * 0.07f, noiseOffset + world.y * 0.07f);
        float chance = Mathf.Lerp(1f, Mathf.InverseLerp(0.25f, 0.75f, n), patchiness);
        return roll < chance;
    }

    static Vector2 Rotate(Vector2 v, float a)
    {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
